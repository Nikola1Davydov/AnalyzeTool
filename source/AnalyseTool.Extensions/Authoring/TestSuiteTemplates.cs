namespace AnalyseTool.Extensions.Authoring;

/// <summary>
///     The suites a new file of model tests can start from: the examples of the three kinds, or a suite people run as it is —
///     Model health for any model, Naming for a BIM standard to adapt.
/// </summary>
public static class TestSuiteTemplates
{
    /// <summary>Three example tests, one of each kind: the default.</summary>
    public const string Example = "example";

    /// <summary>What a BIM coordinator checks in any model: warnings, links, CAD, rooms, views and sheets, what to purge.</summary>
    public const string ModelHealth = "model-health";

    /// <summary>Names as a BIM standard wants them: no leftovers of copying, no names nobody chose, masks to adapt.</summary>
    public const string Naming = "naming";

    /// <summary>Every template, the default first.</summary>
    public static IReadOnlyList<string> All { get; } = [Example, ModelHealth, Naming];

    /// <summary>The C# of a new suite from a template; <see langword="null" /> or empty is <see cref="Example" />.</summary>
    /// <exception cref="ArgumentException">An unknown template.</exception>
    public static string Source(string? template, string name)
    {
        var className = ExtensionScaffold.ToClassName(name);
        var title = name.Replace("\"", "\\\"", StringComparison.Ordinal);
        return (string.IsNullOrWhiteSpace(template) ? Example : template.Trim().ToLowerInvariant()) switch
        {
            Example => ExtensionScaffold.TestSuite(name),
            ModelHealth => ModelHealthSource(className, title),
            Naming => NamingSource(className, title),
            _ => throw new ArgumentException($"There is no template '{template}': {string.Join(", ", All)}.", nameof(template))
        };
    }

