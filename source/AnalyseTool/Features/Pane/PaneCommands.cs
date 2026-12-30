using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using AnalyseTool.Extensions.Catalog;
using AnalyseTool.Extensions.Loading;
using AnalyseTool.Extensions.Manifest;
using AnalyseTool.Extensions.Storage;
using AnalyseTool.Extensions.Usage;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Infrastructure.Ribbon;

namespace AnalyseTool.Features.Pane;

// The dock pane: every button of the ribbon as a tile — AnalyseTool's own and the extensions' — with the user's profile
// (favourites in the dock, tile size, order, theme) and the statistics. A tap goes through the same ButtonRunner as a
// ribbon click, so it runs the same command with the same args and is counted the same way.

/// <summary>A button as the pane shows it.</summary>
/// <param name="Key">Its key: <c>&lt;extension&gt;/&lt;name&gt;</c> — the key of its statistics and of the profile.</param>
/// <param name="Name">The text, line breaks as spaces.</param>
/// <param name="Tooltip">What it does.</param>
/// <param name="Glyph">A Segoe MDL2 Assets character, when the icon is <c>glyph:XXXX</c>.</param>
/// <param name="Image">A PNG icon of the folder as a data URL.</param>
/// <param name="Command">The command it runs; <see langword="null" /> when it opens a page.</param>
/// <param name="Group">The pulldown it sits in on the ribbon: a folder in the pane.</param>
/// <param name="Tab">The ribbon tab it goes on.</param>
/// <param name="Panel">Its section of the folder: the panel of the tab.</param>
/// <param name="OffRibbon">plugin.json keeps it off the ribbon (<c>"ribbon": false</c>); the «+» of the pane is the profile.</param>
/// <param name="Input">The JSON Schema of the input of its command, when it takes one and the button gives none: the pane builds a form.</param>
/// <param name="Dockable">Its page is a small interface, shown inside the pane; otherwise a page opens a window.</param>
/// <param name="HasPage">It opens a page.</param>
/// <param name="Problems">The compiler errors in the files of this button (its command, the commands its page calls).</param>
/// <param name="LastFailure">The error of its last run, when that run failed.</param>
/// <param name="LastFailureAt">When it failed.</param>
/// <param name="Directory">The folder of this button: its <c>&lt;Name&gt;.pushbutton\</c> in a tab, else its extension's; <see langword="null" /> for AnalyseTool's own.</param>
public sealed record PaneButton(string Key, string Name, string? Tooltip, string? Glyph, string? Image, string? Command, string? Group, string? Tab = null, string? Panel = null,
    bool OffRibbon = false, JsonElement? Input = null, bool Dockable = false, bool HasPage = false, IReadOnlyList<string>? Problems = null, string? LastFailure = null,
    DateTimeOffset? LastFailureAt = null, string? Directory = null);

/// <summary>A folder of buttons: AnalyseTool itself, or an extension.</summary>
/// <param name="Id">The folder id.</param>
/// <param name="Name">The description of the extension, or its id.</param>
/// <param name="BuiltIn">AnalyseTool's own buttons.</param>
/// <param name="Enabled">The extension is on (its buttons work).</param>
/// <param name="Problems">Load errors and compiler errors, as <c>file(line): message</c>.</param>
/// <param name="Buttons">Its clickable buttons.</param>
/// <param name="CanAddButtons">One of the user's folders: «+ New button» adds C# or a page to it (not AnalyseTool, not a package, not a DLL).</param>
/// <param name="Description">What its buttons are for.</param>
/// <param name="Directory">The folder on disk, to open in Explorer or an AI tool; <see langword="null" /> for AnalyseTool's own.</param>
/// <param name="Tab">The ribbon tab of its buttons: its name for a folder of the user, the author's for a package.</param>
/// <param name="Panel">The default panel of its buttons (<c>ui.panel</c>, else the name of the folder).</param>
/// <param name="Panels">Its sections in order: the panels of its tab.</param>
/// <param name="TabFromPackage">The tab is the package author's, not the folder name.</param>
/// <param name="DllBuilds">
///     A DLL project (its author builds and edits it): the Revit years it ships a build for; <see langword="null" /> for any
///     other folder.
/// </param>
/// <param name="Parts">
///     «Older buttons»: the folders of plugin.json (the 1.x layout) of the user, each a section with its own state; the folder
///     itself holds all their buttons.
/// </param>
public sealed record PaneFolder(string Id, string Name, bool BuiltIn, bool Enabled, IReadOnlyList<string> Problems, IReadOnlyList<PaneButton> Buttons, bool CanAddButtons,
    string? Description = null, string? Directory = null, string? Tab = null, string? Panel = null, IReadOnlyList<string>? Panels = null, bool TabFromPackage = false,
    IReadOnlyList<PaneFolder>? Parts = null, IReadOnlyList<string>? DllBuilds = null)
{
    /// <summary>
    ///     AnalyseTool's own folder: the tab of the user named «AnalyseTool» (<c>AnalyseTool.tab</c>), whose buttons go on the
    ///     same tab of the ribbon. The built-in buttons live in the add-in folder, the user's in theirs.
    /// </summary>
    public PaneFolder? UserTab { get; init; }

    /// <summary>The repository on GitHub (<c>owner/repo</c>) its buttons come from: they only run here.</summary>
    public string? Repository { get; init; }

    /// <summary>Whether the organization gives it (a folder of the policy): its buttons only run here.</summary>
    public bool Company { get; init; }
}

