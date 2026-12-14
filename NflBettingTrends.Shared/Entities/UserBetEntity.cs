using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace NflBettingTrends.Shared.Entities;

[Table("userBets")]
public class UserBetEntity
{
    public long Id { get; set; }

    public Guid Oid { get; set; }
    
    public DateTime Date { get; set; }
    
    [Precision(18, 2)]
    public decimal BetSize { get; set; }
    
    public double Odds { get; set; }
    
    public long GameId { get; set; }

    [ForeignKey("GameId")] 
    public GameEntity Game { get; set; } = null!;
    
    // Net profit or loss: winnings on a win, minus the stake on a loss, 0 for a push or an unplayed game.
    [Precision(18, 2)]
    public decimal Payout { get; set; }

    // The line taken on the picked team, as shown on the bet slip: -3 means that team gave 3 points.
    // Null on bets placed before the line was recorded.
    public double? Spread { get; set; }

    public long? TeamId { get; set; }

    [ForeignKey("TeamId")] 
    public TeamEntity? Team { get; set; } = null!;

    // The line this bet is graded on. Without a recorded one, falls back to the game's (home team) line.
    // Requires Game to be loaded.
    [NotMapped]
    public double EffectiveSpread => Spread ?? (TeamId == Game.HomeTeamId ? Game.Spread : -Game.Spread);
}