using TributaFlow.Api.Domain;
using Xunit;

namespace TributaFlow.Tests;

public class SurchargeCalculatorTests
{
    private static DateOnly D(string text) => DateOnly.Parse(text);

    [Theory]
    [InlineData("2026-03-31", null, "2026-03-31", 0.00)]          // last day to pay: no surcharge
    [InlineData("2026-03-31", null, "2026-04-01", 0.05)]          // one day late
    [InlineData("2026-03-31", "2026-05-10", "2026-05-09", 0.05)]  // the order arrives tomorrow
    [InlineData("2026-03-31", "2026-05-10", "2026-05-10", 0.10)]  // the order arrives today
    [InlineData("2026-03-31", "2026-05-10", "2026-05-20", 0.10)]  // last day of the reduced period
    [InlineData("2026-03-31", "2026-05-10", "2026-05-21", 0.20)]  // too late
    public void Rate_DependsOnThePhase(string due, string? notified, string today, double expected)
    {
        var quote = SurchargeCalculator.Quote(100m, D(due), notified is null ? null : D(notified), D(today));
        Assert.Equal((decimal)expected, quote.Rate);
    }

    [Theory]
    [InlineData("2026-05-15", "2026-05-20")]  // day 15 -> day 20
    [InlineData("2026-05-18", "2026-06-05")]  // day 16 or later -> day 5 of next month
    [InlineData("2026-06-03", "2026-06-22")]  // 20 June is Saturday -> Monday 22
    [InlineData("2026-12-20", "2027-01-05")]  // next month can be next year
    public void ReducedDeadline_FollowsTheLaw(string notified, string expected) =>
        Assert.Equal(D(expected), SurchargeCalculator.ReducedDeadline(D(notified)));

    [Fact]
    public void Surcharge_IsRoundedToCents()
    {
        var quote = SurchargeCalculator.Quote(96.50m, D("2026-03-31"), null, D("2026-04-01")); // 4.825
        Assert.Equal(4.83m, quote.Surcharge);
        Assert.Equal(101.33m, quote.Total);
    }
}