/// <summary>Everything the pane shows.</summary>
/// <param name="UserName">The Windows user, for the profile.</param>
/// <param name="MachineName">This computer.</param>
/// <param name="ProfileFile">Where the profile is kept.</param>
/// <param name="Folders">AnalyseTool first, then the extensions with buttons.</param>
public sealed record PaneOverview(string UserName, string MachineName, string ProfileFile, IReadOnlyList<PaneFolder> Folders);

/// <summary>Returns the buttons of the dock pane.</summary>
[Command(Description = "Returns every ribbon button for the dock pane, grouped by AnalyseTool and the extensions.")]
public sealed class GetPaneButtons(ButtonCatalog catalog, ExtensionPaths paths, CommandRegistry registry, ButtonUsageStore? usage = null, ExtensionCatalog? extensions = null,
    ExtensionStateStore? store = null) : ICommand<PaneOverview>
{
    private const int MaxImageBytes = 256 * 1024;

    /// <inheritdoc />
    public Task<PaneOverview> ExecuteAsync(CommandContext context)
    {
        var failures = (usage?.Read().Buttons ?? [])
            .Where(button => button.LastRunFailed)
            .ToDictionary(button => ButtonUsageStore.Key(button.Extension, button.Button), StringComparer.OrdinalIgnoreCase);
        var sources = catalog.GetSources();
        var folders = new List<PaneFolder>();
        var tabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var older = new List<PaneFolder>();
        foreach (var source in sources)
        {
            if (ButtonCatalog.IsOlder(source))
            {
                older.Add(Folder(source, failures));
            }
            else if (source.Extension.Tab is not { } tab)
            {
                folders.Add(Folder(source, failures));
            }
            else if (tabs.Add(tab.Id))
            {
                // A tab is one folder of the pane: its buttons are extensions of their own
                folders.Add(TabFolder(tab, sources.Where(other => string.Equals(other.Extension.Tab?.Id, tab.Id, StringComparison.OrdinalIgnoreCase)), failures));
            }
        }

        // A tab with no button yet
        foreach (var tab in extensions?.GetTabs() ?? [])
        {
            if (tabs.Add(tab.Id))
            {
                folders.Add(TabFolder(tab, [], failures));
            }
        }

        // The user's folders of the old layout together: one section each; on the ribbon they stay on their tabs
        if (older.Count > 0)
        {
            folders.Add(new PaneFolder(ButtonCatalog.OlderFolderId, "Older buttons", false, true, [],
                older.SelectMany(part => part.Buttons.Select(button => button with
                {
                    Panel = part.Name,
                    Problems = part.Problems.Count == 0 ? button.Problems : (button.Problems ?? []).Concat(part.Problems).ToList()
                })).ToList(),
                false, "Folders with a plugin.json (the layout of 1.x). ✎ › Move to… puts a button into a tab.", null, null, null,
                older.Select(part => part.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), false, older));
        }

        // A tab of the user named «AnalyseTool» is part of AnalyseTool's own folder, as its buttons are on its tab of the ribbon
        var own = folders.FindIndex(folder => !folder.BuiltIn && folder.CanAddButtons && folder.Id.EndsWith(ButtonFolder.TabSuffix, StringComparison.OrdinalIgnoreCase)
                                              && string.Equals(folder.Name, ButtonCatalog.DefaultTab, StringComparison.OrdinalIgnoreCase));
        var builtIn = folders.FindIndex(folder => folder.Id == ButtonCatalog.BuiltInId);
        if (own >= 0 && builtIn >= 0)
        {
            var userTab = folders[own];
            folders[builtIn] = folders[builtIn] with { UserTab = userTab };
            folders.RemoveAt(own);
        }

        return Task.FromResult(new PaneOverview(Environment.UserName, Environment.MachineName, PaneProfile.FilePath(paths), folders));
    }

    /// <summary>A tab of the user: the buttons of its button folders, each with the problems of its own folder.</summary>
    private PaneFolder TabFolder(ExtensionTab tab, IEnumerable<ButtonSource> members, IReadOnlyDictionary<string, ButtonUsage> failures)
    {
        var buttons = new List<PaneButton>();
        foreach (var member in members)
        {
            var folder = Folder(member, failures);
            buttons.AddRange(folder.Problems.Count == 0
                ? folder.Buttons
                : folder.Buttons.Select(button => button with { Problems = (button.Problems ?? []).Concat(folder.Problems).ToList() }));
        }

        var panels = tab.Panels.Select(panel => panel.Name).ToList();
        return new PaneFolder(tab.Id, tab.Name, false, store?.IsEnabled(tab.Id) ?? true, [], buttons, tab.Zone == ExtensionZone.Dev, null, tab.Directory, tab.Name,
            panels.FirstOrDefault() ?? tab.Name, panels) { Repository = paths.RepositoryOf(tab.Directory), Company = tab.Zone == ExtensionZone.Company };
    }

    /// <summary>A folder with its buttons; a compiler error goes to the button whose file it is in, the rest stays the folder's.</summary>
    private PaneFolder Folder(ButtonSource source, IReadOnlyDictionary<string, ButtonUsage> failures)
    {
        var buttons = Buttons(source, registry).ToList();
        var errors = source.State?.Diagnostics.Where(diagnostic => diagnostic.Severity == "error").ToList() ?? [];
        var attributed = new HashSet<AnalyseTool.Extensions.Building.CompileDiagnostic>();
        if (errors.Count > 0)
        {
            var files = SourcesByClass(source.Extension);
            buttons = buttons.Select(button =>
            {
                var own = FilesOf(source.Extension, button, files);
                var mine = errors.Where(error => own.Contains(Normalize(error.File))).ToList();
                attributed.UnionWith(mine);
                return mine.Count == 0 ? button : button with { Problems = mine.Select(error => $"{error.File}({error.Line},{error.Column}): {error.Message}").ToList() };
            }).ToList();
        }

        buttons = buttons.Select(button => failures.TryGetValue(button.Key, out var failed)
            ? button with { LastFailure = failed.LastError ?? "Failed", LastFailureAt = failed.LastErrorAt }
            : button).ToList();

        var problems = (source.State?.Errors ?? [])
            .Concat(errors.Where(error => !attributed.Contains(error)).Select(error => $"{error.File}({error.Line}): {error.Message}"))
            .ToList();
        return new PaneFolder(
            source.Extension.Id,
            ButtonCatalog.FolderName(source),
            source.BuiltIn,
            source.Shown,
            problems,
            buttons,
            !source.BuiltIn && source.Extension.Zone == ExtensionZone.Dev && source.Extension.Kind != ExtensionKind.Dll,
            source.Extension.Manifest.Description,
            source.BuiltIn ? null : source.Extension.Directory,
            ButtonCatalog.Place(source, new ExtensionButton()).Tab,
            ButtonCatalog.Place(source, new ExtensionButton()).Panel,
            ButtonCatalog.Panels(source),
            !source.BuiltIn && source.Extension.Kind != ExtensionKind.Dll && source.Extension.Zone != ExtensionZone.Dev
            && !string.Equals(ButtonCatalog.Place(source, new ExtensionButton()).Tab, ButtonCatalog.FolderName(source), StringComparison.Ordinal),
            DllBuilds: source.Extension.Kind == ExtensionKind.Dll ? source.Extension.BinaryYears : null)
        {
            Repository = source.BuiltIn ? null : paths.RepositoryOf(source.Extension.Directory),
            Company = source.Extension.Zone == ExtensionZone.Company
        };
    }

    private static string Normalize(string path) => path.Replace('\\', '/').TrimStart('.', '/');

    /// <summary>The C# files of a folder by the classes they declare.</summary>
    private static Dictionary<string, string> SourcesByClass(ExtensionDescriptor extension)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in ExtensionCatalog.GetSourceFiles(extension.Directory))
        {
            try
            {
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\bclass\s+(\w+)"))
                {
                    result.TryAdd(match.Groups[1].Value, Normalize(Path.GetRelativePath(extension.Directory, file)));
                }
            }
            catch (IOException)
            {
            }
        }

        return result;
    }

    /// <summary>The files of a button: of its command's class, and of the classes its page calls with AT.invoke.</summary>
    private static HashSet<string> FilesOf(ExtensionDescriptor extension, PaneButton button, IReadOnlyDictionary<string, string> files)
    {
        var classes = new List<string>();
        var prefix = extension.Id + ".";
        if (button.Command is { } command && command.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            classes.Add(command[prefix.Length..]);
        }

        if (button.HasPage)
        {
            var declared = (extension.Manifest.Ui?.EffectiveButtons() ?? []).SelectMany(item => (item.Items ?? []).Prepend(item))
                .FirstOrDefault(item => string.Equals(ButtonUsageStore.Key(extension.Id, item.Name), button.Key, StringComparison.OrdinalIgnoreCase));
            var page = Path.Combine(extension.Directory, declared?.EntryHtml ?? extension.Manifest.Ui?.EntryHtml ?? "index.html");
            if (File.Exists(page))
            {
                classes.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(page), $@"[""'`]{System.Text.RegularExpressions.Regex.Escape(extension.Id)}\.(\w+)[""'`]")
                    .Select(match => match.Groups[1].Value));
            }
        }

        return classes.Where(files.ContainsKey).Select(name => files[name]).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<PaneButton> Buttons(ButtonSource source, CommandRegistry registry)
    {
        var extension = source.Extension;
        // "pane": false — a button of the ribbon only
        foreach (var button in (extension.Manifest.Ui?.EffectiveButtons() ?? []).Where(button => button.InPane))
        {
            if (button.ResolvedKind == ButtonKind.Pulldown)
            {
                foreach (var child in (button.Items ?? []).Where(child => child.InPane))
                {
                    yield return Create(source, child, ButtonUsageStore.Normalize(button.Name), button, registry);
                }
            }
            else
            {
                yield return Create(source, button, null, button, registry);
            }
        }
    }

    /// <param name="placed">The button that sits on the ribbon: the pulldown for its items.</param>
    private static PaneButton Create(ButtonSource source, ExtensionButton button, string? group, ExtensionButton placed, CommandRegistry registry)
    {
        var extension = source.Extension;
        var (glyph, image) = Icon(extension.Directory, button.Icon);
        var (tab, panel) = ButtonCatalog.Place(source, placed);
        return new PaneButton(ButtonUsageStore.Key(extension.Id, button.Name), ButtonUsageStore.Normalize(button.Name), button.Tooltip, glyph, image,
            string.IsNullOrWhiteSpace(button.Command) ? null : button.Command, group, tab, panel, !button.OnRibbon || !placed.OnRibbon,
            Input(button, registry), ButtonRunner.IsDockable(extension, button), string.IsNullOrWhiteSpace(button.Command),
            Directory: source.BuiltIn ? null : extension.Directory);
    }

    /// <summary>The schema of a form: the command takes properties, and plugin.json gives the button no fixed <c>args</c>.</summary>
    internal static JsonElement? Input(ExtensionButton button, CommandRegistry registry)
    {
        if (string.IsNullOrWhiteSpace(button.Command) || button.Args is not null || registry.Find(button.Command) is not { } descriptor)
        {
            return null;
        }

        return descriptor.Annotations?.InputSchema is { ValueKind: JsonValueKind.Object } schema
               && schema.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object && properties.EnumerateObject().Any()
            ? schema
            : null;
    }

    /// <summary>A glyph character, or a PNG of the folder as a data URL — never a file outside the folder.</summary>
    internal static (string? Glyph, string? Image) Icon(string directory, string? icon)
    {
        if (string.IsNullOrWhiteSpace(icon))
        {
            return (null, null);
        }

        if (icon.StartsWith("glyph:", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(icon["glyph:".Length..].Trim().TrimStart('U', 'u', '+'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var codePoint) && codePoint is > 0 and <= 0x10FFFF
                ? (char.ConvertFromUtf32(codePoint), null)
                : (null, null);
        }

        try
        {
            var root = Path.GetFullPath(directory);
            var path = Path.GetFullPath(Path.Combine(root, icon));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || new FileInfo(path).Length > MaxImageBytes)
            {
                return (null, null);
            }

            var type = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".svg" => "image/svg+xml",
                _ => null
            };
            return type is null ? (null, null) : (null, $"data:{type};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return (null, null);
        }
    }
}

