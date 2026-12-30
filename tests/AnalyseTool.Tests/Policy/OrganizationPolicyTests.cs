using System.IO;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using AnalyseTool.Hosting.Policy;

namespace AnalyseTool.Tests.Policy;

/// <summary>The rules of an organization: which one wins, and the template IT sets them with.</summary>
public sealed class OrganizationPolicyTests
{
    [Test]
    public async Task NoRules_EverythingIsTheUsersChoice()
    {
        var policy = OrganizationPolicy.Read(new FakeStore());

        using (Assert.Multiple())
        {
            await Assert.That(policy.AiClientsAllowed && policy.ExecuteCodeAllowed && policy.OwnButtonsAllowed && policy.GitHubButtonsAllowed && policy.UpdateCheckAllowed).IsTrue();
            await Assert.That(policy.GitHubAuthors).IsEmpty();
            await Assert.That(policy.CompanyFolders).IsEmpty();
            await Assert.That(policy.AllowsRepository("anyone/buttons")).IsTrue();
        }
    }

    [Test]
    public async Task EverySwitch_ForbidsItsOwnThing()
    {
        foreach (var name in PolicyNames.Switches)
        {
            var policy = OrganizationPolicy.Read(new FakeStore { Switches = { [(false, name)] = false } });
            var forbidden = typeof(OrganizationPolicy).GetProperties().Where(property => property.PropertyType == typeof(bool) && !(bool)property.GetValue(policy)!).Select(property => property.Name);

            await Assert.That(forbidden).IsEquivalentTo([name]);
        }
    }

    [Test]
    public async Task RuleOfTheComputer_BeatsTheOneOfTheUser()
    {
        var policy = OrganizationPolicy.Read(new FakeStore
        {
            Switches = { [(true, PolicyNames.AiClientsAllowed)] = false, [(false, PolicyNames.AiClientsAllowed)] = true, [(true, PolicyNames.OwnButtonsAllowed)] = true, [(false, PolicyNames.OwnButtonsAllowed)] = false },
            Lists = { [(true, PolicyNames.GitHubAuthors)] = ["acme"], [(false, PolicyNames.GitHubAuthors)] = ["someone"] }
        });

        using (Assert.Multiple())
        {
            await Assert.That(policy.AiClientsAllowed).IsFalse();
            await Assert.That(policy.OwnButtonsAllowed).IsTrue();
            await Assert.That(policy.GitHubAuthors).IsEquivalentTo(["acme"]);
        }
    }

    [Test]
    public async Task Authors_AreOwnersOrRepositories()
    {
        var policy = OrganizationPolicy.Read(new FakeStore { Lists = { [(true, PolicyNames.GitHubAuthors)] = [" Acme ", "someone/buttons/", ""] } });

        using (Assert.Multiple())
        {
            await Assert.That(policy.AllowsRepository("acme/anything")).IsTrue();
            await Assert.That(policy.AllowsRepository("Someone/Buttons")).IsTrue();
            await Assert.That(policy.AllowsRepository("someone/other")).IsFalse();
            await Assert.That(policy.AllowsRepository("acme-fake/buttons")).IsFalse();
        }
    }

    [Test]
    public async Task Template_HasEveryRule_AtItsPlaceInTheRegistry()
    {
        var (template, _) = Templates();
        XNamespace xml = template.Root!.Name.Namespace;
        var policies = template.Descendants(xml + "policy").ToDictionary(policy => (string)policy.Attribute("name")!);

        await Assert.That(policies.Keys).IsEquivalentTo(PolicyNames.Switches.Concat(PolicyNames.Lists));
        foreach (var name in PolicyNames.Switches)
        {
            await Assert.That((string?)policies[name].Attribute("key")).IsEqualTo(RegistryPolicyStore.KeyPath);
            await Assert.That((string?)policies[name].Attribute("valueName")).IsEqualTo(name);
            await Assert.That((string?)policies[name].Element(xml + "disabledValue")?.Element(xml + "decimal")?.Attribute("value")).IsEqualTo("0");
        }

        foreach (var name in PolicyNames.Lists)
        {
            await Assert.That((string?)policies[name].Descendants(xml + "list").Single().Attribute("key")).IsEqualTo($@"{RegistryPolicyStore.KeyPath}\{name}");
        }
    }

    [Test]
    public async Task Template_FindsEveryTextOfItsLanguageFile()
    {
        var (template, language) = Templates();
        XNamespace xml = language.Root!.Name.Namespace;
        var there = language.Descendants(xml + "string").Select(text => $"$(string.{(string?)text.Attribute("id")})")
            .Concat(language.Descendants(xml + "presentation").Select(text => $"$(presentation.{(string?)text.Attribute("id")})")).ToHashSet();
        var used = template.Descendants().Attributes().Select(attribute => attribute.Value).Where(value => value.StartsWith("$(", StringComparison.Ordinal)).ToHashSet();
        var lists = template.Descendants(template.Root!.Name.Namespace + "list").Select(list => (string?)list.Attribute("id"));

        await Assert.That(used).IsEquivalentTo(there);
        await Assert.That(language.Descendants(xml + "listBox").Select(box => (string?)box.Attribute("refId"))).IsEquivalentTo(lists);
    }

    private static (XDocument Template, XDocument Language) Templates([CallerFilePath] string file = "")
    {
        var folder = Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "..", "source", "AnalyseTool", "Policies");
        return (XDocument.Load(Path.Combine(folder, "AnalyseTool.admx")), XDocument.Load(Path.Combine(folder, "en-US", "AnalyseTool.adml")));
    }

    private sealed class FakeStore : IPolicyStore
    {
        public Dictionary<(bool Machine, string Name), bool> Switches { get; } = [];

        public Dictionary<(bool Machine, string Name), IReadOnlyList<string>> Lists { get; } = [];

        public bool? GetSwitch(bool machine, string name) => Switches.TryGetValue((machine, name), out var value) ? value : null;

        public IReadOnlyList<string> GetList(bool machine, string name) => Lists.GetValueOrDefault((machine, name), []);
    }
}
