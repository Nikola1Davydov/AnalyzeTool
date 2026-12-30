using System.IO;
using System.IO.Compression;
using AnalyseTool.Extensions.Manifest;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Extensions.Sharing;

/// <summary>Takes the folders of buttons out of the zip GitHub makes of a repository.</summary>
internal static class GitHubArchive
{
    private const long MaxExtractedBytes = 500L * 1024 * 1024;
    private const int MaxDepth = 3;

    // Never taken from a repository. bin\ above all: AnalyseTool loads its own builds from there, and a build that came
    // along would run instead of the code people can read
    private static readonly string[] Skipped = [".git", ".github", ".vs", ".idea", ".editor", "bin", "obj", "node_modules"];

    /// <summary>Extracts the repository — or one folder of it — without the folder GitHub wraps it in.</summary>
    public static void Extract(string zipPath, string? path, string target)
    {
        var root = Path.GetFullPath(target);
        Directory.CreateDirectory(root);
        var prefix = string.IsNullOrEmpty(path) ? "" : path.Trim('/') + "/";
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var names = zip.Entries.Select(entry => entry.FullName.Replace('\\', '/')).ToList();
            var extensions = ExtensionFolders(names, prefix);
            long total = 0;
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                var slash = name.IndexOf('/');
                if (slash < 0 || !name[(slash + 1)..].StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var relative = name[(slash + 1 + prefix.Length)..];
                var parts = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || IsSkipped(parts, extensions))
                {
                    continue;
                }

                var destination = Path.GetFullPath(Path.Combine([root, .. parts]));
                if (parts.Any(part => part is "." or ".." || part.Contains(':')) || !destination.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    throw Invalid($"The repository contains an unsafe path: {entry.FullName}");
                }

                if (relative.EndsWith('/'))
                {
                    // An empty folder is kept: a button folder without files tells that the author pushed only a link to it
                    Directory.CreateDirectory(destination);
                    continue;
                }

                total += entry.Length;
                if (total > MaxExtractedBytes)
                {
                    throw Invalid($"The repository unpacks to more than {MaxExtractedBytes / 1024 / 1024} MB: keep the buttons in a repository of their own.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, overwrite: true);
            }
        }
        catch (InvalidDataException exception)
        {
            throw Invalid($"The download is not a readable zip: {exception.Message}");
        }
    }

    /// <summary>
    ///     The extension folders of an unpacked repository: at its root, or together in one folder of it. A repository that is
    ///     one extension (a <c>plugin.json</c> at its root) is that folder itself.
    /// </summary>
    public static IReadOnlyList<string> FindFolders(string root)
    {
        if (File.Exists(Path.Combine(root, ExtensionManifest.FileName)))
        {
            return [root];
        }

        IReadOnlyList<string> level = [root];
        for (var depth = 0; depth < MaxDepth && level.Count > 0; depth++)
        {
            var found = level
                .Select(directory => (Directory: directory, Folders: Directory.GetDirectories(directory).Where(IsExtensionFolder).Order(StringComparer.OrdinalIgnoreCase).ToList()))
                .Where(item => item.Folders.Count > 0)
                .ToList();
            if (found.Count == 1)
            {
                return found[0].Folders;
            }

            if (found.Count > 1)
            {
                var names = string.Join(", ", found.Select(item => "«" + Path.GetRelativePath(root, item.Directory).Replace('\\', '/') + "»"));
                throw Invalid($"The repository has buttons in several folders: {names}. Open one of them on GitHub and paste its address.");
            }

            level = level.SelectMany(Directory.GetDirectories).ToList();
        }

        return [];
    }

    private static bool IsExtensionFolder(string directory)
    {
        return ButtonFolder.IsTab(directory) || File.Exists(Path.Combine(directory, ExtensionManifest.FileName));
    }

    /// <summary>The folders of the zip that hold a <c>plugin.json</c>, relative to what is taken; the root is the empty text.</summary>
    private static HashSet<string> ExtensionFolders(IEnumerable<string> names, string prefix)
    {
        return names
            .Select(name => name[(name.IndexOf('/') + 1)..])
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length > 0 && parts[^1].Equals(ExtensionManifest.FileName, StringComparison.OrdinalIgnoreCase))
            .Select(parts => string.Join('/', parts[..^1]))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsSkipped(string[] parts, HashSet<string> extensions)
    {
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            // <year>\ beside a plugin.json holds the DLLs its author built: everything in it is the extension. Any other
            // folder named like a year is no exception, and in a tab there is none: its buttons are C#
            if (part.Length == 4 && part.All(char.IsAsciiDigit) && extensions.Contains(string.Join('/', parts[..index])) && !parts[..index].Any(ButtonFolder.IsTab))
            {
                return false;
            }

            if (Skipped.Contains(part, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static CommandException Invalid(string message)
    {
        return new CommandException(ExtensionErrorCodes.Invalid, message);
    }
}
