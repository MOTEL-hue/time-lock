using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace TimeLock.App;

/// <summary>מבקש מהשירות לבדוק עדכון ומציג את ההתקדמות (אחוזים) עד שמסתיים.</summary>
sealed class UpdateDialog : Window
{
    readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, FontSize = 15, Margin = new Thickness(0, 0, 0, 12) };
    readonly ProgressBar _bar = new() { Height = 22, Minimum = 0, Maximum = 100 };
    readonly DateTime _started = DateTime.UtcNow;

    public UpdateDialog(Window owner)
    {
        Owner = owner; Title = "בדיקת עדכון"; Width = 460; SizeToContent = SizeToContent.Height;
        FlowDirection = FlowDirection.RightToLeft; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize; Theme.Style(this);
        var close = new Button { Content = "סגירה", IsCancel = true, Padding = new Thickness(20, 4, 20, 4), Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var root = new StackPanel { Margin = new Thickness(18) };
        root.Children.Add(_text); root.Children.Add(_bar); root.Children.Add(close);
        Content = root;

        try { if (File.Exists(Paths.UpdateStatusFile)) File.Delete(Paths.UpdateStatusFile); } catch (IOException) { }
        File.WriteAllText(Paths.UpdateFlagFile, "1");
        _text.Text = "שולח בקשה לשירות..."; _bar.IsIndeterminate = true;

        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        t.Tick += (_, _) => Tick();
        t.Start(); Closed += (_, _) => t.Stop();
    }

    void Tick()
    {
        var st = UpdateStatus.Read();
        if (st == null || st.AtUtc < _started.AddSeconds(-1))
        {
            if ((DateTime.UtcNow - _started).TotalSeconds > 20)
            { _bar.IsIndeterminate = false; _text.Text = "השירות לא הגיב. ודאי שהוא פועל (המסך הראשי אומר אם הוא פועל)."; }
            return;
        }
        _text.Text = st.Message;
        switch (st.State)
        {
            case "checking": _bar.IsIndeterminate = true; break;
            case "downloading": _bar.IsIndeterminate = false; _bar.Value = st.Percent; break;
            case "failed": _bar.IsIndeterminate = false; _bar.Value = 0; break;
            default: _bar.IsIndeterminate = false; _bar.Value = 100; break;
        }
    }
}
