using System.Text.RegularExpressions;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Extensions.Sharing;

/// <summary>A link to buttons on GitHub: <c>https://github.com/owner/repo</c>, or a branch and a folder of it (<c>/tree/main/buttons</c>).</summary>
/// <param name="Owner">The user or organization.</param>
/// <param name="Name">The repository.</param>
/// <param name="Branch">The branch the link names; <see langword="null" /> for the default one.</param>
/// <param name="Path">The folder the link names, with <c>/</c>; <see langword="null" /> for the whole repository.</param>
public sealed partial record GitHubLink(string Owner, string Name, string? Branch, string? Path)
{
    /// <summary>Gets <c>owner/repo</c>.</summary>
    public string Repository => $"{Owner}/{Name}";

    /// <summary>Gets the page of the repository.</summary>
    public string Url => $"https://github.com/{Repository}";

    /// <summary>Gets the name of its folder in the profile: <c>owner.repo</c>. An owner has no dot, so the name is unique.</summary>
    public string FolderName => $"{Owner}.{Name}";

    /// <summary>Reads a link as people paste it: the address of the page, of a branch or a folder, of <c>git clone</c>, or <c>owner/repo</c>.</summary>
    /// <exception cref="CommandException"><see cref="ExtensionErrorCodes.Invalid" /> when it is not one.</exception>
    public static GitHubLink Parse(string? text)
    {
        var link = (text ?? "").Trim();
        link = Prefix().Replace(link, "").Split('?', '#')[0].Trim('/');
        var parts = link.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !OwnerPattern().IsMatch(parts[0]))
        {
            throw NotALink();
        }

        var name = parts[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? parts[1][..^4] : parts[1];
        if (!NamePattern().IsMatch(name) || name.All(character => character == '.'))
        {
            throw NotALink();
        }

        if (parts.Length == 2)
        {
            return new GitHubLink(parts[0], name, null, null);
        }

        if (parts[2] != "tree" || parts.Length < 4)
        {
            throw NotALink();
        }

        var folders = parts.Skip(3).Select(Uri.UnescapeDataString).ToList();
        if (folders.Any(part => part is "." or ".." || part.Contains('\\') || part.Contains('/')))
        {
            throw NotALink();
        }

        return new GitHubLink(parts[0], name, folders[0], folders.Count > 1 ? string.Join('/', folders.Skip(1)) : null);
    }

    private static CommandException NotALink()
    {
        return new CommandException(ExtensionErrorCodes.Invalid, "This is not a link to a GitHub repository. Paste its address, for example https://github.com/owner/buttons.");
    }

    [GeneratedRegex(@"^(https?://(www\.)?github\.com/|git@github\.com:|github\.com/)", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();

    [GeneratedRegex("^[A-Za-z0-9](?:[A-Za-z0-9_-]*[A-Za-z0-9])?$")]
    private static partial Regex OwnerPattern();

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex NamePattern();
}
