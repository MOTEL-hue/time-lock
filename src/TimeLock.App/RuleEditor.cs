using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TimeLock.App;

/// <summary>עריכת חסימה אחת. מוצגת בתוך החלון הראשי ולא בחלון נפרד.</summary>
public sealed class RuleEditor : UserControl
{
    static readonly (DayOfWeek Day, string Name)[] DayNames =
    {
        (DayOfWeek.Sunday, "ראשון"), (DayOfWeek.Monday, "שני"), (DayOfWeek.Tuesday, "שלישי"),
        (DayOfWeek.Wednesday, "רביעי"), (DayOfWeek.Thursday, "חמישי"), (DayOfWeek.Friday, "שישי"),
        (DayOfWeek.Saturday, "שבת")
    };

    readonly Guid _id;
    readonly TextBox _name = new(), _start = new() { Width = 70 }, _end = new() { Width = 70 };
    readonly ComboBox _startAp = new() { Width = 60, ItemsSource = new[] { "AM", "PM" } }, _endAp = new() { Width = 60, ItemsSource = new[] { "AM", "PM" } };
    readonly List<(DayOfWeek Day, CheckBox Box)> _days = new();
    readonly TextBlock _clockLine = new() { FontWeight = FontWeights.Bold };
    readonly RadioButton _modeDays = new() { Content = "בימים קבועים בשבוע", IsChecked = true, Margin = new Thickness(0, 0, 16, 0) };
    readonly RadioButton _modeDates = new() { Content = "בתאריכים מסוימים (חד פעמי)" };
    readonly DatePicker _from = new() { Width = 130 };
    readonly DatePicker _to = new() { Width = 130 };
    StackPanel _datesPanel = null!;
    readonly ComboBox _strict = new();
    readonly CheckBox _local = new() { Content = "להשאיר רשת מקומית ומדפסת פתוחות (בחסימת אינטרנט)", IsChecked = true };
    readonly CheckBox _all = new() { Content = "כיבוי כל כרטיסי הרשת (גם רשת מקומית)" };
    readonly CheckBox _wifi = new() { Content = "כיבוי ה-WiFi בלבד" };
    readonly CheckBox _net = new() { Content = "חסימת אינטרנט" };
    readonly CheckBox _browsers = new() { Content = "כל הדפדפנים" };
    readonly CheckBox _players = new() { Content = "נגני מדיה (וידאו ומוזיקה)" };
    readonly CheckBox _video = new() { Content = "פתיחת קבצי וידאו מכל סוג" };
    readonly CheckBox _audio = new() { Content = "פתיחת קבצי שמע מכל סוג" };
    readonly TextBox _sites = new() { AcceptsReturn = true, Height = 54, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBox _search = new();
    readonly StackPanel _appsPanel = new();
    readonly HashSet<string> _checked = new(StringComparer.OrdinalIgnoreCase);
    readonly RadioButton _modeBlock = new() { Content = "חסום את התוכנות שאסמן", IsChecked = true, GroupName = "mode" };
    readonly RadioButton _modeExcept = new() { Content = "הכול חסום חוץ מהתוכנות שאסמן (רק הן יישארו פתוחות)", GroupName = "mode" };
    readonly TextBox _extra = new();
    readonly AppConfig _cfg;
    readonly Action _save;

    readonly Window _win;
    public BlockRule? Result { get; private set; }
    public event Action<BlockRule>? Saved;
    public event Action? Cancelled;

    public RuleEditor(Window owner, BlockRule? existing, AppConfig cfg, Action save)
    {
        _cfg = cfg; _save = save;
        _win = owner;
        _id = existing?.Id ?? Guid.NewGuid();

        Background = Theme.Bg;
        var root = new StackPanel { Margin = new Thickness(20, 14, 20, 14) };
        void Add(UIElement e, double top = 6) { if (e is FrameworkElement f) f.Margin = new Thickness(0, top, 0, 0); root.Children.Add(e); }
        TextBlock Label(string t) => new() { Text = t, FontWeight = FontWeights.SemiBold, Foreground = Theme.Navy };

        Add(new TextBlock { Text = existing == null ? "חסימה חדשה" : "עריכת חסימה", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Theme.Navy }, 0);
        _clockLine.Text = ClockText.Now(cfg.Clock12);
        var ct = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        ct.Tick += (_, _) => _clockLine.Text = ClockText.Now(cfg.Clock12);
        ct.Start(); Unloaded += (_, _) => ct.Stop();
        var clockRow = new StackPanel { Orientation = Orientation.Horizontal };
        var toggle = new Button { Content = "שעון 12 / 24", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(12, 0, 0, 0) };
        toggle.Click += (_, _) =>
        {
            bool ok = ReadTime(_start, _startAp, out var s0) & ReadTime(_end, _endAp, out var e0);
            cfg.Clock12 = !cfg.Clock12; save(); _clockLine.Text = ClockText.Now(cfg.Clock12);
            if (ok) ShowTimes(s0, e0); else SyncAp();
        };
        clockRow.Children.Add(_clockLine); clockRow.Children.Add(toggle);
        Add(clockRow, 0);
        Add(Label("שם החסימה"), 10); Add(_name, 2);
        Add(Label("מתי"), 10);
        var modes = new StackPanel { Orientation = Orientation.Horizontal };
        modes.Children.Add(_modeDays); modes.Children.Add(_modeDates);
        Add(modes, 2);
        var dates = new StackPanel { Orientation = Orientation.Horizontal };
        dates.Children.Add(new TextBlock { Text = "מתאריך ", VerticalAlignment = VerticalAlignment.Center });
        dates.Children.Add(_from);
        dates.Children.Add(HebLabel(_from));
        dates.Children.Add(new TextBlock { Text = "  עד תאריך ", VerticalAlignment = VerticalAlignment.Center });
        dates.Children.Add(_to);
        dates.Children.Add(HebLabel(_to));
        dates.Children.Add(new TextBlock { Text = "  (בלי \"עד\": יום אחד)", VerticalAlignment = VerticalAlignment.Center, Foreground = System.Windows.Media.Brushes.Gray });
        _datesPanel = dates;
        Add(dates, 4);
        Add(Label("ימים"), 10);
        var days = new WrapPanel();
        foreach (var (d, n) in DayNames)
        {
            var cb = new CheckBox { Content = n, Margin = new Thickness(0, 0, 12, 0) };
            _days.Add((d, cb)); days.Children.Add(cb);
        }
        Add(days, 2);
        void Mode() { bool d = _modeDates.IsChecked == true; _datesPanel.IsEnabled = d; days.IsEnabled = !d; }
        _modeDays.Checked += (_, _) => Mode(); _modeDates.Checked += (_, _) => Mode();
        Loaded += (_, _) => Mode();
        Add(Label("שעות (למשל 10:00 עד 12:00). אם ההתחלה והסוף זהות: כל היום"), 10);
        var times = new StackPanel { Orientation = Orientation.Horizontal };
        times.Children.Add(new TextBlock { Text = "מ-", VerticalAlignment = VerticalAlignment.Center });
        times.Children.Add(_start); times.Children.Add(_startAp);
        times.Children.Add(new TextBlock { Text = "  עד  ", VerticalAlignment = VerticalAlignment.Center });
        times.Children.Add(_end); times.Children.Add(_endAp);
        Add(times, 2);
        Add(Label("חומרה"), 10);
        _strict.Items.Add("קלה: אפשר לבטל עם הסיסמה");
        _strict.Items.Add("בינונית: אפשר לבטל רק עם קוד החירום");
        _strict.Items.Add("קשה: אי אפשר לבטל עד סוף השעות");
        _strict.SelectedIndex = 0;
        Add(_strict, 2);
        Add(Label("מה לחסום"), 10);
        foreach (var c in new UIElement[] { _all, _wifi, _net, _local, _browsers, _players, _video, _audio }) Add(c, 3);
        Add(new TextBlock { Text = "אתרים לחסימה (אחד בכל שורה, למשל facebook.com)" }, 8); Add(_sites, 2);
        Add(Label("תוכנות במחשב"), 12);
        Add(_modeBlock, 3); Add(_modeExcept, 3);
        var tools = new DockPanel();
        var rescan = new Button { Content = "סריקה מחדש של המחשב", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(8, 0, 0, 0) };
        rescan.Click += (_, _) => Rescan();
        DockPanel.SetDock(rescan, Dock.Left);
        tools.Children.Add(rescan);
        _search.ToolTip = "חיפוש בשם התוכנה";
        _search.TextChanged += (_, _) => FillList();
        tools.Children.Add(_search);
        Add(tools, 4);
        Add(new TextBlock { Text = "סמן את התוכנות. אפשר לשנות שם של תוכנה בכפתור \"שינוי שם\".", Foreground = System.Windows.Media.Brushes.Gray }, 2);
        var box = new ScrollViewer { Height = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _appsPanel,
            BorderBrush = System.Windows.Media.Brushes.LightGray, BorderThickness = new Thickness(1) };
        Add(box, 4);
        Add(new TextBlock { Text = "תוכנות נוספות שאינן ברשימה (שמות קבצים, מופרדים בפסיק)" }, 8); Add(_extra, 2);

        var ok = new Button { Content = "שמירה", IsDefault = true, Padding = new Thickness(28, 6, 28, 6), Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => Save();
        var cancel = new Button { Content = "ביטול", IsCancel = true, Padding = new Thickness(20, 6, 20, 6) };
        cancel.Click += (_, _) => Cancelled?.Invoke();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 8, 14, 10) };
        bar.Children.Add(ok); bar.Children.Add(cancel);
        var dock = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom);
        dock.Children.Add(bar);
        dock.Children.Add(new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dock;

        Loaded += (_, _) =>
        {
            if (_cfg.Apps.Count == 0) Rescan(); else FillList();
        };
        Load(existing);
    }

