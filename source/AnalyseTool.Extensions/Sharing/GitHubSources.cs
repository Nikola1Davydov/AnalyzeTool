using System.IO;
using System.Text.Json;
using AnalyseTool.Extensions.Catalog;
using AnalyseTool.Extensions.Loading;
using AnalyseTool.Extensions.Manifest;
using AnalyseTool.Extensions.Storage;
using AnalyseTool.Hosting.Policy;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Extensions.Sharing;

/// <summary>A folder a repository brings: a tab, a folder of model tests, or an extension of <c>plugin.json</c>.</summary>
/// <param name="Name">The name of the tab or of the extension.</param>
/// <param name="Buttons">Its buttons.</param>
/// <param name="Tests">It holds model tests.</param>
public sealed record SharedFolder(string Name, IReadOnlyList<string> Buttons, bool Tests);

/// <summary>What a link leads to, before anything of it is installed.</summary>
/// <param name="Repository"><c>owner/repo</c>.</param>
/// <param name="Url">Its page.</param>
/// <param name="Commit">The commit that was looked at: adding takes exactly this one.</param>
/// <param name="Message">The first line of its message.</param>
/// <param name="CommittedAt">When it was made.</param>
/// <param name="Folders">What it brings.</param>
/// <param name="Notes">What the user should know: buttons that are skipped, folders without files.</param>
/// <param name="AlreadyAdded">The repository is added already.</param>
public sealed record GitHubPreview(string Repository, string Url, string Commit, string Message, DateTimeOffset? CommittedAt, IReadOnlyList<SharedFolder> Folders, IReadOnlyList<string> Notes, bool AlreadyAdded);

/// <summary>A repository whose buttons are installed.</summary>
/// <param name="Repository"><c>owner/repo</c>.</param>
/// <param name="Url">Its page.</param>
/// <param name="Branch">The branch it follows; <see langword="null" /> for the default one.</param>
/// <param name="Path">The folder of the repository it follows; <see langword="null" /> for all of it.</param>
/// <param name="Directory">Where it is installed.</param>
/// <param name="Commit">The installed commit.</param>
/// <param name="Message">The first line of its message.</param>
/// <param name="CommittedAt">When it was made.</param>
/// <param name="InstalledAt">When it was installed.</param>
/// <param name="UpdateAvailable">GitHub has a newer commit.</param>
/// <param name="LatestMessage">The first line of the message of that commit.</param>
/// <param name="CheckedAt">When GitHub was asked last.</param>
/// <param name="CheckError">Why the last question got no answer.</param>
/// <param name="Folders">What it brings.</param>
/// <param name="Notes">Buttons that are skipped, folders without files.</param>
public sealed record GitHubSource(string Repository, string Url, string? Branch, string? Path, string Directory, string Commit, string Message, DateTimeOffset? CommittedAt, DateTimeOffset InstalledAt,
    bool UpdateAvailable, string? LatestMessage, DateTimeOffset? CheckedAt, string? CheckError, IReadOnlyList<SharedFolder> Folders, IReadOnlyList<string> Notes);

