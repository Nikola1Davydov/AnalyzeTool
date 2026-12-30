using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AnalyseTool.Extensions.Building;

/// <summary>
///     Which classes of C# files are commands, read from the text alone, before anything compiles: a class that can be created
///     and has <c>[RevitCommand]</c> or comes from <c>IRevitTask</c> / <c>RevitTask&lt;…&gt;</c>, through a base class of the
///     same files too.
/// </summary>
internal static class CommandClasses
{
    /// <summary>Finds the names of the command classes.</summary>
    /// <param name="sources">The texts of all files that compile together: a base class can be in another one.</param>
    public static IReadOnlySet<string> Find(IEnumerable<string> sources)
    {
        var texts = sources.ToList();
        // No parsing for the many files that have nothing to do with commands
        if (!texts.Any(text => text.Contains("RevitTask", StringComparison.Ordinal) || text.Contains("RevitCommand", StringComparison.Ordinal)))
        {
            return new HashSet<string>();
        }

        var classes = texts
            .SelectMany(text => CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            .Where(type => type is ClassDeclarationSyntax or RecordDeclarationSyntax)
            .ToList();
        var tasks = new HashSet<string>(StringComparer.Ordinal) { "IRevitTask", "RevitTask" };
        while (classes.Where(type => type.BaseList?.Types.Any(parent => tasks.Contains(NameOf(parent.Type))) == true).Count(type => tasks.Add(type.Identifier.Text)) > 0)
        {
        }

        return classes
            .Where(type => !type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword)) && (tasks.Contains(type.Identifier.Text) || HasAttribute(type)))
            .Select(type => type.Identifier.Text)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static bool HasAttribute(TypeDeclarationSyntax type)
    {
        return type.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => NameOf(attribute.Name) is "RevitCommand" or "RevitCommandAttribute");
    }

    /// <summary>The name without its namespace and type arguments.</summary>
    private static string NameOf(TypeSyntax type)
    {
        return type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.Text,
            SimpleNameSyntax simple => simple.Identifier.Text,
            _ => ""
        };
    }
}
