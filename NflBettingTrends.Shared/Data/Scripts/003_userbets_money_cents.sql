-- BetSize and Payout were decimal(18,0), which rounded every amount to whole dollars. Safe to run twice.
-- Payouts get their cents back the next time bets are graded. Cents already dropped from a BetSize cannot be recovered.
ALTER TABLE dbo.userBets ALTER COLUMN BetSize decimal(18,2) NULL;
ALTER TABLE dbo.userBets ALTER COLUMN Payout decimal(18,2) NULL;
