using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.WebView.Controls;
using Autodesk.Revit.UI;

namespace AnalyseTool.Hosting.WebView.Automation;

/// <summary>What to do on a page.</summary>
[PublicAPI]
[JsonConverter(typeof(JsonStringEnumConverter<PageActionKind>))]
public enum PageActionKind
{
    /// <summary>Clicks the element.</summary>
    Click,

    /// <summary>Replaces the text of a field.</summary>
    Type,

    /// <summary>Chooses an option of a select by its text.</summary>
    Choose,

    /// <summary>Presses a key, in the element when one is named.</summary>
    Press
}

/// <summary>One action on a page.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Element">The number of the element.</param>
/// <param name="Text">The text, the option or the key.</param>
[PublicAPI]
public sealed record PageAction(PageActionKind Kind, int? Element = null, string? Text = null);

/// <summary>What a page shows.</summary>
/// <param name="Title">Its title.</param>
/// <param name="Content">Its text, line by line; what can be operated has a number: <c>[3] button "Run"</c>.</param>
/// <param name="Truncated">There is more than fits.</param>
/// <param name="Busy">A command of the page still runs, or it still loads.</param>
/// <param name="Errors">The errors of its scripts since it was loaded.</param>
/// <param name="Notes">What happened since the last read that the page does not show: its dialogs, a refused command.</param>
[PublicAPI]
public sealed record PageSnapshot(string Title, string Content, bool Truncated, bool Busy, IReadOnlyList<string> Errors, IReadOnlyList<string> Notes);

/// <summary>The error codes of <see cref="IPageAutomation" />.</summary>
[PublicAPI]
public static class PageErrorCodes
{
    /// <summary>No page is open for the AI client.</summary>
    public const string NoPage = "no_page";

    /// <summary>The page cannot do that: the element is gone, disabled or covered.</summary>
    public const string PageActionRefused = "page_action_refused";

    /// <summary>The page does not load or answer.</summary>
    public const string PageFailed = "page_failed";

    /// <summary>The page asks the user a question, and they have not answered yet.</summary>
    public const string PageWaitsForUser = "page_waits_for_user";

    /// <summary>A page an AI client uses called a command that is not open to AI clients.</summary>
    public const string CommandNotForAi = "command_not_for_ai";
}

/// <summary>
///     One window whose page an AI client reads and operates. It is a window of its own, marked as such: the windows the user
///     opened are never operated.
/// </summary>
/// <remarks>
///     Any page may call any command of the pipeline, settings included. A page a client operates — and may have written —
///     must not give it more than it has: such a page calls only what the <c>allowsCommand</c> of <see cref="OpenAsync" /> lets through.
/// </remarks>
[PublicAPI]
public interface IPageAutomation
{
    /// <summary>Opens a page in the window, in place of the one there; the same page again is loaded anew.</summary>
    /// <param name="page">The page.</param>
    /// <param name="title">The title of the window.</param>
    /// <param name="allowsCommand">The commands the page may call.</param>
    /// <param name="animate">Show the user what the client does: a pointer, clicks, text letter by letter.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<PageSnapshot> OpenAsync(ExternalPage page, string title, Func<string, bool> allowsCommand, bool animate, CancellationToken cancellationToken);

    /// <summary>Reads the open page.</summary>
    Task<PageSnapshot> ReadAsync(CancellationToken cancellationToken);

    /// <summary>Does one thing on the open page and reads it.</summary>
    Task<PageSnapshot> ActAsync(PageAction action, CancellationToken cancellationToken);

    /// <summary>Returns a PNG of the open page.</summary>
    Task<byte[]> CaptureAsync(CancellationToken cancellationToken);

    /// <summary>Closes the window, if it is open.</summary>
    Task CloseAsync();
}

/// <inheritdoc cref="IPageAutomation" />
internal sealed class PageAutomation(WebViewServices services, UIControlledApplication application) : IPageAutomation
{
    private readonly SemaphoreSlim _one = new(1, 1);
    private WebViewWindow? _window;

