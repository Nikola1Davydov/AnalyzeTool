using System.IO;
using AnalyseTool.Extensions;
using AnalyseTool.Extensions.Authoring;
using AnalyseTool.Extensions.Testing;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Policy;
using AnalyseTool.Tests.Extensions;

namespace AnalyseTool.Tests.ModelTests;

/// <summary>Suites written as C# in an extension folder: compiled, declared and reloaded with the extension.</summary>
[NotInParallel("extensions")]
public sealed class ModelTestLoadingTests
{
    [Test]
    public async Task CreateTestSuite_CompilesAndDeclaresTheExamples()
    {
        using var environment = new ExtensionTestEnvironment();

        var state = await environment.Manager.CreateTestSuiteAsync("BEP Project X", null, null, null, CancellationToken.None);

        var suite = environment.Tests.GetSuites().Single();
        using (Assert.Multiple())
        {
            await Assert.That(state.Errors).IsEmpty();
            await Assert.That(state.Diagnostics.Where(diagnostic => diagnostic.Severity == "error")).IsEmpty();
            await Assert.That(suite.Id).IsEqualTo("bep-project-x.BEPProjectX");
            await Assert.That(suite.Name).IsEqualTo("BEP Project X");
            await Assert.That(suite.Tests.Select(test => test.Kind)).IsEquivalentTo(["Rule", "Rule", "Model"]);
            await Assert.That(suite.Tests[0].Name).IsEqualTo("Doors · ALL_MODEL_MARK · not empty");
            await Assert.That(suite.Tests[0].File).IsEqualTo(Path.Combine("src", "BEPProjectX.cs"));
            await Assert.That(environment.History.GetHistory(state.Descriptor.Directory)).HasSingleItem();
        }
    }

    [Test]
    public async Task SavedSuite_ReloadsItsTests_AndADefineThatThrowsIsAnError()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreateTestSuiteAsync("Checks", null, null, null, CancellationToken.None);

        await environment.Manager.WriteFileAsync(state.Descriptor.Id, "src/Checks.cs", """
            using AnalyseTool.Sdk.Testing;
            using Autodesk.Revit.DB;

            public sealed class Checks : IModelTestSuite
            {
                public void Define(ISuite s)
                {
                    s.Elements(BuiltInCategory.OST_Walls).Parameter("Fire Rating").OneOf("EI30", "EI60").Id("walls-fire");
                }
            }

            public sealed class Broken : IModelTestSuite
            {
                public void Define(ISuite s) => throw new InvalidOperationException("not yet");
            }
            """, CancellationToken.None);

