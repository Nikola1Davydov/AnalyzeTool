using System.IO;
using System.Text.Json.Nodes;
using AnalyseTool.Extensions.Authoring;
using AnalyseTool.Extensions.Catalog;
using AnalyseTool.Extensions.Manifest;
using AnalyseTool.Extensions.Storage;

namespace AnalyseTool.Extensions.Testing;

/// <summary>
///     The model tests AnalyseTool ships: the folder «AnalyseTool» on the Tests tab, with the ready suites of
///     <see cref="TestSuiteTemplates" /> — Model health and Naming. AnalyseTool writes it into the installed packages
///     (<c>extensions-dist\analysetool.tests</c>) when it starts, as an installer would: it follows the version of the add-in,
///     the user cannot change it (a suite of their own starts from the same template with New suite), and its accepted
///     failures live in the profile, so an update keeps them.
/// </summary>
public static class BundledModelTests
{
    /// <summary>The id of the folder.</summary>
    public const string Id = "analysetool-tests";

    /// <summary>The folder in <see cref="ExtensionPaths.ManagedRoot" />.</summary>
    public const string FolderName = "analysetool" + ExtensionCatalog.TestsSuffix;

    /// <summary>The name the Tests tab shows.</summary>
    public const string Name = "AnalyseTool";

    // The class names follow the titles: ModelHealth.cs, Naming.cs
    private static readonly (string Template, string Title)[] Suites =
    [
        (TestSuiteTemplates.ModelHealth, "Model health"),
        (TestSuiteTemplates.Naming, "Naming")
    ];

    /// <summary>
    ///     Writes the folder as this version of AnalyseTool has it: files that differ are replaced, a suite a later version
    ///     dropped goes. Unchanged files are left alone, so the cached build stays valid.
    /// </summary>
    /// <param name="paths">The profile.</param>
    /// <param name="version">The version of the add-in: the version of the folder.</param>
    /// <returns>Whether anything changed on disk.</returns>
    public static bool Install(ExtensionPaths paths, string version)
    {
        var directory = Path.Combine(paths.ManagedRoot, FolderName);
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [ExtensionManifest.FileName] = Manifest(version)
        };
        foreach (var (template, title) in Suites)
        {
            files[Path.Combine(ExtensionCatalog.SourceFolder, ExtensionScaffold.ToClassName(title) + ".cs")] = TestSuiteTemplates.Source(template, title);
        }

        var changed = false;
        foreach (var (relative, content) in files)
        {
            var path = Path.Combine(directory, relative);
            if (File.Exists(path) && File.ReadAllText(path) == content)
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            changed = true;
        }

        var sources = Path.Combine(directory, ExtensionCatalog.SourceFolder);
        foreach (var stale in Directory.EnumerateFiles(sources, "*.cs").Where(file => !files.ContainsKey(Path.GetRelativePath(directory, file))).ToList())
        {
            File.Delete(stale);
            changed = true;
        }

        return changed;
    }

    private static string Manifest(string version)
    {
        var manifest = new JsonObject
        {
            ["schema"] = 2,
            ["id"] = Id,
            ["name"] = Name,
            ["version"] = version,
            ["description"] = "The model tests that come with AnalyseTool: Model health and Naming. Start a suite of your own from them with New suite.",
            ["publisher"] = "AnalyseTool",
            ["build"] = "host",
            ["ui"] = new JsonObject { ["buttons"] = new JsonArray() }
        };
        return manifest.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
    }
}
