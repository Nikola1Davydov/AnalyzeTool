using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace AnalyseTool.Hosting.WebView.Controls;

/// <summary>
///     A surface with a content of its own that it can lend to a guest for a while: the own content stays alive beneath,
///     hidden, and is there again as it was.
/// </summary>
/// <remarks>A guest nobody sees any more — the pane was closed, or another tab is in front — is sent away.</remarks>
internal class LendingSurface : ContentControl
{
    private static readonly TimeSpan HiddenFor = TimeSpan.FromMilliseconds(500);

    private readonly System.Windows.Controls.Grid _layers = new();
    private UIElement? _own;
    private UIElement? _guest;
    private Action? _ended;
    private bool _seen;

    public LendingSurface()
    {
        Content = _layers;
    }

    /// <summary>Gets or sets the own content.</summary>
    public UIElement? Own
    {
        get => _own;
        set
        {
            if (_own is not null)
            {
                _layers.Children.Remove(_own);
            }

            _own = value;
            if (value is not null)
            {
                value.Visibility = _guest is null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
                _layers.Children.Insert(0, value);
            }
        }
    }

    /// <summary>Shows a guest over the own content, in place of an earlier one.</summary>
    /// <param name="guest">What to show.</param>
    /// <param name="ended">Called once, when the guest is gone, for whatever reason.</param>
    public void Lend(UIElement guest, Action ended)
    {
        EndLoan();
        _guest = guest;
        _ended = ended;
        _seen = guest.IsVisible;
        guest.IsVisibleChanged += OnGuestVisibleChanged;
        if (_own is not null)
        {
            _own.Visibility = System.Windows.Visibility.Hidden;
        }

        _layers.Children.Add(guest);
    }

    /// <summary>Sends the guest away, if there is one: the own content shows again.</summary>
    public void EndLoan()
    {
        if (_guest is not { } guest)
        {
            return;
        }

        var ended = _ended;
        _guest = null;
        _ended = null;
        guest.IsVisibleChanged -= OnGuestVisibleChanged;
        _layers.Children.Remove(guest);
        if (_own is not null)
        {
            _own.Visibility = System.Windows.Visibility.Visible;
        }

        ended?.Invoke();
    }

    private void OnGuestVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (((UIElement)sender).IsVisible)
        {
            _seen = true;
            return;
        }

        if (!_seen)
        {
            return;
        }

        // Moving the pane hides it for a moment too
        var timer = new DispatcherTimer { Interval = HiddenFor };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (ReferenceEquals(_guest, sender) && !_guest.IsVisible)
            {
                EndLoan();
            }
        };
        timer.Start();
    }
}
