using System.IO;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TimeLock.App;

public sealed class MainWindow : Window
{
    static readonly string[] DayShort = { "א", "ב", "ג", "ד", "ה", "ו", "ש" };
    readonly ConfigStore _store = new();
    AppConfig _cfg = new();
    readonly ListBox _list = new() { Margin = new Thickness(0, 8, 0, 8) };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
    readonly Border _statusBox = new() { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10) };
    int _tick;
    readonly TextBlock _lic = new();
    List<BlockRule> _shown = new();
    Button _install = new();
    UIElement? _mainContent;

    public MainWindow()
    {
        Theme.Style(this);
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/timelock.ico"));
        Title = "TimeLock - חסימות לפי שעות (גרסה " + AppInfo.Version + ")"; Width = 800; Height = Math.Min(780, SystemParameters.WorkArea.Height - 40); FontSize = 14;
        FlowDirection = FlowDirection.RightToLeft; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Loaded += (_, _) =>
        {
            try { _cfg = _store.Load(); }
            catch (Exception ex) { Dialogs.Error(this, "קובץ ההגדרות פגום: " + ex.Message); Close(); return; }
            ShowLogin();
        };
    }

    void Enter() { BuildUi(); Refresh(); }

    /// <summary>כניסה והגדרת סיסמה בתוך החלון הראשי, בלי חלון נפרד.</summary>
    void ShowLogin()
    {
        bool first = _cfg.PasswordHash == null;
        var sp = new StackPanel { Width = 340, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(new TextBlock
        {
            Text = first ? "הפעלה ראשונה: בחר סיסמה לניהול החסימות (לפחות 4 תווים)" : "הקלד סיסמה כדי להיכנס",
            FontSize = 16, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
        });
        var p1 = new PasswordBox();
        sp.Children.Add(p1);
        PasswordBox? p2 = null;
        if (first)
        {
            sp.Children.Add(new TextBlock { Text = "הקלד שוב:", Margin = new Thickness(0, 8, 0, 2) });
            p2 = new PasswordBox();
            sp.Children.Add(p2);
        }
        var err = new TextBlock { Foreground = System.Windows.Media.Brushes.Firebrick, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        var ok = new Button { Content = first ? "שמירה והמשך" : "כניסה", IsDefault = true, Padding = new Thickness(26, 6, 26, 6), Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        int tries = 0;
        ok.Click += (_, _) =>
        {
            if (first)
            {
                if (p1.Password.Length < 4) { err.Text = "הסיסמה צריכה להכיל לפחות 4 תווים."; return; }
                if (p1.Password != p2!.Password) { err.Text = "הסיסמאות לא זהות."; return; }
                var code = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString();
                _cfg.PasswordHash = PasswordHasher.Hash(p1.Password);
                _cfg.EmergencyCodeHash = PasswordHasher.Hash(code);
                _cfg.FirstRunUtc ??= DateTime.UtcNow;
                Save();
                ShowEmergencyCode(code);
                return;
            }
            if (PasswordHasher.Verify(p1.Password, _cfg.PasswordHash)) { Enter(); return; }
            p1.Clear();
            err.Text = "סיסמה שגויה.";
            if (++tries >= 3) { Dialogs.Error(this, "3 ניסיונות שגויים."); Close(); }
        };
        sp.Children.Add(ok);
        sp.Children.Add(err);
        Content = CardPage(sp);
        Dispatcher.BeginInvoke(new Action(() => p1.Focus()));
    }

    void ShowEmergencyCode(string code)
    {
        var sp = new StackPanel { Width = 420, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = "קוד החירום שלך", FontSize = 16, FontWeight = FontWeights.Bold });
        sp.Children.Add(new TextBox { Text = code, IsReadOnly = true, FontSize = 30, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 10, 0, 10) });
        sp.Children.Add(new TextBlock
        {
            Text = "רשום אותו ושמור במקום בטוח. הוא יוצג רק עכשיו, והוא נדרש כדי לבטל חסימה בינונית.",
            TextWrapping = TextWrapping.Wrap
        });
        var go = new Button { Content = "רשמתי, המשך", IsDefault = true, Padding = new Thickness(26, 6, 26, 6), Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        go.Click += (_, _) => Enter();
        sp.Children.Add(go);
        Content = CardPage(sp);
    }

    /// <summary>עמוד עם כרטיס לבן ממורכז (כניסה, קוד חירום).</summary>
    static UIElement CardPage(UIElement inner)
    {
        var card = new Border
        {
            Background = Theme.Card, CornerRadius = new CornerRadius(16), Padding = new Thickness(28),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.15 },
            Child = inner
        };
        var logo = new System.Windows.Controls.Image
        {
            Source = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/timelock.ico")),
            Width = 72, Height = 72, Margin = new Thickness(0, 0, 0, 14), HorizontalAlignment = HorizontalAlignment.Center
        };
        if (inner is StackPanel sp) sp.Children.Insert(0, logo);
        return new Grid { Children = { card } };
    }

    void BuildUi()
    {
        var outer = new DockPanel();
        var header = new Border { Background = Theme.Navy, Padding = new Thickness(20, 14, 20, 14) };
        var hp = new DockPanel();
        var logo = new System.Windows.Controls.Image
        {
            Source = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/timelock.ico")),
            Width = 44, Height = 44, Margin = new Thickness(0, 0, 0, 0)
        };
        DockPanel.SetDock(logo, Dock.Right);
        hp.Children.Add(logo);
        var titles = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        titles.Children.Add(new TextBlock { Text = "TimeLock", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White });
        _clock.Foreground = System.Windows.Media.Brushes.White; _clock.FontSize = 13; _clock.FontWeight = FontWeights.Normal; _clock.Margin = new Thickness(0, 2, 0, 0);
        titles.Children.Add(_clock);
        hp.Children.Add(titles);
        header.Child = hp;
        DockPanel.SetDock(header, Dock.Top);
        outer.Children.Add(header);

        var root = new DockPanel { Margin = new Thickness(16, 14, 16, 12) };
        var top = new StackPanel();
        _statusBox.Child = _status;
        top.Children.Add(_statusBox);
        _lic.Foreground = Theme.Muted; _lic.Margin = new Thickness(2, 8, 0, 0);
        top.Children.Add(_lic);
        _upd.Margin = new Thickness(2, 2, 0, 0);
        top.Children.Add(_upd);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        Button B(string t, Action a)
        {
            var b = new Button { Content = t, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) =>
            {
                try { a(); }
                catch (UnauthorizedAccessException) { Dialogs.Error(this, "אין הרשאה לשמור. הפעל את התוכנה כמנהל."); }
                catch (Exception ex) { Dialogs.Error(this, "שגיאה: " + ex.Message); }
            };
            return b;
        }
        var newBtn = B("＋  חסימה חדשה", NewRule); newBtn.Tag = "primary";
        buttons.Children.Add(newBtn);
        buttons.Children.Add(B("עריכה", EditRule));
        buttons.Children.Add(B("הפעלה / כיבוי", ToggleRule));
        buttons.Children.Add(B("דלג על ההפעלה הקרובה", SkipRule));
        var delBtn = B("מחיקה", DeleteRule); delBtn.Tag = "danger";
        buttons.Children.Add(delBtn);
        buttons.Children.Add(B("שינוי סיסמה", ChangePassword));
        buttons.Children.Add(B("שעון 12 / 24", () => { _cfg.Clock12 = !_cfg.Clock12; Save(); TickClock(); }));
        buttons.Children.Add(B("בדוק עדכון עכשיו", () => new UpdateDialog(this).ShowDialog()));
        buttons.Children.Add(B("יומן אירועים", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", Paths.LogFile) { UseShellExecute = true })));
        buttons.Children.Add(B("רישיון", LicenseDialog));
        _install = B("התקנת השירות (נדרש כדי שהחסימות יפעלו)", InstallService);
        buttons.Children.Add(_install);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        _list.Background = System.Windows.Media.Brushes.Transparent; _list.BorderThickness = new Thickness(0);
        _list.Margin = new Thickness(0, 12, 0, 8);
        if (Application.Current.TryFindResource("RuleCard") is Style card) _list.ItemContainerStyle = card;
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        root.Children.Add(_list);
        outer.Children.Add(root);
        Content = _mainContent = outer;
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) => TickClock();
        t.Start();
        TickClock();
    }

    readonly TextBlock _clock = new() { FontSize = 18, FontWeight = FontWeights.Bold };

    readonly TextBlock _upd = new() { Foreground = Theme.Muted, FontSize = 12 };

    void TickClock()
    {
        _clock.Text = ClockText.Now(_cfg.Clock12);
        if (++_tick % 15 == 0) Refresh();
        var st = UpdateStatus.Read();
        _upd.Text = st == null ? "עדכון: עוד לא נבדק מאז שהשירות עלה (הבדיקה האוטומטית כל 6 שעות)"
            : "עדכון: " + st.Message + "  (" + st.AtUtc.ToLocalTime().ToString("HH:mm") + ")";
    }

    void Save() => _store.Save(_cfg);

    void Refresh()
    {
        _shown = _cfg.Rules.ToList();
        var keep = _list.SelectedIndex;
        _list.Items.Clear();
        var now = DateTime.Now;
        foreach (var r in _shown) _list.Items.Add(RuleCardContent(r, now));
        if (_shown.Count == 0) _list.Items.Add(new TextBlock { Text = "אין חסימות עדיין. לחץ על \"חסימה חדשה\".", Foreground = Theme.Muted, FontSize = 15 });
        if (keep >= 0 && keep < _list.Items.Count) _list.SelectedIndex = keep;
        _status.Text = ServiceText();
        _install.Visibility = _status.Text.StartsWith("השירות פועל") ? Visibility.Collapsed : Visibility.Visible;
        bool running = _status.Text.StartsWith("השירות פועל");
        _status.Foreground = running ? Theme.GoodFg : Theme.BadFg;
        _statusBox.Background = running ? Theme.GoodBg : Theme.BadBg;
        _status.Text = (running ? "●  " : "▲  ") + _status.Text;
        var lic = LicenseService.Evaluate(_cfg, DateTime.UtcNow);
        _lic.Text = lic.Status switch
        {
            LicenseStatus.Licensed => "רישיון: פעיל" + (lic.Holder != null ? " (" + lic.Holder + ")" : ""),
            LicenseStatus.Trial => $"תקופת ניסיון: נשארו {lic.TrialDaysLeft} ימים",
            _ => "תקופת הניסיון הסתיימה. החסימות כבויות עד הזנת רישיון."
        };
    }

    static string ServiceText()
    {
        try
        {
            using var sc = new ServiceController("TimeLock");
            return sc.Status == ServiceControllerStatus.Running
                ? "השירות פועל. החסימות נאכפות לפי ההגדרות."
                : "השירות מותקן אבל לא פועל, ולכן שום חסימה לא נאכפת!";
        }
        catch (InvalidOperationException) { return "השירות לא מותקן, ולכן שום חסימה לא נאכפת. הרץ: TimeLock.Service.exe --install"; }
    }

    static UIElement RuleCardContent(BlockRule r, DateTime now)
    {
        var days = r.FromDate != null
            ? "בתאריך " + HebDate.Both(r.FromDate.Value, "dd/MM/yy") + (r.ToDate != null && r.ToDate.Value.Date != r.FromDate.Value.Date ? " עד " + HebDate.Both(r.ToDate.Value, "dd/MM/yy") : "")
            : "ימים " + string.Join(" ", r.Days.OrderBy(d => (int)d).Select(d => DayShort[(int)d]));
        var time = r.StartMinute == r.EndMinute ? "כל היום" : $"{r.StartMinute / 60:00}:{r.StartMinute % 60:00} - {r.EndMinute / 60:00}:{r.EndMinute % 60:00}";
        var strict = r.Strictness switch { Strictness.Soft => "קלה", Strictness.Code => "בינונית", _ => "קשה" };
        var what = string.Join(", ", r.Targets.Select(t => t.Kind switch
        {
            TargetKind.AllNetwork => "כל הרשת", TargetKind.Wifi => "WiFi", TargetKind.Internet => "אינטרנט",
            TargetKind.Websites => "אתרים", TargetKind.Programs => "תוכנות", TargetKind.Browsers => "דפדפנים",
            TargetKind.MediaPlayers => "נגנים", TargetKind.FileTypes => "קבצי מדיה", _ => "הכול חוץ מ..."
        }));
        bool active = Schedule.IsActive(r, now);
        bool skipped = r.SkipUntil != null && r.SkipUntil > now;

        var title = new DockPanel();
        var mark = new TextBlock
        {
            Text = r.Enabled ? "✔" : "✖", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 0),
            Foreground = r.Enabled ? Theme.GoodFg : Theme.BadFg, VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(mark, Dock.Right);
        title.Children.Add(mark);
        if (active || skipped || !r.Enabled)
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 2, 10, 2), VerticalAlignment = VerticalAlignment.Center,
                Background = active ? Theme.BadBg : Theme.Line
            };
            chip.Child = new TextBlock
            {
                FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = active ? Theme.BadFg : Theme.Muted,
                Text = active ? "פעילה עכשיו" : skipped ? "מדולגת עד " + HebDate.Both(r.SkipUntil!.Value, "dd/MM HH:mm", withYear: false) : "כבויה"
            };
            DockPanel.SetDock(chip, Dock.Left);
            title.Children.Add(chip);
        }
        title.Children.Add(new TextBlock { Text = r.Name, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 0, 0), Foreground = Theme.Text });

        var sp = new StackPanel();
        sp.Children.Add(title);
        sp.Children.Add(new TextBlock { Text = $"{days}   ·   {time}", Margin = new Thickness(0, 4, 0, 0), Foreground = Theme.Text });
        sp.Children.Add(new TextBlock { Text = $"חומרה: {strict}   ·   חוסם: {what}", Margin = new Thickness(0, 2, 0, 0), Foreground = Theme.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        return sp;
    }

    BlockRule? Selected()
    {
        var i = _list.SelectedIndex;
        if (i < 0 || i >= _shown.Count) { Dialogs.Info(this, "בחר חסימה מהרשימה."); return null; }
        return _shown[i];
    }

    /// <summary>בדיקה לפני שינוי חסימה שפעילה כרגע, לפי החומרה שלה.</summary>
    bool Guard(BlockRule r)
    {
        if (!Schedule.IsActive(r, DateTime.Now)) return true;
        switch (r.Strictness)
        {
            case Strictness.Hard:
                var left = Schedule.Remaining(r, DateTime.Now);
                Dialogs.Error(this, $"זו חסימה קשה והיא פעילה. אפשר יהיה לשנות אותה בעוד {(int)left.TotalHours:0}:{left.Minutes:00} שעות.");
                return false;
            case Strictness.Code:
                var c = Dialogs.Ask(this, "קוד חירום", "החסימה פעילה. הקלד את קוד החירום:");
                if (c != null && PasswordHasher.Verify(c, _cfg.EmergencyCodeHash)) return true;
                Dialogs.Error(this, "קוד חירום שגוי."); return false;
            default:
                var p = Dialogs.Ask(this, "אימות", "החסימה פעילה. הקלד שוב את הסיסמה:");
                if (p != null && PasswordHasher.Verify(p, _cfg.PasswordHash)) return true;
                Dialogs.Error(this, "סיסמה שגויה."); return false;
        }
    }

    /// <summary>עריכת חסימה בתוך החלון הראשי (במקום חלון נפרד).</summary>
    void ShowEditor(BlockRule? existing, Action<BlockRule> onSaved)
    {
        var ed = new RuleEditor(this, existing, _cfg, Save);
        ed.Saved += r => { Content = _mainContent; onSaved(r); };
        ed.Cancelled += () => Content = _mainContent;
        Content = ed;
    }

    void NewRule() => ShowEditor(null, r => { _cfg.Rules.Add(r); Save(); Refresh(); });

    void EditRule()
    {
        var r = Selected(); if (r == null || !Guard(r)) return;
        ShowEditor(r, nr => { var i = _cfg.Rules.IndexOf(r); if (i >= 0) _cfg.Rules[i] = nr; Save(); Refresh(); });
    }

    /// <summary>כיבוי חד פעמי: החסימה לא תפעל בהפעלה הקרובה (או הנוכחית), וחוזרת לפעול לבד אחר כך.</summary>
    void SkipRule()
    {
        var r = Selected(); if (r == null) return;
        if (r.SkipUntil != null && r.SkipUntil > DateTime.Now)
        {
            if (Dialogs.Confirm(this, "החסימה מדולגת עד " + HebDate.Both(r.SkipUntil.Value, "dd/MM HH:mm", withYear: false) + ".\nלבטל את הדילוג ולהחזיר אותה לפעול?"))
            { r.SkipUntil = null; Save(); Refresh(); }
            return;
        }
        if (!r.Enabled) { Dialogs.Info(this, "החסימה כבויה לגמרי. אין מה לדלג."); return; }
        if (!Guard(r)) return;
        var end = Schedule.NextOccurrenceEnd(r, DateTime.Now);
        if (end == null) { Dialogs.Info(this, "אין הפעלה של החסימה בשבוע הקרוב."); return; }
        r.SkipUntil = end; Save(); Refresh();
        Dialogs.Info(this, "החסימה לא תפעל עד " + HebDate.Both(end.Value, "dd/MM HH:mm", withYear: false) + ". אחר כך היא חוזרת לפעול לבד, לפי ההגדרות.");
    }

    void ToggleRule()
    {
        var r = Selected(); if (r == null) return;
        if (r.Enabled && !Guard(r)) return;
        r.Enabled = !r.Enabled; r.SkipUntil = null; Save(); Refresh();
    }

    void DeleteRule()
    {
        var r = Selected(); if (r == null || !Guard(r)) return;
        if (!Dialogs.Confirm(this, "למחוק את החסימה \"" + r.Name + "\"?")) return;
        _cfg.Rules.Remove(r); Save(); Refresh();
    }

    void InstallService()
    {
        var dir = Path.GetDirectoryName(Environment.ProcessPath) ?? "";
        var exe = Path.Combine(dir, "TimeLock.Service.exe");
        if (!File.Exists(exe))
        {
            Dialogs.Error(this, "לא נמצא הקובץ TimeLock.Service.exe באותה תיקייה של התוכנה. פתח את קובץ ה-zip המלא והרץ משם.");
            return;
        }
        if (!Dialogs.Confirm(this, "להתקין את שירות TimeLock במחשב? ההתקנה מעתיקה את הקבצים ל-Program Files ויוצרת קיצור דרך בשולחן העבודה.")) return;
        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        int code;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(exe, "--install")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = System.Diagnostics.Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(90000);
            code = p.ExitCode;
        }
        finally { Mouse.OverrideCursor = null; }
        Refresh();
        if (code == 0) Dialogs.Info(this, "השירות הותקן. מעכשיו פותחים את התוכנה מקיצור הדרך TimeLock בשולחן העבודה.");
        else Dialogs.Error(this, "ההתקנה נכשלה. נסה להפעיל את התוכנה כמנהל, ולסגור חלונות TimeLock נוספים.");
    }

    void ChangePassword()
    {
        var old = Dialogs.Ask(this, "שינוי סיסמה", "הקלד את הסיסמה הנוכחית:");
        if (old == null || !PasswordHasher.Verify(old, _cfg.PasswordHash)) { Dialogs.Error(this, "סיסמה שגויה."); return; }
        var p1 = Dialogs.Ask(this, "שינוי סיסמה", "סיסמה חדשה (לפחות 4 תווים):");
        if (p1 == null || p1.Length < 4) return;
        if (Dialogs.Ask(this, "שינוי סיסמה", "הקלד שוב:") != p1) { Dialogs.Error(this, "הסיסמאות לא זהות."); return; }
        _cfg.PasswordHash = PasswordHasher.Hash(p1); Save();
        Dialogs.Info(this, "הסיסמה שונתה.");
    }

    void LicenseDialog()
    {
        var key = Dialogs.Ask(this, "רישיון", "הדבק כאן את מפתח הרישיון (ריק = ביטול):", secret: false);
        if (string.IsNullOrWhiteSpace(key)) return;
        _cfg.LicenseKey = key.Trim(); Save(); Refresh();
        Dialogs.Info(this, _lic.Text);
    }
}
