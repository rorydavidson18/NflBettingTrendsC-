using NflBettingTrends.Interfaces;
using NflBettingTrends.Models;
using NflBettingTrends.Shared.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace NflBettingTrends.Pages.Games;

[AllowAnonymous]
public class GameQuery(IGamesService gamesService) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long? GameId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Team1 { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public string? Team2 { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public bool CareAboutHomeAndAway { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public double? Spread { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public bool SpreadGreaterThanOrEqualTo { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public double? Total { get; set; }
    
    [BindProperty(SupportsGet = true)]
    public bool TotalGreaterThanOrEqualTo { get; set; }

    [BindProperty(SupportsGet = true)] 
    public DateTime StartDate { get; set; } = new(1999, 1, 1);

    [BindProperty(SupportsGet = true)]
    public DateTime EndDate { get; set; } = DateTime.Now;

    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    public const int PageSize = 100;

    // Every match, used for the percentages and chart.
    public List<GameEntity> Games { get; set; } = [];

    // The newest-first slice shown in the table.
    public List<GameEntity> PageGames { get; set; } = [];

    public int PageCount => Math.Max(1, (int)Math.Ceiling(Games.Count / (double)PageSize));

    public TrendsModel Trends { get; set; } = new();

    public List<AtsBinModel> AtsBins { get; set; } = [];

    private readonly IGamesService gamesService = gamesService;

    public async Task OnGetAsync()
    {
        Games = await gamesService.GetGames(GameId, Team1, Team2, CareAboutHomeAndAway, Spread,
            SpreadGreaterThanOrEqualTo, Total, TotalGreaterThanOrEqualTo, StartDate, EndDate);

        Trends = gamesService.CalculateTrends(Games);
        AtsBins = gamesService.CalculateAtsBins(Games);

        PageNumber = Math.Clamp(PageNumber, 1, PageCount);
        PageGames = Games
            .OrderByDescending(g => g.Date)
            .Skip((PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    // The current search, on another page of the table.
    public string PageLink(int page)
    {
        var query = Request.Query
            .Where(q => !string.Equals(q.Key, nameof(PageNumber), StringComparison.OrdinalIgnoreCase))
            .SelectMany(q => q.Value, (q, value) => KeyValuePair.Create(q.Key, value))
            .Append(KeyValuePair.Create(nameof(PageNumber), (string?)page.ToString()));

        return QueryString.Create(query).Value!;
    }
}