    void SyncAp() { _startAp.Visibility = _endAp.Visibility = _cfg.Clock12 ? Visibility.Visible : Visibility.Collapsed; }

    string Fmt(int minute) => _cfg.Clock12 ? $"{(minute / 60 % 12 == 0 ? 12 : minute / 60 % 12)}:{minute % 60:00}" : T(minute);

    void ShowTimes(int s, int e)
    {
        _start.Text = Fmt(s); _end.Text = Fmt(e);
        _startAp.SelectedIndex = s / 60 >= 12 ? 1 : 0; _endAp.SelectedIndex = e / 60 >= 12 ? 1 : 0;
        SyncAp();
    }

    bool ReadTime(TextBox t, ComboBox ap, out int minute)
    {
        if (!_cfg.Clock12) return ParseTime(t.Text, out minute);
        minute = 0;
        var p = t.Text.Trim().Split(':');
        if (p.Length != 2 || !int.TryParse(p[0], out var h) || !int.TryParse(p[1], out var m)) return false;
        if (h is < 1 or > 12 || m is < 0 or > 59) return false;
        minute = (h % 12 + (ap.SelectedIndex == 1 ? 12 : 0)) * 60 + m;
        return true;
    }

    static string T(int minute) => $"{minute / 60:00}:{minute % 60:00}";

