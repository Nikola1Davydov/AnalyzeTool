using System.IO;
using AnalyseTool.Extensions.Loading;
using AnalyseTool.Extensions.Storage;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Policy;
using AnalyseTool.Tests.Extensions;

namespace AnalyseTool.Tests.Policy;

/// <summary>What the rules of an organization do to the buttons: its own folders only run, the user's may be forbidden.</summary>
public sealed class ManagedButtonsTests
{
    [Test]
    public async Task CompanyFolder_Runs_ButIsNeverWrittenTo()
    {
        var share = Directory.CreateTempSubdirectory("company-").FullName;
        try
        {
            WriteButton(share);
            var before = Files(share);
            using var environment = new ExtensionTestEnvironment(new OrganizationPolicy { CompanyFolders = [share] });

            await environment.Host.ReloadAllAsync(CancellationToken.None);
            var state = environment.Host.GetStates().Single();

            using (Assert.Multiple())
            {
                await Assert.That(state.Descriptor.Zone).IsEqualTo(ExtensionZone.Company);
                await Assert.That(environment.Registry.Find("office.titles.Echo")).IsNotNull();
                await Assert.That(Files(share)).IsEquivalentTo(before);
                await Assert.That(Directory.Exists(environment.Paths.CompanyBuildsRoot)).IsTrue();
            }

            var refused = await Assert.ThrowsAsync<CommandException>(async () => await environment.Manager.WriteFileAsync("office.titles", "Echo.cs", "", CancellationToken.None));
            await Assert.That(refused!.Message).Contains("organization");
            await Assert.ThrowsAsync<CommandException>(async () => await environment.Manager.RemoveAsync("office.titles"));
            await Assert.That(Files(share)).IsEquivalentTo(before);
        }
        finally
        {
            Directory.Delete(share, true);
        }
    }

    [Test]
    public async Task OwnButtonsForbidden_ThoseThereDoNotLoad_AndNoneIsMade()
    {
        using var environment = new ExtensionTestEnvironment(new OrganizationPolicy { OwnButtonsAllowed = false });
        WriteButton(environment.Paths.DevRoot);

        await environment.Host.ReloadAllAsync(CancellationToken.None);
        var tab = await Assert.ThrowsAsync<CommandException>(async () => await environment.Manager.CreateTabAsync("Mine", null, CancellationToken.None));
        var root = Assert.Throws<CommandException>(() => environment.Paths.AddRoot(environment.Root));

        using (Assert.Multiple())
        {
            await Assert.That(environment.Host.GetStates()).IsEmpty();
            await Assert.That(tab!.Code).IsEqualTo(CommandErrorCodes.ManagedByPolicy);
            await Assert.That(root.Code).IsEqualTo(CommandErrorCodes.ManagedByPolicy);
            // Nothing of the user is deleted: it loads again when the rule goes
            await Assert.That(File.Exists(Path.Combine(environment.Paths.DevRoot, "Office.tab", "Checks.panel", "Titles.pushbutton", "bundle.json"))).IsTrue();
        }
    }

    private static void WriteButton(string root)
    {
        var button = Path.Combine(root, "Office.tab", "Checks.panel", "Titles.pushbutton");
        Directory.CreateDirectory(button);
        File.WriteAllText(Path.Combine(button, "bundle.json"), """{ "name": "Titles", "command": "Echo" }""");
        File.WriteAllText(Path.Combine(button, "Echo.cs"), ExtensionTestEnvironment.EchoCommand());
    }

    private static List<string> Files(string folder) => Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();
}