        var after = environment.Host.GetState(state.Descriptor.Id)!;
        var suites = environment.Tests.GetSuites();
        using (Assert.Multiple())
        {
            await Assert.That(suites).HasSingleItem();
            await Assert.That(suites[0].Tests.Single().Id).IsEqualTo("checks.Checks/walls-fire");
            await Assert.That(after.Errors.Any(error => error.Contains("Broken.Define threw InvalidOperationException: not yet"))).IsTrue();
        }
    }

    [Test]
    public async Task AddTestSuite_PutsASecondSuiteIntoTheSameFolder()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreateTestSuiteAsync("Project A", null, null, null, CancellationToken.None);

        await environment.Manager.AddTestSuiteAsync(state.Descriptor.Id, "Sheets", CancellationToken.None);
        var again = async () => await environment.Manager.AddTestSuiteAsync(state.Descriptor.Id, "Sheets", CancellationToken.None);

        var suites = environment.Tests.GetSuites();
        using (Assert.Multiple())
        {
            await Assert.That(suites.Select(suite => suite.Name)).IsEquivalentTo(["Project A", "Sheets"]);
            await Assert.That(suites.Select(suite => suite.ExtensionName).Distinct()).IsEquivalentTo(["Project A"]);
            await Assert.That(environment.History.GetHistory(state.Descriptor.Directory).Count).IsEqualTo(2);
            await Assert.That(again).Throws<CommandException>();
        }
    }

    [Test]
    public async Task CreateTestSuite_FolderEndsInTests_IdDoesNot()
    {
        using var environment = new ExtensionTestEnvironment();

        var state = await environment.Manager.CreateTestSuiteAsync("Project A", null, null, null, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(Path.GetFileName(state.Descriptor.Directory)).IsEqualTo("project-a.tests");
            await Assert.That(state.Descriptor.Id).IsEqualTo("project-a");
            await Assert.That(environment.Tests.GetSuites().Single().Id).IsEqualTo("project-a.ProjectA");
        }
    }

    [Test]
    public async Task Suite_OutsideATestsFolder_DoesNotLoad_AndSaysWhy()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreatePluginFolderAsync("Tools", null, null, ExtensionTemplate.Command, null, null, CancellationToken.None);

        await environment.Manager.WriteFileAsync(state.Descriptor.Id, "src/Rules.cs", """
            using AnalyseTool.Sdk.Testing;

            public sealed class Rules : IModelTestSuite { public void Define(ISuite s) => s.Test("A", _ => { }); }
            """, CancellationToken.None);

        var after = environment.Host.GetState(state.Descriptor.Id)!;
        var name = Path.GetFileName(state.Descriptor.Directory);
        using (Assert.Multiple())
        {
            await Assert.That(environment.Tests.GetSuites()).IsEmpty();
            await Assert.That(after.Errors.Any(error => error.Contains($"rename «{name}» to «{name}.tests»"))).IsTrue();
        }
    }

    [Test]
    public async Task AddTestSuite_ToAFolderThatIsNotOfTests_IsRefused()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreatePluginFolderAsync("Tools", null, null, ExtensionTemplate.Command, null, null, CancellationToken.None);

        var add = async () => await environment.Manager.AddTestSuiteAsync(state.Descriptor.Id, "Sheets", CancellationToken.None);

        await Assert.That(add).Throws<CommandException>();
    }

    [Test]
    public async Task SuitesOfOneName_InTwoNamespaces_GetTwoIds()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreateTestSuiteAsync("Checks", null, null, null, CancellationToken.None);

        await environment.Manager.WriteFileAsync(state.Descriptor.Id, "src/Checks.cs", """
            using AnalyseTool.Sdk.Testing;

            namespace Arc { public sealed class Rules : IModelTestSuite { public void Define(ISuite s) => s.Test("A", _ => { }); } }
            namespace Mep { public sealed class Rules : IModelTestSuite { public void Define(ISuite s) => s.Test("B", _ => { }); } }
            """, CancellationToken.None);

        await Assert.That(environment.Tests.GetSuites().Select(suite => suite.Id)).IsEquivalentTo(["checks.Arc.Rules", "checks.Mep.Rules"]);
    }

    [Test]
    public async Task RemovedExtension_TakesItsSuitesAlong()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreateTestSuiteAsync("Checks", null, null, null, CancellationToken.None);

        await environment.Host.UnloadAsync(state.Descriptor.Id);

        await Assert.That(environment.Tests.GetSuites()).IsEmpty();
    }

    [Test]
    [Arguments(ModelTestTemplate.ModelHealth, "Model health", 23)]
    [Arguments(ModelTestTemplate.Naming, "Naming", 9)]
    public async Task ReadySuite_CompilesAndDeclaresItsTests_EachWithAnIdOfItsOwn(ModelTestTemplate template, string name, int count)
    {
        using var environment = new ExtensionTestEnvironment();

        var state = await environment.Manager.CreateTestSuiteAsync(name, null, null, null, CancellationToken.None, template);

        var suite = environment.Tests.GetSuites().Single();
        using (Assert.Multiple())
        {
            await Assert.That(state.Errors).IsEmpty();
            await Assert.That(state.Diagnostics.Where(diagnostic => diagnostic.Severity == "error")).IsEmpty();
            await Assert.That(suite.Name).IsEqualTo(name);
            await Assert.That(suite.Tests.Count).IsEqualTo(count);
            // A test of a ready suite keeps its baseline when people rename it: every one has an explicit id, none numbered
            await Assert.That(suite.Tests.Select(test => test.Id.Split('/')[^1]).All(id => id.All(c => char.IsLower(c) || c == '-'))).IsTrue();
        }
    }

    [Test]
    public async Task ModelHealth_RunsAsItIs_NothingSkipped_TheCostlyOnesAreSlow()
    {
        using var environment = new ExtensionTestEnvironment();

        await environment.Manager.CreateTestSuiteAsync("Model health", null, null, null, CancellationToken.None, ModelTestTemplate.ModelHealth);

        var tests = environment.Tests.GetSuites().Single().Tests;
        using (Assert.Multiple())
        {
            await Assert.That(tests.Where(test => test.Skip is not null)).IsEmpty();
            await Assert.That(tests.Where(test => test.Slow).Select(test => test.Name)).IsEquivalentTo(["Nothing to purge", "No duplicate types"]);
            await Assert.That(tests.Where(test => test.Fix is not null).Select(test => test.Fix!)).IsEquivalentTo(["Pin", "Pin", "Pin", "Pin", "Delete the room", "Ungroup"]);
        }
    }

    [Test]
    public async Task Naming_TheMasksOfAnOffice_AreSkippedUntilSet()
    {
        using var environment = new ExtensionTestEnvironment();

        await environment.Manager.CreateTestSuiteAsync("Naming", null, null, null, CancellationToken.None, ModelTestTemplate.Naming);

        var skipped = environment.Tests.GetSuites().Single().Tests.Where(test => test.Skip is not null).Select(test => test.Id.Split('/')[^1]);
        await Assert.That(skipped).IsEquivalentTo(["sheet-number", "view-prefix", "family-prefix"]);
    }

    [Test]
    public async Task AddTestSuite_FromATemplate_JoinsTheFolder()
    {
        using var environment = new ExtensionTestEnvironment();
        var state = await environment.Manager.CreateTestSuiteAsync("Project A", null, null, null, CancellationToken.None);

        await environment.Manager.AddTestSuiteAsync(state.Descriptor.Id, "Health", CancellationToken.None, ModelTestTemplate.ModelHealth);

        await Assert.That(environment.Tests.GetSuites().Select(suite => suite.Name)).IsEquivalentTo(["Project A", "Health"]);
    }

    [Test]
    public async Task BundledTests_LoadWhereTheOrganizationForbidsButtonsOfOnesOwn()
    {
        using var environment = new ExtensionTestEnvironment(new OrganizationPolicy { OwnButtonsAllowed = false });
        BundledModelTests.Install(environment.Paths, "2.1.0");

        await environment.Host.ReloadAllAsync(CancellationToken.None);

        await Assert.That(environment.Tests.GetSuites().Select(suite => suite.ExtensionName).Distinct()).IsEquivalentTo(["AnalyseTool"]);
        await Assert.That(environment.Paths.GetListedRoots().Any(root => root.Path == environment.Paths.BundledRoot)).IsFalse();
    }

    [Test]
    public async Task BundledTests_LoadAsTheFolderAnalyseTool_ReadOnly_WithTheirBaselineInTheProfile()
    {
        using var environment = new ExtensionTestEnvironment();

        var written = BundledModelTests.Install(environment.Paths, "2.1.0");
        await environment.Host.ReloadAllAsync(CancellationToken.None);

        var suites = environment.Tests.GetSuites();
        var add = async () => await environment.Manager.AddTestSuiteAsync(BundledModelTests.Id, "Mine", CancellationToken.None);
        using (Assert.Multiple())
        {
            await Assert.That(written).IsTrue();
            await Assert.That(suites.Select(suite => suite.Id)).IsEquivalentTo(["analysetool-tests.ModelHealth", "analysetool-tests.Naming"]);
            await Assert.That(suites.All(suite => suite.ExtensionName == "AnalyseTool" && suite.ReadOnly)).IsTrue();
            await Assert.That(suites.Sum(suite => suite.Tests.Count)).IsEqualTo(32);
            await Assert.That(suites[0].Directory).StartsWith(environment.Paths.BundledRoot);
            // The user's suites go into folders of their own: the shipped one is AnalyseTool's
            await Assert.That(add).Throws<CommandException>();
        }
    }

    [Test]
    public async Task BundledTests_AreNeverChanged()
    {
        using var environment = new ExtensionTestEnvironment();
        BundledModelTests.Install(environment.Paths, "2.1.0");
        await environment.Host.ReloadAllAsync(CancellationToken.None);
        var manager = environment.Manager;
        var health = Path.Combine(environment.Paths.BundledRoot, BundledModelTests.FolderName, "src", "ModelHealth.cs");
        var shipped = File.ReadAllText(health);

        Func<Task>[] changes =
        [
            () => manager.WriteFileAsync(BundledModelTests.Id, "src/ModelHealth.cs", "// changed", CancellationToken.None),
            () => manager.DeleteFileAsync(BundledModelTests.Id, "src/ModelHealth.cs", CancellationToken.None),
            () => manager.PinAsync(BundledModelTests.Id, null, CancellationToken.None),
            () => manager.RemoveAsync(BundledModelTests.Id)
        ];

        foreach (var change in changes)
        {
            var refused = await Assert.ThrowsAsync<CommandException>(change);
            await Assert.That(refused!.Code).IsEqualTo(ExtensionErrorCodes.ExtensionManaged);
        }

        await Assert.That(File.ReadAllText(health)).IsEqualTo(shipped);
    }

    [Test]
    public async Task BundledTests_AStartWithTheSameVersion_WritesNothing_AChangedOrStaleFileIsPutRight()
    {
        using var environment = new ExtensionTestEnvironment();
        BundledModelTests.Install(environment.Paths, "2.1.0");
        var folder = Path.Combine(environment.Paths.BundledRoot, BundledModelTests.FolderName);
        var health = Path.Combine(folder, "src", "ModelHealth.cs");

        var again = BundledModelTests.Install(environment.Paths, "2.1.0");
        File.WriteAllText(health, "// changed by hand");
        File.WriteAllText(Path.Combine(folder, "src", "Dropped.cs"), "// a suite an older version had");
        var repaired = BundledModelTests.Install(environment.Paths, "2.1.0");

        using (Assert.Multiple())
        {
            await Assert.That(again).IsFalse();
            await Assert.That(repaired).IsTrue();
            await Assert.That(File.ReadAllText(health)).Contains("public sealed class ModelHealth : IModelTestSuite");
            await Assert.That(Directory.GetFiles(Path.Combine(folder, "src")).Select(Path.GetFileName)).IsEquivalentTo(["ModelHealth.cs", "Naming.cs"]);
            await Assert.That(File.ReadAllText(Path.Combine(folder, "plugin.json"))).Contains("\"version\": \"2.1.0\"");
        }
    }

    [Test]
    public async Task TestSuiteTemplate_NamesItsClassAfterTheSuite()
    {
        var source = ExtensionScaffold.TestSuite("Fire \"safety\"");

        using (Assert.Multiple())
        {
            await Assert.That(source).Contains("public sealed class FireSafety : IModelTestSuite");
            await Assert.That(source).Contains("s.Name(\"Fire \\\"safety\\\"\");");
        }
    }
}