/// <summary>
///     Buttons shared on GitHub: a link to a public repository installs its tabs, a newer commit is offered as an update.
///     They only run here — the author changes them — so an update never meets an edit of the user. Each repository is a
///     folder of <see cref="ExtensionPaths.GitHubRoot" />, and <c>github-sources.json</c> keeps which commit it holds.
/// </summary>
/// <remarks>
///     The copy is replaced as a whole: downloaded and checked aside, then swapped, with the previous one back when the swap
///     fails. No git is needed on this machine.
/// </remarks>
public sealed class GitHubSources(GitHubClient github, ExtensionPaths paths, ExtensionCatalog catalog, ExtensionHost host, TimeProvider time)
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>The folder for downloads and swaps: beside the installed copies, so a move stays on one volume.</summary>
    private string WorkRoot => Path.Combine(paths.GitHubRoot, ExtensionPaths.GitHubWorkFolder);

    /// <summary>Lists the added repositories; asks GitHub for newer commits once a day, or now.</summary>
    public async Task<IReadOnlyList<GitHubSource>> ListAsync(bool checkNow, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = Read();
            var now = time.GetUtcNow();
            var changed = false;
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                // Not allowed here: nothing of it runs, so nothing to ask GitHub
                if (!paths.Policy.AllowsRepository(entry.Repository))
                {
                    continue;
                }

                if (checkNow || entry.CheckedAt is not { } last || now - last >= CheckInterval || last > now)
                {
                    entries[index] = await CheckAsync(entry, now, cancellationToken).ConfigureAwait(false);
                    changed = true;
                }
            }

            if (changed)
            {
                Write(entries);
            }

            return entries.Select(Describe).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Downloads what a link leads to and tells what it would bring; nothing is installed.</summary>
    public async Task<GitHubPreview> PreviewAsync(string text, CancellationToken cancellationToken)
    {
        var link = Allowed(GitHubLink.Parse(text));
        var commit = await github.GetLatestAsync(link, cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? work = null;
        try
        {
            work = NewWorkFolder();
            var (staged, empty) = await StageAsync(link, commit.Id, work, cancellationToken).ConfigureAwait(false);
            var (folders, notes) = Contents(staged, link, empty);
            return new GitHubPreview(link.Repository, link.Url, commit.Id, commit.Message, commit.At, folders, notes, Find(Read(), link.Repository) is not null);
        }
        finally
        {
            if (work is not null)
            {
                Discard(work);
            }

            _gate.Release();
        }
    }

    /// <summary>Installs the buttons of a repository.</summary>
    /// <param name="text">The link.</param>
    /// <param name="commitId">The commit the user saw in the preview: what they agreed to is what runs.</param>
    /// <param name="cancellationToken">Stops before anything is replaced.</param>
    public async Task<GitHubSource> AddAsync(string text, string commitId, CancellationToken cancellationToken)
    {
        var link = Allowed(GitHubLink.Parse(text));
        if (!GitHubClient.IsCommitId(commitId))
        {
            throw new CommandException(ExtensionErrorCodes.Invalid, "Look at the repository first: adding it takes the commit of the preview.");
        }

        var latest = await github.GetLatestAsync(link, cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = Read();
            if (Find(entries, link.Repository) is not null)
            {
                throw new CommandException(ExtensionErrorCodes.ExtensionExists, $"{link.Repository} is added already. Remove it first to follow another branch or folder.");
            }

            var known = string.Equals(latest.Id, commitId, StringComparison.OrdinalIgnoreCase);
            var installed = known ? latest : new GitHubCommit(commitId, "", null);
            return await InstallAsync(link, installed, latest, entries, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Installs the latest commit of an added repository; an installed one that is current stays as it is.</summary>
    public async Task<GitHubSource> UpdateAsync(string repository, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = Read();
            var entry = Find(entries, repository) ?? throw NotAdded(repository);
            var link = Allowed(LinkOf(entry));
            var latest = await github.GetLatestAsync(link, cancellationToken).ConfigureAwait(false);
            if (string.Equals(latest.Id, entry.Commit, StringComparison.OrdinalIgnoreCase) && Directory.Exists(DirectoryOf(link)))
            {
                var current = entry with { Latest = latest.Id, LatestMessage = latest.Message, CheckedAt = time.GetUtcNow(), CheckError = null };
                entries[entries.IndexOf(entry)] = current;
                Write(entries);
                return Describe(current);
            }

            return await InstallAsync(link, latest, latest, entries, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Removes a repository: its buttons leave the ribbon, its folder moves to <c>trash\</c> of the profile.</summary>
    public async Task RemoveAsync(string repository)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var entries = Read();
            var entry = Find(entries, repository) ?? throw NotAdded(repository);
            var link = LinkOf(entry);
            var directory = DirectoryOf(link);
            await UnloadAsync(directory).ConfigureAwait(false);
            try
            {
                if (Directory.Exists(directory))
                {
                    var trash = Path.Combine(paths.ProfileRoot, "trash", $"{link.FolderName}-{DateTime.Now:yyyyMMdd-HHmmss}");
                    Directory.CreateDirectory(Path.GetDirectoryName(trash)!);
                    ExtensionManager.MoveWithRetry(directory, trash);
                }

                entries.Remove(entry);
                Write(entries);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw InUse(link, exception);
            }
            finally
            {
                await host.ReloadAllAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<GitHubSource> InstallAsync(GitHubLink link, GitHubCommit commit, GitHubCommit latest, List<Entry> entries, CancellationToken cancellationToken)
    {
        var work = NewWorkFolder();
        try
        {
            var (staged, empty) = await StageAsync(link, commit.Id, work, cancellationToken).ConfigureAwait(false);
            // Throws when there is nothing to run: an update never replaces working buttons with an empty folder
            Contents(staged, link, empty);
            var target = DirectoryOf(link);
            KeepBuilds(target, staged);

            // From here to the end nothing is cancelled: the copy is either the old one or the new one
            var backup = Path.Combine(work, "old");
            await UnloadAsync(target).ConfigureAwait(false);
            try
            {
                var replaces = Directory.Exists(target);
                if (replaces)
                {
                    ExtensionManager.MoveWithRetry(target, backup);
                }

                try
                {
                    ExtensionManager.MoveWithRetry(staged, target);
                }
                catch when (replaces && !Directory.Exists(target))
                {
                    Directory.Move(backup, target);
                    throw;
                }

                var now = time.GetUtcNow();
                var entry = new Entry(link.Repository, link.Branch, link.Path, commit.Id, commit.Message, commit.At, now, latest.Id, latest.Message, now, null, empty.Count > 0 ? empty : null);
                var index = entries.FindIndex(item => Same(item.Repository, link.Repository));
                if (index < 0)
                {
                    entries.Add(entry);
                }
                else
                {
                    entries[index] = entry;
                }

                Write(entries);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw InUse(link, exception);
            }
            finally
            {
                await host.ReloadAllAsync(CancellationToken.None).ConfigureAwait(false);
            }

            return Describe(Find(entries, link.Repository)!);
        }
        finally
        {
            Discard(work);
        }
    }

    /// <summary>Downloads a commit and lays out its extension folders as a root of extensions, without the folders that came empty.</summary>
    private async Task<(string Directory, IReadOnlyList<string> Empty)> StageAsync(GitHubLink link, string commit, string work, CancellationToken cancellationToken)
    {
        var zip = Path.Combine(work, "repository.zip");
        var unpacked = Path.Combine(work, "unpacked");
        var staged = Path.Combine(work, "new");
        await github.DownloadAsync(link, commit, zip, cancellationToken).ConfigureAwait(false);
        GitHubArchive.Extract(zip, link.Path, unpacked);
        // A link straight to a tab (…/tree/main/Sheets.tab): that tab alone
        var single = link.Path?.Split('/')[^1] is { } last && ButtonFolder.IsTab(last) ? last : null;
        var folders = single is null ? GitHubArchive.FindFolders(unpacked) : [unpacked];
        Directory.CreateDirectory(staged);
        foreach (var folder in folders)
        {
            var name = ExtensionPaths.SamePath(folder, unpacked) ? single ?? link.Name : Path.GetFileName(folder);
            ExtensionManager.MoveWithRetry(folder, Path.Combine(staged, name));
        }

        // A folder with its own .git is pushed as a link: it comes without files, and would be a button that does nothing
        var empty = Directory.EnumerateDirectories(staged, "*", SearchOption.AllDirectories)
            .Where(folder => (ButtonFolder.IsTab(folder) || folder.EndsWith(ButtonFolder.ButtonSuffix, StringComparison.OrdinalIgnoreCase)) && !Directory.EnumerateFileSystemEntries(folder).Any())
            .ToList();
        empty.ForEach(Directory.Delete);
        return (staged, empty.Select(ButtonFolder.Bare).ToList());
    }

    /// <summary>What a root of extensions brings, and what of it does not load.</summary>
    /// <exception cref="CommandException">Nothing in it can run.</exception>
    private (IReadOnlyList<SharedFolder> Folders, IReadOnlyList<string> Notes) Contents(string directory, GitHubLink link, IReadOnlyList<string> empty)
    {
        var problems = new Dictionary<string, string>();
        var descriptors = catalog.ScanRoot(new ExtensionRoot(directory, ExtensionZone.GitHub, true), problems);
        const string emptyHint = "They were pushed as links, because every button folder has its own .git: the author has to push the files without these .git folders.";
        if (descriptors.Count == 0)
        {
            throw new CommandException(ExtensionErrorCodes.Invalid, empty.Count > 0
                ? $"The button folders of {link.Repository} came without files. {emptyHint}"
                : $"{link.Repository} has no buttons: AnalyseTool looks for folders named <Name>.tab, or folders with a plugin.json.");
        }

        var folders = descriptors
            .GroupBy(descriptor => descriptor.Tab?.Id ?? descriptor.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => new SharedFolder(
                group.First().Tab?.Name ?? group.First().Manifest.Name ?? group.Key,
                group.SelectMany(descriptor => descriptor.Manifest.Ui?.EffectiveButtons() ?? []).SelectMany(Names).ToList(),
                group.First().Directory.EndsWith(ExtensionCatalog.TestsSuffix, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var notes = new List<string>();
        if (empty.Count > 0)
        {
            notes.Add($"Without files: {string.Join(", ", empty)}. {emptyHint}");
        }

        // One id exists once, and what is here already stays: the user's own buttons win over shared ones
        var installed = DirectoryOf(link);
        var taken = descriptors
            .Where(descriptor => host.GetState(descriptor.Id) is { } state && !IsInside(state.Descriptor.Directory, installed))
            .Select(descriptor => descriptor.Manifest.Name ?? descriptor.Id)
            .ToList();
        if (taken.Count > 0)
        {
            notes.Add($"Skipped, because you have a button with the same id already: {string.Join(", ", taken)}.");
        }

        // Sources pushed without what their author builds: the buttons would come and do nothing
        var unbuilt = descriptors
            .Where(descriptor => descriptor.Kind == ExtensionKind.Dll && descriptor.EntryAssemblyPath is null)
            .Select(descriptor => descriptor.Manifest.Name ?? descriptor.Id)
            .ToList();
        if (unbuilt.Count > 0)
        {
            notes.Add($"No build for Revit {host.RevitVersion}: {string.Join(", ", unbuilt)}. The author has to push the DLLs too, in a folder {host.RevitVersion}\\.");
        }

        var withoutPage = descriptors.SelectMany(MissingPages).ToList();
        if (withoutPage.Count > 0)
        {
            notes.Add($"The page is not in the repository: {string.Join(", ", withoutPage)}. The author may publish the finished buttons on another branch.");
        }

        notes.AddRange(problems.Select(problem => $"{Path.GetFileName(problem.Key)}: {problem.Value}"));
        return (folders, notes);
    }

    /// <summary>The names of a button as a person reads them: a menu gives one per entry, <c>Select › Doors</c>.</summary>
    private static IEnumerable<string> Names(ExtensionButton button)
    {
        var name = Usage.ButtonUsageStore.Normalize(button.Name);
        return button.Items is { Count: > 0 } items ? items.Select(item => $"{name} › {Usage.ButtonUsageStore.Normalize(item.Name)}") : [name];
    }

    /// <summary>The buttons of an extension that open a page file it does not have.</summary>
    private static IEnumerable<string> MissingPages(ExtensionDescriptor descriptor)
    {
        var ui = descriptor.Manifest.Ui;
        if (ui is null || !string.IsNullOrWhiteSpace(ui.DevUrl))
        {
            return [];
        }

        return ui.EffectiveButtons()
            .SelectMany(button => button.Items is { Count: > 0 } items ? items : [button])
            .Where(button => string.IsNullOrWhiteSpace(button.Command))
            .Where(button =>
            {
                var page = (string.IsNullOrWhiteSpace(button.EntryHtml) ? ui.EntryHtml : button.EntryHtml) ?? "index.html";
                return !File.Exists(Path.Combine(descriptor.Directory, page.Split('?', '#')[0].TrimStart('/', '\\')));
            })
            .Select(button => Usage.ButtonUsageStore.Normalize(button.Name));
    }

    /// <summary>
    ///     Takes the builds of the installed copy along: unchanged buttons need no compiler, and a button whose new code does
    ///     not compile keeps running its last good build.
    /// </summary>
    private static void KeepBuilds(string installed, string staged)
    {
        if (!Directory.Exists(installed))
        {
            return;
        }

        foreach (var build in Directory.EnumerateDirectories(installed, Building.ExtensionBuilder.OutputFolder, SearchOption.AllDirectories).ToList())
        {
            var target = Path.Combine(staged, Path.GetRelativePath(installed, build));
            if (Directory.Exists(target) || !Directory.Exists(Path.GetDirectoryName(target)))
            {
                continue;
            }

            try
            {
                ExtensionManager.CopyDirectory(build, target);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A build in use: the button is compiled again
            }
        }
    }

    private async Task<Entry> CheckAsync(Entry entry, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            var latest = await github.GetLatestAsync(LinkOf(entry), cancellationToken).ConfigureAwait(false);
            return entry with { Latest = latest.Id, LatestMessage = latest.Message, CheckedAt = now, CheckError = null };
        }
        catch (CommandException exception)
        {
            // Counts as a check: no new request every time the pane opens while offline
            return entry with { CheckedAt = now, CheckError = exception.Message };
        }
    }

    private async Task UnloadAsync(string directory)
    {
        foreach (var state in host.GetStates().Where(state => IsInside(state.Descriptor.Directory, directory)))
        {
            await host.UnloadAsync(state.Descriptor.Id).ConfigureAwait(false);
        }
    }

    private GitHubSource Describe(Entry entry)
    {
        var link = LinkOf(entry);
        var directory = DirectoryOf(link);
        IReadOnlyList<SharedFolder> folders = [];
        IReadOnlyList<string> notes;
        try
        {
            (folders, notes) = Directory.Exists(directory) ? Contents(directory, link, entry.Empty ?? []) : ([], ["Its folder is gone. Update brings it back."]);
        }
        catch (CommandException exception)
        {
            notes = [exception.Message];
        }

        if (!paths.Policy.AllowsRepository(entry.Repository))
        {
            return new GitHubSource(entry.Repository, link.Url, entry.Branch, entry.Path, directory, entry.Commit, entry.Message, entry.CommittedAt, entry.InstalledAt,
                false, null, entry.CheckedAt, null, folders, [$"Your organization does not allow {NotAllowed(entry.Repository)}: they do not load."]);
        }

        var update = !Directory.Exists(directory) || (entry.Latest is { } latest && !string.Equals(latest, entry.Commit, StringComparison.OrdinalIgnoreCase));
        return new GitHubSource(entry.Repository, link.Url, entry.Branch, entry.Path, directory, entry.Commit, entry.Message, entry.CommittedAt, entry.InstalledAt,
            update, update ? entry.LatestMessage : null, entry.CheckedAt, entry.CheckError, folders, notes);
    }

    /// <summary>The link, when the rules of the organization allow buttons from it.</summary>
    private GitHubLink Allowed(GitHubLink link)
    {
        OrganizationPolicy.Require(paths.Policy.AllowsRepository(link.Repository), NotAllowed(link.Repository));
        return link;
    }

    private string NotAllowed(string repository)
    {
        return paths.Policy.GitHubButtonsAllowed ? $"buttons from {repository}" : "buttons from GitHub";
    }

    private string DirectoryOf(GitHubLink link)
    {
        return Path.Combine(paths.GitHubRoot, link.FolderName);
    }

    private string NewWorkFolder()
    {
        var work = Path.Combine(WorkRoot, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        return work;
    }

    private static void Discard(string work)
    {
        try
        {
            ExtensionManager.DeleteDirectory(work);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An antivirus still reads it: it is no root of extensions, so nothing of it loads
        }
    }

    private static GitHubLink LinkOf(Entry entry)
    {
        var parts = entry.Repository.Split('/');
        return new GitHubLink(parts[0], parts[1], entry.Branch, entry.Path);
    }

    private static bool IsInside(string directory, string root)
    {
        return Path.GetFullPath(directory).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Same(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static Entry? Find(List<Entry> entries, string repository)
    {
        return entries.FirstOrDefault(entry => Same(entry.Repository, repository.Trim()));
    }

    private static CommandException NotAdded(string repository)
    {
        return new CommandException(CommandErrorCodes.NotFound, $"{repository} is not added.");
    }

    private static CommandException InUse(GitHubLink link, Exception exception)
    {
        return new CommandException(ExtensionErrorCodes.Invalid, $"The folder of {link.Repository} is in use, nothing was changed: {exception.Message}");
    }

    private List<Entry> Read()
    {
        try
        {
            var file = File.Exists(paths.GitHubSourcesFile) ? JsonSerializer.Deserialize<SourcesFile>(File.ReadAllText(paths.GitHubSourcesFile), Json) : null;
            // The file can be edited by hand: an entry that names no repository is no source
            return (file?.Sources ?? []).Where(entry => IsRepository(entry.Repository)).ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsRepository(string? repository)
    {
        try
        {
            return repository is not null && GitHubLink.Parse(repository).Repository == repository;
        }
        catch (CommandException)
        {
            return false;
        }
    }

    private void Write(List<Entry> entries)
    {
        AtomicFile.WriteAllText(paths.GitHubSourcesFile, JsonSerializer.Serialize(new SourcesFile(entries), Json));
    }

    private sealed record SourcesFile(IReadOnlyList<Entry>? Sources);

    private sealed record Entry(string Repository, string? Branch, string? Path, string Commit, string Message, DateTimeOffset? CommittedAt, DateTimeOffset InstalledAt, string? Latest, string? LatestMessage,
        DateTimeOffset? CheckedAt, string? CheckError, IReadOnlyList<string>? Empty);
}
