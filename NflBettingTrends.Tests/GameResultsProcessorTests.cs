using NflBettingTrends.Shared.Entities;
using NflBettingTrends.Shared.Services;

namespace NflBettingTrends.Tests;

public sealed class GameResultsProcessorTests : IDisposable
{
    private const decimal Stake = 100m;

    // Bets start with a value no grading can produce, so each test shows what grading actually wrote.
    private const decimal Untouched = -12345m;

    private readonly TestDatabase database = new();

    public void Dispose() => database.Dispose();

    // gameSpread is from the home team's side: negative means the home team is favored.
    private async Task<decimal> Grade(
        int homeScore, int awayScore, double gameSpread, long? teamId,
        double odds = -110, double? betSpread = null, decimal stake = Stake)
    {
        await using (var db = database.CreateContext())
        {
            var game = new GameEntity
            {
                HomeTeamId = TestDatabase.HomeTeamId,
                AwayTeamId = TestDatabase.AwayTeamId,
                Date = new DateTime(2026, 9, 13),
                HomeScore = homeScore,
                AwayScore = awayScore,
                Spread = gameSpread
            };

            db.UserBets.Add(new UserBetEntity
            {
                Oid = TestDatabase.UserId,
                Date = new DateTime(2026, 9, 12),
                BetSize = stake,
                Odds = odds,
                Payout = Untouched,
                Game = game,
                TeamId = teamId,
                Spread = betSpread
            });
            await db.SaveChangesAsync();
        }

        await using (var db = database.CreateContext())
        {
            await new GameResultsProcessor(db).ProcessAsync(TestDatabase.UserId);
        }

        await using (var db = database.CreateContext())
        {
            return db.UserBets.Single().Payout;
        }
    }

    [Theory]
    [InlineData(10.07, -110, 9.15)]   // 9.1545...
    [InlineData(0.46, 150, 0.69)]
    [InlineData(0.07, -110, 0.06)]    // 0.0636...
    [InlineData(0.05, -200, 0.03)]    // exactly half a cent rounds up
    public async Task Winnings_are_rounded_to_the_cent(decimal stake, double odds, decimal expected)
    {
        var payout = await Grade(27, 20, -3, TestDatabase.HomeTeamId, odds, stake: stake);

        Assert.Equal(expected, payout);
    }

    [Fact]
    public async Task Losing_bet_loses_the_stake_to_the_cent()
    {
        var payout = await Grade(27, 20, -3, TestDatabase.AwayTeamId, stake: 10.07m);

        Assert.Equal(-10.07m, payout);
    }

    [Theory]
    [InlineData(-110, 90.91)]
    [InlineData(150, 150)]
    [InlineData(100, 100)]
    public async Task Winning_bet_shows_the_winnings_without_the_stake(double odds, decimal expected)
    {
        var payout = await Grade(27, 20, -3, TestDatabase.HomeTeamId, odds);

        Assert.Equal(expected, payout);
    }

    [Theory]
    [InlineData(27, 20, -3, TestDatabase.AwayTeamId)] // home favorite covers
    [InlineData(21, 20, -3, TestDatabase.HomeTeamId)] // home favorite wins but does not cover
    public async Task Losing_bet_loses_the_stake(int home, int away, double spread, long teamId)
    {
        Assert.Equal(-Stake, await Grade(home, away, spread, teamId));
    }

    [Theory]
    [InlineData(21, 20, -3, TestDatabase.AwayTeamId)] // away underdog covers in a loss
    [InlineData(17, 20, 7, TestDatabase.HomeTeamId)]  // home underdog covers in a loss
    public async Task Underdog_wins_the_bet_by_covering(int home, int away, double spread, long teamId)
    {
        Assert.True(await Grade(home, away, spread, teamId) > 0);
    }

    [Theory]
    [InlineData(TestDatabase.HomeTeamId)]
    [InlineData(TestDatabase.AwayTeamId)]
    public async Task Push_neither_wins_nor_loses(long teamId)
    {
        Assert.Equal(0m, await Grade(23, 20, -3, teamId));
    }

    // Home wins 23-20 and the game is recorded at -3.5, so without the locked line -3 would be graded a loss.
    [Theory]
    [InlineData(TestDatabase.HomeTeamId, -2.5, true)]
    [InlineData(TestDatabase.HomeTeamId, -3.5, false)]
    [InlineData(TestDatabase.AwayTeamId, 3.5, true)]
    [InlineData(TestDatabase.AwayTeamId, 2.5, false)]
    public async Task Bet_is_graded_on_its_own_spread_not_the_games(long teamId, double betSpread, bool wins)
    {
        var payout = await Grade(23, 20, -3.5, teamId, betSpread: betSpread);

        Assert.Equal(wins, payout > 0);
    }

    [Fact]
    public async Task Locked_spread_can_turn_a_game_line_loss_into_a_push()
    {
        var payout = await Grade(23, 20, -3.5, TestDatabase.HomeTeamId, betSpread: -3);

        Assert.Equal(0m, payout);
    }

    [Fact]
    public async Task Pick_em_is_a_real_line_and_not_treated_as_missing()
    {
        var payout = await Grade(21, 20, -3, TestDatabase.HomeTeamId, betSpread: 0);

        Assert.True(payout > 0);
    }

    [Fact]
    public async Task Bet_without_a_team_is_left_alone()
    {
        Assert.Equal(Untouched, await Grade(27, 20, -3, teamId: null));
    }

    [Fact]
    public async Task Game_without_a_score_shows_no_profit_or_loss()
    {
        Assert.Equal(0m, await Grade(0, 0, 7, TestDatabase.HomeTeamId));
    }
}
