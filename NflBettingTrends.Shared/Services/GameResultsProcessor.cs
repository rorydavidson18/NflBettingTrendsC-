using NflBettingTrends.Interfaces;
using NflBettingTrends.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace NflBettingTrends.Shared.Services;

public class GameResultsProcessor : IGameResultsProcessor
{
    private readonly NflDbContext dbContext;

    public GameResultsProcessor(NflDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task ProcessAsync(Guid oid)
    {
        var userBets = await dbContext.UserBets
            .Where(e => e.Oid == oid)
            .Include(e => e.Game)
            .Include(e => e.Team)
            .ToListAsync();

        foreach (var userBet in userBets)
        {
            var game = userBet.Game;

            if (!game.IsPlayed)
            {
                // Not played yet, so nothing has been won or lost.
                userBet.Payout = 0;
                continue;
            }

            var pickedHome = userBet.TeamId == game.HomeTeamId;

            if (!pickedHome && userBet.TeamId != game.AwayTeamId)
            {
                continue;
            }

            var margin = pickedHome
                ? game.HomeScore - game.AwayScore
                : game.AwayScore - game.HomeScore;
            var spreadResult = margin + userBet.EffectiveSpread;

            if (spreadResult == 0)
            {
                userBet.Payout = 0;
            }
            else if (spreadResult > 0)
            {
                userBet.Payout = CalculateProfit(userBet.BetSize, userBet.Odds);
            }
            else
            {
                userBet.Payout = -userBet.BetSize;
            }
        }

        await dbContext.SaveChangesAsync();
    }

    // Winnings only; the returned stake is not profit. Rounded to the cent, halves up.
    private static decimal CalculateProfit(decimal betSize, double odds)
    {
        var oddsDecimal = (decimal)odds;

        // Multiply before dividing, so an exact half cent is not lost to a repeating fraction.
        var profit = odds < 0
            ? betSize * 100m / Math.Abs(oddsDecimal)
            : betSize * oddsDecimal / 100m;

        return Math.Round(profit, 2, MidpointRounding.AwayFromZero);
    }
}