    static bool ParseTime(string s, out int minute)
    {
        minute = 0;
        var p = s.Trim().Split(':');
        if (p.Length != 2 || !int.TryParse(p[0], out var h) || !int.TryParse(p[1], out var m)) return false;
        if (h is < 0 or > 23 || m is < 0 or > 59) return false;
        minute = h * 60 + m;
        return true;
    }

    static List<string> Split(string s) =>
        s.Split(new[] { '\n', '\r', ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    void Load(BlockRule? r)
    {
        if (r == null)
        {
            _name.Text = "שעות עבודה"; ShowTimes(10 * 60, 12 * 60);
            foreach (var (d, b) in _days) b.IsChecked = d != DayOfWeek.Friday && d != DayOfWeek.Saturday;
            return;
        }
        _name.Text = r.Name; ShowTimes(r.StartMinute, r.EndMinute);
        foreach (var (d, b) in _days) b.IsChecked = r.Days.Contains(d);
        if (r.FromDate != null) { _modeDates.IsChecked = true; _from.SelectedDate = r.FromDate; _to.SelectedDate = r.ToDate; }
        _strict.SelectedIndex = (int)r.Strictness;
        _local.IsChecked = r.AllowLocalNetwork;
        foreach (var t in r.Targets)
        {
            switch (t.Kind)
            {
                case TargetKind.AllNetwork: _all.IsChecked = true; break;
                case TargetKind.Wifi: _wifi.IsChecked = true; break;
                case TargetKind.Internet: _net.IsChecked = true; break;
                case TargetKind.Browsers: _browsers.IsChecked = true; break;
                case TargetKind.MediaPlayers: _players.IsChecked = true; break;
                case TargetKind.FileTypes:
                    if (t.Values.Contains("@video")) _video.IsChecked = true;
                    if (t.Values.Contains("@audio")) _audio.IsChecked = true;
                    break;
                case TargetKind.Websites: _sites.Text = string.Join(Environment.NewLine, t.Values); break;
                case TargetKind.Programs:
                    foreach (var v in t.Values) Check(v);
                    break;
                case TargetKind.AllExcept:
                    _modeExcept.IsChecked = true;
                    foreach (var v in t.Values)
                        foreach (var exe in Catalog.ExpandCategory(v)) Check(exe);
                    break;
            }
        }
    }

    void Check(string exe)
    {
        var n = Catalog.NormalizeProcess(exe);
        if (n == null) return;
        _checked.Add(n);
        if (!_cfg.Apps.Any(a => a.Exe.Equals(n, StringComparison.OrdinalIgnoreCase)))
            _cfg.Apps.Add(new KnownApp { Exe = n, Name = n });
    }

    void Rescan()
    {
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            _cfg.Apps = KnownApps.Merge(_cfg.Apps, AppScanner.Scan());
            try { _save(); } catch (Exception) { /* נשמר בשמירת החסימה */ }
        }
        finally { Mouse.OverrideCursor = null; }
        FillList();
    }

    void FillList()
    {
        _appsPanel.Children.Clear();
        var q = _search.Text.Trim();
        foreach (var app in _cfg.Apps
                     .Where(a => q.Length == 0 || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                 a.Exe.Contains(q, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList())
        {
            var a = app;
            var row = new DockPanel { Margin = new Thickness(4, 2, 4, 2) };
            var rename = new Button { Content = "שינוי שם", Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(8, 0, 0, 0) };
            DockPanel.SetDock(rename, Dock.Left);
            var cb = new CheckBox { Content = $"{a.Name}  ({a.Exe})", IsChecked = _checked.Contains(a.Exe) };
            cb.Checked += (_, _) => _checked.Add(a.Exe);
            cb.Unchecked += (_, _) => _checked.Remove(a.Exe);
            rename.Click += (_, _) =>
            {
                var name = Dialogs.Ask(_win, "שינוי שם", "שם חדש לתוכנה:", secret: false, initial: a.Name);
                if (string.IsNullOrWhiteSpace(name)) return;
                a.Name = name.Trim();
                try { _save(); } catch (Exception) { }
                FillList();
            };
            row.Children.Add(rename);
            row.Children.Add(cb);
            _appsPanel.Children.Add(row);
        }
    }

    void Save()
    {
        if (!ReadTime(_start, _startAp, out var s) | !ReadTime(_end, _endAp, out var e))
        { Dialogs.Error(_win, _cfg.Clock12 ? "השעות צריכות להיכתב כך: 3:54 ולבחור AM או PM." : "השעות צריכות להיכתב כך: 10:00"); return; }
        var days = _days.Where(d => d.Box.IsChecked == true).Select(d => d.Day).ToList();
        bool byDate = _modeDates.IsChecked == true;
        if (byDate)
        {
            if (_from.SelectedDate == null) { Dialogs.Error(_win, "צריך לבחור תאריך התחלה."); return; }
            if (_to.SelectedDate != null && _to.SelectedDate < _from.SelectedDate) { Dialogs.Error(_win, "תאריך הסיום לפני תאריך ההתחלה."); return; }
        }
        else if (days.Count == 0) { Dialogs.Error(_win, "צריך לבחור לפחות יום אחד."); return; }

        var r = new BlockRule
        {
            Id = _id, Name = string.IsNullOrWhiteSpace(_name.Text) ? "חסימה" : _name.Text.Trim(),
            Days = byDate ? new() : days, FromDate = byDate ? _from.SelectedDate!.Value.Date : null, ToDate = byDate ? _to.SelectedDate?.Date : null, StartMinute = s, EndMinute = e, Strictness = (Strictness)_strict.SelectedIndex,
            AllowLocalNetwork = _local.IsChecked == true
        };
        void T1(CheckBox c, TargetKind k) { if (c.IsChecked == true) r.Targets.Add(new Target { Kind = k }); }
        T1(_all, TargetKind.AllNetwork); T1(_wifi, TargetKind.Wifi); T1(_net, TargetKind.Internet);
        T1(_browsers, TargetKind.Browsers); T1(_players, TargetKind.MediaPlayers);
        var types = new List<string>();
        if (_video.IsChecked == true) types.Add("@video");
        if (_audio.IsChecked == true) types.Add("@audio");
        if (types.Count > 0) r.Targets.Add(new Target { Kind = TargetKind.FileTypes, Values = types });

        var sites = Split(_sites.Text);
        var bad = sites.Where(x => Catalog.NormalizeSite(x) == null).ToList();
        if (bad.Count > 0) { Dialogs.Error(_win, "כתובת אתר לא תקינה: " + bad[0]); return; }
        if (sites.Count > 0) r.Targets.Add(new Target { Kind = TargetKind.Websites, Values = sites });
        var exes = new HashSet<string>(_checked, StringComparer.OrdinalIgnoreCase);
        foreach (var x in Split(_extra.Text))
        {
            var n = Catalog.NormalizeProcess(x);
            if (n != null) exes.Add(n);
        }
        if (_modeExcept.IsChecked == true)
        {
            if (exes.Count == 0) { Dialogs.Error(_win, "במצב \"הכול חסום חוץ מ...\" צריך לסמן לפחות תוכנה אחת מותרת."); return; }
            r.Targets.Add(new Target { Kind = TargetKind.AllExcept, Values = exes.OrderBy(x => x).ToList() });
        }
        else if (exes.Count > 0)
            r.Targets.Add(new Target { Kind = TargetKind.Programs, Values = exes.OrderBy(x => x).ToList() });
        if (r.Targets.Count == 0) { Dialogs.Error(_win, "צריך לבחור לפחות דבר אחד לחסום."); return; }

        if (r.Strictness == Strictness.Hard &&
            !Dialogs.Confirm(_win, "חסימה קשה לא ניתנת לביטול עד סוף השעות, גם לא על ידך. להמשיך?")) return;
        Result = r;
        Saved?.Invoke(r);
    }

    /// <summary>התאריך העברי ליד בורר התאריך, מתעדכן כשבוחרים.</summary>
    static TextBlock HebLabel(DatePicker picker)
    {
        var t = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 0) };
        void Sync() => t.Text = picker.SelectedDate is DateTime d ? HebDate.Format(d) : "";
        picker.SelectedDateChanged += (_, _) => Sync();
        Sync();
        return t;
    }
}
