using System.IO;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AnalyseTool.Tests.WireTypes;

/// <summary>The XML comments of the types in <c>source/</c>, read from the code: they become the hints of the TypeScript types.</summary>
internal sealed partial class SourceComments
{
    private readonly Dictionary<string, string> _types = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Type, string Property), string> _properties = [];
    private readonly HashSet<string> _nullableResponses = new(StringComparer.Ordinal);

    public SourceComments(string sourceFolder)
    {
        var files = Directory.EnumerateFiles(sourceFolder, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(sourceFolder, file).Split('/', '\\').Any(part => part is "bin" or "obj" or "ClientApp" or "node_modules"));
        foreach (var file in files)
        {
            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview)).GetRoot();
            foreach (var type in root.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                Read(type);
            }
        }
    }

    /// <summary>What a type is.</summary>
    public string? OfType(Type type)
    {
        return _types.GetValueOrDefault(Key(type));
    }

    /// <summary>What a property holds.</summary>
    public string? OfProperty(Type type, string property)
    {
        return _properties.GetValueOrDefault((Key(type), property));
    }

    /// <summary>Whether a command can answer null: <c>ICommand&lt;ModelTestRun?&gt;</c> — reflection does not keep the question mark there.</summary>
    public bool CanAnswerNull(Type command)
    {
        return _nullableResponses.Contains(Key(command));
    }

    private static string Key(Type type) => $"{type.Namespace}.{type.Name}";

    private void Read(BaseTypeDeclarationSyntax type)
    {
        var scope = type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
        var key = $"{scope}.{type.Identifier.Text}";
        if (type.BaseList?.Types.Select(item => item.Type).OfType<GenericNameSyntax>().FirstOrDefault(item => item.Identifier.Text == "ICommand") is { } contract
            && contract.TypeArgumentList.Arguments[^1] is NullableTypeSyntax)
        {
            _nullableResponses.Add(key);
        }

        var documentation = Documentation(type);
        if (Summary(documentation) is { } summary)
        {
            _types.TryAdd(key, summary);
        }

        foreach (var parameter in documentation?.Content.OfType<XmlElementSyntax>().Where(element => element.StartTag.Name.ToString() == "param") ?? [])
        {
            if (parameter.StartTag.Attributes.OfType<XmlNameAttributeSyntax>().FirstOrDefault()?.Identifier.Identifier.Text is { } name)
            {
                _properties.TryAdd((key, name), Text(parameter));
            }
        }

        foreach (var property in (type as TypeDeclarationSyntax)?.Members.OfType<PropertyDeclarationSyntax>() ?? [])
        {
            if (Summary(Documentation(property)) is { } text)
            {
                _properties.TryAdd((key, property.Identifier.Text), text);
            }
        }
    }

    private static DocumentationCommentTriviaSyntax? Documentation(SyntaxNode node)
    {
        return node.GetLeadingTrivia().Select(trivia => trivia.GetStructure()).OfType<DocumentationCommentTriviaSyntax>().FirstOrDefault();
    }

    private static string? Summary(DocumentationCommentTriviaSyntax? documentation)
    {
        return documentation?.Content.OfType<XmlElementSyntax>().FirstOrDefault(element => element.StartTag.Name.ToString() == "summary") is { } summary ? Text(summary) : null;
    }

    private static string Text(XmlElementSyntax element)
    {
        var text = string.Concat(element.Content.Select(node => node.ToString()));
        text = LineStart().Replace(text, " ");
        text = Reference().Replace(text, match => $"`{match.Groups[1].Value.Split('.')[^1]}`");
        text = Code().Replace(text, "`");
        text = Tag().Replace(text, "");
        return Space().Replace(System.Net.WebUtility.HtmlDecode(text), " ").Trim();
    }

    [GeneratedRegex(@"\s*\r?\n\s*///")]
    private static partial Regex LineStart();

    [GeneratedRegex("""<(?:see|paramref) (?:cref|langword|name)="([^"]+)"\s*/>""")]
    private static partial Regex Reference();

    [GeneratedRegex("</?c>")]
    private static partial Regex Code();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
