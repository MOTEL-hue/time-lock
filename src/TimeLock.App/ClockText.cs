using System.Globalization;

namespace TimeLock.App;

static class ClockText
{
    public static string Now(bool twelveHour)
    {
        var n = DateTime.Now;
        // העברי קודם (העיקרי) והלועזי בסוגריים
        return "עכשיו במחשב: " + n.ToString("dddd", new CultureInfo("he-IL")) + ", " + HebDate.Both(n, "dd/MM/yyyy") + "  " +
            (twelveHour ? n.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture) : n.ToString("HH:mm:ss"));
    }
}