/// <summary>
///     The «Refresh» button of the ribbon and of the pane: reads every extension folder again, compiles what changed and
///     rebuilds the ribbon. Saved files reload by themselves; this is for what the watcher cannot see (a network folder, a
///     folder copied in while Revit was busy). Shows nothing when it worked — the buttons themselves are the answer.
/// </summary>
[Command(Description = "Reads every extension folder again, compiles what changed and rebuilds the ribbon and the pane.")]
public sealed class RefreshButtons(ExtensionHost host) : ICommand<Empty>
{
    /// <inheritdoc />
    public async Task<Empty> ExecuteAsync(CommandContext context)
    {
        await host.ReloadAllAsync(context.CancellationToken).ConfigureAwait(false);
        return Empty.Value;
    }
}

/// <summary>Input of <see cref="RunButton" />.</summary>
public sealed record RunButtonRequest(
    [property: Description("The key of the button: <extension>/<name>.")] string Key,
    [property: Description("The input of its command, from the form of the pane.")] JsonElement? Input = null);

/// <summary>Runs a button from the dock pane: what a click on the ribbon does, the result coming back instead of a dialog.</summary>
[Command(Description = "Clicks a ribbon button: runs its command with its args, or opens its page, and counts the click.")]
public sealed class RunButton(ButtonCatalog catalog, ButtonRunner runner) : ICommand<RunButtonRequest, ButtonRunResult>
{
    /// <inheritdoc />
    public Task<ButtonRunResult> ExecuteAsync(RunButtonRequest request, CommandContext context)
    {
        var entry = catalog.Find(request.Key) ?? throw new CommandException(CommandErrorCodes.NotFound, $"There is no button '{request.Key}'.");
        if (!entry.Source.Shown)
        {
            throw new CommandException(CommandErrorCodes.BadRequest, $"The extension '{entry.Source.Extension.Id}' is turned off.");
        }

        return runner.RunAsync(entry.Source.Extension, entry.Button, action => Infrastructure.App.Ui.InvokeAsync(() =>
        {
            action();
            return true;
        }), request.Input is { ValueKind: JsonValueKind.Object } input ? input : null);
    }
}

