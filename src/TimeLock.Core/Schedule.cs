namespace TimeLock;

public static class Schedule
{
    static bool DayOk(BlockRule r, DateTime date)
    {
        if (r.FromDate != null)
        {
            var from = r.FromDate.Value.Date;
            var to = (r.ToDate ?? r.FromDate).Value.Date;
            return date.Date >= from && date.Date <= to;
        }
        return r.Days.Contains(date.DayOfWeek);
    }

    public static bool IsActive(BlockRule r, DateTime now) =>
        Raw(r, now) && !(r.SkipUntil != null && now < r.SkipUntil);

    /// <summary>סוף ההפעלה הקרובה (או הנוכחית) של החסימה, לפי ההגדרות ובלי להתחשב בדילוג שכבר קיים. null אם אין הפעלה בשבוע הקרוב.</summary>
    public static DateTime? NextOccurrenceEnd(BlockRule r, DateTime now)
    {
        var t = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0);
        if (r.SkipUntil != null && r.SkipUntil > t) t = new DateTime(r.SkipUntil.Value.Year, r.SkipUntil.Value.Month, r.SkipUntil.Value.Day, r.SkipUntil.Value.Hour, r.SkipUntil.Value.Minute, 0);
        bool started = false;
        for (int i = 0; i < 9 * 24 * 60; i++, t = t.AddMinutes(1))
        {
            var on = Raw(r, t);
            if (!started) { if (on) started = true; }
            else if (!on) return t;
        }
        return null;
    }

    static bool Raw(BlockRule r, DateTime now)
    {
        if (!r.Enabled || (r.FromDate == null && r.Days.Count == 0)) return false;
        int m = now.Hour * 60 + now.Minute;
        if (r.StartMinute == r.EndMinute) return DayOk(r, now);
        if (r.StartMinute < r.EndMinute) return DayOk(r, now) && m >= r.StartMinute && m < r.EndMinute;
        // חוצה חצות: אחרי ההתחלה שייך ליום ההתחלה, לפני הסוף שייך ליום שלפניו
        if (m >= r.StartMinute) return DayOk(r, now);
        if (m < r.EndMinute) return DayOk(r, now.AddDays(-1));
        return false;
    }

    /// <summary>הזמן שנשאר עד סוף החסימה הפעילה.</summary>
    public static TimeSpan Remaining(BlockRule r, DateTime now)
    {
        if (r.StartMinute == r.EndMinute) return now.Date.AddDays(1) - now;
        var end = now.Date.AddMinutes(r.EndMinute);
        if (end <= now) end = end.AddDays(1);
        return end - now;
    }
}
