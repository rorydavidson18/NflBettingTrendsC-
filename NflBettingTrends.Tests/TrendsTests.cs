using NflBettingTrends.Services;
using NflBettingTrends.Shared.Entities;

namespace NflBettingTrends.Tests;

public sealed class TrendsTests
{
    // Calculations only; no database is used.
    private readonly GamesService service = new(null!);

    private static readonly List<GameEntity> OneCoverAndOneUpcoming =
    [
        new() { HomeScore = 24, AwayScore = 10, Spread = -3, Total = 30 },
        new() { Spread = -3, Total = 40 }
    ];

    [Fact]
    public void Upcoming_games_do_not_count_toward_percentages()
    {
        var trends = service.CalculateTrends(OneCoverAndOneUpcoming);

        Assert.Equal((100d, 100d), (trends.SpreadPercentage, trends.TotalPercentage));
    }

    [Fact]
    public void Upcoming_games_do_not_count_in_the_chart()
    {
        var bins = service.CalculateAtsBins(OneCoverAndOneUpcoming);

        Assert.Equal(1, bins.Sum(b => b.GameCount));
    }
}