    public Task<PageSnapshot> OpenAsync(ExternalPage page, string title, Func<string, bool> allowsCommand, bool animate, CancellationToken cancellationToken)
    {
        return OnUiAsync(async () =>
        {
            // Opened again it stays where the user moved it
            var place = _window is { WindowState: WindowState.Normal } open ? (open.Left, open.Top) : ((double Left, double Top)?)null;
            _window?.Close();
            var host = new WebViewHost(services, page) { AutomationCommands = allowsCommand, AutomationAnimated = animate };
            var window = new WebViewWindow(host, new WebViewWindowOptions { Title = $"{title} · AI client", Width = 900, Height = 730 }, title, application.MainWindowHandle)
            {
                // The user keeps working in Revit
                ShowActivated = false
            };
            if (place is { } point)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = point.Left;
                window.Top = point.Top;
            }

            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_window, window))
                {
                    _window = null;
                }
            };
            Mark(window, host);
            _window = window;
            window.Show();
            return await (await DriverAsync(cancellationToken)).ReadAsync(cancellationToken);
        }, cancellationToken);
    }

    public Task<PageSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        return OnUiAsync(async () => await (await DriverAsync(cancellationToken)).ReadAsync(cancellationToken), cancellationToken);
    }

    public Task<PageSnapshot> ActAsync(PageAction action, CancellationToken cancellationToken)
    {
        return OnUiAsync(async () => await (await DriverAsync(cancellationToken)).ActAsync(action, cancellationToken), cancellationToken);
    }

    public Task<byte[]> CaptureAsync(CancellationToken cancellationToken)
    {
        return OnUiAsync(async () => await (await DriverAsync(cancellationToken)).CaptureAsync(cancellationToken), cancellationToken);
    }

    public async Task CloseAsync()
    {
        // Not behind a running call: closing the window is what ends it
        if (Application.Current?.Dispatcher is { } dispatcher)
        {
            await dispatcher.InvokeAsync(() => _window?.Close());
        }
    }

    private async Task<PageDriver> DriverAsync(CancellationToken cancellationToken)
    {
        if (_window is not { } window)
        {
            throw new CommandException(PageErrorCodes.NoPage, "No page is open for AI clients, or the user closed it. Open one with OpenButtonPage.");
        }

        if (window.WindowState == WindowState.Minimized)
        {
            // A minimized page draws nothing
            window.WindowState = WindowState.Normal;
        }

        try
        {
            return await window.Host.Driver.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new CommandException(PageErrorCodes.PageFailed, "The page does not load.");
        }
    }

    /// <summary>The line above the page that says who uses it.</summary>
    private static void Mark(WebViewWindow window, WebViewHost host)
    {
        var line = new TextBlock
        {
            Text = "An AI client uses this page. Close the window to stop it.",
            Foreground = Brushes.White,
            Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x6C, 0xBD)),
            Padding = new Thickness(12, 6, 12, 6),
            TextWrapping = TextWrapping.Wrap
        };
        DockPanel.SetDock(line, Dock.Top);
        window.Content = null;
        var panel = new DockPanel();
        panel.Children.Add(line);
        panel.Children.Add(host);
        window.Content = panel;
    }

    private async Task<T> OnUiAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        var dispatcher = Application.Current?.Dispatcher
                         ?? throw new CommandException(CommandErrorCodes.Failed, "The user interface of Revit is not available.");
        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await (await dispatcher.InvokeAsync(work, System.Windows.Threading.DispatcherPriority.Normal, cancellationToken).Task.ConfigureAwait(false)).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            // The user closed the window in the middle
            throw new CommandException(PageErrorCodes.NoPage, "The page was closed. Open it again with OpenButtonPage.", exception);
        }
        finally
        {
            _one.Release();
        }
    }
}
