using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TimeLock.App;

/// <summary>סורק את המחשב ומחזיר תוכנות: מתפריט התחל, ממה שמותקן, ומחלונות פתוחים עכשיו.</summary>
public static class AppScanner
{
    static readonly string[] Noise = { "uninstall", "unins0", "setup", "installer", "updater", "crashpad", "redist", "vc_redist", "helper" };

    public static List<KnownApp> Scan()
    {
        var found = new Dictionary<string, KnownApp>(StringComparer.OrdinalIgnoreCase);

        void Add(string? name, string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            path = path.Trim().Trim('"');
            var comma = path.IndexOf(".exe,", StringComparison.OrdinalIgnoreCase);
            if (comma >= 0) path = path[..(comma + 4)];
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
            var exe = Catalog.NormalizeProcess(Path.GetFileName(path));
            if (exe == null || Catalog.Protected.Contains(exe)) return;
            if (Noise.Any(n => exe.Contains(n, StringComparison.OrdinalIgnoreCase))) return;
            if (string.IsNullOrWhiteSpace(name)) name = exe;
            found.TryAdd(exe, new KnownApp { Exe = exe, Name = name.Trim(), Path = path });
        }

        try { ScanStartMenu(Add); } catch (Exception) { }
        try { ScanRegistry(Add); } catch (Exception) { }
        try { ScanRunning(Add); } catch (Exception) { }
        return found.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static void ScanStartMenu(Action<string?, string?> add)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) return;
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            foreach (var root in new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs)
            })
            {
                if (!Directory.Exists(root)) continue;
                foreach (var lnk in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    try
                    {
                        dynamic sc = shell.CreateShortcut(lnk);
                        string target = sc.TargetPath;
                        add(Path.GetFileNameWithoutExtension(lnk), target);
                    }
                    catch (Exception) { }
                }
            }
        }
        finally { Marshal.ReleaseComObject(shell); }
    }

    static void ScanRegistry(Action<string?, string?> add)
    {
        var places = new (RegistryKey Hive, string Sub)[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };
        foreach (var (hive, sub) in places)
        {
            using var key = hive.OpenSubKey(sub);
            if (key == null) continue;
            foreach (var name in key.GetSubKeyNames())
            {
                try
                {
                    using var k = key.OpenSubKey(name);
                    add(k?.GetValue("DisplayName") as string, k?.GetValue("DisplayIcon") as string);
                }
                catch (Exception) { }
            }
        }
    }

    static void ScanRunning(Action<string?, string?> add)
    {
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero || p.SessionId == 0) continue;
                var module = p.MainModule;
                var desc = module?.FileVersionInfo.FileDescription;
                add(string.IsNullOrWhiteSpace(desc) ? p.ProcessName : desc, module?.FileName);
            }
            catch (Exception) { }
            finally { p.Dispose(); }
        }
    }
}
