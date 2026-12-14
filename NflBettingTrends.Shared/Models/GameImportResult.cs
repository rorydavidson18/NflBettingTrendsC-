namespace NflBettingTrends.Shared.Models;

public class GameImportResult
{
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }

    /// <summary>Games not yet in the database that have no spread or total posted.</summary>
    public int SkippedWithoutLines { get; set; }

    /// <summary>Team codes in the file that match no team in the database. Their games are skipped.</summary>
    public SortedSet<string> UnknownTeams { get; } = [];

    /// <summary>Score or line differences on games that were entered before the importer linked them.</summary>
    public List<string> ChangesToExistingGames { get; } = [];
}
