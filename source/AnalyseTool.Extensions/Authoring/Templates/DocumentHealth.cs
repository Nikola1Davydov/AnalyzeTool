using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AnalyseTool.Sdk.Testing;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;

/// <summary>
/// Document health: what makes a model slow, heavy or hard to work with. This file is yours: change the limits, remove what
/// does not fit your office, add your own rules. Accept the failures of an old model once, and only new ones show.
/// The guide: LLM.md next to AnalyseTool, section «Model tests».
/// </summary>
public sealed class DocumentHealth : IModelTestSuite
{
    private const double MaxFileSizeMb = 500;

    /// <summary>Names Revit or a hurried user leaves behind: «Copy of …», «… Copy 1», in English, German, Russian and French.</summary>
    private static readonly Regex CopiedName = new(
        @"^(Copy of|Kopie von|Копия|Copie de)\b|\b(Copy|Kopie|Копия|Copie)( \d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public void Define(ISuite s)
    {
        s.Name("Document health");

        DefineModel(s);
        DefineElements(s);
        DefineTypes(s);
        DefineViews(s);
    }

    private static void DefineModel(ISuite s)
    {
        // One failure per warning: accept the old ones, and a new warning is seen at once
        s.Test("No warnings", m =>
        {
            foreach (var warning in m.Document.GetWarnings())
            {
                m.Cancellation.ThrowIfCancellationRequested();
                var elements = warning.GetFailingElements().Concat(warning.GetAdditionalElements()).Distinct()
                    .Select(m.Document.GetElement).OfType<Element>().ToList();
                m.Assert.Fail(warning.GetDescriptionText(), new Evidence
                {
                    Element = elements.FirstOrDefault(),
                    Related = elements.Skip(1).ToList(),
                    Key = warning.GetFailureDefinitionId().Guid.ToString("N")
                });
            }
        }).Id("warnings").Severity(TestSeverity.Warning);

        s.Test($"File is smaller than {MaxFileSizeMb.ToString(CultureInfo.InvariantCulture)} MB", m =>
        {
            var path = m.Document.PathName;
            if (m.Document.IsModelInCloud || !File.Exists(path))
            {
                m.Assert.Inconclusive("The model is not a saved file on a disk: its size is not known.");
                return;
            }

            var size = new FileInfo(path).Length / 1024.0 / 1024.0;
            m.Assert.True(size <= MaxFileSizeMb, $"The file has {size.ToString("0", CultureInfo.InvariantCulture)} MB.", new Evidence { Key = "size" });
        }).Id("file-size").Severity(TestSeverity.Info);

        s.Elements<RevitLinkType>()
            .Where(link => !link.IsNestedLink)
            .Check("Revit links are loaded", (link, m) =>
            {
                var status = link.GetLinkedFileStatus();
                m.Assert.True(status == LinkedFileStatus.Loaded, $"The link is not loaded: {status}.");
            }).Id("links-loaded").Severity(TestSeverity.Warning);
    }

    private static void DefineElements(ISuite s)
    {
        s.Elements<ImportInstance>()
            .Check("CAD files are linked, not imported", (import, m) => m.Assert.True(import.IsLinked, "The CAD file is imported: link it instead."))
            .Fix("Delete the import", import => import.Document.Delete(import.Id))
            .Id("cad-imports");

        s.Elements<Family>()
            .Check("No in-place families", (family, m) => m.Assert.True(!family.IsInPlace, "The family is modelled in place: make it loadable."))
            .Id("in-place-families").Severity(TestSeverity.Warning);

        s.Elements<Room>()
            .Check("Rooms are placed", (room, m) => m.Assert.True(room.Location is not null, "The room is in the schedule, but not in the model."))
            .Fix("Delete the room", room => room.Document.Delete(room.Id))
            .Id("rooms-placed").Severity(TestSeverity.Warning);

        s.Elements<Room>()
            .Where(room => room.Location is not null)
            .Check("Rooms are enclosed", (room, m) => m.Assert.True(room.Area > 0, "The room has no area: it is not enclosed, or another room is in the same space."))
            .Id("rooms-enclosed").Severity(TestSeverity.Warning);

        // Parameters that have to be filled: copy this rule for those of your BIM execution plan
        s.Elements(BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows)
            .Parameter(BuiltInParameter.ALL_MODEL_MARK).NotEmpty()
            .Id("marks").Severity(TestSeverity.Warning);

        s.Test("Doors, windows and rooms of the open plan have a tag", m =>
        {
            var view = m.Document.ActiveView;
            if (view is not { ViewType: ViewType.FloorPlan, IsTemplate: false })
            {
                m.Assert.Inconclusive("Open a floor plan: this test looks at the active view.");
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
    }

    private static void DefineTypes(ISuite s)
    {
        s.Elements<ElementType>()
            .Check("Types are used", (type, m) => m.Assert.True(!Unused.Of(m).Contains(type.Id), "Nothing uses the type: Purge Unused would remove it."))
            .Fix("Delete the type", type => type.Document.Delete(type.Id))
            .Id("unused-types").Severity(TestSeverity.Info).Slow();

        // A hint, not a proof: the values of the parameters and the layers are the same
        s.Test("No duplicate types", m =>
        {
            foreach (var group in Types(m).GroupBy(type => { m.Cancellation.ThrowIfCancellationRequested(); return Signature(type); }).Where(group => group.Count() > 1))
            {
                var types = group.OrderBy(type => type.Id.Value).ToList();
                foreach (var type in types.Skip(1))
                {
                    m.Assert.Fail($"The type has the same values as «{types[0].Name}».", new Evidence { Element = type, Related = [types[0]] });
                }
            }
        }).Id("duplicate-types").Severity(TestSeverity.Info).Slow();

        s.Test("No names of copies", m =>
                m.Assert.Empty(m.Elements<Family>().Cast<Element>().Concat(Types(m)).Concat(m.Elements<View>()).Where(element => CopiedName.IsMatch(element.Name)),
                    "The name is one of a copy"))
            .Id("copied-names").Severity(TestSeverity.Info);

        s.Elements<GroupType>()
            .Where(group => group.Category?.BuiltInCategory == BuiltInCategory.OST_IOSModelGroups)
            .Check("Model groups are placed more than once", (group, m) => m.Assert.True(group.Groups.Size != 1, "The group is placed once: it only costs time."))
            .Id("single-groups").Severity(TestSeverity.Info);
    }

    private static void DefineViews(ISuite s)
    {
        // Working views are often not on a sheet on purpose: accept them, or give them a name the filter leaves out
        s.Elements<View>()
            .Where(view => IsModelView(view) && !view.Name.StartsWith('{') && !IsStartingView(view))
            .Check("Views are on a sheet", (view, m) => m.Assert.True(IsPlaced(view), "The view is on no sheet."))
            .Fix("Delete the view", DeleteView)
            .Id("views-on-sheets").Severity(TestSeverity.Info);

        s.Elements<View>()
            .Where(view => IsModelView(view) && IsPlaced(view))
            .Check("Views on sheets have a template", (view, m) => m.Assert.True(view.ViewTemplateId != ElementId.InvalidElementId, "The view is on a sheet, but has no view template."))
            .Id("views-have-template").Severity(TestSeverity.Info);

        s.Elements<View>()
            .Where(view => view.IsTemplate)
            .Check("View templates are used", (view, m) => m.Assert.True(UsedTemplates.Of(m).Contains(view.Id), "No view and no view type uses the template."))
            .Fix("Delete the template", view => view.Document.Delete(view.Id))
            .Id("unused-templates").Severity(TestSeverity.Info);

        s.Elements<ViewSheet>()
            .Where(sheet => !sheet.IsPlaceholder)
            .Check("Sheets are not empty", (sheet, m) => m.Assert.True(HasContent(sheet), "There is nothing on the sheet but its title block."))
            .Fix("Delete the sheet", sheet => sheet.Document.Delete(sheet.Id))
            .Id("empty-sheets").Severity(TestSeverity.Info);
    }

    /// <summary>The types users make and name: loadable families, walls, floors, roofs, ceilings.</summary>
    private static IEnumerable<ElementType> Types(IModelTestContext m)
    {
        // The parts of a stacked wall are not in its parameters: two different ones would look the same
        return m.Elements<FamilySymbol>().Cast<ElementType>()
            .Concat(m.Elements<HostObjAttributes>().Where(type => type is not WallType { Kind: WallKind.Stacked }));
    }

    /// <summary>Everything that tells two types apart, but the name.</summary>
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

    private static bool IsModelView(View view)
    {
        return !view.IsTemplate && view.ViewType is ViewType.FloorPlan or ViewType.CeilingPlan or ViewType.EngineeringPlan or ViewType.AreaPlan
            or ViewType.Section or ViewType.Elevation or ViewType.Detail or ViewType.ThreeD;
    }

    private static bool IsStartingView(View view)
    {
        return StartingViewSettings.GetStartingViewSettings(view.Document).ViewId == view.Id;
    }

    /// <summary>On a sheet itself, or by one of its dependent views.</summary>
    private static bool IsPlaced(View view)
    {
        return view.GetPlacementOnSheetStatus() != ViewPlacementOnSheetStatus.NotPlaced
               || view.GetDependentViewIds().Select(view.Document.GetElement).OfType<View>()
                   .Any(dependent => dependent.GetPlacementOnSheetStatus() != ViewPlacementOnSheetStatus.NotPlaced);
    }

    /// <summary>Callouts and dependent views go with a view: it stays when one of them is on a sheet.</summary>
    private static void DeleteView(View view)
    {
        var document = view.Document;
        var viewports = new FilteredElementCollector(document).OfClass(typeof(Viewport)).ToElementIds().ToHashSet();
        using var attempt = new SubTransaction(document);
        attempt.Start();
        if (document.Delete(view.Id).Any(viewports.Contains))
        {
            attempt.RollBack();
            throw new InvalidOperationException("a view that depends on it is on a sheet: not deleted");
        }

        attempt.Commit();
    }

    private static bool HasContent(ViewSheet sheet)
    {
        return sheet.GetAllPlacedViews().Count > 0
               || new FilteredElementCollector(sheet.Document).WherePasses(new ElementOwnerViewFilter(sheet.Id)).Any(element => element
                   is TextNote or ImageInstance or CurveElement or FilledRegion or ImportInstance
                   or ScheduleSheetInstance { IsTitleblockRevisionSchedule: false }
                   || element is FamilyInstance && element.Category?.BuiltInCategory != BuiltInCategory.OST_TitleBlocks);
    }

    /// <summary>What Purge Unused would remove.</summary>
    private static readonly PerRun<ISet<ElementId>> Unused = new(m => m.Document.GetUnusedElements(new HashSet<ElementId>()));

    /// <summary>The templates of the views and those new views get from their type.</summary>
    private static readonly PerRun<ISet<ElementId>> UsedTemplates = new(m => m.Elements<View>().Where(view => !view.IsTemplate).Select(view => view.ViewTemplateId)
        .Concat(m.Elements<ViewFamilyType>().Select(type => type.DefaultTemplateId)).ToHashSet());

    /// <summary>A value of the whole model that every element of one test run asks for: found once per run.</summary>
    private sealed class PerRun<T>(Func<IModelTestContext, T> find) where T : class
    {
        private readonly ConditionalWeakTable<IModelTestContext, T> _values = new();

        public T Of(IModelTestContext m) => _values.GetValue(m, key => find(key));
    }
}
