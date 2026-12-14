using System.ComponentModel.DataAnnotations;

namespace NflBettingTrends.Shared.Models;

public class UserBetInsertModel
{
    [Range(0.01, (double)decimal.MaxValue, ErrorMessage = "Bet size must be greater than 0")]
    public decimal BetSize { get; set; }

    public int Odds { get; set; }

    [Range(1, long.MaxValue, ErrorMessage = "GameId must reference a valid game")]
    public long GameId { get; set; }

    [Range(1, 50, ErrorMessage = "TeamId must reference a valid team")]
    public long TeamId { get; set; }

    [Required(ErrorMessage = "Enter the spread you took")]
    [Range(-60, 60, ErrorMessage = "Spread must be between -60 and 60")]
    public double? Spread { get; set; }
}
