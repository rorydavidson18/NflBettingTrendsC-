using NflBettingTrends.Shared.Entities;
using NflBettingTrends.Shared.Models;
using NflBettingTrends.Shared.Services;

namespace NflBettingTrends.Tests;

public sealed class GameImportServiceTests : IDisposable
{
    private const string Header =
        "game_id,game_type,gameday,gametime,away_team,away_score,home_team,home_score,spread_line,total_line,stadium";

    private readonly TestDatabase database = new();

    public void Dispose() => database.Dispose();

    private static string Row(string id = "2026_01_AWY_HOM", string type = "REG", string day = "2026-09-13",
        string away = "AWY", string awayScore = "17", string home = "HOM", string homeScore = "24",
        string spreadLine = "3.5", string totalLine = "44.5") =>
        $"{id},{type},{day},13:00,{away},{awayScore},{home},{homeScore},{spreadLine},{totalLine},\"Field, The\"";

    private async Task<GameImportResult> Import(bool dryRun, params string[] rows)
    {
        await using var db = database.CreateContext();
        using var csv = new StringReader(string.Join("\n", rows.Prepend(Header)));

        return await new GameImportService(db).ImportAsync(csv, dryRun);
    }

    private Task<GameImportResult> Import(params string[] rows) => Import(false, rows);

    private GameEntity OnlyGame()
    {
        using var db = database.CreateContext();
        return db.Games.Single();
    }

    private long AddHandEnteredGame(double spread = -3, int homeScore = 0, int awayScore = 0)
    {
        using var db = database.CreateContext();
        var game = new GameEntity
        {
            HomeTeamId = TestDatabase.HomeTeamId,
            AwayTeamId = TestDatabase.AwayTeamId,
            Date = new DateTime(2026, 9, 13),
            Spread = spread,
            Total = 40,
            HomeScore = homeScore,
            AwayScore = awayScore
        };
        db.Games.Add(game);
        db.SaveChanges();
        return game.Id;
    }

    [Fact]
    public async Task Adds_a_game_with_the_home_favorite_as_a_negative_spread()
    {
        var result = await Import(Row(spreadLine: "3.5"));

        var game = OnlyGame();
        Assert.Equal(1, result.Added);
        Assert.Equal(-3.5, game.Spread);
        Assert.Equal(44.5, game.Total);
        Assert.Equal((24, 17), (game.HomeScore, game.AwayScore));
        Assert.Equal(new DateTime(2026, 9, 13, 13, 0, 0), game.Date);
        Assert.Equal("2026_01_AWY_HOM", game.ExternalId);
        Assert.False(game.PlayoffGame);
    }

    [Fact]
    public async Task Marks_anything_but_the_regular_season_as_playoff()
    {
        await Import(Row(type: "DIV"));

        Assert.True(OnlyGame().PlayoffGame);
    }

    [Fact]
    public async Task Upcoming_game_is_added_unplayed_and_filled_in_later()
    {
        await Import(Row(awayScore: "", homeScore: ""));
        Assert.False(OnlyGame().IsPlayed);

        var result = await Import(Row());

        Assert.Equal(1, result.Updated);
        Assert.True(OnlyGame().IsPlayed);
    }

    [Fact]
    public async Task Importing_the_same_file_again_changes_nothing()
    {
        await Import(Row());

        var result = await Import(Row());

        Assert.Equal((0, 0, 1), (result.Added, result.Updated, result.Unchanged));
    }

    [Fact]
    public async Task Hand_entered_game_keeps_its_id_and_reports_what_changed()
    {
        var id = AddHandEnteredGame(spread: -3);

        // The source dates it a day earlier than it was typed in.
        var result = await Import(Row(day: "2026-09-12", spreadLine: "3.5"));

        Assert.Equal(id, OnlyGame().Id);
        Assert.Equal(0, result.Added);
        Assert.Contains(result.ChangesToExistingGames, c => c.Contains("spread -3 -> -3.5"));
    }

    [Fact]
    public async Task A_blank_in_the_file_does_not_wipe_recorded_scores_or_lines()
    {
        AddHandEnteredGame(spread: -3, homeScore: 21, awayScore: 10);

        await Import(Row(awayScore: "", homeScore: "", spreadLine: "", totalLine: ""));

        var game = OnlyGame();
        Assert.Equal((21, 10, -3d, 40d), (game.HomeScore, game.AwayScore, game.Spread, game.Total));
    }

    [Fact]
    public async Task New_game_without_lines_is_skipped()
    {
        var result = await Import(Row(spreadLine: "", totalLine: ""));

        Assert.Equal(1, result.SkippedWithoutLines);
        using var db = database.CreateContext();
        Assert.Empty(db.Games);
    }

    [Fact]
    public async Task Pick_em_is_stored_as_plain_zero()
    {
        await Import(Row(spreadLine: "0"));

        Assert.Equal("0", OnlyGame().Spread.ToString());
    }

    [Fact]
    public async Task Preview_saves_nothing()
    {
        var result = await Import(dryRun: true, Row());

        Assert.Equal(1, result.Added);
        using var db = database.CreateContext();
        Assert.Empty(db.Games);
    }

    [Theory]
    [InlineData("LA", "LAR")]
    [InlineData("STL", "LAR")]
    [InlineData("SD", "LAC")]
    [InlineData("OAK", "LV")]
    public async Task Translates_team_codes(string theirs, string ours)
    {
        using (var db = database.CreateContext())
        {
            db.Teams.Add(new TeamEntity { Id = 3, Name = ours, Abbreviation = ours, DivisionId = 1 });
            db.SaveChanges();
        }

        await Import(Row(away: theirs));

        Assert.Equal(3, OnlyGame().AwayTeamId);
    }

    [Fact]
    public async Task Unknown_team_is_reported_and_its_game_skipped()
    {
        var result = await Import(Row(away: "XYZ"), Row());

        Assert.Equal(["XYZ"], result.UnknownTeams);
        Assert.Equal(1, result.Added);
    }

    [Fact]
    public async Task A_file_cut_off_part_way_saves_nothing()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Import(Row(), "2026_02_AWY_HOM,REG,2026-09"));

        using var db = database.CreateContext();
        Assert.Empty(db.Games);
    }

    [Fact]
    public async Task A_file_with_changed_columns_is_rejected()
    {
        await using var db = database.CreateContext();
        using var csv = new StringReader("game_id,home\n1,HOM");

        await Assert.ThrowsAsync<InvalidDataException>(() => new GameImportService(db).ImportAsync(csv));
    }
}