/// <summary>The profile of the pane: favourites, tile size, order, theme. Kept in the AnalyseTool profile folder.</summary>
/// <param name="Profile">The profile as the pane wrote it; <see langword="null" /> before the first save.</param>
public sealed record PaneProfileResult(JsonElement? Profile);

/// <summary>Input of <see cref="SavePaneProfile" />.</summary>
public sealed record SavePaneProfileRequest([property: Description("The whole profile, as the pane keeps it.")] JsonElement Profile);

/// <summary>Reads the profile of the pane.</summary>
[Command(Description = "Returns the profile of the dock pane: the favourite buttons, the tile size, the order and the theme.")]
public sealed class GetPaneProfile(ExtensionPaths paths) : ICommand<PaneProfileResult>
{
    /// <inheritdoc />
    public Task<PaneProfileResult> ExecuteAsync(CommandContext context)
    {
        return Task.FromResult(new PaneProfileResult(PaneProfile.Read(paths)));
    }
}

/// <summary>Saves the profile of the pane.</summary>
[Command(Description = "Saves the profile of the dock pane; its hidden folders and buttons leave the Revit ribbon.")]
public sealed class SavePaneProfile(ExtensionPaths paths, RibbonVisibility visibility) : ICommand<SavePaneProfileRequest, Empty>
{
    /// <inheritdoc />
    public Task<Empty> ExecuteAsync(SavePaneProfileRequest request, CommandContext context)
    {
        if (request.Profile.ValueKind != JsonValueKind.Object)
        {
            throw new CommandException(CommandErrorCodes.BadRequest, "The profile must be a JSON object.");
        }

        PaneProfile.Write(paths, request.Profile);
        // The «+» of the pane decides what the Revit ribbon loads: it rebuilds when that changes
        visibility.Update(request.Profile);
        return Task.FromResult(Empty.Value);
    }
}
