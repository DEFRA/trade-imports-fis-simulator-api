using TradeImportsFisSimulatorApi.IuuNotifications.Services;

namespace TradeImportsFisSimulatorApi.Test.IuuNotifications.Services;

public class IuuReferenceGeneratorTest
{
    private const string AcceptanceCriteriaPattern = "^GBN-FIS-[0-9]{2}-[0-9A-HJKMNP-TV-Z]{6}$";

    private static readonly DateTimeOffset In2026 = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Next_WhenNoReference_ShouldReturnFirstOfYear()
    {
        Assert.Equal("GBN-FIS-26-000001", IuuReferenceGenerator.Next(null, In2026));
    }

    [Theory]
    [InlineData("GBN-FIS-26-000001", "GBN-FIS-26-000002")]
    [InlineData("GBN-FIS-26-000009", "GBN-FIS-26-00000A")]
    [InlineData("GBN-FIS-26-00000H", "GBN-FIS-26-00000J")]
    [InlineData("GBN-FIS-26-00000K", "GBN-FIS-26-00000M")]
    [InlineData("GBN-FIS-26-00000N", "GBN-FIS-26-00000P")]
    [InlineData("GBN-FIS-26-00000T", "GBN-FIS-26-00000V")]
    [InlineData("GBN-FIS-26-00000Z", "GBN-FIS-26-000010")]
    [InlineData("GBN-FIS-26-0ZZZZZ", "GBN-FIS-26-100000")]
    public void Next_ShouldIncrementSequenceInCrockfordBase32(string last, string expected)
    {
        Assert.Equal(expected, IuuReferenceGenerator.Next(last, In2026));
    }

    [Fact]
    public void Next_WhenLastReferenceFromAnotherYear_ShouldStartYearAgain()
    {
        Assert.Equal("GBN-FIS-26-000001", IuuReferenceGenerator.Next("GBN-FIS-25-00ABCD", In2026));
    }

    [Theory]
    [InlineData("IUU.GB.2026.0000041")]
    [InlineData("1")]
    public void Next_WhenLastReferenceNotInFisFormat_ShouldReturnFirstOfYear(string last)
    {
        Assert.Equal("GBN-FIS-26-000001", IuuReferenceGenerator.Next(last, In2026));
    }

    [Fact]
    public void Next_WhenYearRunsOut_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() => IuuReferenceGenerator.Next("GBN-FIS-26-ZZZZZZ", In2026));
    }

    [Fact]
    public void Next_ShouldUseTwoDigitUtcYear()
    {
        var newYearInUtc = new DateTimeOffset(2027, 1, 1, 0, 30, 0, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(-5));

        Assert.Equal("GBN-FIS-27-000001", IuuReferenceGenerator.Next("GBN-FIS-26-000005", newYearInUtc));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("GBN-FIS-26-000001")]
    [InlineData("GBN-FIS-26-00000Z")]
    [InlineData("GBN-FIS-26-0ZZZZZ")]
    public void Next_ShouldMatchAcceptanceCriteriaFormat(string? last)
    {
        Assert.Matches(AcceptanceCriteriaPattern, IuuReferenceGenerator.Next(last, In2026));
    }

    [Fact]
    public void Pattern_ShouldBeAcceptanceCriteriaFormat()
    {
        Assert.Equal(AcceptanceCriteriaPattern, IuuReferenceGenerator.Pattern);
    }

    [Theory]
    [InlineData("GBN-FIS-26-000001", true)]
    [InlineData("GBN-FIS-00-ABCDEF", true)]
    [InlineData("GBN-FIS-99-ZZZZZZ", true)]
    [InlineData("GBN-FIS-26-00000I", false)]
    [InlineData("GBN-FIS-26-00000L", false)]
    [InlineData("GBN-FIS-26-00000O", false)]
    [InlineData("GBN-FIS-26-00000U", false)]
    [InlineData("GBN-FIS-26-00000a", false)]
    [InlineData("GBN-FIS-2026-000001", false)]
    [InlineData("GBN-FIS-26-0000001", false)]
    [InlineData("GBN-FIS-26-00001", false)]
    [InlineData("gbn-fis-26-000001", false)]
    [InlineData(" GBN-FIS-26-000001", false)]
    [InlineData("GBN-FIS-26-000001\n", false)]
    [InlineData("IUU.GB.2026.0000001", false)]
    [InlineData("", false)]
    public void IsValid_ShouldMatchFisFormat(string reference, bool expected)
    {
        Assert.Equal(expected, IuuReferenceGenerator.IsValid(reference));
    }

    [Theory]
    [InlineData("GBN-FIS-26-000001", 26, 1)]
    [InlineData("GBN-FIS-26-00001A", 26, 42)]
    [InlineData("GBN-FIS-07-000100", 7, 1024)]
    [InlineData("GBN-FIS-99-ZZZZZZ", 99, IuuReferenceGenerator.MaxSequence)]
    public void TryParse_ShouldReadYearAndSequence(string reference, int expectedYear, long expectedSequence)
    {
        Assert.True(IuuReferenceGenerator.TryParse(reference, out var year, out var sequence));
        Assert.Equal(expectedYear, year);
        Assert.Equal(expectedSequence, sequence);
    }

    [Theory]
    [InlineData("IUU.GB.2026.0000041")]
    [InlineData("GBN-FIS-26-00000I")]
    public void TryParse_WhenNotInFisFormat_ShouldReturnFalse(string reference)
    {
        Assert.False(IuuReferenceGenerator.TryParse(reference, out var year, out var sequence));
        Assert.Equal(0, year);
        Assert.Equal(0, sequence);
    }

    [Theory]
    [InlineData(26, 1, "GBN-FIS-26-000001")]
    [InlineData(26, 42, "GBN-FIS-26-00001A")]
    [InlineData(7, 1024, "GBN-FIS-07-000100")]
    public void ToReference_ShouldFormatYearAndSequence(int year, long sequence, string expected)
    {
        Assert.Equal(expected, IuuReferenceGenerator.ToReference(year, sequence));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(100, 1)]
    [InlineData(26, -1)]
    [InlineData(26, IuuReferenceGenerator.MaxSequence + 1)]
    public void ToReference_WhenOutOfRange_ShouldThrow(int year, long sequence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IuuReferenceGenerator.ToReference(year, sequence));
    }
}
