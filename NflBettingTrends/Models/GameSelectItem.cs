namespace NflBettingTrends.Models;

public class GameSelectItem
{
    public string Value { get; set; } = "";
    public string Text { get; set; } = "";
    public string HomeTeamId { get; set; } = "";
    public string AwayTeamId { get; set; } = "";
    public double Spread { get; set; }
}