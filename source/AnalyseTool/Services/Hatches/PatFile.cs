using System.Globalization;
using System.IO;
using System.Text;

namespace AnalyseTool.Services.Hatches;

/// <summary>One family of parallel lines of a fill pattern, as a <c>.pat</c> file and Revit describe it.</summary>
/// <param name="Angle">The direction of the lines, degrees from the horizontal.</param>
/// <param name="OriginX">A point of the first line, where its first dash starts.</param>
/// <param name="OriginY">See <paramref name="OriginX" />.</param>
/// <param name="Shift">How far the dashes of the next line move along it.</param>
/// <param name="Offset">The distance to the next line; not zero.</param>
/// <param name="Segments">Dash, gap, dash, gap …, all positive; a dash of 0 is a dot. Empty for a solid line.</param>
public sealed record HatchGrid(double Angle, double OriginX, double OriginY, double Shift, double Offset, IReadOnlyList<double> Segments);

/// <summary>A pattern of a <c>.pat</c> file.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Description">The text after the name.</param>
/// <param name="IsModel"><see langword="true" /> for <c>;%TYPE=MODEL</c>.</param>
/// <param name="Grids">Its lines, in the unit of the file.</param>
public sealed record PatPattern(string Name, string? Description, bool IsModel, IReadOnlyList<HatchGrid> Grids);

/// <summary>What a <c>.pat</c> file holds.</summary>
/// <param name="MillimetersPerUnit">The unit by <c>;%UNITS</c>; <see langword="null" /> when the file does not say it.</param>
/// <param name="Patterns">The patterns that could be read.</param>
/// <param name="Problems">What could not be read, with the line.</param>
public sealed record PatContent(double? MillimetersPerUnit, IReadOnlyList<PatPattern> Patterns, IReadOnlyList<string> Problems);

/// <summary>Reads the hatch files of AutoCAD and Revit.</summary>
public static class PatFile
{
    /// <summary>Reads a file; one without UTF-8 is taken as Latin-1, so a German name of an old file stays readable.</summary>
    public static PatContent Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(bytes);
        }

        return Parse(text);
    }

    /// <summary>Reads the text of a file.</summary>
    public static PatContent Parse(string text)
    {
        double? unit = null;
        var patterns = new List<PatPattern>();
        var problems = new List<string>();
        (string Name, string? Description)? header = null;
        var isModel = false;
        var grids = new List<HatchGrid>();
        var number = 0;

        foreach (var raw in text.Split('\n'))
        {
            number++;
            var line = raw.Trim();
            if (line.StartsWith(";%", StringComparison.Ordinal))
            {
                var setting = line[2..].Split(';')[0].Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
                switch (setting)
                {
                    case "UNITS=MM":
                        unit = 1;
                        break;
                    case "UNITS=INCH":
                        unit = 25.4;
                        break;
                    case "TYPE=MODEL":
                        isModel = true;
                        break;
                    case "TYPE=DRAFTING":
                        isModel = false;
                        break;
                }

                continue;
            }

            line = line.Split(';')[0].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == '*')
            {
                Finish();
                var comma = line.IndexOf(',');
                header = comma < 0 ? (line[1..].Trim(), null) : (line[1..comma].Trim(), line[(comma + 1)..].Trim());
                continue;
            }

            if (header is null)
            {
                problems.Add($"Line {number}: there is no pattern name (*NAME) before it.");
                continue;
            }

            if (ParseGrid(line) is { } grid)
            {
                grids.Add(grid);
            }
            else
            {
                problems.Add($"Line {number}: «{line}» is not angle, x, y, shift, offset, dashes.");
            }
        }

        Finish();
        return new PatContent(unit, patterns, problems);

        void Finish()
        {
            if (header is { } current && grids.Count > 0)
            {
                patterns.Add(new PatPattern(current.Name, string.IsNullOrEmpty(current.Description) ? null : current.Description, isModel, grids.ToList()));
            }
            else if (header is { } empty)
            {
                problems.Add($"«{empty.Name}» has no lines.");
            }

            grids.Clear();
            isModel = false;
        }
    }

    private static HatchGrid? ParseGrid(string line)
    {
        var values = new List<double>();
        foreach (var part in line.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            {
                return null;
            }

            values.Add(value);
        }

        if (values.Count < 5 || values[4] == 0)
        {
            return null;
        }

        var (segments, moved) = Dashes(values.Skip(5).ToList());
        // Counted the other way, the lines are the same: a distance below zero is one above it with the shift turned
        var angle = values[0] * Math.PI / 180;
        return new HatchGrid(values[0], values[1] + moved * Math.Cos(angle), values[2] + moved * Math.Sin(angle), Math.Sign(values[4]) * values[3], Math.Abs(values[4]), segments);
    }

    /// <summary>
    ///     A dash is positive, a gap negative. Revit wants them by turns, a dash first and a gap last: neighbours of one kind
    ///     are joined, also the last with the first, because the line repeats them.
    /// </summary>
    /// <returns>The dashes, and how far along the line the first of them starts now.</returns>
    private static (List<double> Segments, double Moved) Dashes(List<double> values)
    {
        // Nothing but dashes is a solid line; a dot alone needs a gap too
        if (!values.Any(value => value < 0))
        {
            return ([], 0);
        }

        var parts = new List<(bool Dash, double Length)>();
        foreach (var value in values)
        {
            var dash = value >= 0;
            if (parts.Count > 0 && parts[^1].Dash == dash)
            {
                parts[^1] = (dash, parts[^1].Length + Math.Abs(value));
            }
            else
            {
                parts.Add((dash, Math.Abs(value)));
            }
        }

        if (!parts.Any(part => part.Dash))
        {
            return ([], 0);
        }

        var moved = 0d;
        if (!parts[0].Dash)
        {
            // The gap at the start goes to the end
            moved = parts[0].Length;
            parts.Add(parts[0]);
            parts.RemoveAt(0);
            if (!parts[^2].Dash)
            {
                parts[^2] = (false, parts[^2].Length + parts[^1].Length);
                parts.RemoveAt(parts.Count - 1);
            }
        }
        else if (parts[^1].Dash)
        {
            // The dash at the end runs into the first one of the next round
            moved = -parts[^1].Length;
            parts[0] = (true, parts[0].Length + parts[^1].Length);
            parts.RemoveAt(parts.Count - 1);
        }

        return (parts.Select(part => part.Length).ToList(), moved);
    }
}
