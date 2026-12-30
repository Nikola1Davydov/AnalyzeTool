using System.Windows;
using System.Windows.Interop;
using AnalyseTool.Hosting.WebView.Controls;

namespace AnalyseTool.Hosting.Tests;

/// <summary>Where a window opens: over Revit, which is no WPF window.</summary>
public sealed class WebViewWindowTests
{
    [Test]
    public async Task PlaceOver_AnOwner_OpensInItsMiddle()
    {
        var (window, owner) = await OpenAsync(minimized: false);

        // A pixel of rounding on a scaled screen
        await Assert.That(Math.Abs(window.X + window.Width / 2 - owner.X - owner.Width / 2)).IsLessThanOrEqualTo(2);
        await Assert.That(Math.Abs(window.Y + window.Height / 2 - owner.Y - owner.Height / 2)).IsLessThanOrEqualTo(2);
    }

    [Test]
    public async Task PlaceOver_AMinimizedOwner_OpensOnTheScreen()
    {
        var (window, _) = await OpenAsync(minimized: true);

        // A minimized window is at -32000
        await Assert.That(window.X).IsGreaterThan(-10000);
        await Assert.That(window.Y).IsGreaterThan(-10000);
    }

    /// <summary>The places of the window and its owner, in units of WPF.</summary>
    private static async Task<(Rect Window, Rect Owner)> OpenAsync(bool minimized)
    {
        var done = new TaskCompletionSource<(Rect, Rect)>();
        var thread = new Thread(() =>
        {
            try
            {
                var owner = new Window { Left = 120, Top = 90, Width = 700, Height = 500, ShowActivated = false, ShowInTaskbar = false, Opacity = 0, AllowsTransparency = true, WindowStyle = WindowStyle.None };
                owner.Show();
                if (minimized)
                {
                    owner.WindowState = WindowState.Minimized;
                }

                var window = new Window { Width = 300, Height = 200, ShowActivated = false, ShowInTaskbar = false, Opacity = 0, AllowsTransparency = true, WindowStyle = WindowStyle.None };
                WebViewWindow.PlaceOver(window, new WindowInteropHelper(owner).Handle);
                window.Show();
                var places = (new Rect(window.Left, window.Top, window.Width, window.Height), new Rect(owner.Left, owner.Top, owner.Width, owner.Height));
                window.Close();
                owner.Close();
                done.SetResult(places);
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return await done.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
