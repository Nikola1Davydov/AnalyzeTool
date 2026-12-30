using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AnalyseTool.Hosting.Commands;
using AnalyseTool.Hosting.WebView.Controls;
using Autodesk.Revit.UI;
using Nice3point.Revit.Toolkit;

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
/// <param name="AcceptDialogs">Whether a question of the page (<c>confirm</c>) is answered with OK.</param>
[PublicAPI]
public sealed record PageAction(PageActionKind Kind, int? Element = null, string? Text = null, bool AcceptDialogs = false);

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

    /// <summary>A page an AI client uses called a command that is not open to AI clients.</summary>
    public const string CommandNotForAi = "command_not_for_ai";
}

/// <summary>How <see cref="IPageAutomation.OpenAsync" /> opens a page.</summary>
/// <param name="Animate">Show the user what the client does: a pointer, clicks, text letter by letter.</param>
/// <param name="InPane">Over the dock pane instead of in a window; a window when the add-in has no pane.</param>
[PublicAPI]
public sealed record PageOpenOptions(bool Animate = true, bool InPane = false);

/// <summary>
///     One page an AI client reads and operates: in a window of its own or over the dock pane, marked as such. The pages the
///     user opened, the pane itself included, are never operated.
/// </summary>
/// <remarks>
///     Any page may call any command of the pipeline, settings included. A page a client operates — and may have written —
///     must not give it more than it has: such a page calls only what the <c>allowsCommand</c> of <see cref="OpenAsync" /> lets through.
/// </remarks>
[PublicAPI]
public interface IPageAutomation
{
    /// <summary>Opens a page, in place of the one there; the same page again is loaded anew.</summary>
    /// <param name="page">The page.</param>
    /// <param name="title">The title of the window.</param>
    /// <param name="allowsCommand">The commands the page may call.</param>
    /// <param name="options">Where it opens, and how it shows what the client does.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<PageSnapshot> OpenAsync(ExternalPage page, string title, Func<string, bool> allowsCommand, PageOpenOptions options, CancellationToken cancellationToken);

    /// <summary>Reads the open page.</summary>
    Task<PageSnapshot> ReadAsync(CancellationToken cancellationToken);

    /// <summary>Does one thing on the open page and reads it.</summary>
    Task<PageSnapshot> ActAsync(PageAction action, CancellationToken cancellationToken);

    /// <summary>Returns a PNG of the open page.</summary>
    Task<byte[]> CaptureAsync(CancellationToken cancellationToken);

    /// <summary>Closes the page, if one is open.</summary>
    Task CloseAsync();
}

/// <inheritdoc cref="IPageAutomation" />
internal sealed class PageAutomation(WebViewServices services, UIControlledApplication application, DockPaneContent? dockPane = null) : IPageAutomation
{
    private readonly SemaphoreSlim _one = new(1, 1);
    private OpenedPage? _open;

    public Task<PageSnapshot> OpenAsync(ExternalPage page, string title, Func<string, bool> allowsCommand, PageOpenOptions options, CancellationToken cancellationToken)
    {
        return OnUiAsync(async () =>
        {
            // Opened again a window stays where the user moved it
            var place = _open?.Window is { WindowState: WindowState.Normal } last ? (last.Left, last.Top) : ((double Left, double Top)?)null;
            _open?.Close();
            var host = new WebViewHost(services, page) { AutomationCommands = allowsCommand, AutomationAnimated = options.Animate };
            if (options.InPane && dockPane is not null)
            {
                OpenInPane(dockPane, host);
            }
            else
            {
                OpenInWindow(host, title, place);
            }

            return await (await DriverAsync(cancellationToken)).ReadAsync(cancellationToken);
        }, cancellationToken);
    }

    private void OpenInWindow(WebViewHost host, string title, (double Left, double Top)? place)
    {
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

        var opened = new OpenedPage(host, window, window.Close);
        window.Closed += (_, _) => Closed(opened);
        window.Content = null;
        window.Content = Marked(host, "An AI client uses this page. Close the window to stop it.", null);
        _open = opened;
        window.Show();
    }

    private void OpenInPane(DockPaneContent pane, WebViewHost host)
    {
        var opened = new OpenedPage(host, null, pane.EndLoan);
        pane.Lend(Marked(host, "An AI client uses this page.", pane.EndLoan), () =>
        {
            Closed(opened);
            host.Dispose();
        });
        _open = opened;
        try
        {
            RevitContext.UiApplication.GetDockablePane(pane.Id).Show();
        }
        catch (Exception exception)
        {
            pane.EndLoan();
            throw new CommandException(PageErrorCodes.PageFailed, $"Revit does not show the pane now: {exception.Message} Open the page in a window (inPane: false).", exception);
        }
    }

    private void Closed(OpenedPage page)
    {
        if (ReferenceEquals(_open, page))
        {
            _open = null;
        }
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
        // Not behind a running call: closing the page is what ends it
        if (Application.Current?.Dispatcher is { } dispatcher)
        {
            await dispatcher.InvokeAsync(() => _open?.Close());
        }
    }

    private async Task<PageDriver> DriverAsync(CancellationToken cancellationToken)
    {
        if (_open is not { } page)
        {
            throw new CommandException(PageErrorCodes.NoPage, "No page is open for AI clients, or the user closed it. Open one with OpenButtonPage.");
        }

        if (page.Window is { WindowState: WindowState.Minimized } window)
        {
            // A minimized page draws nothing
            window.WindowState = WindowState.Normal;
        }

        try
        {
            return await page.Host.Driver.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new CommandException(PageErrorCodes.PageFailed, "The page does not load.");
        }
    }

    /// <summary>A page under the line that says who uses it.</summary>
    private static DockPanel Marked(WebViewHost host, string text, Action? stop)
    {
        var line = new DockPanel { Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x6C, 0xBD)) };
        if (stop is not null)
        {
            var button = new Button { Content = "Stop", Padding = new Thickness(12, 2, 12, 2), Margin = new Thickness(0, 4, 8, 4), VerticalAlignment = VerticalAlignment.Center };
            button.Click += (_, _) => stop();
            DockPanel.SetDock(button, Dock.Right);
            line.Children.Add(button);
        }

        line.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = Brushes.White,
            Padding = new Thickness(12, 6, 12, 6),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        });
        DockPanel.SetDock(line, Dock.Top);
        var panel = new DockPanel();
        panel.Children.Add(line);
        panel.Children.Add(host);
        return panel;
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
            // The user closed the page in the middle
            throw new CommandException(PageErrorCodes.NoPage, "The page was closed. Open it again with OpenButtonPage.", exception);
        }
        finally
        {
            _one.Release();
        }
    }

    /// <param name="Host">The page.</param>
    /// <param name="Window">Its window; <see langword="null" /> over the pane.</param>
    /// <param name="Close">Ends it.</param>
    private sealed record OpenedPage(WebViewHost Host, WebViewWindow? Window, Action Close);
}
