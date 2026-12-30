using AnalyseTool.Features.Hatches;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Services.Hatches;

namespace AnalyseTool.Tests.Hatches;

/// <summary>Hatch files of AutoCAD and Revit, and what a pattern must have before Revit is asked.</summary>
public sealed class PatFileTests
{
    [Test]
    public async Task Parse_RevitFile_ReadsUnitTypeAndLines()
    {
        var content = PatFile.Parse("""
            ;%UNITS=MM
            *Brick, 250 x 75
            ;%TYPE=MODEL
            0, 0,0, 0,75
            90, 0,0, 75,125, 75,-75 ; joints
            *Lines
            ;%TYPE=DRAFTING
            45, 0,0, 0,3
            """);

        var brick = content.Patterns[0];
        using (Assert.Multiple())
        {
            await Assert.That(content.MillimetersPerUnit).IsEqualTo(1);
            await Assert.That(content.Problems).IsEmpty();
            await Assert.That(content.Patterns.Select(pattern => $"{pattern.Name}|{pattern.Description}|{pattern.IsModel}")).IsEquivalentTo(["Brick|250 x 75|True", "Lines||False"]);
            await Assert.That(brick.Grids[0].Segments).IsEmpty();
            await Assert.That(brick.Grids[1]).IsEquivalentTo(new HatchGrid(90, 0, 0, 75, 125, [75, 75]));
        }
    }

    [Test]
    public async Task Parse_AutoCadFile_HasNoUnit_AndABadLineIsNamed()
    {
        var content = PatFile.Parse("*ANSI31, iron\r\n45, 0,0, 0,.125\r\nnonsense\r\n*EMPTY\r\n");

        using (Assert.Multiple())
        {
            await Assert.That(content.MillimetersPerUnit).IsNull();
            await Assert.That(content.Patterns.Single().Grids.Single().Offset).IsEqualTo(0.125);
            await Assert.That(content.Problems).HasCount(2);
            await Assert.That(content.Problems[0]).Contains("Line 3");
        }
    }

    [Test]
    [Arguments("0, 0,0, 0,1, -2,3", 2, "3,2")]
    [Arguments("0, 0,0, 0,1, 3,-2,1", -1, "4,2")]
    [Arguments("0, 0,0, 0,1, 1,2,-3", 0, "3,3")]
    [Arguments("0, 0,0, 0,1, 0,-3", 0, "0,3")]
    [Arguments("0, 0,0, 0,1, -1,3,-2", 1, "3,3")]
    [Arguments("0, 0,0, 0,1, 5", 0, "")]
    public async Task Parse_Dashes_BeginWithADashAndEndWithAGap(string line, double originX, string segments)
    {
        var grid = PatFile.Parse("*A\n" + line).Patterns.Single().Grids.Single();

        using (Assert.Multiple())
        {
            await Assert.That(grid.OriginX).IsEqualTo(originX);
            await Assert.That(string.Join(",", grid.Segments)).IsEqualTo(segments);
        }
    }

    [Test]
    public async Task Parse_NegativeOffset_IsTurned()
    {
        var grid = PatFile.Parse("*A\n0, 0,0, 2,-3, 1,-1").Patterns.Single().Grids.Single();

        await Assert.That((grid.Shift, grid.Offset)).IsEqualTo((-2, 3));
    }

    [Test]
    [Arguments(0, new double[0], "offset")]
    [Arguments(1, new double[] { 1 }, "without a gap")]
    [Arguments(1, new double[] { 1, -1 }, "negative")]
    public async Task Create_WrongLine_IsNamedBeforeRevitIsAsked(double offset, double[] segments, string message)
    {
        var request = new CreateFillPatternRequest("A", [new HatchGrid(0, 0, 0, 0, 1, []), new HatchGrid(0, 0, 0, 0, offset, segments)]);

        var error = await Assert.That(() => CreateFillPattern.Check(request)).Throws<CommandException>();

        await Assert.That(error!.Message).Contains("Line 2").And.Contains(message);
    }
}
