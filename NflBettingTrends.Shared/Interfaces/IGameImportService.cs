using NflBettingTrends.Shared.Models;

namespace NflBettingTrends.Shared.Interfaces;

public interface IGameImportService
{
    /// <summary>Adds and updates games from an nflverse games.csv. A dry run reports what would change and saves nothing.</summary>
    public Task<GameImportResult> ImportAsync(TextReader csv, bool dryRun = false);
}
