using Autodesk.Revit.UI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AnalyseTool.Hosting.WebView.Controls;

/// <summary>
///     The content of the one dock pane of the add-in.
/// </summary>
/// <remarks>
///     <para>
///         Revit allows registering a pane only in <c>OnStartup</c>, before the host is built, so the content starts as
///         an empty control and gets its <see cref="WebViewHost" /> when the host starts. Revit may restore the pane from a
///         saved layout at any time after that; the WebView initializes on <c>Loaded</c>.
///     </para>
///     <para>One pane for every page: another route only navigates the same WebView.</para>
///     <para>A page an AI client uses lies over it for a while: the WebView of the user is never operated.</para>
/// </remarks>
internal sealed class DockPaneContent : LendingSurface
{
    private WebViewServices? _services;
    private string _route;

    public DockPaneContent(DockablePaneId id, string route)
    {
        Id = id;
        _route = route;
        Loaded += (_, _) => EnsureHost();
    }

    public DockablePaneId Id { get; }

    /// <summary>Called when the host starts: from then on the pane can show its page.</summary>
    public void Attach(WebViewServices services)
    {
        _services = services;
        Dispatcher.InvokeAsync(EnsureHost);
    }

    /// <summary>Replaces the WebView with one that shows an external page; <see cref="Navigate" /> brings ClientApp back.</summary>
    public void Show(ExternalPage page)
    {
        if (_services is null)
        {
            return;
        }

        EndLoan();
        (Own as WebViewHost)?.Dispose();
        Own = new WebViewHost(_services, page);
    }

    /// <summary>Lets the ClientApp page of the pane show an external page in a frame.</summary>
    public Task MountAsync(ExternalPage page)
    {
        EnsureHost();
        return Own is WebViewHost { Page: null } host ? host.MountAsync(page) : Task.CompletedTask;
    }

    public void Navigate(string route)
    {
        _route = route;
        // The user, or a button they clicked, wants the pane
        EndLoan();
        if (Own is WebViewHost { Page: not null } external)
        {
            external.Dispose();
            Own = null;
            EnsureHost();
            return;
        }

        if (Own is WebViewHost host)
        {
            host.Navigate(route);
        }
        else
        {
            EnsureHost();
        }
    }

    private void EnsureHost()
    {
        if (_services is not null && Own is not WebViewHost && IsLoaded)
        {
            Own = new WebViewHost(_services, _route);
        }
    }
}

/// <summary>Hands the services to the dock pane when the host starts.</summary>
internal sealed class DockPaneAttachment(DockPaneContent pane, IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        pane.Attach(services.GetRequiredService<WebViewServices>());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
