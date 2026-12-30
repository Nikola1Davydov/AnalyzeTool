using AnalyseTool.Hosting.Commands;
using AnalyseTool.Services.Parameters;
using Microsoft.Extensions.Logging;

namespace AnalyseTool.Services.Hatches;

/// <summary>A fill pattern of the document.</summary>
/// <param name="Id">Its element id.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsModel">A model pattern; else a drafting one.</param>
public sealed record FillPatternInfo(long Id, string Name, bool IsModel);

/// <summary>A line piece in the plane of the view, millimetres.</summary>
public sealed record HatchLine(double X1, double Y1, double X2, double Y2);

/// <summary>Reads and writes fill patterns. Call it on the Revit thread.</summary>
public sealed class FillPatternService(ILogger<FillPatternService>? logger = null)
{
    private const double MillimetersPerFoot = 304.8;

    /// <summary>The fill patterns of the document, without the solid one: nobody can make another of it.</summary>
    public IReadOnlyList<FillPatternInfo> List(Document document)
    {
        return Elements(document)
            .Select(element => (Element: element, Pattern: element.GetFillPattern()))
            .Where(item => !item.Pattern.IsSolidFill)
            .Select(item => new FillPatternInfo(item.Element.Id.Value, item.Element.Name, item.Pattern.Target == FillPatternTarget.Model))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Creates a fill pattern, or gives an existing one of the same name and kind new lines.</summary>
    /// <param name="document">The document.</param>
    /// <param name="name">The name.</param>
    /// <param name="isModel">A model pattern: real size, moves with the element. Else a drafting one: size on paper.</param>
    /// <param name="orientation">How a drafting pattern lies; a model pattern always follows its host.</param>
    /// <param name="grids">The lines, millimetres.</param>
    /// <param name="overwrite">Replace the pattern of this name.</param>
    /// <returns>The pattern, and whether it was there before.</returns>
    public (FillPatternInfo Pattern, bool Replaced) Create(Document document, string name, bool isModel, FillPatternHostOrientation orientation, IReadOnlyList<HatchGrid> grids, bool overwrite)
    {
        var target = isModel ? FillPatternTarget.Model : FillPatternTarget.Drafting;
        var existing = Elements(document).FirstOrDefault(element => string.Equals(element.Name, name, StringComparison.OrdinalIgnoreCase) && element.GetFillPattern().Target == target);
        if (existing is not null && !overwrite)
        {
            throw new CommandException(HatchErrorCodes.Exists, $"There is a fill pattern «{existing.Name}» already.");
        }

        if (existing?.GetFillPattern().IsSolidFill == true)
        {
            throw new CommandException(CommandErrorCodes.BadRequest, $"«{existing.Name}» is the solid fill of Revit: choose another name.");
        }

        using var transaction = new Transaction(document, existing is null ? $"Create fill pattern «{name}»" : $"Change fill pattern «{name}»");
        transaction.Start();
        var failures = CollectingFailuresPreprocessor.Apply(transaction, logger);
        FillPatternElement element;
        try
        {
            using var pattern = new FillPattern(existing?.Name ?? name, target, isModel ? FillPatternHostOrientation.ToHost : orientation);
            pattern.SetFillGrids(grids.Select(ToRevit).ToList());
            // Revit does not draw a dash of zero length: this gives the dots a size
            pattern.ExpandDots();
            if (existing is null)
            {
                element = FillPatternElement.Create(document, pattern);
            }
            else
            {
                existing.SetFillPattern(pattern);
                element = existing;
            }
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException exception)
        {
            // Too dense, a name it does not take: only Revit knows its limits
            throw new CommandException(HatchErrorCodes.Refused, $"Revit does not take this pattern: {exception.Message}");
        }

        if (failures.RollbackReason(transaction.Commit()) is { } reason)
        {
            throw new CommandException(HatchErrorCodes.Refused, reason);
        }

        return (new FillPatternInfo(element.Id.Value, element.Name, isModel), existing is not null);
    }

    /// <summary>The selected lines as seen in the view: detail and model lines, also those in a group, and the outlines of filled regions.</summary>
    /// <param name="document">The document.</param>
    /// <param name="view">The view whose plane they are drawn in.</param>
    /// <param name="ids">The selected elements.</param>
    /// <returns>The lines from their lower left corner, curves as short pieces; and how many elements were none.</returns>
    public (IReadOnlyList<HatchLine> Lines, int Ignored) Lines(Document document, View view, IEnumerable<ElementId> ids)
    {
        var lines = new List<HatchLine>();
        var ignored = 0;
        var queue = new Queue<ElementId>(ids);
        while (queue.TryDequeue(out var id))
        {
            switch (document.GetElement(id))
            {
                case Group group:
                    foreach (var member in group.GetMemberIds())
                    {
                        queue.Enqueue(member);
                    }

                    break;
                case CurveElement { GeometryCurve: { } curve }:
                    Add(curve);
                    break;
                case FilledRegion region:
                    foreach (var curve in region.GetBoundaries().SelectMany(loop => loop))
                    {
                        Add(curve);
                    }

                    break;
                default:
                    ignored++;
                    break;
            }
        }

        if (lines.Count == 0)
        {
            return (lines, ignored);
        }

        var left = lines.Min(line => Math.Min(line.X1, line.X2));
        var bottom = lines.Min(line => Math.Min(line.Y1, line.Y2));
        return (lines.Select(line => new HatchLine(line.X1 - left, line.Y1 - bottom, line.X2 - left, line.Y2 - bottom)).ToList(), ignored);

        void Add(Curve curve)
        {
            // An endless line has no ends to repeat
            if (!curve.IsBound && !curve.IsCyclic)
            {
                return;
            }

            var points = curve.Tessellate();
            for (var index = 1; index < points.Count; index++)
            {
                var line = new HatchLine(X(points[index - 1]), Y(points[index - 1]), X(points[index]), Y(points[index]));
                // A model line that runs into the depth of the view is a point there
                if (Math.Abs(line.X1 - line.X2) + Math.Abs(line.Y1 - line.Y2) > 1e-6)
                {
                    lines.Add(line);
                }
            }
        }

        double X(XYZ point) => point.DotProduct(view.RightDirection) * MillimetersPerFoot;

        double Y(XYZ point) => point.DotProduct(view.UpDirection) * MillimetersPerFoot;
    }

    private static IEnumerable<FillPatternElement> Elements(Document document)
    {
        return new FilteredElementCollector(document).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>();
    }

    private static FillGrid ToRevit(HatchGrid grid)
    {
        var result = new FillGrid
        {
            Angle = grid.Angle * Math.PI / 180,
            Origin = new UV(grid.OriginX / MillimetersPerFoot, grid.OriginY / MillimetersPerFoot),
            Shift = grid.Shift / MillimetersPerFoot,
            Offset = grid.Offset / MillimetersPerFoot
        };
        // A caller may leave out the dashes of a solid line
        result.SetSegments((grid.Segments ?? []).Select(length => length / MillimetersPerFoot).ToList());
        return result;
    }
}

/// <summary>The error codes of the hatch commands.</summary>
public static class HatchErrorCodes
{
    /// <summary>A fill pattern of this name is there and may not be replaced.</summary>
    public const string Exists = "fill_pattern_exists";

    /// <summary>Revit did not take the pattern.</summary>
    public const string Refused = "fill_pattern_refused";
}
