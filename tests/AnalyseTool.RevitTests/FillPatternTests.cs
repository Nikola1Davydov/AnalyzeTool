using AnalyseTool.Hosting.Commands;
using AnalyseTool.Services.Hatches;

namespace AnalyseTool.RevitTests;

/// <summary>Fill patterns in a real document: sizes, angles and dashes as Revit holds them.</summary>
public sealed class FillPatternTests : SeededModel
{
    private static readonly HatchGrid[] Bricks = [new(0, 0, 0, 0, 75, []), new(90, 0, 0, 75, 125, [75, 75])];
    private readonly FillPatternService _service = new();

    [Test]
    public async Task Create_ModelPattern_HasTheLinesInFeetAndTheirDirection()
    {
        var (pattern, replaced) = _service.Create(Document, "Bricks", true, FillPatternHostOrientation.ToView, Bricks, false);

        var fill = ((FillPatternElement)Document.GetElement(new ElementId(pattern.Id))).GetFillPattern();
        var joints = fill.GetFillGrids()[1];
        using (Assert.Multiple())
        {
            await Assert.That(replaced).IsFalse();
            await Assert.That(fill.Target).IsEqualTo(FillPatternTarget.Model);
            await Assert.That(joints.Offset * 304.8).IsEqualTo(125).Within(1e-6);
            await Assert.That(joints.GetSegments()[0] * 304.8).IsEqualTo(75).Within(1e-6);
            // Radians, not degrees: a line of 90 degrees goes up
            await Assert.That(joints.GetSegmentDirection().V).IsEqualTo(1).Within(1e-6);
            await Assert.That(_service.List(Document).Any(item => item.Name == "Bricks" && item.IsModel)).IsTrue();
        }
    }

    [Test]
    public async Task Create_NameTaken_FailsUnlessItMayReplace()
    {
        var first = _service.Create(Document, "Bricks", false, FillPatternHostOrientation.ToView, Bricks, false);

        var error = await Assert.That(() => _service.Create(Document, "bricks", false, FillPatternHostOrientation.ToView, Bricks, false)).Throws<CommandException>();
        var second = _service.Create(Document, "bricks", false, FillPatternHostOrientation.ToView, [new HatchGrid(45, 0, 0, 0, 3, [])], true);

        using (Assert.Multiple())
        {
            await Assert.That(error!.Code).IsEqualTo(HatchErrorCodes.Exists);
            await Assert.That(second.Replaced).IsTrue();
            await Assert.That(second.Pattern.Id).IsEqualTo(first.Pattern.Id);
        }
    }
}
