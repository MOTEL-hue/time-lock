using System.IO.Compression;

namespace TimeLock.Service;

/// <summary>
/// עדכון אוטומטי בטוח: מוריד, בודק חתימה ו-hash, מריץ בדיקה עצמית על הגרסה החדשה,
/// ומחליף רק כשאין שום חסימה פעילה. אם משהו נכשל, הגרסה הנוכחית ממשיכה כרגיל.
/// </summary>
public sealed class Updater
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    const long MaxPackage = 150L * 1024 * 1024;

    readonly Log _log;
    DateTime _next = DateTime.UtcNow.AddMinutes(2);
    int _busy;
    string? _stagedDir, _stagedVersion;

    static Updater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("TimeLock-Updater");

    public Updater(Log log) => _log = log;

    public static string InstallDir => AppContext.BaseDirectory;

    /// <summary>ניקוי קבצים ישנים משדרוג קודם.</summary>
    public static void CleanupOld()
    {
        try
        {
            foreach (var f in Directory.GetFiles(InstallDir, "*.old")) { try { File.Delete(f); } catch (Exception) { } }
            var upd = Path.Combine(Paths.Dir, "update");
            if (Directory.Exists(upd)) Directory.Delete(upd, true);
        }
        catch (Exception) { }
    }

    /// <summary>נקרא כל כמה שניות. מחזיר true אם הוחלף והשירות צריך להיכבות ולעלות מחדש.</summary>
    public bool Poll(bool idle)
    {
        if (_stagedDir != null) return idle && Apply();
        var flag = Paths.UpdateFlagFile;
        if (File.Exists(flag))
        {
            try { File.Delete(flag); } catch (Exception) { }
            _next = DateTime.UtcNow;
            _log.Write("התבקשה בדיקת עדכון מהתוכנה");
            if (_stagedDir != null) UpdateStatus.Write("waiting", 100, $"גרסה {_stagedVersion} הורדה ונבדקה. תותקן כשלא תהיה חסימה פעילה.");
        }
        if (DateTime.UtcNow >= _next && Interlocked.CompareExchange(ref _busy, 1, 0) == 0)
        {
            _next = DateTime.UtcNow.AddHours(6);
            _ = Task.Run(async () =>
            {
                try { await CheckAsync(); }
                catch (Exception e)
                {
                    _log.Write("בדיקת עדכון נכשלה: " + e.Message);
                    UpdateStatus.Write("failed", 0, "הבדיקה נכשלה: " + e.Message + ". ננסה שוב בעוד שעה.");
                    _next = DateTime.UtcNow.AddHours(1);
                }
                finally { Volatile.Write(ref _busy, 0); }
            });
        }
        return false;
    }

    async Task CheckAsync()
    {
        UpdateStatus.Write("checking", 0, "בודק באתר אם יש גרסה חדשה...");
        var manifest = await Http.GetByteArrayAsync(UpdateService.ManifestUrl);
        var m = UpdateService.Parse(manifest);
        if (m == null) { _log.Write("עדכון נדחה: פרטי הגרסה לא תקינים"); UpdateStatus.Write("failed", 0, "פרטי הגרסה באתר לא תקינים."); return; }
        if (!UpdateService.IsNewer(m.Version, AppInfo.Version)) { _log.Write($"בדיקת עדכון: הגרסה {AppInfo.Version} עדכנית (באתר: {m.Version})"); UpdateStatus.Write("uptodate", 100, $"הגרסה שלך ({AppInfo.Version}) עדכנית. אין גרסה חדשה."); return; }
        _log.Write($"נמצאה גרסה חדשה {m.Version}, מורידים");
        UpdateStatus.Write("downloading", 0, $"נמצאה גרסה חדשה {m.Version}. מורידים...");

        var dir = Path.Combine(Paths.Dir, "update");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var zip = Path.Combine(dir, "pkg.zip");
        long lastStatus = 0;
        using (var resp = await Http.GetAsync(m.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            if (resp.Content.Headers.ContentLength > MaxPackage) throw new InvalidOperationException("החבילה גדולה מדי");
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(zip);
            var buf = new byte[81920]; long total = 0; int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                total += n;
                if (total > MaxPackage) throw new InvalidOperationException("החבילה גדולה מדי");
                await dst.WriteAsync(buf.AsMemory(0, n));
                var len = resp.Content.Headers.ContentLength ?? 0;
                if (len > 0 && Environment.TickCount64 - lastStatus > 500)
                {
                    lastStatus = Environment.TickCount64;
                    var pct = (int)(total * 100 / len);
                    UpdateStatus.Write("downloading", pct, $"מורידים את גרסה {m.Version}: {pct}%");
                }
            }
        }
        if (!UpdateService.Sha256Matches(zip, m.Sha256)) { _log.Write("עדכון נדחה: hash לא תואם"); UpdateStatus.Write("failed", 0, "הקובץ שהורד לא תקין (בדיקת חתימה נכשלה). לא עודכן."); return; }

        var stage = Path.Combine(dir, "stage");
        ZipFile.ExtractToDirectory(zip, stage);
        var newService = Path.Combine(stage, "TimeLock.Service.exe");
        if (!File.Exists(newService)) { _log.Write("עדכון נדחה: חסר קובץ שירות"); UpdateStatus.Write("failed", 0, "בחבילה חסר קובץ. לא עודכן."); return; }
        // הגרסה החדשה חייבת לעלות ולדווח על הגרסה הנכונה, לפני שמחליפים משהו
        if (Run.Exe(newService, "--selftest", m.Version) != 0) { _log.Write("עדכון נדחה: בדיקה עצמית נכשלה"); UpdateStatus.Write("failed", 0, "בדיקת הגרסה החדשה נכשלה. נשארים עם הגרסה הנוכחית."); return; }

        _stagedDir = stage; _stagedVersion = m.Version;
        _log.Write($"גרסה {m.Version} הורדה ונבדקה, תוחלף כשלא תהיה חסימה פעילה");
        UpdateStatus.Write("waiting", 100, $"גרסה {m.Version} הורדה ונבדקה. תותקן כשלא תהיה חסימה פעילה.");
    }

    bool Apply()
    {
        var swapped = new List<string>();
        try
        {
            foreach (var name in new[] { "TimeLock.Service.exe", "TimeLock.exe" })
            {
                var neu = Path.Combine(_stagedDir!, name);
                if (!File.Exists(neu)) continue;
                var cur = Path.Combine(InstallDir, name);
                var old = cur + ".old";
                if (File.Exists(old)) File.Delete(old);
                // קובץ שרץ אפשר לשנות לו שם אבל לא לדרוס אותו
                if (File.Exists(cur)) File.Move(cur, old);
                swapped.Add(name);
                File.Copy(neu, cur, true);
            }
        }
        catch (Exception e)
        {
            _log.Write("החלפת הגרסה נכשלה, חוזרים לגרסה הקודמת: " + e.Message);
            foreach (var name in swapped)
            {
                var cur = Path.Combine(InstallDir, name);
                try { if (File.Exists(cur + ".old")) File.Move(cur + ".old", cur, true); } catch (Exception) { }
            }
            _stagedDir = null;
            _next = DateTime.UtcNow.AddHours(6);
            return false;
        }
        _log.Write($"הגרסה הוחלפה ל-{_stagedVersion}, השירות עולה מחדש");
        UpdateStatus.Write("applying", 100, $"גרסה {_stagedVersion} הותקנה. סגרי את התוכנה ופתחי אותה שוב.");
        // גיבוי למקרה שהגדרות ההפעלה מחדש של Windows לא קיימות
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",
                "/c timeout /t 8 /nobreak >nul & sc start " + Installer.ServiceName)
            { CreateNoWindow = true, UseShellExecute = false });
        }
        catch (Exception) { }
        return true;
    }
}
