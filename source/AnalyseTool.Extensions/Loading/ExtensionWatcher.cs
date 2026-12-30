using System.Collections.Concurrent;
using System.IO;
using AnalyseTool.Extensions.Catalog;
using AnalyseTool.Extensions.Manifest;
using AnalyseTool.Extensions.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AnalyseTool.Extensions.Loading;

/// <summary>
///     Loads the extensions when the add-in starts and reloads an extension whenever its files change: save a <c>.cs</c> in
///     any editor, or let an AI client write it, and the button runs the new code a moment later.
/// </summary>
/// <remarks>
///     Changes under <c>bin\</c>, <c>obj\</c> and <c>.git\</c> are the host's and git's own and never trigger a load. Bursts of
///     changes (an editor saving several files, a restore) become one reload per extension after a short quiet period.
/// </remarks>
public sealed partial class ExtensionWatcher(ExtensionHost host, ExtensionPaths paths, ILogger<ExtensionWatcher> logger) : BackgroundService
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);
    // baseline\: the accepted failures of model tests, written by AnalyseTool itself — not code, nothing to reload
    private static readonly string[] Ignored = ["bin", "obj", ".git", ".vs", "node_modules", "baseline"];

    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);
    // The roots without a working watcher; with _watchers under one lock
    private readonly HashSet<string> _unwatched = new(StringComparer.OrdinalIgnoreCase);
    // The roots that were away at the last retry; only the retry uses it
    private readonly HashSet<string> _away = new(StringComparer.OrdinalIgnoreCase);
    private CancellationToken _stopping;

    /// <summary>Gets a task that completes once the first load of every extension is done.</summary>
    public Task FirstLoad => _firstLoad.Task;

    private readonly TaskCompletionSource _firstLoad = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Watches the roots again — after the user added or removed a folder of extensions.</summary>
    public void RefreshRoots()
    {
        lock (_watchers)
        {
            DisposeWatchers();
            _unwatched.Clear();
            foreach (var root in WatchedRoots())
            {
                Watch(root);
            }
        }
    }

    /// <summary>
    ///     Tries the folders again that could not be read or watched — a share that was not there when Revit started, or that
    ///     went away since — and loads the extensions once one of them is back.
    /// </summary>
    internal async Task RetryRootsAsync(CancellationToken cancellationToken)
    {
        List<string> unwatched;
        lock (_watchers)
        {
            unwatched = _unwatched.ToList();
        }

        var problems = host.GetFolderProblems();
        if (unwatched.Count == 0 && problems.Count == 0)
        {
            return;
        }

        var isBack = false;
        foreach (var root in WatchedRoots())
        {
            var isUnwatched = unwatched.Contains(root.Path, StringComparer.OrdinalIgnoreCase);
            var isMissing = problems.ContainsKey(root.Path);
            if (!isUnwatched && !isMissing)
            {
                continue;
            }

            // Outside the lock: a share that is away can take long to say so
            if (!CanList(root.Path))
            {
                _away.Add(root.Path);
                continue;
            }

            isBack |= isMissing | _away.Remove(root.Path);
            if (isUnwatched)
            {
                lock (_watchers)
                {
                    Watch(root);
                }
            }
        }

        if (isBack)
        {
            await host.ReloadAllAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // Buttons from GitHub only run here: an update loads them itself
    private IEnumerable<ExtensionRoot> WatchedRoots()
    {
        return paths.GetRoots().Where(root => root.Zone != ExtensionZone.GitHub);
    }

    private static bool CanList(string directory)
    {
        try
        {
            _ = Directory.GetDirectories(directory);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Watches one root; one that cannot be watched is tried again, and is one line of the log until it can.</summary>
    private void Watch(ExtensionRoot root)
    {
        var rootPath = root.Path;
        if (_watchers.Remove(rootPath, out var old))
        {
            old.Dispose();
        }

        try
        {
            // The folder of the organization is not ours to make
            if (root.Zone != ExtensionZone.Company)
            {
                Directory.CreateDirectory(rootPath);
            }

            var watcher = new FileSystemWatcher(rootPath)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                InternalBufferSize = 64 * 1024
            };
            watcher.Changed += (_, e) => OnChanged(rootPath, e.FullPath);
            watcher.Created += (_, e) => OnChanged(rootPath, e.FullPath);
            watcher.Deleted += (_, e) => OnChanged(rootPath, e.FullPath);
            watcher.Renamed += (_, e) =>
            {
                OnChanged(rootPath, e.OldFullPath);
                OnChanged(rootPath, e.FullPath);
            };
            watcher.Error += (_, e) => OnWatcherFailed(rootPath, watcher, e.GetException());
            _watchers[rootPath] = watcher;
            watcher.EnableRaisingEvents = true;
            if (watcher.EnableRaisingEvents)
            {
                _unwatched.Remove(rootPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            MarkUnwatched(rootPath, exception);
        }
    }

    private void OnWatcherFailed(string root, FileSystemWatcher watcher, Exception exception)
    {
        // Too many changes at once: some are missed, but it goes on watching
        if (exception is InternalBufferOverflowException)
        {
            LogWatcherFailed(logger, exception, root);
            return;
        }

        lock (_watchers)
        {
            if (_watchers.TryGetValue(root, out var current) && ReferenceEquals(current, watcher))
            {
                MarkUnwatched(root, exception);
            }
        }
    }

    private void MarkUnwatched(string root, Exception exception)
    {
        if (_unwatched.Add(root))
        {
            LogWatcherFailed(logger, exception, root);
        }
    }

    private void DisposeWatchers()
    {
        foreach (var watcher in _watchers.Values)
        {
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stopping = stoppingToken;
        // Off the startup path of Revit: compiling sources must not hold up the ribbon
        await Task.Yield();
        try
        {
            // The model tests AnalyseTool ships: written before the first load, as this version has them
            InstallBundledTests();
            await host.ReloadAllAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFirstLoadFailed(logger, exception);
        }
        finally
        {
            _firstLoad.TrySetResult();
        }

        RefreshRoots();

        using var timer = new PeriodicTimer(RetryInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await RetryRootsAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRetryFailed(logger, exception);
            }
        }
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        lock (_watchers)
        {
            DisposeWatchers();
        }

        base.Dispose();
    }

    private void OnChanged(string root, string fullPath)
    {
        var relative = Path.GetRelativePath(root, fullPath);
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Length == 0 || parts[0] is "." or ".." || parts[0].StartsWith('.'))
        {
            return;
        }

        // The 1.x layout <root>\<year>\<id>: the extension folder is one level deeper
        var depth = parts[0].Length == 4 && parts[0].All(char.IsDigit) ? 2 : 1;
        // A file lying in the root itself, or the year folder of the 1.x layout: no extension folder
        if (parts.Length < depth || (parts.Length == depth && File.Exists(fullPath)))
        {
            return;
        }

        if (parts.Skip(depth).Any(part => Ignored.Contains(part, StringComparer.OrdinalIgnoreCase)))
        {
            return;
        }

        // A tab: a change in a button folder reloads that button; any other (its _shared\ C#, a bundle.json, a new folder) all
        if (parts[0].EndsWith(ButtonFolder.TabSuffix, StringComparison.OrdinalIgnoreCase))
        {
            var button = Array.FindIndex(parts, part => part.EndsWith(ButtonFolder.ButtonSuffix, StringComparison.OrdinalIgnoreCase));
            depth = button > 0 && button < parts.Length - 1 ? button + 1 : 1;
        }

        var folder = Path.Combine([root, .. parts.Take(depth)]);
        Schedule(folder);
    }

    private void Schedule(string folder)
    {
        var source = new CancellationTokenSource();
        var previous = _pending.AddOrUpdate(folder, source, (_, old) =>
        {
            old.Cancel();
            return source;
        });

        _ = ReloadLaterAsync(folder, source);
    }

    private async Task ReloadLaterAsync(string folder, CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(Quiet, source.Token).ConfigureAwait(false);
            await FirstLoad.ConfigureAwait(false);
            _pending.TryRemove(new KeyValuePair<string, CancellationTokenSource>(folder, source));
            var id = host.GetStates().FirstOrDefault(state => ExtensionPaths.SamePath(state.Descriptor.Directory, folder))?.Descriptor.Id;
            if (id is not null)
            {
                await host.ReloadAsync(id, _stopping).ConfigureAwait(false);
            }
            else if (File.Exists(Path.Combine(folder, ExtensionManifest.FileName)) || !Directory.Exists(folder) || ButtonFolder.IsTab(folder) || ButtonFolder.IsButton(folder))
            {
                // A new folder, or one whose plugin.json was broken before: a full scan finds it
                await host.ReloadAllAsync(_stopping).ConfigureAwait(false);
            }

            LogReloaded(logger, folder);
        }
        catch (OperationCanceledException)
        {
            // A newer change of the same folder took over, or the add-in stops
        }
        catch (Exception exception)
        {
            LogReloadFailed(logger, exception, folder);
        }
        finally
        {
            source.Dispose();
        }
    }

    // A folder that cannot be written (a locked file, a full disk) keeps what an earlier start wrote: the tests still run
    private void InstallBundledTests()
    {
        try
        {
            var version = typeof(ExtensionWatcher).Assembly.GetName().Version ?? new Version(1, 0, 0);
            if (Testing.BundledModelTests.Install(paths, $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}"))
            {
                LogBundledTestsInstalled(logger, Testing.BundledModelTests.FolderName);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogBundledTestsFailed(logger, exception, Testing.BundledModelTests.FolderName);
        }
    }

    [LoggerMessage(LogLevel.Information, "The model tests of AnalyseTool were written to {Folder}")]
    private static partial void LogBundledTestsInstalled(ILogger logger, string folder);

    [LoggerMessage(LogLevel.Warning, "The model tests of AnalyseTool could not be written to {Folder}")]
    private static partial void LogBundledTestsFailed(ILogger logger, Exception exception, string folder);

    [LoggerMessage(LogLevel.Debug, "Extension folder {Folder} changed and was reloaded")]
    private static partial void LogReloaded(ILogger logger, string folder);

    [LoggerMessage(LogLevel.Warning, "Extension folder {Folder} changed but could not be reloaded")]
    private static partial void LogReloadFailed(ILogger logger, Exception exception, string folder);

    [LoggerMessage(LogLevel.Warning, "The folder {Root} of extensions cannot be watched: it is tried again, until then changes need a manual reload")]
    private static partial void LogWatcherFailed(ILogger logger, Exception? exception, string root);

    [LoggerMessage(LogLevel.Warning, "The folders of extensions that were away could not be tried again")]
    private static partial void LogRetryFailed(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Error, "The extensions could not be loaded")]
    private static partial void LogFirstLoadFailed(ILogger logger, Exception exception);
}
