using NflBettingTrends.Interfaces;
using NflBettingTrends.Models;
using NflBettingTrends.Shared.Entities;
using NflBettingTrends.Shared.Interfaces;
using NflBettingTrends.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace NflBettingTrends.Pages.Bets;

[Authorize(Policy = "BetTracker")]
public class BetInsert : PageModel
{
    [BindProperty]
    public UserBetInsertModel Bet { get; set; } = new();

    public string? Message { get; set; }

    public List<UserBetEntity> Bets { get; set; } = [];

    public List<SelectListItem> Teams { get; set; } = new();

    public List<GameSelectItem> Games { get; set; } = new();

    public decimal TotalPayout => Bets.Sum(b => b.Payout);

    private readonly IUserBetsService userBetsService;
    private readonly ITeamsService teamsService;
    private readonly IGamesService gamesService;

    public BetInsert(IUserBetsService userBetsService, ITeamsService teamsService, IGamesService gamesService)
    {
        this.userBetsService = userBetsService;
        this.teamsService = teamsService;
        this.gamesService = gamesService;
    }

    public async Task OnGet()
    {
        var oid = Guid.Parse(User.GetObjectId()!);
        Bets = await userBetsService.GetUserBets(oid);
        await LoadTeams();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var oid = Guid.Parse(User.GetObjectId()!);

        if (ModelState.IsValid)
        {
            try
            {
                await userBetsService.InsertUserBet(Bet, oid);
                TempData["Success"] = "Bet saved successfully!";
                return RedirectToPage("/Bets/BetInsert");
            }
            catch (DbUpdateException)
            {
                Message = "Could not place bet — GameId does not match an existing game.";
            }
        }

        Bets = await userBetsService.GetUserBets(oid);
        await LoadTeams();
        return Page();
    }

    public async Task LoadTeams()
    {
        Teams = (await teamsService.GetAllTeams())
            .OrderBy(e => e.Abbreviation)
            .Select(e => new SelectListItem()
            {
                Value = e.Id.ToString(),
                Text = e.Abbreviation
            })
            .ToList();

        // Recent and upcoming games only: the full history is thousands of options.
        Games = (await gamesService.GetGamesSince(DateTime.Today.AddDays(-30)))
            .OrderByDescending(g => g.Date)
            .Select(g => new GameSelectItem()
            {
                Value = g.Id.ToString(),
                Text = $"{g.Date:MM/dd/yyyy} — {g.HomeTeam.Abbreviation} vs {g.AwayTeam.Abbreviation}",
                HomeTeamId = g.HomeTeamId.ToString(),
                AwayTeamId = g.AwayTeamId.ToString(),
                Spread = g.Spread
            })
            .ToList();
    }
}
