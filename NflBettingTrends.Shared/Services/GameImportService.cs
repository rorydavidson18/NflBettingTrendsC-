using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using NflBettingTrends.Shared.Data;
using NflBettingTrends.Shared.Entities;
using NflBettingTrends.Shared.Interfaces;
using NflBettingTrends.Shared.Models;

namespace NflBettingTrends.Shared.Services;

public class GameImportService(NflDbContext dbContext) : IGameImportService
{
    // Game data from the nflverse project (https://github.com/nflverse/nfldata).
    public const string SourceUrl = "https://raw.githubusercontent.com/nflverse/nfldata/master/data/games.csv";

    // nflverse codes that differ from ours, including where relocated franchises used to play.
    private static readonly Dictionary<string, string> TeamAliases = new()
    {
        ["LA"] = "LAR",
        ["STL"] = "LAR",
        ["SD"] = "LAC",
        ["OAK"] = "LV"
    };

    public async Task<GameImportResult> ImportAsync(TextReader csv, bool dryRun = false)
    {
        var rows = ReadRows(csv);
        var result = new GameImportResult();

        var teams = await dbContext.Teams.ToDictionaryAsync(t => t.Abbreviation, t => t.Id);
        var games = await dbContext.Games.ToListAsync();

        var linked = games.Where(g => g.ExternalId != null).ToDictionary(g => g.ExternalId!);
        var unlinked = games.Where(g => g.ExternalId == null).ToList();
        var teamCodes = teams.ToDictionary(t => t.Value, t => t.Key);

        foreach (var row in rows)
        {
            var homeKnown = TryGetTeam(row["home_team"], teams, result, out var homeId);
            var awayKnown = TryGetTeam(row["away_team"], teams, result, out var awayId);

            if (!homeKnown || !awayKnown)
            {
                continue;
            }

            var date = ParseKickoff(row["gameday"], row["gametime"]);
            var homeScore = ParseInt(row["home_score"]);
            var awayScore = ParseInt(row["away_score"]);
            var spreadLine = ParseDouble(row["spread_line"]);
            var total = ParseDouble(row["total_line"]);

            // nflverse counts a home favorite as positive; we count it as negative. (0 stays 0, not -0.)
            double? spread = spreadLine == 0 ? 0 : -spreadLine;

            var externalId = row["game_id"];
            var wasUnlinked = false;

            if (!linked.TryGetValue(externalId, out var game))
            {
                // A game typed in by hand: same teams within a day. Adopting it keeps its Id, so bets stay attached.
                game = unlinked.FirstOrDefault(g =>
                    g.HomeTeamId == homeId && g.AwayTeamId == awayId &&
                    Math.Abs((g.Date.Date - date.Date).TotalDays) <= 1);

                if (game != null)
                {
                    unlinked.Remove(game);
                    wasUnlinked = true;
                }
            }

            if (game == null)
            {
                if (spread == null || total == null)
                {
                    result.SkippedWithoutLines++;
                    continue;
                }

                game = new GameEntity();
                dbContext.Games.Add(game);
            }

            if (wasUnlinked)
            {
                var label = $"#{game.Id} {teamCodes[awayId]} @ {teamCodes[homeId]} {date:yyyy-MM-dd}";

                if (homeScore != null && awayScore != null &&
                    (game.HomeScore != homeScore || game.AwayScore != awayScore))
                {
                    result.ChangesToExistingGames.Add(
                        $"{label}: score {game.AwayScore}-{game.HomeScore} -> {awayScore}-{homeScore}");
                }

                if (spread != null && game.Spread != spread)
                {
                    result.ChangesToExistingGames.Add($"{label}: spread {game.Spread} -> {spread}");
                }

                if (total != null && game.Total != total)
                {
                    result.ChangesToExistingGames.Add($"{label}: total {game.Total} -> {total}");
                }
            }

            game.ExternalId = externalId;
            game.HomeTeamId = homeId;
            game.AwayTeamId = awayId;
            game.Date = date;
            game.PlayoffGame = row["game_type"] != "REG";

            // A blank in the file never wipes something already recorded.
            game.Spread = spread ?? game.Spread;
            game.Total = total ?? game.Total;

            if (homeScore != null && awayScore != null)
            {
                game.HomeScore = homeScore.Value;
                game.AwayScore = awayScore.Value;
            }

            switch (dbContext.Entry(game).State)
            {
                case EntityState.Added:
                    result.Added++;
                    break;
                case EntityState.Modified:
                    result.Updated++;
                    break;
                default:
                    result.Unchanged++;
                    break;
            }
        }

        if (dryRun)
        {
            dbContext.ChangeTracker.Clear();
        }
        else
        {
            await dbContext.SaveChangesAsync();
        }

        return result;
    }

    private static bool TryGetTeam(string code, Dictionary<string, long> teams, GameImportResult result, out long teamId)
    {
        if (teams.TryGetValue(TeamAliases.GetValueOrDefault(code, code), out teamId))
        {
            return true;
        }

        result.UnknownTeams.Add(code);
        return false;
    }

    // Reads the whole file first, so a truncated or changed download fails before anything is touched.
    private static List<Dictionary<string, string>> ReadRows(TextReader csv)
    {
        using var parser = new TextFieldParser(csv);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;

        var header = parser.ReadFields() ?? throw new InvalidDataException("The games file is empty.");

        string[] required =
        [
            "game_id", "game_type", "gameday", "gametime", "home_team", "away_team",
            "home_score", "away_score", "spread_line", "total_line"
        ];
        var missing = required.Except(header).ToList();

        if (missing.Count > 0)
        {
            throw new InvalidDataException($"The games file is missing columns: {string.Join(", ", missing)}");
        }

        var rows = new List<Dictionary<string, string>>();

        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields()!;

            if (fields.Length != header.Length)
            {
                throw new InvalidDataException(
                    $"Row {rows.Count + 2} of the games file has {fields.Length} fields, expected {header.Length}.");
            }

            rows.Add(header.Zip(fields).ToDictionary(pair => pair.First, pair => pair.Second));
        }

        return rows;
    }

    // Kickoff in US Eastern time, as published. Older rows can be missing the time.
    private static DateTime ParseKickoff(string day, string time)
    {
        var date = DateTime.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return TimeSpan.TryParse(time, CultureInfo.InvariantCulture, out var kickoff) ? date + kickoff : date;
    }

    private static int? ParseInt(string value) =>
        value is "" or "NA" ? null : int.Parse(value, CultureInfo.InvariantCulture);

    private static double? ParseDouble(string value) =>
        value is "" or "NA" ? null : double.Parse(value, CultureInfo.InvariantCulture);
}
