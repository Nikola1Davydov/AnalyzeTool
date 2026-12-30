using System.ComponentModel;
using AnalyseTool.Extensions.Sharing;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Extensions.Features;

// Buttons shared on GitHub. None of these is for AI clients: they install code of someone else, and that is the user's
// decision — so no [McpTool].

/// <summary>Input of <see cref="GetGitHubSources" />.</summary>
public sealed record GetGitHubSourcesRequest([property: Description("Ask GitHub for updates now; otherwise at most once a day.")] bool Check = false);

/// <summary>Lists the repositories whose buttons are installed.</summary>
[Command(Description = "Lists the GitHub repositories whose buttons are installed, and whether a newer version is there (GitHub is asked at most once a day).")]
public sealed class GetGitHubSources(GitHubSources sources) : ICommand<GetGitHubSourcesRequest, IReadOnlyList<GitHubSource>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<GitHubSource>> ExecuteAsync(GetGitHubSourcesRequest request, CommandContext context)
    {
        return sources.ListAsync(request.Check, context.CancellationToken);
    }
}

/// <summary>Input of <see cref="PreviewGitHubSource" />.</summary>
public sealed record PreviewGitHubSourceRequest([property: Description("The address of a public repository, of a branch or of a folder of it.")] string Link);

/// <summary>Shows what a repository brings, before it is added.</summary>
[Command(Description = "Tells which buttons a public GitHub repository brings. Nothing is installed.")]
public sealed class PreviewGitHubSource(GitHubSources sources) : ICommand<PreviewGitHubSourceRequest, GitHubPreview>
{
    /// <inheritdoc />
    public Task<GitHubPreview> ExecuteAsync(PreviewGitHubSourceRequest request, CommandContext context)
    {
        return sources.PreviewAsync(request.Link, context.CancellationToken);
    }
}

/// <summary>Input of <see cref="AddGitHubSource" />.</summary>
public sealed record AddGitHubSourceRequest(
    [property: Description("The address, as for the preview.")] string Link,
    [property: Description("The commit of the preview: what the user saw is what is installed.")] string Commit);

/// <summary>Installs the buttons of a repository, to run only.</summary>
[Command(Description = "Installs the buttons of a public GitHub repository, to run only: the author changes them, updates replace them.")]
public sealed class AddGitHubSource(GitHubSources sources) : ICommand<AddGitHubSourceRequest, GitHubSource>
{
    /// <inheritdoc />
    public Task<GitHubSource> ExecuteAsync(AddGitHubSourceRequest request, CommandContext context)
    {
        return sources.AddAsync(request.Link, request.Commit, context.CancellationToken);
    }
}

/// <summary>Input of the commands on one added repository.</summary>
public sealed record GitHubSourceRequest([property: Description("The repository: owner/repo.")] string Repository);

/// <summary>Installs the latest version of an added repository.</summary>
[Command(Description = "Installs the latest version of the buttons of an added GitHub repository.")]
public sealed class UpdateGitHubSource(GitHubSources sources) : ICommand<GitHubSourceRequest, GitHubSource>
{
    /// <inheritdoc />
    public Task<GitHubSource> ExecuteAsync(GitHubSourceRequest request, CommandContext context)
    {
        return sources.UpdateAsync(request.Repository, context.CancellationToken);
    }
}

/// <summary>Removes an added repository with its buttons.</summary>
[Command(Description = "Removes an added GitHub repository: its buttons leave the ribbon, its folder moves to the trash of the profile.")]
public sealed class RemoveGitHubSource(GitHubSources sources) : ICommand<GitHubSourceRequest, IReadOnlyList<GitHubSource>>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<GitHubSource>> ExecuteAsync(GitHubSourceRequest request, CommandContext context)
    {
        await sources.RemoveAsync(request.Repository).ConfigureAwait(false);
        return await sources.ListAsync(false, context.CancellationToken).ConfigureAwait(false);
    }
}
