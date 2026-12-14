-- Prepares for the game importer. Run before the first import and before deploying the web app.
-- Safe to run twice.

-- The source's id for a game, so re-imports update it and do not add it again.
IF COL_LENGTH('dbo.games', 'ExternalId') IS NULL
    ALTER TABLE dbo.games ADD ExternalId nvarchar(20) NULL;

-- EXEC so these compile after the column above exists.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_games_ExternalId' AND object_id = OBJECT_ID('dbo.games'))
    EXEC('CREATE UNIQUE INDEX UX_games_ExternalId ON dbo.games (ExternalId) WHERE ExternalId IS NOT NULL');

-- The import may correct a game's line. Bets with no line of their own get the current one, so they grade as before.
UPDATE b
SET Spread = CASE WHEN b.TeamId = g.HomeTeamId THEN g.Spread ELSE -g.Spread END
FROM dbo.userBets b
JOIN dbo.games g ON g.Id = b.GameId
WHERE b.Spread IS NULL AND b.TeamId IN (g.HomeTeamId, g.AwayTeamId);
