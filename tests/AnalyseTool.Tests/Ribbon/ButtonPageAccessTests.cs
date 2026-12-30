using System.IO;
using AnalyseTool.Extensions.Authoring;
using AnalyseTool.Features.ButtonPages;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Policy;
using AnalyseTool.Infrastructure.App;
using AnalyseTool.Infrastructure.Ribbon;
using AnalyseTool.Tests.Extensions;
using Microsoft.Extensions.Configuration;

namespace AnalyseTool.Tests.Ribbon;

/// <summary>What an AI client may open and what the page may then call: never more than the client has itself.</summary>
[NotInParallel("extensions")]
public sealed class ButtonPageAccessTests
{
    [Test]
    public async Task Find_OnlyPagesOfTheUsersOwnButtons()
    {
        using var environment = new ExtensionTestEnvironment();
        await environment.Manager.CreateFolderAsync("Sheets", null, null, null, null, CancellationToken.None);
        await environment.Manager.AddButtonAsync("sheets", "List", null, ExtensionTemplate.Page, CancellationToken.None);
        await environment.Manager.AddButtonAsync("sheets", "Renumber", null, ExtensionTemplate.Command, CancellationToken.None);
        var catalog = new ButtonCatalog(environment.Host);

        var found = ButtonPageAccess.Find(catalog, "sheets/List");

        using (Assert.Multiple())
        {
            await Assert.That(found.Button.Name).IsEqualTo("List");
            await Assert.That(Code(catalog, "sheets/Renumber")).IsEqualTo(ButtonPageErrorCodes.PageNotAllowed);
            await Assert.That(Code(catalog, "analysetool/Parameters")).IsEqualTo(ButtonPageErrorCodes.PageNotAllowed);
            await Assert.That(Code(catalog, "sheets/Nothing")).IsEqualTo(CommandErrorCodes.NotFound);
            await Assert.That(Assert.Throws<CommandException>(() => ButtonPageAccess.Find(catalog, "sheets/Nothing")).Message).Contains("sheets/List");
        }

        await environment.Manager.SetEnabledAsync("sheets", false, CancellationToken.None);
        await Assert.That(Code(catalog, "sheets/List")).IsEqualTo(CommandErrorCodes.BadRequest);
    }

    [Test]
    public async Task Find_AnInstalledPackage_IsNotForAiClients()
    {
        using var environment = new ExtensionTestEnvironment();
        var folder = Path.Combine(environment.Paths.ManagedRoot, "pkg");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "plugin.json"), """{ "id": "pkg", "version": "1.0.0", "ui": { "button": { "text": "Page" }, "buttons": [ { "name": "Page" } ] } }""");
        await File.WriteAllTextAsync(Path.Combine(folder, "index.html"), "<p>x</p>");
        await environment.Host.ReloadAllAsync(CancellationToken.None);

        await Assert.That(Code(new ButtonCatalog(environment.Host), "pkg/Page")).IsEqualTo(ButtonPageErrorCodes.PageNotAllowed);
    }

    [Test]
    public async Task Allows_OnlyWhatTheClientMayCallItself()
    {
        var registry = new ExtensionTestEnvironment().Registry;
        var commands = CommandRegistry.Describe([typeof(SetScriptingEnabled), typeof(SetMcpEnabled), typeof(SetAiPagesEnabled), typeof(ReadPage)])
            .ToList();
        registry.SetGroup("test", commands.Append(commands[0] with { Name = "sheets.Open", Annotations = new CommandAnnotations(true, false, false) })
            .Append(commands[0] with { Name = "sheets.Hidden", Annotations = new CommandAnnotations(false, false, false) }));

        using (Assert.Multiple())
        {
            // A page the client wrote must not turn on what only the user turns on
            await Assert.That(ButtonPageAccess.Allows(registry, "SetScriptingEnabled")).IsFalse();
            await Assert.That(ButtonPageAccess.Allows(registry, "SetMcpEnabled")).IsFalse();
            await Assert.That(ButtonPageAccess.Allows(registry, "SetAiPagesEnabled")).IsFalse();
            await Assert.That(ButtonPageAccess.Allows(registry, "sheets.Hidden")).IsFalse();
            await Assert.That(ButtonPageAccess.Allows(registry, "sheets.Open")).IsTrue();
            await Assert.That(ButtonPageAccess.Allows(registry, "ReadPage")).IsTrue();
        }
    }

    [Test]
    public async Task Switch_IsOffUntilTheUserTurnsItOn_AndTheOrganizationCanForbidIt()
    {
        var free = new AiPageSwitch(Settings(null), OrganizationPolicy.None);
        var before = Assert.Throws<CommandException>(free.Require);
        free.SetEnabled(true);
        free.Require();
        var forbidden = new AiPageSwitch(Settings("true"), new OrganizationPolicy { AiPagesAllowed = false });

        using (Assert.Multiple())
        {
            await Assert.That(before.Code).IsEqualTo(ButtonPageErrorCodes.AiPagesOff);
            await Assert.That(free.Enabled).IsTrue();
            await Assert.That(new AiPageSwitch(Settings("true"), OrganizationPolicy.None).Enabled).IsTrue();
            await Assert.That(forbidden.Enabled).IsFalse();
            await Assert.That(Assert.Throws<CommandException>(forbidden.Require).Code).IsEqualTo(CommandErrorCodes.ManagedByPolicy);
            await Assert.That(Assert.Throws<CommandException>(() => forbidden.SetEnabled(true)).Code).IsEqualTo(CommandErrorCodes.ManagedByPolicy);
        }
    }

    private static string Code(ButtonCatalog catalog, string key)
    {
        return Assert.Throws<CommandException>(() => ButtonPageAccess.Find(catalog, key)).Code;
    }

    private static IConfiguration Settings(string? enabled)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AiPages:Enabled"] = enabled }).Build();
    }
}
