using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NflBettingTrends.Shared.Entities;

[Table("games")]
public class GameEntity
{
    public long Id { get; set; }
    
    // The id from the imported data. Null on games typed in by hand and not yet matched.
    [MaxLength(20)]
    public string? ExternalId { get; set; }

    public long HomeTeamId { get; set; }

    [ForeignKey("HomeTeamId")] 
    public TeamEntity HomeTeam { get; set; } = null!;
    
    public long AwayTeamId { get; set; }
    
    [ForeignKey("AwayTeamId")]
    public TeamEntity AwayTeam { get; set; } = null!;
    
    public DateTime Date { get; set; }
    
    public int HomeScore { get; set; }
    
    public int AwayScore { get; set; }
    
    public double Spread { get; set; }

    // 0-0 marks a game that has not been played (no NFL game has ended 0-0 since 1943).
    [NotMapped]
    public bool IsPlayed => HomeScore != 0 || AwayScore != 0;

    [NotMapped]
    public double SpreadResult => (HomeScore - AwayScore) + Spread;
    
    [NotMapped]
    public string SpreadResultString => !IsPlayed ? "" : SpreadResult == 0 ? "Push" : SpreadResult > 0 ? 
        $"{HomeTeam.Abbreviation} covered by {SpreadResult}" : 
        $"{AwayTeam.Abbreviation} covered by {Math.Abs(SpreadResult)}";
    
    public double Total { get; set; }
    
    [NotMapped]
    public double TotalResult => (HomeScore + AwayScore) - Total;
    
    [NotMapped]
    public string TotalResultString => !IsPlayed ? "" : TotalResult == 0 ? "Push" : TotalResult > 0 ? 
        $"Over hit by {TotalResult}" : 
        $"Under hit by {Math.Abs(TotalResult)}";
    
    public bool? PlayoffGame { get; set; }
}