using AnalyseTool.Sdk.Testing;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

/// <summary>
/// Naming: what a BIM standard (a BEP) says about names — sheets, views, types, families, rooms, materials.
/// The tests that run find what no standard wants: leftovers of copying and names nobody chose. The masks of your
/// office are examples, skipped until you set them: change the pattern, then delete the .Skip(...).
/// The guide: LLM.md next to AnalyseTool, section «Model tests».
/// </summary>
public sealed class Naming : IModelTestSuite
{
    // What copying leaves behind: «Level 1 Copy 1», «Grundriss Kopie 1», «Concrete(1)». Add the word of your Revit
    private const string Leftovers = @"(?i)\b(copy|kopie|copie|copia|копия)\b|\(\d+\)$";

    // Names a template ships with and nobody chose: «Generic - 200mm», «Default». Add the words of your Revit
    private const string Defaults = @"(?i)^(generic|default)\b";

    public void Define(ISuite s)
    {
        s.Name("Naming").Trait("Kind", "Naming");

        // ── Sheets ──────────────────────────────────────────────────────────────────────────────────
        s.Elements<ViewSheet>()
         .Where(sheet => !sheet.IsPlaceholder)
         .Parameter(BuiltInParameter.SHEET_NAME).NotEmpty().NotOneOf("Unnamed").NotMatches(Leftovers)
         .Name("Sheet names are set, with no copy leftovers").Id("sheet-name");

        // Your standard: A-101, S-201…
        s.Elements<ViewSheet>()
         .Where(sheet => !sheet.IsPlaceholder)
         .Parameter(BuiltInParameter.SHEET_NUMBER).Matches(@"^[A-Z]{1,3}-\d{3}$")
         .Name("Sheet numbers follow the standard").Id("sheet-number").Skip("A mask of your office: set it in a suite of your own (New suite › Naming), then delete this Skip");

        // ── Views ───────────────────────────────────────────────────────────────────────────────────
        s.Elements<View>()
         .Where(IsNamedView)
         .Parameter(BuiltInParameter.VIEW_NAME).NotMatches(Leftovers)
         .Name("View names have no copy leftovers").Id("view-name");

        // Your standard: a discipline first — ARC_, STR_, MEP_…
        s.Elements<View>()
         .Where(IsNamedView)
         .Parameter(BuiltInParameter.VIEW_NAME).Matches(@"^(ARC|STR|MEP)_")
         .Name("View names start with the discipline").Id("view-prefix").Skip("A mask of your office: set it in a suite of your own (New suite › Naming), then delete this Skip");

        // ── Types ───────────────────────────────────────────────────────────────────────────────────
        // Checked on what is placed: an unused «Generic» type is Purge's business, a placed one is this test's
        s.Elements(BuiltInCategory.OST_Walls, BuiltInCategory.OST_Floors, BuiltInCategory.OST_Roofs, BuiltInCategory.OST_Ceilings,
                   BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows, BuiltInCategory.OST_Stairs, BuiltInCategory.OST_StairsRailing,
                   BuiltInCategory.OST_Columns, BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_StructuralFraming)
         .TypeName().NotMatches(Leftovers).NotMatches(Defaults)
         .Name("Placed types are no copies and not Generic").Id("type-name");

        // ── Families ────────────────────────────────────────────────────────────────────────────────
        s.Elements<Family>()
         .Value("Family name", family => family.Name).NotMatches(Leftovers)
         .Name("Family names have no copy leftovers").Id("family-name");

        // Your standard: an office prefix — ACME_Door…
        s.Elements<Family>()
         .Where(family => !family.IsInPlace)
         .Value("Family name", family => family.Name).Matches(@"^ACME_")
         .Name("Family names carry the office prefix").Id("family-prefix").Skip("A mask of your office: set it in a suite of your own (New suite › Naming), then delete this Skip");

        // ── Rooms ───────────────────────────────────────────────────────────────────────────────────
        // «Room» is what Revit names a new room: add the word of your Revit (Raum, Pièce…)
        s.Elements<Room>()
         .Where(room => room.Area > 0)
         .Parameter(BuiltInParameter.ROOM_NAME).NotEmpty().NotOneOf("Room", "Raum").NotMatches(Leftovers)
         .Name("Rooms have a name of their own").Id("room-name");

        // ── Materials ───────────────────────────────────────────────────────────────────────────────
        s.Elements<Material>()
         .Value("Material name", material => material.Name).NotMatches(Leftovers)
         .Name("Material names have no copy leftovers").Id("material-name").Severity(TestSeverity.Warning);
    }

    // Views people name: not templates, sheets, browsers or Revit's own «{3D}»
    private static bool IsNamedView(View view)
    {
        return !view.IsTemplate && !view.Name.StartsWith("{")
            && view.ViewType is not (ViewType.DrawingSheet or ViewType.ProjectBrowser or ViewType.SystemBrowser or ViewType.Internal or ViewType.Undefined)
            && !(view is ViewSchedule schedule && (schedule.IsTitleblockRevisionSchedule || schedule.IsInternalKeynoteSchedule));
    }
}
