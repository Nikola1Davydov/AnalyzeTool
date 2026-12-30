using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AnalyseTool.Extensions;
using AnalyseTool.Extensions.Testing;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Infrastructure;

namespace AnalyseTool.Tests.WireTypes;

/// <summary>The TypeScript types of the pages are generated from the C# records; this keeps the file in git current.</summary>
public sealed partial class WireTypesTests
{
    /// <summary>What the pages get without asking (<c>PageEvents</c>).</summary>
    private static readonly Type[] Events = [typeof(ModelTestProgress)];

    /// <summary>The commands of a Debug build only: the Dev page.</summary>
    private const string DevNamespace = "AnalyseTool.Features.Dev";

    [Test]
    public async Task WireTypes_AreCurrent()
    {
        var file = Path.Combine(Repository(), "source", "AnalyseTool", "ClientApp", "src", "api", "wire.g.ts");
        var comments = new SourceComments(Path.Combine(Repository(), "source"));
        var commands = Commands().Select(type =>
        {
            var arguments = Contract(type)!.GetGenericArguments();
            return (CommandNaming.GetName(type), arguments.Length == 2 ? arguments[0] : null, arguments[^1], comments.CanAnswerNull(type));
        }).ToList();
        var expected = new TypeScriptWriter(comments).Write(commands, Events);
        if (Environment.GetEnvironmentVariable("UPDATE_WIRE_TYPES") == "1")
        {
            await File.WriteAllTextAsync(file, expected);
        }

        var actual = File.Exists(file) ? (await File.ReadAllTextAsync(file)).ReplaceLineEndings("\n") : "";
        var changed = expected.Split('\n').Except(actual.Split('\n')).Take(5);

        await Assert.That(actual == expected).IsTrue()
            .Because($"a C# record of a command changed. Run the tests once with UPDATE_WIRE_TYPES=1 and commit wire.g.ts. New lines: {string.Join(" ⏎ ", changed)}");
    }

    [Test]
    public async Task Commands_OfTheSourceAreAllInTheFile()
    {
        // The types are found by reflection: a class that does not load without Revit would be missing silently
        var declared = new[] { "AnalyseTool", "AnalyseTool.Extensions" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(Repository(), "source", project), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Replace('\\', '/').Contains("/obj/") && !path.Replace('\\', '/').Contains("/Features/Dev/") && !path.Contains("ClientApp"))
            .SelectMany(path => CommandClass().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value))
            .ToList();
        var missing = declared.Except(Commands().Select(type => type.Name)).ToList();

        await Assert.That(declared.Count).IsGreaterThan(60);
        await Assert.That(missing).IsEmpty();
    }

    private static List<Type> Commands()
    {
        return new[] { typeof(ToolsRegistration).Assembly, typeof(ExtensionManager).Assembly }
            .SelectMany(LoadableTypes)
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.Namespace != DevNamespace && Contract(type) is not null)
            .ToList();
    }

    private static Type? Contract(Type type)
    {
        return type.GetInterfaces().FirstOrDefault(item => item.IsGenericType &&
            (item.GetGenericTypeDefinition() == typeof(ICommand<>) || item.GetGenericTypeDefinition() == typeof(ICommand<,>)));
    }

    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            types = exception.Types.OfType<Type>().ToArray();
        }

        return types.Where(type =>
        {
            try
            {
                _ = type.Namespace;
                _ = type.GetInterfaces();
                return true;
            }
            catch (Exception exception) when (exception is FileNotFoundException or TypeLoadException)
            {
                return false;
            }
        });
    }

    private static string Repository([CallerFilePath] string file = "")
    {
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", ".."));
    }

    [GeneratedRegex(@"public sealed (?:partial )?class (\w+)(?:\([^{;]*?\))?\s*:\s*ICommand<")]
    private static partial Regex CommandClass();
}
