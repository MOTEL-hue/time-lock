using Xunit;
namespace TimeLock.Tests;

public class HebDateTests
{
    [Fact]
    public void FormatsLikeTheSite()
    {
        Assert.Equal("י״ג טבת תשפ״ז", HebDate.Format(new DateTime(2026, 12, 23)));
        Assert.Equal("כ״ב אדר א׳ תשפ״ז", HebDate.Format(new DateTime(2027, 3, 1)));
        Assert.Equal("ט״ו טבת", HebDate.Format(new DateTime(2026, 12, 25), withYear: false));
    }

    [Fact]
    public void HebrewFirstThenGregorian()
    {
        Assert.Equal("י״ג טבת תשפ״ז (23/12/2026)", HebDate.Both(new DateTime(2026, 12, 23), "dd/MM/yyyy"));
        Assert.Equal("ה׳", HebDate.Gematria(5));
        Assert.Equal("ט״ז", HebDate.Gematria(16));
    }
}
