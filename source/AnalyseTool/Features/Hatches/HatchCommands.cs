using System.ComponentModel;
using System.IO;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Mcp;
using AnalyseTool.Services.Documents;
using AnalyseTool.Services.Hatches;

namespace AnalyseTool.Features.Hatches;

/// <summary>The fill patterns of the active document.</summary>
[McpTool(ReadOnly = true, Title = "Fill patterns")]
[Command(Description = "Lists the fill patterns (hatches) of the active document: id, name, isModel (model pattern: real size; else a drafting pattern: size on paper). The solid fill is left out.")]
public sealed class GetFillPatterns(ActiveDocument document, FillPatternService service) : ICommand<IReadOnlyList<FillPatternInfo>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<FillPatternInfo>> ExecuteAsync(CommandContext context)
    {
        return document.InvokeAsync(service.List, context.CancellationToken);
    }
}

/// <summary>How a drafting pattern lies on its element.</summary>
public enum HatchOrientation
{
    /// <summary>The same in the whole view: it runs on from one element to the next.</summary>
    View,

    /// <summary>Turns with the element.</summary>
    Element,

    /// <summary>Turns with the element, but stays readable like a text.</summary>
    Readable
}

/// <summary>The input of <see cref="CreateFillPattern" />.</summary>
public sealed record CreateFillPatternRequest(
    [property: Description("The name of the pattern.")] string Name,
    [property: Description("The families of parallel lines, in millimetres and degrees, as in a .pat file: a line through (originX, originY) at the angle, repeated every offset, its dashes moved by shift each time. " +
                           "segments: dash, gap, dash, gap …, all positive; empty for a solid line. Bricks 250 x 75: {angle 0, offset 75} and {angle 90, offset 125, shift 75, segments [75, 75]}.")]
    IReadOnlyList<HatchGrid> Grids,
    [property: Description("true: a model pattern, millimetres in the building. false (default): a drafting pattern, millimetres on paper.")] bool IsModel = false,
    [property: Description("How a drafting pattern lies: View (default), Element or Readable. A model pattern always follows its element.")] HatchOrientation Orientation = HatchOrientation.View,
    [property: Description("Give the pattern of this name new lines instead of failing with fill_pattern_exists: everything that uses it changes. Ask the user first.")] bool Overwrite = false);

/// <summary>The result of <see cref="CreateFillPattern" />.</summary>
/// <param name="Pattern">The pattern.</param>
/// <param name="Replaced">It was there before and has new lines now.</param>
public sealed record CreateFillPatternResult(FillPatternInfo Pattern, bool Replaced);

/// <summary>Makes a fill pattern.</summary>
[McpTool(Destructive = true, Title = "Create fill pattern")]
[Command(Description = "Creates a fill pattern (hatch) in the active document from families of parallel lines (MODIFIES the model, one undo step). Fails with fill_pattern_exists when the name is taken and overwrite is not set.")]
public sealed class CreateFillPattern(ActiveDocument document, FillPatternService service) : ICommand<CreateFillPatternRequest, CreateFillPatternResult>
{
    /// <summary>More would only make Revit slow: a drawn pattern of curves has some hundreds.</summary>
    private const int MaxGrids = 2000;

    /// <inheritdoc />
    public Task<CreateFillPatternResult> ExecuteAsync(CreateFillPatternRequest request, CommandContext context)
    {
        Check(request);
        var orientation = request.Orientation switch
        {
            HatchOrientation.Element => FillPatternHostOrientation.ToHost,
            HatchOrientation.Readable => FillPatternHostOrientation.AsText,
            _ => FillPatternHostOrientation.ToView
        };
        return document.InvokeAsync(revitDocument =>
        {
            var (pattern, replaced) = service.Create(revitDocument, request.Name.Trim(), request.IsModel, orientation, request.Grids, request.Overwrite);
            return new CreateFillPatternResult(pattern, replaced);
        }, context.CancellationToken);
    }

    /// <summary>Checked before Revit is reached: its own messages do not say which line is wrong.</summary>
    internal static void Check(CreateFillPatternRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new CommandException(CommandErrorCodes.BadRequest, "The pattern needs a name.");
        }

        if (request.Grids is not { Count: > 0 })
        {
            throw new CommandException(CommandErrorCodes.BadRequest, "The pattern has no lines.");
        }

        if (request.Grids.Count > MaxGrids)
        {
            throw new CommandException(CommandErrorCodes.BadRequest, $"The pattern has {request.Grids.Count} lines, {MaxGrids} are the most: draw it with fewer or longer lines.");
        }

        for (var index = 0; index < request.Grids.Count; index++)
        {
            var grid = request.Grids[index];
            var segments = grid.Segments ?? [];
            var wrong = new[] { grid.Angle, grid.OriginX, grid.OriginY, grid.Shift, grid.Offset }.Concat(segments).Any(value => !double.IsFinite(value)) ? "has a value that is no number"
                : grid.Offset == 0 ? "has no distance (offset) to the next line"
                : segments.Any(length => length < 0) ? "has a negative dash or gap: write both as positive lengths"
                : segments.Count % 2 == 1 ? "has a dash without a gap after it"
                : null;
            if (wrong is not null)
            {
                throw new CommandException(CommandErrorCodes.BadRequest, $"Line {index + 1} {wrong}.");
            }
        }
    }
}

/// <summary>The input of <see cref="ReadPatFile" />.</summary>
public sealed record ReadPatFileRequest([property: Description("The full path of the .pat file.")] string Path);

/// <summary>Reads a hatch file.</summary>
[Command(Description = "Reads the patterns of a .pat file (AutoCAD, Revit): their lines in the unit of the file, and that unit when the file says it.")]
public sealed class ReadPatFile : ICommand<ReadPatFileRequest, PatContent>
{
    /// <inheritdoc />
    public Task<PatContent> ExecuteAsync(ReadPatFileRequest request, CommandContext context)
    {
        try
        {
            return Task.FromResult(PatFile.Read(request.Path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new CommandException(CommandErrorCodes.BadRequest, $"The file could not be read: {exception.Message}");
        }
    }
}

/// <summary>The result of <see cref="GetSelectedLines" />.</summary>
/// <param name="Lines">The lines, millimetres in the model, from their lower left corner; a curve comes in short pieces.</param>
/// <param name="Ignored">How many selected elements are no lines.</param>
/// <param name="ViewScale">The scale of the view (50 for 1:50): a drafting pattern of the same look is that much smaller.</param>
public sealed record SelectedLines(IReadOnlyList<HatchLine> Lines, int Ignored, int ViewScale);

/// <summary>Reads the selected lines, to make a hatch of them.</summary>
[Command(Description = "Reads the lines selected in Revit — detail and model lines, groups of them, outlines of filled regions — in the plane of the active view, in millimetres.")]
public sealed class GetSelectedLines(ActiveDocument document, FillPatternService service) : ICommand<SelectedLines>
{
    /// <inheritdoc />
    public Task<SelectedLines> ExecuteAsync(CommandContext context)
    {
        return document.InvokeUIAsync(uiDocument =>
        {
            var view = uiDocument.Document.ActiveView;
            var (lines, ignored) = service.Lines(uiDocument.Document, view, uiDocument.Selection.GetElementIds());
            return new SelectedLines(lines, ignored, Math.Max(1, view.Scale));
        }, context.CancellationToken);
    }
}
