-- Records the line taken on each bet. Run before deploying the code that uses it.
-- Safe to run twice. Existing bets stay NULL and keep being graded on the game's spread.
IF COL_LENGTH('dbo.userBets', 'Spread') IS NULL
    ALTER TABLE dbo.userBets ADD Spread float NULL;