    private static string ModelHealthSource(string className, string title)
    {
        return $$"""
                 using AnalyseTool.Sdk.Testing;
                 using Autodesk.Revit.DB;
                 using Autodesk.Revit.DB.Architecture;

                 /// <summary>
                 /// Model health: what a BIM coordinator checks in any model — warnings, links and CAD, levels and grids, rooms,
                 /// views and sheets, what to purge. Nothing here depends on a standard: run it as it is, then change the severities
                 /// and delete what your office does not care about.
                 /// An existing model fails many of these at first: accept what is there (the baseline), and from then on only new
                 /// failures count. The guide: LLM.md next to AnalyseTool, section «Model tests».
                 /// </summary>
                 public sealed class {{className}} : IModelTestSuite
                 {
                     public void Define(ISuite s)
                     {
                         s.Name("{{title}}").Trait("Kind", "Health");

                         // ── Revit warnings ──────────────────────────────────────────────────────────────────────────
                         // Duplicates first: they count twice in every schedule and every quantity
                         s.Test("No duplicate instances", m =>
                         {
                             foreach (var warning in m.Document.GetWarnings().Where(IsDuplicate))
                             {
                                 Report(m, warning);
                             }
                         }).Id("duplicate-instances");

                         // Every other warning is a failure of its own: accept today's, and a new one stands out
                         s.Test("No new Revit warnings", m =>
                         {
                             foreach (var warning in m.Document.GetWarnings().Where(warning => !IsDuplicate(warning)))
                             {
                                 Report(m, warning);
                             }
                         }).Id("warnings").Severity(TestSeverity.Warning);

                         // ── Links and CAD ───────────────────────────────────────────────────────────────────────────
                         s.Elements<RevitLinkInstance>()
                          .Check("Revit link is pinned", (link, m) => m.Assert.True(link.Pinned, "The link is not pinned: one drag moves the whole model"))
                          .Fix("Pin", link => link.Pinned = true)
                          .Id("links-pinned");

                         s.Elements<RevitLinkType>()
                          .Check("Revit link is loaded", (link, m) => m.Assert.True(RevitLinkType.IsLoaded(m.Document, link.Id), "The link is not loaded"))
                          .Id("links-loaded").Severity(TestSeverity.Warning);

                         // An absolute path (C:\Users\…) breaks when the project folder moves or a colleague opens it
                         s.Elements<RevitLinkType>()
                          .Where(link => link.IsExternalFileReference())
                          .Check("Revit link has a relative path", (link, m) =>
                              m.Assert.True(link.GetExternalFileReference().PathType != PathType.Absolute, "The link has an absolute path"))
                          .Id("links-relative").Severity(TestSeverity.Warning);

                         s.Elements<ImportInstance>()
                          .Check("CAD is linked, not imported", (cad, m) => m.Assert.True(cad.IsLinked, "Imported CAD: it bloats the model — link it instead"))
                          .Id("cad-imported").Severity(TestSeverity.Warning);

                         s.Elements<ImportInstance>()
                          .Where(cad => cad.IsLinked)
                          .Check("Linked CAD is pinned", (cad, m) => m.Assert.True(cad.Pinned, "The CAD link is not pinned"))
                          .Fix("Pin", cad => cad.Pinned = true)
                          .Id("cad-pinned").Severity(TestSeverity.Warning);

                         // ── Levels and grids ────────────────────────────────────────────────────────────────────────
                         s.Elements<Level>()
                          .Check("Level is pinned", (level, m) => m.Assert.True(level.Pinned, "The level is not pinned"))
                          .Fix("Pin", level => level.Pinned = true)
                          .Id("levels-pinned").Severity(TestSeverity.Warning);

                         s.Elements<Grid>()
                          .Check("Grid is pinned", (grid, m) => m.Assert.True(grid.Pinned, "The grid is not pinned"))
                          .Fix("Pin", grid => grid.Pinned = true)
                          .Id("grids-pinned").Severity(TestSeverity.Warning);

                         // ── Rooms ───────────────────────────────────────────────────────────────────────────────────
                         s.Elements<Room>()
                          .Check("Room is placed", (room, m) => m.Assert.True(room.Location != null, "The room is not placed"))
                          .Fix("Delete the room", room => room.Document.Delete(room.Id))
                          .Id("rooms-placed").Severity(TestSeverity.Warning);

                         s.Elements<Room>()
                          .Where(room => room.Location != null)
                          .Check("Room is enclosed", (room, m) => m.Assert.True(room.Area > 0, "The room is placed but not enclosed: its area is 0"))
                          .Id("rooms-enclosed");

                         // ── Views and sheets ────────────────────────────────────────────────────────────────────────
                         s.Elements<ViewSheet>()
                          .Where(sheet => !sheet.IsPlaceholder)
                          .Check("Sheet is not empty", (sheet, m) =>
                              m.Assert.True(sheet.GetAllPlacedViews().Count > 0 || HasSchedule(sheet), "The sheet shows no view and no schedule"))
                          .Id("sheets-not-empty").Severity(TestSeverity.Warning);

                         // Working views are fine: worth knowing, nothing to fix
                         s.Test("Views are on sheets", m =>
                         {
                             var placed = m.Elements<Viewport>().Select(viewport => viewport.ViewId).ToHashSet();
                             m.Assert.Empty(m.Elements<View>().Where(view => BelongsOnSheet(view) && !placed.Contains(view.Id)), "The view is on no sheet");
                         }).Id("views-on-sheets").Severity(TestSeverity.Info);

                         // ── Content ─────────────────────────────────────────────────────────────────────────────────
                         // Collected through the in-place families: there are few of them, and many family instances
                         s.Test("No in-place families", m =>
                         {
                             foreach (var family in m.Elements<Family>().Where(family => family.IsInPlace))
                             {
                                 foreach (var symbol in family.GetFamilySymbolIds())
                                 {
                                     m.Assert.Empty(new FilteredElementCollector(m.Document).WherePasses(new FamilyInstanceFilter(m.Document, symbol)),
                                         "In-place family: hard to reuse and to schedule — make it a loadable family");
                                 }
                             }
                         }).Id("in-place-families").Severity(TestSeverity.Warning);

                         s.Elements<Group>()
                          .Check("Group holds more than one element", (group, m) => m.Assert.True(group.GetMemberIds().Count > 1, "The group holds one element"))
                          .Fix("Ungroup", group => group.UngroupMembers())
                          .Id("groups-single").Severity(TestSeverity.Info);

                         // What Purge Unused would remove. Revit works it out for the whole model: slow on a large one
                         s.Test("Nothing to purge", m =>
                             m.Assert.Empty(m.Document.GetUnusedElements(new HashSet<ElementId>()).Select(id => m.Document.GetElement(id)).Where(element => element != null),
                                 "Unused: Purge Unused removes it"))
                          .Id("purge").Severity(TestSeverity.Info).Slow();

                         // ── Project ─────────────────────────────────────────────────────────────────────────────────
                         s.Test("Project information is filled", m =>
                         {
                             var project = m.Document.ProjectInformation;
                             m.Assert.NotEmpty(project, BuiltInParameter.PROJECT_NAME);
                             m.Assert.NotEmpty(project, BuiltInParameter.PROJECT_NUMBER);
                             m.Assert.NotEmpty(project, BuiltInParameter.CLIENT_NAME);
                         }).Id("project-information").Severity(TestSeverity.Warning);
                     }

                     private static bool IsDuplicate(FailureMessage warning)
                     {
                         return warning.GetFailureDefinitionId() == BuiltInFailures.OverlapFailures.DuplicateInstances;
                     }

                     // A warning points at its elements; its text keeps two warnings of one element apart in the baseline
                     private static void Report(IModelTestContext m, FailureMessage warning)
                     {
                         var elements = warning.GetFailingElements().Concat(warning.GetAdditionalElements())
                             .Select(id => m.Document.GetElement(id))
                             .Where(element => element != null)
                             .ToList();
                         var text = warning.GetDescriptionText();
                         m.Assert.Fail(text, new Evidence { Element = elements.FirstOrDefault(), Related = elements.Skip(1).ToList(), Key = text });
                     }

                     private static bool HasSchedule(ViewSheet sheet)
                     {
                         return new FilteredElementCollector(sheet.Document, sheet.Id)
                             .OfClass(typeof(ScheduleSheetInstance))
                             .Cast<ScheduleSheetInstance>()
                             .Any(schedule => !schedule.IsTitleblockRevisionSchedule);
                     }

                     // Plans, sections, elevations, details, drafting and 3D views — not templates, sheets, schedules or legends,
                     // not Revit's own «{3D}», and not a view whose dependent views go on the sheets instead
                     private static bool BelongsOnSheet(View view)
                     {
                         if (view.IsTemplate || view.Name.StartsWith("{") || view.GetDependentViewIds().Count > 0)
                         {
                             return false;
                         }

                         return view.ViewType is ViewType.FloorPlan or ViewType.CeilingPlan or ViewType.EngineeringPlan or ViewType.AreaPlan
                             or ViewType.Elevation or ViewType.Section or ViewType.Detail or ViewType.DraftingView or ViewType.ThreeD;
                     }
                 }

                 """;
    }

    private static string NamingSource(string className, string title)
    {
        return $$"""
                 using AnalyseTool.Sdk.Testing;
                 using Autodesk.Revit.DB;
                 using Autodesk.Revit.DB.Architecture;

                 /// <summary>
                 /// Naming: what a BIM standard (a BEP) says about names — sheets, views, types, families, rooms, materials.
                 /// The tests that run find what no standard wants: leftovers of copying and names nobody chose. The masks of your
                 /// office are examples, skipped until you set them: change the pattern, then delete the .Skip(...).
                 /// The guide: LLM.md next to AnalyseTool, section «Model tests».
                 /// </summary>
                 public sealed class {{className}} : IModelTestSuite
                 {
                     // What copying leaves behind: «Level 1 Copy 1», «Grundriss Kopie 1», «Concrete(1)». Add the word of your Revit
                     private const string Leftovers = @"(?i)\b(copy|kopie|copie|copia)\b|\(\d+\)$";

                     // Names a template ships with and nobody chose: «Generic - 200mm», «Default». Add the words of your Revit
                     private const string Defaults = @"(?i)^(generic|default)\b";

                     public void Define(ISuite s)
                     {
                         s.Name("{{title}}").Trait("Kind", "Naming");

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

                 """;
    }
}
