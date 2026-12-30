using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Hosting.Policy;

/// <summary>The names of the rules: the values and subkeys of the registry key, and of <c>AnalyseTool.admx</c>.</summary>
public static class PolicyNames
{
    /// <summary>AI clients may connect (MCP).</summary>
    public const string AiClientsAllowed = "AiClientsAllowed";

    /// <summary>AI clients may run any C# (<c>ExecuteCode</c>).</summary>
    public const string ExecuteCodeAllowed = "ExecuteCodeAllowed";

    /// <summary>AI clients may open and operate the pages of the user's buttons.</summary>
    public const string AiPagesAllowed = "AiPagesAllowed";

    /// <summary>Users may have buttons of their own: create them, add folders of them, install packages.</summary>
    public const string OwnButtonsAllowed = "OwnButtonsAllowed";

    /// <summary>Users may add buttons from GitHub.</summary>
    public const string GitHubButtonsAllowed = "GitHubButtonsAllowed";

    /// <summary>AnalyseTool may ask GitHub for a newer version of itself.</summary>
    public const string UpdateCheckAllowed = "UpdateCheckAllowed";

    /// <summary>List: the authors (<c>owner</c>) or repositories (<c>owner/repo</c>) buttons may come from.</summary>
    public const string GitHubAuthors = "GitHubAuthors";

    /// <summary>List: the folders of buttons of the organization.</summary>
    public const string CompanyFolders = "CompanyFolders";

    /// <summary>Every switch.</summary>
    public static IReadOnlyList<string> Switches { get; } = [AiClientsAllowed, ExecuteCodeAllowed, AiPagesAllowed, OwnButtonsAllowed, GitHubButtonsAllowed, UpdateCheckAllowed];

    /// <summary>Every list.</summary>
    public static IReadOnlyList<string> Lists { get; } = [GitHubAuthors, CompanyFolders];
}

/// <summary>
///     The rules IT sets for the computers of an organization (GPO, Intune). A rule can only forbid: what is allowed, or
///     not set, stays the user's choice, so a rule never ends up in the user's settings. Read once, when Revit starts.
/// </summary>
/// <remarks>
///     A rule for the computer beats the same rule for the user. It guides honest users through the interface, the commands
///     and AI clients; it is no protection against someone who may change the files of AnalyseTool.
/// </remarks>
public sealed class OrganizationPolicy
{
    /// <summary>No rules: everything is the user's choice.</summary>
    public static OrganizationPolicy None { get; } = new();

    /// <summary>Whether AI clients may connect.</summary>
    public bool AiClientsAllowed { get; init; } = true;

    /// <summary>Whether AI clients and pages may run any C#.</summary>
    public bool ExecuteCodeAllowed { get; init; } = true;

    /// <summary>Whether AI clients may open and operate the pages of the user's buttons.</summary>
    public bool AiPagesAllowed { get; init; } = true;

    /// <summary>Whether the user may have buttons of their own.</summary>
    public bool OwnButtonsAllowed { get; init; } = true;

    /// <summary>Whether buttons may come from GitHub.</summary>
    public bool GitHubButtonsAllowed { get; init; } = true;

    /// <summary>Whether AnalyseTool may look for a newer version.</summary>
    public bool UpdateCheckAllowed { get; init; } = true;

    /// <summary>The only authors or repositories buttons may come from; empty for any.</summary>
    public IReadOnlyList<string> GitHubAuthors { get; init; } = [];

    /// <summary>The folders of buttons of the organization: read-only for the user.</summary>
    public IReadOnlyList<string> CompanyFolders { get; init; } = [];

    /// <summary>Reads the rules.</summary>
    public static OrganizationPolicy Read(IPolicyStore store)
    {
        return new OrganizationPolicy
        {
            AiClientsAllowed = Allowed(PolicyNames.AiClientsAllowed),
            ExecuteCodeAllowed = Allowed(PolicyNames.ExecuteCodeAllowed),
            AiPagesAllowed = Allowed(PolicyNames.AiPagesAllowed),
            OwnButtonsAllowed = Allowed(PolicyNames.OwnButtonsAllowed),
            GitHubButtonsAllowed = Allowed(PolicyNames.GitHubButtonsAllowed),
            UpdateCheckAllowed = Allowed(PolicyNames.UpdateCheckAllowed),
            GitHubAuthors = List(PolicyNames.GitHubAuthors).Select(author => author.Trim('/')).ToList(),
            CompanyFolders = List(PolicyNames.CompanyFolders).Select(Environment.ExpandEnvironmentVariables).Where(System.IO.Path.IsPathFullyQualified).ToList()
        };

        bool Allowed(string name) => store.GetSwitch(true, name) ?? store.GetSwitch(false, name) ?? true;

        IReadOnlyList<string> List(string name)
        {
            var machine = Clean(store.GetList(true, name));
            return machine.Count > 0 ? machine : Clean(store.GetList(false, name));
        }

        static List<string> Clean(IReadOnlyList<string> values) =>
            values.Select(value => value.Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Whether buttons may come from a repository (<c>owner/repo</c>).</summary>
    public bool AllowsRepository(string repository)
    {
        return GitHubButtonsAllowed && (GitHubAuthors.Count == 0 || GitHubAuthors.Any(author =>
            string.Equals(author, author.Contains('/') ? repository : repository.Split('/')[0], StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Stops a command that a rule forbids.</summary>
    /// <param name="allowed">The rule.</param>
    /// <param name="what">What is not allowed, for the user: «buttons from GitHub».</param>
    /// <exception cref="CommandException"><see cref="CommandErrorCodes.ManagedByPolicy" />.</exception>
    public static void Require(bool allowed, string what)
    {
        if (!allowed)
        {
            throw new CommandException(CommandErrorCodes.ManagedByPolicy, $"Your organization does not allow {what}.");
        }
    }
}
