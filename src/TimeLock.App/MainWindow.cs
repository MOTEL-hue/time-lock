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
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _lic = new();
    List<BlockRule> _shown = new();
    Button _install = new();
    UIElement? _mainContent;

    public MainWindow()
    {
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
        Content = new Grid { Children = { sp } };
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
        Content = new Grid { Children = { sp } };
    }

    void BuildUi()
    {
        var root = new DockPanel { Margin = new Thickness(14) };
        var top = new StackPanel();
        top.Children.Add(_clock);
        top.Children.Add(_upd);
        top.Children.Add(_status);
        top.Children.Add(_lic);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        Button B(string t, Action a)
        {
            var b = new Button { Content = t, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
            b.Click += (_, _) =>
            {
                try { a(); }
                catch (UnauthorizedAccessException) { Dialogs.Error(this, "אין הרשאה לשמור. הפעל את התוכנה כמנהל."); }
                catch (Exception ex) { Dialogs.Error(this, "שגיאה: " + ex.Message); }
            };
            return b;
        }
        buttons.Children.Add(B("חסימה חדשה", NewRule));
        buttons.Children.Add(B("עריכה", EditRule));
        buttons.Children.Add(B("הפעלה / כיבוי", ToggleRule));
        buttons.Children.Add(B("דלג על ההפעלה הקרובה", SkipRule));
        buttons.Children.Add(B("מחיקה", DeleteRule));
        buttons.Children.Add(B("שינוי סיסמה", ChangePassword));
        buttons.Children.Add(B("שעון 12 / 24", () => { _cfg.Clock12 = !_cfg.Clock12; Save(); TickClock(); }));
        buttons.Children.Add(B("בדוק עדכון עכשיו", () => new UpdateDialog(this).ShowDialog()));
        buttons.Children.Add(B("יומן אירועים", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", Paths.LogFile) { UseShellExecute = true })));
        buttons.Children.Add(B("רישיון", LicenseDialog));
        _install = B("התקנת השירות (נדרש כדי שהחסימות יפעלו)", InstallService);
        buttons.Children.Add(_install);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        root.Children.Add(_list);
        Content = _mainContent = root;
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        t.Tick += (_, _) => TickClock();
        t.Start();
        TickClock();
    }

    readonly TextBlock _clock = new() { FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) };

    readonly TextBlock _upd = new() { Foreground = System.Windows.Media.Brushes.Gray };

    void TickClock()
    {
        _clock.Text = ClockText.Now(_cfg.Clock12);
        var st = UpdateStatus.Read();
        _upd.Text = st == null ? "עדכון: עוד לא נבדק מאז שהשירות עלה (הבדיקה האוטומטית כל 6 שעות)"
            : "עדכון: " + st.Message + "  (" + st.AtUtc.ToLocalTime().ToString("HH:mm") + ")";
    }

    void Save() => _store.Save(_cfg);

    void Refresh()
    {
        _shown = _cfg.Rules.ToList();
        _list.Items.Clear();
        var now = DateTime.Now;
        foreach (var r in _shown) _list.Items.Add(Describe(r, now));
        if (_shown.Count == 0) _list.Items.Add("אין חסימות עדיין. לחץ על \"חסימה חדשה\".");
        _status.Text = ServiceText();
        _install.Visibility = _status.Text.StartsWith("השירות פועל") ? Visibility.Collapsed : Visibility.Visible;
        _status.Foreground = _status.Text.StartsWith("השירות פועל") ? System.Windows.Media.Brushes.DarkGreen : System.Windows.Media.Brushes.Firebrick;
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

    static string Describe(BlockRule r, DateTime now)
    {
        var days = r.FromDate != null
            ? "בתאריך " + r.FromDate.Value.ToString("dd/MM/yy") + (r.ToDate != null && r.ToDate.Value.Date != r.FromDate.Value.Date ? " עד " + r.ToDate.Value.ToString("dd/MM/yy") : "")
            : "ימים " + string.Join("", r.Days.OrderBy(d => (int)d).Select(d => DayShort[(int)d]));
        var time = r.StartMinute == r.EndMinute ? "כל היום" : $"{r.StartMinute / 60:00}:{r.StartMinute % 60:00}-{r.EndMinute / 60:00}:{r.EndMinute % 60:00}";
        var strict = r.Strictness switch { Strictness.Soft => "קלה", Strictness.Code => "בינונית", _ => "קשה" };
        var what = string.Join(", ", r.Targets.Select(t => t.Kind switch
        {
            TargetKind.AllNetwork => "כל הרשת", TargetKind.Wifi => "WiFi", TargetKind.Internet => "אינטרנט",
            TargetKind.Websites => "אתרים", TargetKind.Programs => "תוכנות", TargetKind.Browsers => "דפדפנים",
            TargetKind.MediaPlayers => "נגנים", TargetKind.FileTypes => "קבצי מדיה", _ => "הכול חוץ מ..."
        }));
        var active = Schedule.IsActive(r, now) ? "  ◄ פעילה עכשיו" : "";
        if (r.SkipUntil != null && r.SkipUntil > now) active += "  (מדולגת עד " + r.SkipUntil.Value.ToString("dd/MM HH:mm") + ")";
        return $"{(r.Enabled ? "✔" : "✖")}  {r.Name}  |  {days}  {time}  |  חומרה: {strict}  |  {what}{active}";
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
            if (Dialogs.Confirm(this, "החסימה מדולגת עד " + r.SkipUntil.Value.ToString("dd/MM HH:mm") + ".\nלבטל את הדילוג ולהחזיר אותה לפעול?"))
            { r.SkipUntil = null; Save(); Refresh(); }
            return;
        }
        if (!r.Enabled) { Dialogs.Info(this, "החסימה כבויה לגמרי. אין מה לדלג."); return; }
        if (!Guard(r)) return;
        var end = Schedule.NextOccurrenceEnd(r, DateTime.Now);
        if (end == null) { Dialogs.Info(this, "אין הפעלה של החסימה בשבוע הקרוב."); return; }
        r.SkipUntil = end; Save(); Refresh();
        Dialogs.Info(this, "החסימה לא תפעל עד " + end.Value.ToString("dd/MM HH:mm") + ". אחר כך היא חוזרת לפעול לבד, לפי ההגדרות.");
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
