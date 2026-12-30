using System.Globalization;
using System.IO;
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
public sealed class ModelHealth : IModelTestSuite
{
    // A larger file opens, syncs and saves slowly: the limit is a matter of the project
    private const int MaxFileSizeMb = 500;

    public void Define(ISuite s)
    {
        s.Name("Model health").Trait("Kind", "Health");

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
         .Where(link => !link.IsNestedLink)
         .Check("Revit link is loaded", (link, m) =>
         {
             var status = link.GetLinkedFileStatus();
             m.Assert.True(status == LinkedFileStatus.Loaded, $"The link is not loaded: {status}");
         })
         .Id("links-loaded").Severity(TestSeverity.Warning);

        // An absolute path (C:\Users\…) breaks when the project folder moves or a colleague opens it
        s.Elements<RevitLinkType>()
         .Where(link => !link.IsNestedLink && link.IsExternalFileReference())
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
         .Check("Grid is pinned", (grid, m) => m.Assert.True(Whole(grid).Pinned, "The grid is not pinned"))
         .Fix("Pin", grid => Whole(grid).Pinned = true)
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
         .Check("Sheet is not empty", (sheet, m) => m.Assert.True(HasContent(sheet), "There is nothing on the sheet but its title block"))
         .Id("sheets-not-empty").Severity(TestSeverity.Warning);

        // Working views are fine: worth knowing, nothing to fix
        s.Test("Views are on sheets", m =>
        {
            var placed = PlacedViews(m);
            var starting = StartingViewSettings.GetStartingViewSettings(m.Document).ViewId;
            m.Assert.Empty(m.Elements<View>().Where(view => BelongsOnSheet(view) && view.Id != starting && !placed.Contains(view.Id)), "The view is on no sheet");
        }).Id("views-on-sheets").Severity(TestSeverity.Info);

        s.Test("Views on sheets have a template", m =>
        {
            var placed = PlacedViews(m);
            m.Assert.Empty(m.Elements<View>().Where(view => BelongsOnSheet(view) && placed.Contains(view.Id) && view.ViewTemplateId == ElementId.InvalidElementId),
                "The view is on a sheet, but has no view template");
        }).Id("views-have-template").Severity(TestSeverity.Info);

        // Used by a view, or given to new views by their type
        s.Test("View templates are used", m =>
        {
            var used = m.Elements<View>().Where(view => !view.IsTemplate).Select(view => view.ViewTemplateId)
                .Concat(m.Elements<ViewFamilyType>().Select(type => type.DefaultTemplateId))
                .ToHashSet();
            m.Assert.Empty(m.Elements<View>().Where(view => view.IsTemplate && !used.Contains(view.Id)), "No view and no view type uses the template");
        }).Id("templates-used").Severity(TestSeverity.Info);

        // Looks at the plan you have open, not at every plan of the model
        s.Test("Doors, windows and rooms of the open plan have a tag", m =>
        {
            var view = m.Document.ActiveView;
            if (view is not { ViewType: ViewType.FloorPlan, IsTemplate: false })
            {
                m.Assert.Inconclusive("Open a floor plan: this test looks at the active view");
                return;
            }

            var tagged = new FilteredElementCollector(m.Document, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>()
                .SelectMany(tag => tag.GetTaggedLocalElementIds())
                .Concat(new FilteredElementCollector(m.Document, view.Id).OfClass(typeof(SpatialElementTag)).OfType<RoomTag>().Select(tag => tag.TaggedLocalRoomId))
                .ToHashSet();
            var filter = new ElementMulticategoryFilter(new[] { BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows, BuiltInCategory.OST_Rooms });
            m.Assert.Empty(new FilteredElementCollector(m.Document, view.Id).WhereElementIsNotElementType().WherePasses(filter).Where(element => !tagged.Contains(element.Id)),
                $"No tag in «{view.Name}»");
        }).Id("tags-in-view").Severity(TestSeverity.Info);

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

        s.Elements<GroupType>()
         .Where(group => group.Category?.BuiltInCategory == BuiltInCategory.OST_IOSModelGroups)
         .Check("Model group is placed more than once", (group, m) => m.Assert.True(group.Groups.Size != 1, "The group is placed once: it only costs time"))
         .Id("groups-placed-once").Severity(TestSeverity.Info);

        // A hint, not a proof: the values of the parameters and the layers are the same, only the name differs
        s.Test("No duplicate types", m =>
        {
            foreach (var group in TypesPeopleName(m).GroupBy(type => { m.Cancellation.ThrowIfCancellationRequested(); return Signature(type); }).Where(group => group.Count() > 1))
            {
                var types = group.OrderBy(type => type.Id.Value).ToList();
                foreach (var type in types.Skip(1))
                {
                    m.Assert.Fail($"The type has the same values as «{types[0].Name}»", new Evidence { Element = type, Related = [types[0]] });
                }
            }
        }).Id("duplicate-types").Severity(TestSeverity.Info).Slow();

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

        s.Test($"File is smaller than {MaxFileSizeMb} MB", m =>
        {
            var path = m.Document.PathName;
            if (m.Document.IsModelInCloud || !File.Exists(path))
            {
                m.Assert.Inconclusive("The model is not a saved file on a disk: its size is not known");
                return;
            }

            var size = new FileInfo(path).Length / 1024 / 1024;
            m.Assert.True(size <= MaxFileSizeMb, $"The file has {size} MB", new Evidence { Key = "size" });
        }).Id("file-size").Severity(TestSeverity.Info);
    }

    private static bool IsDuplicate(FailureMessage warning)
    {
        return warning.GetFailureDefinitionId() == BuiltInFailures.OverlapFailures.DuplicateInstances;
    }

    // Revit pins a grid of several segments only as a whole, not a segment of it
    private static Element Whole(Grid grid)
    {
        return grid.Document.GetElement(MultiSegmentGrid.GetMultiSegementGridId(grid)) ?? grid;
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

    // Views, schedules, or what is drawn on the sheet itself: a cover sheet of text and images is not empty
    private static bool HasContent(ViewSheet sheet)
    {
        return sheet.GetAllPlacedViews().Count > 0
            || new FilteredElementCollector(sheet.Document).WherePasses(new ElementOwnerViewFilter(sheet.Id)).Any(element => element
                is TextNote or ImageInstance or CurveElement or FilledRegion or ImportInstance
                or ScheduleSheetInstance { IsTitleblockRevisionSchedule: false }
                || element is FamilyInstance && element.Category?.BuiltInCategory != BuiltInCategory.OST_TitleBlocks);
    }

    private static HashSet<ElementId> PlacedViews(IModelTestContext m)
    {
        return m.Elements<Viewport>().Select(viewport => viewport.ViewId).ToHashSet();
    }

    // Loadable families, walls, floors, roofs, ceilings. Not stacked walls: their parts are no parameters, so two
    // different ones would look the same
    private static IEnumerable<ElementType> TypesPeopleName(IModelTestContext m)
    {
        return m.Elements<FamilySymbol>().Cast<ElementType>()
            .Concat(m.Elements<HostObjAttributes>().Where(type => type is not WallType { Kind: WallKind.Stacked }));
    }

    // Everything that tells two types apart, but the name
    private static string Signature(ElementType type)
    {
        BuiltInParameter[] ignored =
        [
            BuiltInParameter.SYMBOL_NAME_PARAM, BuiltInParameter.ALL_MODEL_TYPE_NAME, BuiltInParameter.SYMBOL_FAMILY_AND_TYPE_NAMES_PARAM,
            BuiltInParameter.IFC_TYPE_GUID, BuiltInParameter.ELEM_PARTITION_PARAM, BuiltInParameter.EDITED_BY
        ];
        var skip = ignored.Select(parameter => (long)parameter).ToHashSet();
        var values = type.Parameters.Cast<Parameter>()
            .Where(parameter => !skip.Contains(parameter.Id.Value))
            .Select(parameter => $"{parameter.Id.Value}={Text(parameter)}")
            .Order(StringComparer.Ordinal);
        var layers = (type as HostObjAttributes)?.GetCompoundStructure()?.GetLayers()
            .Select(layer => $"{layer.Function}:{layer.MaterialId.Value}:{layer.Width.ToString("R", CultureInfo.InvariantCulture)}") ?? [];
        return string.Join("\n", new[] { type.GetType().Name, type.FamilyName, type.Category?.Id.Value.ToString(CultureInfo.InvariantCulture) ?? "" }.Concat(values).Concat(layers));
    }

    private static string Text(Parameter parameter)
    {
        return parameter.StorageType switch
        {
            StorageType.String => parameter.AsString() ?? "",
            StorageType.Integer => parameter.AsInteger().ToString(CultureInfo.InvariantCulture),
            StorageType.Double => parameter.AsDouble().ToString("R", CultureInfo.InvariantCulture),
            StorageType.ElementId => parameter.AsElementId().Value.ToString(CultureInfo.InvariantCulture),
            _ => ""
        };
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
