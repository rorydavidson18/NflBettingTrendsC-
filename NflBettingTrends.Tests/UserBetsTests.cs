using System.ComponentModel.DataAnnotations;
using NflBettingTrends.Shared.Entities;
using NflBettingTrends.Shared.Models;
using NflBettingTrends.Shared.Services;

namespace NflBettingTrends.Tests;

public sealed class UserBetsTests : IDisposable
{
    private readonly TestDatabase database = new();

    public void Dispose() => database.Dispose();

    private static UserBetInsertModel ValidBet(long gameId = 1) => new()
    {
        BetSize = 50m,
        Odds = -110,
        GameId = gameId,
        TeamId = TestDatabase.AwayTeamId,
        Spread = 6.5
    };

    [Fact]
    public async Task Inserting_a_bet_saves_the_spread_and_starts_with_no_profit_or_loss()
    {
        long gameId;
        await using (var db = database.CreateContext())
        {
            var game = new GameEntity
            {
                HomeTeamId = TestDatabase.HomeTeamId,
                AwayTeamId = TestDatabase.AwayTeamId,
                Spread = -7
            };
            db.Games.Add(game);
            await db.SaveChangesAsync();
            gameId = game.Id;
        }

        await using (var db = database.CreateContext())
        {
            await new UserBetsService(db).InsertUserBet(ValidBet(gameId), TestDatabase.UserId);
        }

        await using (var db = database.CreateContext())
        {
            var bet = db.UserBets.Single();
            Assert.Equal(6.5, bet.Spread);
            Assert.Equal(0m, bet.Payout);
        }
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(-61d, false)]
    [InlineData(61d, false)]
    [InlineData(0d, true)]
    [InlineData(-13.5, true)]
    public void Spread_is_required_and_bounded(double? spread, bool valid)
    {
        var model = ValidBet();
        model.Spread = spread;

        var result = Validator.TryValidateObject(
            model, new ValidationContext(model), new List<ValidationResult>(), validateAllProperties: true);

        Assert.Equal(valid, result);
    }
}
