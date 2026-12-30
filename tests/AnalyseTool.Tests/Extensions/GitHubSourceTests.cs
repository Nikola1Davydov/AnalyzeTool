using AnalyseTool.Hosting.Policy;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using AnalyseTool.Extensions;
using AnalyseTool.Extensions.Authoring;
using AnalyseTool.Extensions.Features;
using AnalyseTool.Extensions.Sharing;
using AnalyseTool.Extensions.Storage;
using AnalyseTool.Features.Pane;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.Mcp;
using AnalyseTool.Infrastructure.Ribbon;

namespace AnalyseTool.Tests.Extensions;

/// <summary>Buttons shared on GitHub: a link, a preview, an install that only runs, updates.</summary>
[NotInParallel("extensions")]
public sealed class GitHubSourceTests
{
    private const string Link = "https://github.com/acme/buttons";
    private const string Echo = "Sheets.tab/Numbering.panel/Renumber.pushbutton/Echo.cs";
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);

    [Test]
    [Arguments("https://github.com/acme/buttons", "acme/buttons", null, null)]
    [Arguments(" http://www.github.com/acme/buttons.git ", "acme/buttons", null, null)]
    [Arguments("git@github.com:acme/buttons.git", "acme/buttons", null, null)]
    [Arguments("acme/my.buttons", "acme/my.buttons", null, null)]
    [Arguments("https://github.com/acme/buttons/tree/stable", "acme/buttons", "stable", null)]
    [Arguments("https://github.com/acme/buttons/tree/main/revit/My%20tools?tab=readme#x", "acme/buttons", "main", "revit/My tools")]
    public async Task Link_IsReadAsPeoplePasteIt(string text, string repository, string? branch, string? path)
    {
        var link = GitHubLink.Parse(text);

        await Assert.That(link.Repository).IsEqualTo(repository);
        await Assert.That(link.Branch).IsEqualTo(branch);
        await Assert.That(link.Path).IsEqualTo(path);
    }

    [Test]
    [Arguments("")]
    [Arguments("https://gitlab.com/acme/buttons")]
    [Arguments("https://github.com/acme")]
    [Arguments("https://github.com/acme/..")]
    [Arguments("https://github.com/acme/buttons/issues/3")]
    [Arguments("https://github.com/acme/buttons/tree/main/%2E%2E/x")]
    public async Task Link_ToAnythingElse_IsRefused(string text)
    {
        await Assert.That(() => GitHubLink.Parse(text)).Throws<CommandException>();
    }

    [Test]
    public async Task Preview_TellsWhatComes_AndInstallsNothing()
    {
        using var shared = new Shared();

        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(preview.Folders.Single().Name).IsEqualTo("Sheets");
            await Assert.That(preview.Folders.Single().Buttons).IsEquivalentTo(["Renumber"]);
            await Assert.That(preview.Notes).IsEmpty();
            await Assert.That(preview.AlreadyAdded).IsFalse();
            await Assert.That(shared.Environment.Host.GetStates()).IsEmpty();
            await Assert.That(await shared.Sources.ListAsync(false, CancellationToken.None)).IsEmpty();
            await Assert.That(shared.GitHub.UserAgent).IsEqualTo("AnalyseTool");
        }
    }

    [Test]
    public async Task Preview_NamesTheEntriesOfAMenu()
    {
        using var shared = new Shared();
        shared.GitHub.Push("Menu", new Dictionary<string, string>
        {
            ["Sheets.tab/Numbering.panel/Select.pulldown/Doors.pushbutton/bundle.json"] = """{ "command": "OpenWindow" }""",
            ["Sheets.tab/Numbering.panel/Select.pulldown/Walls.pushbutton/bundle.json"] = """{ "command": "OpenWindow" }"""
        });

        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None);

        await Assert.That(preview.Folders.Single().Buttons).IsEquivalentTo(["Select › Doors", "Select › Walls"]);
    }

    [Test]
    public async Task Add_TheButtonRuns_AndTheFolderIsReadOnlyInThePane()
    {
        using var shared = new Shared();

        var source = await shared.AddAsync();

        var environment = shared.Environment;
        var state = environment.Host.GetState("sheets.renumber")!;
        var folder = (await shared.PaneAsync()).Single();
        using (Assert.Multiple())
        {
            await Assert.That(state.Errors).IsEmpty();
            await Assert.That(state.Commands).Contains("sheets.renumber.Echo");
            await Assert.That(state.Descriptor.Zone).IsEqualTo(ExtensionZone.GitHub);
            await Assert.That(source.Directory).IsEqualTo(Path.Combine(environment.Root, "extensions-github", "acme.buttons"));
            await Assert.That(source.UpdateAvailable).IsFalse();
            await Assert.That(folder.CanAddButtons).IsFalse();
            await Assert.That(folder.Repository).IsEqualTo("acme/buttons");
            await Assert.That(folder.Tab).IsEqualTo("Sheets");
            await Assert.That(folder.Buttons.Single().Name).IsEqualTo("Renumber");
        }
    }

    [Test]
    public async Task Add_TakesTheCommitOfThePreview_NotANewerOne()
    {
        using var shared = new Shared();
        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None);
        shared.GitHub.Push("Changed after the preview", Button(answer: "43"));

        var source = await shared.Sources.AddAsync(Link, preview.Commit, CancellationToken.None);

        await Assert.That(File.ReadAllText(shared.Installed(Echo))).Contains("42");
        await Assert.That(source.Commit).IsEqualTo(preview.Commit);
        await Assert.That(source.UpdateAvailable).IsTrue();
        await Assert.That(source.LatestMessage).IsEqualTo("Changed after the preview");
    }

    [Test]
    public async Task ASharedButton_OnlyRuns_EveryChangeIsRefused()
    {
        using var shared = new Shared();
        await shared.AddAsync();
        var manager = shared.Environment.Manager;
        const string id = "sheets.renumber";
        var tab = shared.Environment.Host.GetState(id)!.Descriptor.Tab!.Id;

        Func<Task>[] changes =
        [
            () => manager.WriteFileAsync(id, "Echo.cs", "// changed", CancellationToken.None),
            () => manager.DeleteFileAsync(id, "Echo.cs", CancellationToken.None),
            () => Task.Run(() => manager.SaveVersion(id, "Mine")),
            () => manager.RestoreAsync(id, "abc", null, CancellationToken.None),
            () => manager.PinAsync(id, null, CancellationToken.None),
            () => manager.RemoveAsync(id),
            () => manager.UpdateButtonAsync(id, "Renumber", "Mine", null, null, null, CancellationToken.None, null),
            () => manager.AddButtonAsync(id, "Mine", null, ExtensionTemplate.Command, CancellationToken.None),
            () => manager.AddTabButtonAsync(tab, "Mine", null, ExtensionTemplate.Command, null, CancellationToken.None),
            () => manager.RenameTabAsync(tab, "Mine", CancellationToken.None),
            () => manager.RemoveTabAsync(tab)
        ];
        foreach (var change in changes)
        {
            var exception = await Assert.That(change).Throws<CommandException>();
            await Assert.That(exception!.Code).IsEqualTo(ExtensionErrorCodes.ExtensionManaged);
        }

        await Assert.That(File.ReadAllText(shared.Installed(Echo))).Contains("42");
        await Assert.That(manager.ReadFile(id, "Echo.cs")).Contains("42");
    }

    [Test]
    public async Task Update_ReplacesTheCopy_AndAFailingOneKeepsIt()
    {
        using var shared = new Shared();
        await shared.AddAsync();
        shared.GitHub.Push("Better", Button(answer: "43"));

        var updated = await shared.Sources.UpdateAsync("acme/buttons", CancellationToken.None);
        shared.GitHub.Push("Nothing left", new() { ["README.md"] = "Gone" });
        await Assert.That(async () => { await shared.Sources.UpdateAsync("acme/buttons", CancellationToken.None); }).Throws<CommandException>();

        using (Assert.Multiple())
        {
            await Assert.That(updated.Message).IsEqualTo("Better");
            await Assert.That(updated.UpdateAvailable).IsFalse();
            await Assert.That(File.ReadAllText(shared.Installed(Echo))).Contains("43");
            await Assert.That(shared.Environment.Host.GetState("sheets.renumber")!.Commands).Contains("sheets.renumber.Echo");
            await Assert.That(Directory.GetDirectories(Path.Combine(shared.Environment.Paths.GitHubRoot, ".work"))).IsEmpty();
        }
    }

    [Test]
    public async Task Update_ThatDoesNotCompile_KeepsTheLastGoodBuildRunning()
    {
        using var shared = new Shared();
        await shared.AddAsync();
        var broken = Button();
        broken[Echo] = "public class Echo { this is no C# }";
        shared.GitHub.Push("Broken", broken);

        await shared.Sources.UpdateAsync("acme/buttons", CancellationToken.None);

        var state = shared.Environment.Host.GetState("sheets.renumber")!;
        await Assert.That(state.UsesOlderBuild).IsTrue();
        await Assert.That(state.Commands).Contains("sheets.renumber.Echo");
    }

    [Test]
    public async Task Updates_AreAskedForOnceADay_AndOfflineIsNoError()
    {
        using var shared = new Shared();
        await shared.AddAsync();
        shared.GitHub.Push("Better", Button(answer: "43"));
        var before = shared.GitHub.Questions;

        var sameDay = await shared.Sources.ListAsync(false, CancellationToken.None);
        var questionsSameDay = shared.GitHub.Questions - before;
        shared.Time.Now = Monday.AddDays(1);
        var nextDay = await shared.Sources.ListAsync(false, CancellationToken.None);
        shared.GitHub.Offline = true;
        shared.Time.Now = Monday.AddDays(2);
        var offline = await shared.Sources.ListAsync(false, CancellationToken.None);
        var questions = shared.GitHub.Questions;
        await shared.Sources.ListAsync(false, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(questionsSameDay).IsEqualTo(0);
            await Assert.That(sameDay.Single().UpdateAvailable).IsFalse();
            await Assert.That(nextDay.Single().UpdateAvailable).IsTrue();
            // What was known stays known
            await Assert.That(offline.Single().UpdateAvailable).IsTrue();
            await Assert.That(offline.Single().CheckError).IsNotNull();
            await Assert.That(shared.GitHub.Questions).IsEqualTo(questions);
        }
    }

    [Test]
    public async Task ATabOfTheSameName_StaysTheUsersOwn_AndTheSharedOneIsAFolderOfItsOwn()
    {
        using var shared = new Shared();
        var environment = shared.Environment;
        var own = await environment.Manager.CreateTabAsync("Sheets", null, CancellationToken.None);
        await environment.Manager.AddTabButtonAsync(own.Id, "Export", null, ExtensionTemplate.Command, null, CancellationToken.None);

        await shared.AddAsync();
        var folders = await shared.PaneAsync();
        var theirs = folders.Single(folder => folder.Repository is not null);
        await environment.Manager.SetTabEnabledAsync(theirs.Id, false, CancellationToken.None);

        using (Assert.Multiple())
        {
            await Assert.That(folders.Count).IsEqualTo(2);
            await Assert.That(folders.Single(folder => folder.Id == "sheets.tab").CanAddButtons).IsTrue();
            await Assert.That(theirs.Id).IsEqualTo("acme.buttons:sheets.tab");
            // Off is the shared tab only
            await Assert.That(environment.Host.GetState("sheets.renumber")!.Enabled).IsFalse();
            await Assert.That(environment.Host.GetState("sheets.export")!.Enabled).IsTrue();
        }
    }

    [Test]
    public async Task AButtonTheUserHasAlready_Wins_AndThePreviewSaysSo()
    {
        using var shared = new Shared();
        var environment = shared.Environment;
        var own = await environment.Manager.CreateTabAsync("Sheets", null, CancellationToken.None);
        await environment.Manager.AddTabButtonAsync(own.Id, "Renumber", null, ExtensionTemplate.Command, null, CancellationToken.None);

        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None);
        await shared.AddAsync();

        await Assert.That(preview.Notes.Single()).Contains("Renumber");
        await Assert.That(environment.Host.GetState("sheets.renumber")!.Descriptor.Zone).IsEqualTo(ExtensionZone.Dev);
    }

    [Test]
    public async Task ButtonFoldersPushedWithTheirOwnGit_ComeEmpty_AndTheMessageSaysWhy()
    {
        using var shared = new Shared();
        shared.GitHub.Push("Links only", new() { ["Sheets.tab/Numbering.panel/Renumber.pushbutton/"] = "" });

        var allEmpty = await Assert.That(async () => { await shared.Sources.PreviewAsync(Link, CancellationToken.None); }).Throws<CommandException>();
        var files = Button();
        files["Sheets.tab/Numbering.panel/Export.pushbutton/"] = "";
        shared.GitHub.Push("One link", files);
        var source = await shared.AddAsync();

        await Assert.That(allEmpty!.Message).Contains(".git");
        await Assert.That(source.Folders.Single().Buttons).IsEquivalentTo(["Renumber"]);
        await Assert.That(source.Notes.Single()).Contains("Export");
        await Assert.That(shared.Environment.Host.GetState("sheets.export")).IsNull();
    }

    [Test]
    public async Task Repository_BuildsAreNotTaken_AndUnsafePathsAreRefused()
    {
        using var shared = new Shared();
        var files = Button();
        files["Sheets.tab/Numbering.panel/Renumber.pushbutton/bin/2025/planted.dll"] = "x";
        files["Sheets.tab/Numbering.panel/Renumber.pushbutton/.git/config"] = "x";
        shared.GitHub.Push("With a build", files);
        await shared.AddAsync();
        await Assert.That(File.Exists(shared.Installed("Sheets.tab/Numbering.panel/Renumber.pushbutton/bin/2025/planted.dll"))).IsFalse();
        await Assert.That(Directory.Exists(shared.Installed("Sheets.tab/Numbering.panel/Renumber.pushbutton/.git"))).IsFalse();

        files = Button();
        files["../../evil.cs"] = "x";
        shared.GitHub.Push("Unsafe", files);
        var exception = await Assert.That(async () => { await shared.Sources.PreviewAsync(Link, CancellationToken.None); }).Throws<CommandException>();
        await Assert.That(exception!.Message).Contains("unsafe");
    }

    [Test]
    [Arguments("2025/", "")]
    [Arguments("tools/2025/", "")]
    [Arguments("", "2025/")]
    public async Task Repository_ABuildBelowAFolderNamedLikeAYear_IsNotTaken(string before, string inTab)
    {
        using var shared = new Shared();
        var files = Button().ToDictionary(pair => before + pair.Key, pair => pair.Value);
        files[$"{before}Sheets.tab/Numbering.panel/Renumber.pushbutton/{inTab}bin/2025/planted.dll"] = "x";
        shared.GitHub.Push("With a build", files);

        await shared.AddAsync();

        await Assert.That(File.Exists(shared.Installed(Echo))).IsTrue();
        await Assert.That(Directory.GetFiles(shared.Installed(""), "planted.dll", SearchOption.AllDirectories)).IsEmpty();
    }

    [Test]
    public async Task Repository_TheYearFolderOfAnExtension_ComesWhole()
    {
        using var shared = new Shared();
        var files = Button().ToDictionary(pair => pair.Key, pair => pair.Value);
        files["Acme/plugin.json"] = """{ "schema": 2, "id": "acme", "name": "Acme", "version": "1.0.0", "entryAssembly": "Acme.dll", "build": "author" }""";
        files["Acme/2025/Acme.dll"] = "x";
        files["Acme/2025/bin/native.dll"] = "x";
        files["Acme/bin/2025/planted.dll"] = "x";
        shared.GitHub.Push("With a DLL", files);

        await shared.AddAsync();

        await Assert.That(File.Exists(shared.Installed("Acme/2025/bin/native.dll"))).IsTrue();
        await Assert.That(Directory.Exists(shared.Installed("Acme/bin"))).IsFalse();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AnAnswerThatBreaksOff_IsANoteOnThatRepository(bool stalls)
    {
        using var shared = new Shared();
        await shared.AddAsync();
        shared.GitHub.Body = new BrokenStream(stalls);

        var source = (await shared.Sources.ListAsync(true, CancellationToken.None)).Single();

        await Assert.That(source.CheckError).IsNotNull();
        shared.GitHub.Body = null;
        await Assert.That((await shared.Sources.ListAsync(true, CancellationToken.None)).Single().CheckError).IsNull();
    }

    [Test]
    public async Task APreviewWithoutAWorkFolder_DoesNotBlockTheNextOne()
    {
        using var shared = new Shared();
        Directory.CreateDirectory(shared.Environment.Paths.GitHubRoot);
        var work = Path.Combine(shared.Environment.Paths.GitHubRoot, ExtensionPaths.GitHubWorkFolder);
        File.WriteAllText(work, "in the way");
        await Assert.That(async () => { await shared.Sources.PreviewAsync(Link, CancellationToken.None); }).Throws<IOException>();
        File.Delete(work);

        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

        await Assert.That(preview.Folders).HasSingleItem();
    }

    [Test]
    [Arguments("https://github.com/acme/buttons", "revit/buttons/")]
    [Arguments("https://github.com/acme/buttons/tree/main/revit/buttons", "revit/buttons/")]
    [Arguments("https://github.com/acme/buttons/tree/main/revit/Sheets.tab", "revit/")]
    public async Task TabsInAFolderOfTheRepository_AreFound(string link, string folder)
    {
        using var shared = new Shared();
        var files = Button().ToDictionary(pair => folder + pair.Key, pair => pair.Value);
        files["README.md"] = "Read me";
        shared.GitHub.Push("Deeper", files);

        var preview = await shared.Sources.PreviewAsync(link, CancellationToken.None);
        await shared.Sources.AddAsync(link, preview.Commit, CancellationToken.None);

        await Assert.That(File.Exists(shared.Installed(Echo))).IsTrue();
        await Assert.That(shared.Environment.Host.GetState("sheets.renumber")!.Errors).IsEmpty();
    }

    [Test]
    public async Task Remove_TheButtonsGo_TheFolderIsInTheTrash()
    {
        using var shared = new Shared();
        await shared.AddAsync();

        await shared.Sources.RemoveAsync("acme/buttons");

        using (Assert.Multiple())
        {
            await Assert.That(shared.Environment.Host.GetStates()).IsEmpty();
            await Assert.That(await shared.Sources.ListAsync(false, CancellationToken.None)).IsEmpty();
            await Assert.That(Directory.Exists(shared.Installed(""))).IsFalse();
            await Assert.That(Directory.GetDirectories(Path.Combine(shared.Environment.Root, "trash"), "acme.buttons-*")).HasSingleItem();
        }
    }

    [Test]
    public async Task SourcesWithoutTheirBuild_ComeWithANote()
    {
        using var shared = new Shared();
        var files = Button();
        files["Sheets.tab/Numbering.panel/Table.pushbutton/bundle.json"] = """{ "name": "Table", "page": "dist/index.html" }""";
        files["excel/plugin.json"] = """{ "schema": 2, "id": "acme.excel", "name": "Excel", "version": "1.0.0", "build": "author", "entryAssembly": "Acme.Excel.dll" }""";
        shared.GitHub.Push("Sources only", files);

        var preview = await shared.Sources.PreviewAsync(Link, CancellationToken.None);

        await Assert.That(preview.Notes.Count).IsEqualTo(2);
        await Assert.That(preview.Notes[0]).Contains("No build for Revit").And.Contains("Excel");
        await Assert.That(preview.Notes[1]).Contains("The page is not in the repository: Table.");
    }

    [Test]
    [Arguments(true, "Try again in an hour")]
    [Arguments(false, "firewall or proxy")]
    public async Task ARefusedRequest_IsALimitOnlyWhenGitHubSaysSo(bool limited, string expected)
    {
        using var shared = new Shared();
        shared.GitHub.Refuses = limited ? "0" : "42";

        var exception = await Assert.That(() => shared.Sources.PreviewAsync(Link, CancellationToken.None)).Throws<CommandException>();

        await Assert.That(exception!.Message).Contains(expected);
    }

    [Test]
    public async Task APrivateOrMissingRepository_SaysSo()
    {
        using var shared = new Shared();

        var exception = await Assert.That(async () => { await shared.Sources.PreviewAsync("acme/secret", CancellationToken.None); }).Throws<CommandException>();

        await Assert.That(exception!.Message).Contains("no public repository acme/secret");
    }

    [Test]
    public async Task TheCommands_AreNotForAiClients()
    {
        Type[] commands = [typeof(GetGitHubSources), typeof(PreviewGitHubSource), typeof(AddGitHubSource), typeof(UpdateGitHubSource), typeof(RemoveGitHubSource)];

        await Assert.That(commands.Where(command => command.GetCustomAttributes(typeof(McpToolAttribute), true).Length > 0)).IsEmpty();
    }

    [Test]
    public async Task Organization_AllowsOnlyItsAuthors()
    {
        using var shared = new Shared(new OrganizationPolicy { GitHubAuthors = ["other"] });

        var refused = await Assert.ThrowsAsync<CommandException>(async () => await shared.Sources.PreviewAsync(Link, CancellationToken.None));
        await Assert.That(refused!.Code).IsEqualTo(CommandErrorCodes.ManagedByPolicy);

        using var allowed = new Shared(new OrganizationPolicy { GitHubAuthors = ["Acme"] });
        await Assert.That((await allowed.AddAsync()).Repository).IsEqualTo("acme/buttons");
    }

    private static Dictionary<string, string> Button(string answer = "42")
    {
        return new Dictionary<string, string>
        {
            ["Sheets.tab/Numbering.panel/Renumber.pushbutton/bundle.json"] = """{ "name": "Renumber", "command": "Echo" }""",
            [Echo] = ExtensionTestEnvironment.EchoCommand(answer: answer)
        };
    }

    private sealed class Shared : IDisposable
    {
        public Shared(OrganizationPolicy? policy = null)
        {
            Environment = new ExtensionTestEnvironment(policy);
            GitHub.Push("First", Button());
            Sources = new GitHubSources(new GitHubClient(GitHub) { AnswerLimit = TimeSpan.FromSeconds(1) }, Environment.Paths, Environment.Catalog, Environment.Host, Time);
        }

        public ExtensionTestEnvironment Environment { get; }

        public FakeGitHub GitHub { get; } = new();

        public ManualTime Time { get; } = new(Monday);

        public GitHubSources Sources { get; }

        public string Installed(string path) => Path.Combine(Environment.Paths.GitHubRoot, "acme.buttons", path);

        public async Task<GitHubSource> AddAsync()
        {
            var preview = await Sources.PreviewAsync(Link, CancellationToken.None);
            return await Sources.AddAsync(Link, preview.Commit, CancellationToken.None);
        }

        public async Task<IReadOnlyList<PaneFolder>> PaneAsync()
        {
            var command = new GetPaneButtons(new ButtonCatalog(Environment.Host), Environment.Paths, Environment.Registry, null, Environment.Catalog, Environment.Store);
            return (await command.ExecuteAsync(null!)).Folders.Where(folder => !folder.BuiltIn).ToList();
        }

        public void Dispose() => Environment.Dispose();
    }

    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>An answer whose connection breaks after the headers, or stays open and sends nothing.</summary>
    private sealed class BrokenStream(bool stalls) : MemoryStream
    {
        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (stalls)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            throw new IOException("The connection was closed.");
        }

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await ReadAsync(Memory<byte>.Empty, cancellationToken);
        }
    }

    /// <summary>The repository acme/buttons: its commits, and the zip GitHub makes of each.</summary>
    private sealed class FakeGitHub : HttpMessageHandler
    {
        private readonly List<(string Id, string Message, Dictionary<string, string> Files)> _commits = [];

        public bool Offline { get; set; }

        /// <summary>Answers 403 with this many requests left.</summary>
        public string? Refuses { get; set; }

        /// <summary>The body of the next answers about a commit, in place of a good one.</summary>
        public Stream? Body { get; set; }

        /// <summary>How often the latest commit was asked for.</summary>
        public int Questions { get; private set; }

        public string? UserAgent { get; private set; }

        public void Push(string message, Dictionary<string, string> files)
        {
            _commits.Add(((_commits.Count + 1).ToString("x40"), message, files));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UserAgent = request.Headers.UserAgent.ToString();
            var address = request.RequestUri!;
            if (address.Host == "api.github.com")
            {
                Questions++;
            }

            if (Offline)
            {
                throw new HttpRequestException("No network");
            }

            if (Refuses is not null)
            {
                var refused = new HttpResponseMessage(HttpStatusCode.Forbidden);
                refused.Headers.Add("x-ratelimit-remaining", Refuses);
                return Task.FromResult(refused);
            }

            if (address.Host == "api.github.com" && Body is not null)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(Body) });
            }

            if (address.Host == "api.github.com" && address.AbsolutePath.StartsWith("/repos/acme/buttons/commits", StringComparison.Ordinal))
            {
                var (id, message, _) = _commits[^1];
                object commit = new { sha = id, commit = new { message = message + "\n\nDetails", committer = new { date = "2026-11-01T10:00:00Z" } } };
                var json = JsonSerializer.Serialize(address.Query.Length > 0 ? new[] { commit } : commit);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
            }

            var found = _commits.FirstOrDefault(commit => address.AbsoluteUri == $"https://github.com/acme/buttons/archive/{commit.Id}.zip");
            return Task.FromResult(found.Files is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Zip(found.Files, $"buttons-{found.Id}/")) });
        }

        private static byte[] Zip(Dictionary<string, string> files, string root)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (path, text) in files)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(root + path).Open());
                    writer.Write(text);
                }
            }

            return stream.ToArray();
        }
    }
}
