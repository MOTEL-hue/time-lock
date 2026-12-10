using System.Globalization;

namespace TimeLock.App;

static class ClockText
{
    public static string Now(bool twelveHour)
    {
        var n = DateTime.Now;
        return "עכשיו במחשב: " + n.ToString("dddd, dd/MM/yyyy", new CultureInfo("he-IL")) + "  " +
            (twelveHour ? n.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture) : n.ToString("HH:mm:ss"));
    }
}
