// Imports games by hand, for the first history load and any time the nightly job is not running.
//
//   dotnet run --project NflBettingTrends.Importer             preview only, saves nothing
//   dotnet run --project NflBettingTrends.Importer -- --apply  save the changes
//
// Options: --settings <appsettings.json with the connection string>   --file <local games.csv>
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NflBettingTrends.Shared.Data;
using NflBettingTrends.Shared.Services;

string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

var apply = args.Contains("--apply");
var settingsPath = Option("--settings") ?? Path.Combine("NflBettingTrends", "appsettings.json");

using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath),
    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
var connectionString = settings.RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString();

var options = new DbContextOptionsBuilder<NflDbContext>()
    .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
    .Options;

var file = Option("--file");
using TextReader csv = file != null
    ? File.OpenText(file)
    : new StringReader(await new HttpClient().GetStringAsync(GameImportService.SourceUrl));

await using var db = new NflDbContext(options);
var result = await new GameImportService(db).ImportAsync(csv, dryRun: !apply);

Console.WriteLine(apply ? "Imported." : "Preview only, nothing was saved. Add --apply to save.");
Console.WriteLine($"  Added:                 {result.Added}");
Console.WriteLine($"  Updated:               {result.Updated}");
Console.WriteLine($"  Unchanged:             {result.Unchanged}");
Console.WriteLine($"  Skipped, no lines yet: {result.SkippedWithoutLines}");

if (result.UnknownTeams.Count > 0)
{
    Console.WriteLine($"  Unknown team codes:    {string.Join(", ", result.UnknownTeams)}");
}

if (result.ChangesToExistingGames.Count > 0)
{
    Console.WriteLine($"Differences from games you entered ({result.ChangesToExistingGames.Count}):");
    result.ChangesToExistingGames.ForEach(change => Console.WriteLine($"  {change}"));
}
