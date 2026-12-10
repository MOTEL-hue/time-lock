namespace TimeLock;

public static class KnownApps
{
    /// <summary>
    /// מוסיף תוכנות חדשות מהסריקה. תוכנה שכבר ברשימה נשארת כמו שהיא, כולל שם שערכו, ולעולם לא נמחקת.
    /// </summary>
    public static List<KnownApp> Merge(IEnumerable<KnownApp> existing, IEnumerable<KnownApp> scanned)
    {
        var map = new Dictionary<string, KnownApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in existing)
            if (!string.IsNullOrWhiteSpace(a.Exe)) map.TryAdd(a.Exe, a);
        foreach (var s in scanned)
        {
            if (string.IsNullOrWhiteSpace(s.Exe)) continue;
            if (!map.TryGetValue(s.Exe, out var cur)) map[s.Exe] = s;
            else if (string.IsNullOrEmpty(cur.Path)) cur.Path = s.Path;
        }
        // שם באנגלית מוחלף בעברי כשיש לו תרגום. שם שכבר בעברית (כולל שם שערכת בעצמך) לא נוגעים בו.
        foreach (var a in map.Values)
            if (!HebrewNames.HasHebrew(a.Name) && HebrewNames.For(a.Exe) is { } he) a.Name = he;
        return map.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}
