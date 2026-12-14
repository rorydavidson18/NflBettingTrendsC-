# Runbook: move the Functions app to Flex Consumption (.NET 10)

**Status:** steps 1 to 5 run on 2026-12-14. `nfl-betting-nightly-flex` is live; `nfl-betting-nightly-func` is stopped and disabled, not yet removed.

## Why a new app is needed

- [.NET 10 can't run on Linux Consumption](https://learn.microsoft.com/azure/azure-functions/dotnet-isolated-process-guide#supported-versions).
- [An existing app can't be converted to Flex Consumption in place](https://learn.microsoft.com/azure/azure-functions/flex-consumption-plan). You create a new app and redeploy.
- The current app runs .NET 9, which left support on 2026-11-10.

## Current and target

| | Current | Target |
|---|---|---|
| App | `nfl-betting-nightly-func` | `nfl-betting-nightly-flex` (new) |
| Plan | `WestUS2LinuxDynamicPlan` (Y1, Linux) | Flex Consumption |
| Runtime | `dotnet-isolated` 9.0 | `dotnet-isolated` 10.0 |
| Resource group / region | `BettingProject` / West US 2 | same |
| Storage | `nflbettingfuncsa` | same account |
| Application Insights | `nfl-betting-nightly-func` | same component |

`az functionapp flex-migration list` reports the current app as eligible. These steps create the new app by hand, not with `flex-migration start`, so every setting is explicit.

SQL needs no firewall change: the server already has the "allow Azure services" rule.

### App settings

| Setting on the current app | On the new app |
|---|---|
| `ConnectionStrings__DefaultConnection` | copy |
| `ConnectionStrings__ServiceBus` | copy (`Program.cs` reads it) |
| `ServiceBus` | copy (the queue trigger reads it) |
| `AzureWebJobsStorage` | set by `az functionapp create` |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | set by `--app-insights` |
| `FUNCTIONS_WORKER_RUNTIME`, `FUNCTIONS_EXTENSION_VERSION`, `WEBSITE_RUN_FROM_PACKAGE`, `WEBSITE_CONTENTSHARE`, `WEBSITE_CONTENTAZUREFILECONNECTIONSTRING` | don't copy ([deprecated on Flex](https://learn.microsoft.com/azure/azure-functions/functions-app-settings#flex-consumption-plan-deprecations)) |
| `WEBSITE_USE_PLACEHOLDER_DOTNETISOLATED`, `WEBSITE_MOUNT_ENABLED` | don't copy (Consumption-only) |
| `TZ` | don't copy (not supported, see below) |

There are no entries under "Connection strings", no managed identity, no CORS rules and no deployment source to carry over.

## Timer time zone

The timer `0 0 2 * * *` in `NightlyFunction.cs` **already runs at 02:00 UTC**. Application Insights shows the runs at about 01:59 UTC each night, which is 9 pm EST / 10 pm EDT the evening before.

- [`TZ` is not supported on Linux, on either Consumption or Flex](https://learn.microsoft.com/azure/azure-functions/functions-bindings-timer#ncrontab-time-zones).
- The `extensions.timers.timeZone` block in `host.json` is not a [documented setting](https://learn.microsoft.com/azure/azure-functions/functions-host-json) and has no effect.

So the move does not change when the job runs. If you want the 2 am Eastern that was originally intended, change the expression to `0 0 7 * * *` before step 4 (02:00 EST, 03:00 EDT).

## Before you start

1. The database must have the `userBets.Spread` column, or the new code fails. In the Azure portal query editor, this must return a number, not `NULL`:

   ```sql
   SELECT COL_LENGTH('dbo.userBets', 'Spread');
   ```

   If it returns `NULL`, run `NflBettingTrends.Shared/Data/Scripts/001_add_userbets_spread.sql`.
2. Commit the code you intend to deploy, and check that `dotnet test NflBettingTrends.Tests` passes.
3. Don't cut over between 01:45 and 02:15 UTC, or the nightly run can be missed.
4. Run all commands in one terminal, from the repository root. Start with `az login` if needed.

```bash
RG=BettingProject
OLD_APP=nfl-betting-nightly-func
NEW_APP=nfl-betting-nightly-flex
```

## 1. Create the new app

It has no code yet, so it consumes nothing.

```bash
az functionapp create -g "$RG" -n "$NEW_APP" \
  --flexconsumption-location westus2 \
  --runtime dotnet-isolated --runtime-version 10.0 \
  --storage-account nflbettingfuncsa \
  --app-insights nfl-betting-nightly-func \
  --instance-memory 2048 \
  --https-only true \
  -o none
```

## 2. Copy the three settings

The values pass through a private temporary file and are never printed. Keep `-o none`: without it, `az` echoes the values.

```bash
SETTINGS=$(mktemp)
az functionapp config appsettings list -g "$RG" -n "$OLD_APP" \
  --query "[?name=='ServiceBus' || name=='ConnectionStrings__ServiceBus' || name=='ConnectionStrings__DefaultConnection']" \
  -o json > "$SETTINGS"
az functionapp config appsettings set -g "$RG" -n "$NEW_APP" --settings @"$SETTINGS" -o none
rm -f "$SETTINGS"
```

Check the names. Expect the three above, plus `AzureWebJobsStorage`, `APPLICATIONINSIGHTS_CONNECTION_STRING` and a deployment storage setting added by Azure:

```bash
az functionapp config appsettings list -g "$RG" -n "$NEW_APP" --query "[].name" -o tsv
```

## 3. Turn off the old app

Do this **before** the new app gets code, so only one app ever consumes `game-results`. The disable settings keep the functions off even if someone starts the app again.

```bash
az functionapp config appsettings set -g "$RG" -n "$OLD_APP" \
  --settings AzureWebJobs.NightlyPublishUserOids.Disabled=true AzureWebJobs.ProcessGameResult.Disabled=true \
  -o none
```

```bash
az functionapp stop -g "$RG" -n "$OLD_APP"
```

Confirm it says `Stopped`:

```bash
az functionapp show -g "$RG" -n "$OLD_APP" --query state -o tsv
```

Messages sent to the queue from now on wait there until the new app picks them up.

## 4. Deploy to the new app

```bash
(cd NflBettingTrends.Functions && func azure functionapp publish "$NEW_APP")
```

## 5. Verify

Both functions should be listed:

```bash
az functionapp function list -g "$RG" -n "$NEW_APP" --query "[].name" -o tsv
```

Run the nightly job once by hand. This recalculates real payouts, exactly as the nightly run does. Expect `202 Accepted`:

```bash
HOST=$(az functionapp show -g "$RG" -n "$NEW_APP" --query properties.defaultHostName -o tsv)
KEY=$(az functionapp keys list -g "$RG" -n "$NEW_APP" --query masterKey -o tsv)
curl -i -X POST "https://$HOST/admin/functions/NightlyPublishUserOids" \
  -H "x-functions-key: $KEY" -H "Content-Type: application/json" -d '{}'
unset KEY
```

After 2 to 5 minutes, check that both functions ran successfully **on the new app** (`cloud_RoleName`):

```bash
APPID=$(az resource show -g "$RG" -n nfl-betting-nightly-func --resource-type microsoft.insights/components --query properties.AppId -o tsv)
az rest --method get --resource https://api.applicationinsights.io \
  --url "https://api.applicationinsights.io/v1/apps/$APPID/query" \
  --url-parameters 'query=requests | where timestamp > ago(1h) | project timestamp, name, success, cloud_RoleName | order by timestamp desc' \
  --query "tables[0].rows" -o tsv
```

The queue should be empty, with nothing dead-lettered:

```bash
az servicebus queue show -g "$RG" --namespace-name nfl-betting-servicebus -n game-results \
  --query "countDetails.[activeMessageCount,deadLetterMessageCount]" -o tsv
```

Check again after the next 02:00 UTC run.

## Rollback

The old app keeps its .NET 9 build, so turning it back on restores the previous behaviour. Stop the new app first:

```bash
az functionapp stop -g "$RG" -n "$NEW_APP"
```

```bash
az functionapp config appsettings delete -g "$RG" -n "$OLD_APP" \
  --setting-names AzureWebJobs.NightlyPublishUserOids.Disabled AzureWebJobs.ProcessGameResult.Disabled \
  -o none
```

```bash
az functionapp start -g "$RG" -n "$OLD_APP"
```

If the old build predates grading on the spread taken, it re-grades bets on the game's spread until the new app runs again.

## Later: remove the old app

After several good nights. This can't be undone.

```bash
az functionapp delete -g "$RG" -n nfl-betting-nightly-func
```

- **Keep** the Application Insights component, which is also named `nfl-betting-nightly-func`, and the storage account `nflbettingfuncsa`. The new app uses both.
- If `az appservice plan list -g BettingProject -o table` still shows `WestUS2LinuxDynamicPlan` with no apps, it can be deleted too.

## After cutover

Update `README.md`: remove the "not moved yet" note.
