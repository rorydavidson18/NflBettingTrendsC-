using NflBettingTrends.Shared.Data;
using NflBettingTrends.Shared.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace NflBettingTrends.Tests;

/// <summary>A throwaway in-memory database with two teams, so tests never touch Azure SQL.</summary>
public sealed class TestDatabase : IDisposable
{
    public const long HomeTeamId = 1;
    public const long AwayTeamId = 2;

    public static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly SqliteConnection connection = new("DataSource=:memory:");
    private readonly DbContextOptions<NflDbContext> options;

    public TestDatabase()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<NflDbContext>().UseSqlite(connection).Options;

        using var db = CreateContext();
        db.Database.EnsureCreated();

        var division = new DivisionEntity { Name = "East", Conference = new ConferenceEntity { Name = "AFC" } };
        db.Teams.AddRange(
            new TeamEntity { Id = HomeTeamId, Name = "Home", Abbreviation = "HOM", Division = division },
            new TeamEntity { Id = AwayTeamId, Name = "Away", Abbreviation = "AWY", Division = division });
        db.SaveChanges();
    }

    public NflDbContext CreateContext() => new(options);

    public void Dispose() => connection.Dispose();
}
