using NflBettingTrends.Interfaces;
using NflBettingTrends.Shared.Interfaces;
using NflBettingTrends.Shared.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace NflBettingTrends.Functions.Functions;

public class NightlyFunction
{
    private readonly ILogger<NightlyFunction> logger;
    private readonly IServiceBusService serviceBusService;
    private readonly IGameImportService gameImportService;
    private static readonly HttpClient Http = new();

    public NightlyFunction(ILogger<NightlyFunction> logger, IServiceBusService serviceBusService,
        IGameImportService gameImportService)
    {
        this.logger = logger;
        this.serviceBusService = serviceBusService;
        this.gameImportService = gameImportService;
    }
    
    [Function("NightlyPublishUserOids")]
    public async Task Run([TimerTrigger("0 0 11 * * *")] TimerInfo timer)
    {
        logger.LogInformation($"NightlyPublishUserOids started at: {DateTime.UtcNow}");

        // Import first so bets are graded on the latest scores. If the import fails, still grade what we have,
        // then let the run show as failed.
        try
        {
            using var csv = new StringReader(await Http.GetStringAsync(GameImportService.SourceUrl));
            var result = await gameImportService.ImportAsync(csv);

            logger.LogInformation("Games imported: {Added} added, {Updated} updated, {Skipped} without lines.",
                result.Added, result.Updated, result.SkippedWithoutLines);

            if (result.UnknownTeams.Count > 0)
            {
                logger.LogWarning("Unknown team codes: {Teams}", string.Join(", ", result.UnknownTeams));
            }
        }
        finally
        {
            await serviceBusService.PublishGameResultAsync();
            logger.LogInformation("Successfully published messages to Service Bus.");
        }
    }
}