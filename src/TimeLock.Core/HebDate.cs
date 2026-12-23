using System.Globalization;

namespace TimeLock;

/// <summary>התאריך העברי ("י״ג טבת תשפ״ז"), כדי שבכל תאריך בתוכנה יופיע העברי קודם והלועזי לידו.
/// מחושב בלי תלות בהגדרות השפה של המחשב.</summary>
public static class HebDate
{
    static readonly HebrewCalendar Cal = new();
    static readonly string[] Months = { "תשרי", "חשון", "כסלו", "טבת", "שבט", "אדר", "ניסן", "אייר", "סיון", "תמוז", "אב", "אלול" };
    static readonly string[] LeapMonths = { "תשרי", "חשון", "כסלו", "טבת", "שבט", "אדר א׳", "אדר ב׳", "ניסן", "אייר", "סיון", "תמוז", "אב", "אלול" };
    static readonly string[] Ones = { "", "א", "ב", "ג", "ד", "ה", "ו", "ז", "ח", "ט" };
    static readonly string[] Tens = { "", "י", "כ", "ל", "מ", "נ", "ס", "ע", "פ", "צ" };
    static readonly string[] Hundreds = { "", "ק", "ר", "ש", "ת", "תק", "תר", "תש", "תת", "תתק" };

    public static string Gematria(int n)
    {
        n %= 1000;
        int rest = n % 100;
        var s = Hundreds[n / 100] + (rest == 15 ? "טו" : rest == 16 ? "טז" : Tens[rest / 10] + Ones[rest % 10]);
        return s.Length == 1 ? s + "׳" : s[..^1] + "״" + s[^1];
    }

    /// <summary>"י״ג טבת תשפ״ז", או בלי השנה ("י״ג טבת") לתאריך קצר.</summary>
    public static string Format(DateTime date, bool withYear = true)
    {
        int y = Cal.GetYear(date), m = Cal.GetMonth(date), d = Cal.GetDayOfMonth(date);
        var month = (Cal.IsLeapYear(y) ? LeapMonths : Months)[m - 1];
        return Gematria(d) + " " + month + (withYear ? " " + Gematria(y) : "");
    }

    /// <summary>העברי קודם והלועזי בסוגריים: "י״ג טבת תשפ״ז (23/12/2026)".</summary>
    public static string Both(DateTime date, string gregorianFormat, bool withYear = true) =>
        Format(date, withYear) + " (" + date.ToString(gregorianFormat, CultureInfo.InvariantCulture) + ")";
}
