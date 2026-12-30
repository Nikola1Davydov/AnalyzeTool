using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using AnalyseTool.Hosting.Commands;

namespace AnalyseTool.Extensions.Sharing;

/// <summary>A commit of a repository: what an installed copy is compared with.</summary>
/// <param name="Id">The full commit id.</param>
/// <param name="Message">The first line of its message.</param>
/// <param name="At">When it was made.</param>
public sealed record GitHubCommit(string Id, string Message, DateTimeOffset? At);

/// <summary>
///     The two questions asked to GitHub about a public repository, without an account: its latest commit, and its files as
///     a zip. The requests carry nothing but the program name.
/// </summary>
public sealed class GitHubClient(HttpMessageHandler handler)
{
    private const long MaxDownloadBytes = 200L * 1024 * 1024;

    private readonly HttpClient _http = new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>How long the body of an answer may take after its headers; tests shorten it.</summary>
    internal TimeSpan AnswerLimit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets the latest commit of the branch of a link — of its folder, when the link names one.</summary>
    public async Task<GitHubCommit> GetLatestAsync(GitHubLink link, CancellationToken cancellationToken)
    {
        var branch = link.Branch is null ? "HEAD" : Uri.EscapeDataString(link.Branch);
        var address = link.Path is null
            ? $"https://api.github.com/repos/{link.Repository}/commits/{branch}"
            : $"https://api.github.com/repos/{link.Repository}/commits?sha={branch}&path={Uri.EscapeDataString(link.Path)}&per_page=1";
        using var response = await SendAsync(address, "application/vnd.github+json", link, cancellationToken).ConfigureAwait(false);
        // The time limit of HttpClient ends with the headers: the answer itself needs one of its own
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(AnswerLimit);
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false));
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                if (root.GetArrayLength() == 0)
                {
                    throw new CommandException(CommandErrorCodes.NotFound, $"{link.Repository} has no folder «{link.Path}» on this branch.");
                }

                root = root[0];
            }

            var id = root.GetProperty("sha").GetString();
            if (id is null || !IsCommitId(id))
            {
                throw Unavailable("GitHub sent an answer AnalyseTool does not understand.");
            }

            var commit = root.GetProperty("commit");
            var message = (commit.GetProperty("message").GetString() ?? "").Split('\n')[0].Trim();
            var at = commit.TryGetProperty("committer", out var committer) && committer.ValueKind == JsonValueKind.Object
                                                                           && committer.TryGetProperty("date", out var date) && date.TryGetDateTimeOffset(out var value)
                ? value
                : (DateTimeOffset?)null;
            return new GitHubCommit(id, message, at);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Unavailable("GitHub did not answer in time.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw Unavailable($"The answer from GitHub broke off: {exception.Message}");
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Unavailable("GitHub sent an answer AnalyseTool does not understand.");
        }
    }

    /// <summary>Downloads the files of one commit as a zip.</summary>
    public async Task DownloadAsync(GitHubLink link, string commit, string zipPath, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromMinutes(5));
        using var response = await SendAsync($"https://github.com/{link.Repository}/archive/{commit}.zip", null, link, cancellationToken).ConfigureAwait(false);
        try
        {
            await using var source = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
            await using var target = File.Create(zipPath);
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, limit.Token).ConfigureAwait(false)) > 0)
            {
                total += read;
                if (total > MaxDownloadBytes)
                {
                    throw new CommandException(ExtensionErrorCodes.Invalid, $"{link.Repository} is larger than {MaxDownloadBytes / 1024 / 1024} MB: keep the buttons in a repository of their own.");
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Unavailable("The download from GitHub took too long.");
        }
        catch (Exception exception) when (exception is HttpRequestException or HttpIOException)
        {
            throw Unavailable($"The download from GitHub broke off: {exception.Message}");
        }
    }

    /// <summary>Whether a text is a full commit id: it becomes part of an address.</summary>
    public static bool IsCommitId(string text)
    {
        return text.Length is 40 or 64 && text.All(char.IsAsciiHexDigit);
    }

    private async Task<HttpResponseMessage> SendAsync(string address, string? accept, GitHubLink link, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("AnalyseTool", null));
            if (accept is not null)
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
            }

            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw Unavailable($"GitHub cannot be reached: {exception.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw Unavailable("GitHub did not answer in time.");
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = response.StatusCode;
        var limited = status == HttpStatusCode.TooManyRequests || response.Headers.RetryAfter is not null
                      || (response.Headers.TryGetValues("x-ratelimit-remaining", out var remaining) && remaining.FirstOrDefault() == "0");
        response.Dispose();
        throw status switch
        {
            HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity => new CommandException(CommandErrorCodes.NotFound,
                link.Branch is null
                    ? $"GitHub has no public repository {link.Repository}. A private one cannot be used."
                    : $"GitHub has no public repository {link.Repository} with a branch «{link.Branch}». A private one cannot be used."),
            HttpStatusCode.Conflict => new CommandException(CommandErrorCodes.NotFound, $"The repository {link.Repository} is empty."),
            // Without an account GitHub counts requests per address: a whole office shares one limit
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests when limited => Unavailable("GitHub takes no more requests from this network for now. Try again in an hour."),
            HttpStatusCode.Forbidden or HttpStatusCode.ProxyAuthenticationRequired => Unavailable(
                $"The request to GitHub was refused ({(int)status}). A firewall or proxy of your network may block it, or GitHub blocks {link.Repository}."),
            _ => Unavailable($"GitHub answered {(int)status}.")
        };
    }

    private static CommandException Unavailable(string message)
    {
        return new CommandException(ExtensionErrorCodes.GitHubUnavailable, message);
    }
}
