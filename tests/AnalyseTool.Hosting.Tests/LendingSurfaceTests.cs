using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AnalyseTool.Hosting.WebView.Controls;

namespace AnalyseTool.Hosting.Tests;

/// <summary>The dock pane lends its place to the page of an AI client and gets it back.</summary>
public sealed class LendingSurfaceTests
{
    [Test]
    public async Task Lend_HidesTheOwnContent_AndEndLoanBringsItBack()
    {
        await RunAsync(async (surface, _) =>
        {
            var own = new Border();
            var guest = new Border();
            var ended = 0;
            surface.Own = own;

            surface.Lend(guest, () => ended++);
            var during = (own.IsVisible, guest.IsVisible, own.Parent);
            surface.EndLoan();
            surface.EndLoan();

            await Assert.That(during).IsEqualTo((false, true, own.Parent));
            await Assert.That(own.IsVisible).IsTrue();
            await Assert.That(guest.Parent).IsNull();
            await Assert.That(ended).IsEqualTo(1);
        });
    }

    [Test]
    public async Task Lend_ASecondGuest_EndsTheFirst_AndANewOwnContentStaysBeneath()
    {
        await RunAsync(async (surface, _) =>
        {
            var ended = new List<string>();
            var own = new Border();
            var second = new Border();

            surface.Lend(new Border(), () => ended.Add("first"));
            surface.Lend(second, () => ended.Add("second"));
            surface.Own = own;

            await Assert.That(ended).IsEquivalentTo(["first"]);
            await Assert.That(second.IsVisible).IsTrue();
            await Assert.That(own.IsVisible).IsFalse();
        });
    }

    [Test]
    public async Task Lend_ThePaneIsClosed_EndsTheLoan_ButNotWhenItOnlyMoves()
    {
        await RunAsync(async (surface, window) =>
        {
            var ended = 0;
            surface.Lend(new Border(), () => ended++);

            window.Hide();
            window.Show();
            await Task.Delay(800);
            var moved = ended;
            window.Hide();
            await Task.Delay(800);

            await Assert.That(moved).IsEqualTo(0);
            await Assert.That(ended).IsEqualTo(1);
        });
    }

    private static async Task RunAsync(Func<LendingSurface, Window, Task> test)
    {
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            _ = OnUiAsync();
            Dispatcher.Run();

            async Task OnUiAsync()
            {
                // Not before the dispatcher runs: a test may end without waiting for anything
                await Task.Yield();
                try
                {
                    var surface = new LendingSurface();
                    var window = new Window { Content = surface, Width = 300, Height = 200, ShowActivated = false, ShowInTaskbar = false, Opacity = 0, AllowsTransparency = true, WindowStyle = WindowStyle.None };
                    window.Show();
                    await test(surface, window);
                    window.Close();
                    done.SetResult();
                }
                catch (Exception exception)
                {
                    done.SetException(exception);
                }
                finally
                {
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
