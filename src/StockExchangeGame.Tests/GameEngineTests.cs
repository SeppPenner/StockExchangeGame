// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GameEngineTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for the persisted game engine and player actions.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Data.SQLite;
using System.IO;
using System.Linq;

using Languages.Implementation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Database.Generic;
using StockExchangeGame.Database.Models;
using StockExchangeGame.DummyData;
using StockExchangeGame.Game;

/// <summary>Exercises the game rules through the real SQLite adapter.</summary>
[TestClass]
public sealed class GameEngineTests
{
    /// <summary>A fresh save for each test.</summary>
    private GameEngineTestSave save = null!;

    /// <summary>Creates a test database.</summary>
    [TestInitialize]
    public void Initialize() => this.save = new GameEngineTestSave();

    /// <summary>Removes the test database.</summary>
    [TestCleanup]
    public void Cleanup() => this.save.Dispose();

    /// <summary>Starts a default game on an empty save and resets the complete session on request.</summary>
    [TestMethod]
    public void CreatesAndResetsGame()
    {
        var engine = this.save.Open();
        Assert.AreEqual("Player", engine.PlayerName);
        Assert.AreEqual(DateTime.Today, engine.CurrentDate);
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.AreEqual(180, engine.GetPriceHistory(1, int.MaxValue).Count);
        Assert.AreEqual(2, engine.GetMarkets().Count);
        Assert.HasCount(5, engine.GetRanking());
        Assert.IsTrue(engine.GetRanking().Single(entry => entry.IsPlayer).Rank > 0);
        Assert.AreEqual(1, engine.GetQuotes(1).Count);
        Assert.IsEmpty(engine.GetQuotes(-1));
        Assert.IsEmpty(engine.GetPriceHistory(-1, 180));
        Assert.IsEmpty(engine.GetPriceHistory(1, -1));
        Assert.AreEqual(2, engine.GetPriceHistory(1, 2).Count);
        Assert.AreEqual(engine.CurrentDate.AddDays(-1), engine.GetPriceHistory(1, 2)[0].Date);

        var changes = 0;
        engine.StateChanged += (_, _) => changes++;
        Assert.AreEqual(GameActionResult.InvalidName, engine.NewGame("  "));
        Assert.AreEqual(GameActionResult.InvalidName, engine.NewGame(new string('a', GameRules.MaximumNameLength + 1)));
        Assert.AreEqual(0, changes);
        Assert.AreEqual(CheatEffect.Money, engine.ApplyCheat("GELDREGEN").Effect);
        Assert.AreEqual(GameActionResult.Success, engine.NewGame("  Ada  "));
        Assert.AreEqual(2, changes);
        Assert.AreEqual("Ada", this.save.Open().PlayerName);
        Assert.AreEqual(DateTime.Today, this.save.LastGeneratedDate);
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.IsFalse(engine.CheatsUsed);

        var player = this.save.Adapter.Get<Merchant>(GameRules.PlayerMerchantId);
        this.save.Adapter.Delete(player);
        Assert.AreEqual("Player", this.save.Open().PlayerName);
    }

    /// <summary>Starts a game using the empty database supplied with the repository.</summary>
    [TestMethod]
    public void StartsUsingRepositoryDatabaseTemplate()
    {
        var path = this.save.Adapter.GetDatabasePath();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "LegacyEmptyDatabase.sqlite3"), path, overwrite: true);
        var adapter = new DatabaseAdapter(this.save.Adapter.GetCurrentLanguage(), path);
        var engine = new GameEngine(adapter, new DummyDataGenerator(adapter, new Random(17)), new Random(17));
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.IsNotEmpty(engine.GetQuotes());
        engine.AdvanceDay();
        adapter = new DatabaseAdapter(adapter.GetCurrentLanguage(), path);
        var reopened = new GameEngine(adapter, new DummyDataGenerator(adapter, new Random(17)), new Random(17));
        Assert.AreEqual(engine.CurrentDate, reopened.CurrentDate);
        CollectionAssert.AreEqual(engine.GetQuotes().ToArray(), reopened.GetQuotes().ToArray());
    }

    /// <summary>Preserves the listing and its quote when upgrading a populated old market schema.</summary>
    [TestMethod]
    public void UpgradesPopulatedLegacyMarket()
    {
        var path = this.save.Adapter.GetDatabasePath();
        File.Copy(Path.Combine(AppContext.BaseDirectory, "LegacyEmptyDatabase.sqlite3"), path, overwrite: true);
        this.save.ExecuteSql("""
            INSERT INTO Stock VALUES (3, 'Existing stock', '2026-03-04', 5000, 0, 0, '2026-03-04');
            INSERT INTO StockMarket VALUES (7, 'Existing market', '2026-03-04', 0, '2026-03-04', 3);
            INSERT INTO StockHistory VALUES (1, '2026-03-04', '2026-03-04', 56.75, 0, 3, '2026-03-04');
            INSERT INTO Merchant VALUES (1, 'Existing player', '2026-03-04', 0, '2026-03-04', 42000);
            """);
        var adapter = new DatabaseAdapter(this.save.Adapter.GetCurrentLanguage(), path);
        var engine = new GameEngine(adapter, new DummyDataGenerator(adapter, new Random(17)), new Random(17));
        var quote = engine.GetQuotes(7).Single();
        Assert.AreEqual("Existing player", engine.PlayerName);
        Assert.AreEqual(42_000, engine.Cash);
        Assert.AreEqual("Existing market", quote.MarketName);
        Assert.AreEqual(56.75, quote.Price);
    }

    /// <summary>Advancing the day persists even when the save has no listed shares.</summary>
    [TestMethod]
    public void TradingDateSurvivesRestartWithNoStocks()
    {
        using var empty = new GameEngineTestSave(stockCount: 0);
        var engine = empty.Open();
        Assert.IsEmpty(engine.GetQuotes());
        engine.AdvanceDay();
        engine = empty.Open();
        Assert.AreEqual(DateTime.Today.AddDays(1), engine.CurrentDate);
        engine.AdvanceDay();
        Assert.AreEqual(DateTime.Today.AddDays(2), empty.Open().CurrentDate);
    }

    /// <summary>Two sessions depositing into separate companies must conserve cash and company assets.</summary>
    [TestMethod]
    public void SaveLockPreventsSimultaneousSessionsFromCreatingMoney()
    {
        var first = this.save.Open();
        first.CreateDummyCompany("Alder");
        first.CreateDummyCompany("Birch");
        var worth = first.NetWorth;
        var path = this.save.Adapter.GetDatabasePath();
        var companies = first.GetDummyCompanies();
        using (DatabaseAdapter.LockGameSave(path))
        {
            var exception = Assert.ThrowsExactly<IOException>(() => DatabaseAdapter.LockGameSave(path).Dispose());
            Assert.AreEqual(unchecked((int)0x80070020), exception.HResult);
            Assert.AreEqual(GameActionResult.Success, first.DepositToCompany(companies[0].Id, 500));
        }

        using (DatabaseAdapter.LockGameSave(path))
        {
            var second = new GameEngine(new DatabaseAdapter(this.save.Adapter.GetCurrentLanguage(), path), this.save, new Random(17));
            Assert.AreEqual(GameActionResult.Success, second.DepositToCompany(companies[1].Id, 500));
        }

        Assert.AreEqual(worth, this.save.Open().NetWorth);
    }

    /// <summary>Validates orders and proves the reported maximum is affordable.</summary>
    [TestMethod]
    public void MaximumOrderIncludesFeesAndRespectsMarketSupply()
    {
        var engine = this.save.Open();
        Assert.AreEqual(GameActionResult.InvalidAmount, engine.Buy(1, 0));
        Assert.AreEqual(GameActionResult.InvalidAmount, engine.Sell(1, -1));
        Assert.AreEqual(GameActionResult.NotFound, engine.Buy(-1, 1));
        Assert.AreEqual(GameActionResult.NotFound, engine.Sell(-1, 1));
        Assert.AreEqual(0L, engine.GetMaximumPurchase(-1));
        Assert.AreEqual(GameActionResult.NotEnoughSharesAvailable, engine.Buy(1, long.MaxValue));
        Assert.AreEqual(GameActionResult.NotEnoughSharesOwned, engine.Sell(1, 1));
        Assert.AreEqual(GameRules.MinimumOrderFee, engine.GetOrderFee(500));
        Assert.AreEqual(25.0, engine.GetOrderFee(10_000));
        Assert.AreEqual(0.0, engine.GetOrderFee(double.NaN));
        Assert.AreEqual(0.0, engine.GetOrderFee(double.PositiveInfinity));

        var maximum = engine.GetMaximumPurchase(2);
        Assert.AreEqual(498L, maximum);
        Assert.AreEqual(GameActionResult.InsufficientFunds, engine.Buy(2, maximum + 1));
        var originalWorth = engine.NetWorth;
        Assert.AreEqual(GameActionResult.Success, engine.Buy(2, maximum));
        Assert.AreEqual(originalWorth - engine.GetOrderFee(maximum * 100), engine.NetWorth, 1e-8);
        Assert.AreEqual(100.0, engine.GetQuotes().Single(quote => quote.StockId == 2).Price);
        Assert.AreEqual(maximum, engine.GetPortfolio().Single().Amount);

        engine.NewGame("Ada");
        Assert.AreEqual(980L, engine.GetMaximumPurchase(1));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 980));
        Assert.AreEqual(0L, engine.GetMaximumPurchase(1));
    }

    /// <summary>Checks same-day ledger replay, average cost, tax assessment, payment and conservation.</summary>
    [TestMethod]
    public void UsesRunningAverageAcrossInterleavedTrades()
    {
        var engine = this.save.Open();
        var originalCash = engine.Cash;
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 20));
        engine.ApplyCheat("BULLRUN");
        Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 15));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 5));
        Assert.AreEqual(55.0, engine.GetPortfolio().Single().AveragePurchasePrice, 1e-10);
        engine = this.save.Open();
        Assert.AreEqual(55.0, engine.GetPortfolio().Single().AveragePurchasePrice, 1e-10);
        Assert.AreEqual(5L, engine.GetPurchases()[0].Amount);
        Assert.AreEqual(engine.CurrentDate, engine.GetSales()[0].Date);
        Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 10));
        Assert.IsEmpty(engine.GetPortfolio());
        Assert.AreEqual(2, engine.GetOpenTaxes().Count);
        Assert.AreEqual(50.0, engine.GetOpenTaxes().Sum(tax => tax.OpenAmount), 1e-8);
        Assert.AreEqual(engine.CurrentDate.AddDays(GameRules.TaxDueDays), engine.GetOpenTaxes()[0].DueDate);
        Assert.AreEqual(originalCash + 200 - 4 * GameRules.MinimumOrderFee, engine.Cash, 1e-8);

        var worth = engine.NetWorth;
        foreach (var tax in engine.GetOpenTaxes())
        {
            Assert.AreEqual(GameActionResult.Success, engine.PayTax(tax.Id));
            Assert.AreEqual(GameActionResult.NotFound, engine.PayTax(tax.Id));
        }

        Assert.AreEqual(worth, engine.NetWorth, 1e-8);
        Assert.IsEmpty(this.save.Open().GetOpenTaxes());
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 1));
        Assert.AreEqual(60.0, engine.GetPortfolio().Single().AveragePurchasePrice, 1e-8);
        Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 1));
        Assert.IsEmpty(engine.GetOpenTaxes());
    }

    /// <summary>Checks the maximum order and dilution at large share counts without integer overflow.</summary>
    [TestMethod]
    public void HandlesLongShareCounts()
    {
        this.save.Open();
        var stock = this.save.Adapter.Get<Stock>(1);
        stock.Total = long.MaxValue;
        this.save.Adapter.Update(stock);
        this.save.SetCash(1.0e22);
        var engine = this.save.Open();
        var maximum = long.MaxValue - 20;
        Assert.AreEqual(maximum, engine.GetMaximumPurchase(1));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, maximum));
        Assert.AreEqual(0L, engine.GetQuotes().Single(quote => quote.StockId == 1).AvailableShares);
        Assert.AreEqual(GameActionResult.InvalidAmount, engine.IncreaseCapital(1, 1));
        Assert.AreEqual(GameActionResult.Success, this.save.Open().Sell(1, maximum));
    }

    /// <summary>Checks minimum stake, share limit and persisted price dilution.</summary>
    [TestMethod]
    public void DilutesTheCurrentPriceOnCapitalIncrease()
    {
        var engine = this.save.Open();
        Assert.AreEqual(GameActionResult.NotFound, engine.IncreaseCapital(3, 5));
        Assert.AreEqual(GameActionResult.InvalidAmount, engine.IncreaseCapital(1, 0));
        Assert.AreEqual(GameActionResult.InvalidAmount, engine.IncreaseCapital(1, 501));
        Assert.AreEqual(GameActionResult.StakeTooSmall, engine.IncreaseCapital(1, 100));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        Assert.AreEqual(GameActionResult.Success, engine.IncreaseCapital(1, 500));
        var quote = this.save.Open().GetQuotes().Single(row => row.StockId == 1);
        Assert.AreEqual(1_500L, quote.TotalShares);
        Assert.AreEqual(1_380L, quote.AvailableShares);
        Assert.AreEqual(100L, quote.OwnedShares);
        Assert.AreEqual(40.0, quote.Price, 1e-8);
        Assert.AreEqual(50.0, quote.PreviousPrice, 1e-8);
        Assert.AreEqual(180, engine.GetPriceHistory(1, int.MaxValue).Count);
        Assert.AreEqual(GameActionResult.StakeTooSmall, engine.IncreaseCapital(1, 1));
    }

    /// <summary>Checks company fees, ownership, validation, persistence and balance conservation.</summary>
    [TestMethod]
    public void TransfersCompanyMoneyWithoutChangingNetWorth()
    {
        var engine = this.save.Open();
        Assert.AreEqual(GameActionResult.InvalidName, engine.CreateDummyCompany(" "));
        Assert.AreEqual(GameActionResult.InvalidName, engine.CreateDummyCompany(new string('x', 41)));
        Assert.AreEqual(GameActionResult.Success, engine.CreateDummyCompany("  Alder  "));
        Assert.AreEqual(GameActionResult.InvalidName, engine.CreateDummyCompany("alder"));
        Assert.AreEqual(GameRules.StartCash - GameRules.DummyCompanyFee, engine.NetWorth);
        var company = engine.GetDummyCompanies().Single();
        Assert.AreEqual("Alder", company.Name);
        foreach (var invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -10.0, 0.0 })
        {
            Assert.AreEqual(GameActionResult.InvalidSum, engine.DepositToCompany(company.Id, invalid));
            Assert.AreEqual(GameActionResult.InvalidSum, engine.WithdrawFromCompany(company.Id, invalid));
        }

        Assert.AreEqual(GameActionResult.NotFound, engine.DepositToCompany(-1, 1));
        Assert.AreEqual(GameActionResult.NotFound, engine.WithdrawFromCompany(-1, 1));
        Assert.AreEqual(GameActionResult.NotEnoughCompanyFunds, engine.WithdrawFromCompany(company.Id, 1));
        Assert.AreEqual(GameActionResult.InsufficientFunds, engine.DepositToCompany(company.Id, engine.Cash + 1));
        Assert.AreEqual(GameActionResult.Success, engine.DepositToCompany(company.Id, engine.Cash));
        Assert.AreEqual(0.0, engine.Cash);
        Assert.IsFalse(engine.IsGameOver);
        Assert.AreEqual(GameActionResult.InsufficientFunds, engine.CreateDummyCompany("Birch"));
        Assert.AreEqual(GameActionResult.Success, engine.WithdrawFromCompany(company.Id, 500));
        engine = this.save.Open();
        Assert.AreEqual(500.0, engine.Cash);
        Assert.AreEqual(48_500.0, engine.GetDummyCompanies().Single().SumInEuro);
        Assert.AreEqual(49_000.0, engine.NetWorth);
    }

    /// <summary>Checks strict due dates, partial collection, penalty persistence and manual payment.</summary>
    [TestMethod]
    public void CollectsOverdueTaxInDueOrderAndPenalizesEachClaimOnce()
    {
        var engine = this.save.Open(new GameEngineTestRandom());
        engine.CreateDummyCompany("Reserve");
        var company = engine.GetDummyCompanies().Single();
        engine.DepositToCompany(company.Id, engine.Cash - 40);
        var due = engine.CurrentDate.AddDays(4);
        this.save.AddTax(1, due.AddDays(1), 200);
        this.save.AddTax(2, due, 100, 25);
        engine = this.save.Open(new GameEngineTestRandom());

        engine.AdvanceDay();
        Assert.AreEqual("NewsTaxDueSoon", engine.GetNews().Single().MessageKey);
        for (var i = 0; i < 3; i++)
        {
            engine.AdvanceDay();
        }

        Assert.AreEqual(due, engine.CurrentDate);
        Assert.AreEqual(40.0, engine.Cash);
        Assert.IsFalse(engine.GetOpenTaxes()[0].IsOverdue);
        Assert.AreEqual(GameActionResult.InsufficientFunds, engine.PayTax(2));
        engine.AdvanceDay();
        Assert.AreEqual(0.0, engine.Cash);
        Assert.AreEqual(42.5, engine.GetOpenTaxes()[0].OpenAmount, 1e-8);
        Assert.IsTrue(engine.GetOpenTaxes()[0].IsOverdue);
        Assert.AreEqual("NewsTaxCollected", engine.GetNews()[0].MessageKey);
        engine = this.save.Open(new GameEngineTestRandom());
        engine.AdvanceDay();
        Assert.AreEqual(42.5, engine.GetOpenTaxes()[0].OpenAmount, 1e-8);
        Assert.AreEqual(220.0, engine.GetOpenTaxes()[1].OpenAmount, 1e-8);
        engine.WithdrawFromCompany(company.Id, 50);
        engine.AdvanceDay();
        Assert.AreEqual(212.5, engine.GetOpenTaxes().Single().OpenAmount, 1e-8);
        engine.WithdrawFromCompany(company.Id, 300);
        Assert.AreEqual(GameActionResult.Success, engine.PayTax(1));
        Assert.IsEmpty(this.save.Open().GetOpenTaxes());
    }

    /// <summary>Fires the goal once even when the save drops below the target before restarting.</summary>
    [TestMethod]
    public void GoalStaysReachedAfterMarketLossAndRestart()
    {
        this.save.Open();
        this.save.SetCash(GameRules.TargetNetWorth - 1);
        var engine = this.save.Open();
        var reached = 0;
        engine.GoalReached += (_, _) => reached++;
        engine.ApplyCheat("GELDREGEN");
        Assert.AreEqual(1, reached);
        Assert.IsTrue(engine.IsGoalReached);
        Assert.AreEqual(GameActionResult.Success, engine.Buy(2, 600));
        engine.ApplyCheat("BAERENMARKT");
        Assert.IsLessThan(GameRules.TargetNetWorth, engine.NetWorth);
        engine = this.save.Open();
        Assert.IsTrue(engine.IsGoalReached);
        engine.GoalReached += (_, _) => reached++;
        engine.ApplyCheat("GELDREGEN");
        Assert.AreEqual(1, reached);
        engine.NewGame("Ada");
        Assert.IsFalse(engine.IsGoalReached);
        engine.ApplyCheat("DAGOBERT");
        Assert.AreEqual(2, reached);
    }

    /// <summary>Derives bankruptcy from persisted insolvency and raises its event only on transition.</summary>
    [TestMethod]
    public void BankruptcyStopsActionsAndSurvivesRestart()
    {
        var engine = this.save.Open();
        this.save.SetCash(105);
        this.save.AddTax(1, engine.CurrentDate, 100);
        engine = this.save.Open(new GameEngineTestRandom());
        var bankrupt = 0;
        var changes = 0;
        engine.PlayerBankrupt += (_, _) => bankrupt++;
        engine.StateChanged += (_, _) => changes++;
        engine.AdvanceDay();
        Assert.AreEqual(1, bankrupt);
        Assert.AreEqual(1, changes);
        Assert.IsTrue(engine.IsGameOver);
        Assert.AreEqual(-5.0, engine.NetWorth, 1e-8);
        var date = engine.CurrentDate;
        engine.AdvanceDay();
        Assert.AreEqual(date, engine.CurrentDate);
        Assert.AreEqual(CheatEffect.None, engine.ApplyCheat("DAGOBERT").Effect);
        Assert.AreEqual(GameActionResult.GameOver, engine.Buy(1, 1));
        Assert.AreEqual(GameActionResult.GameOver, engine.Sell(1, 1));
        Assert.AreEqual(GameActionResult.GameOver, engine.IncreaseCapital(1, 1));
        Assert.AreEqual(GameActionResult.GameOver, engine.CreateDummyCompany("Reserve"));
        Assert.AreEqual(GameActionResult.GameOver, engine.PayTax(1));
        Assert.AreEqual(GameActionResult.GameOver, engine.DepositToCompany(1, 1));
        Assert.AreEqual(GameActionResult.GameOver, engine.WithdrawFromCompany(1, 1));
        Assert.AreEqual(0L, engine.GetMaximumPurchase(1));
        Assert.AreEqual(1, changes);
        Assert.IsTrue(this.save.Open().IsGameOver);
        engine.NewGame("Ada");
        Assert.IsFalse(engine.IsGameOver);
        this.save.SetCash(0);
        Assert.IsTrue(this.save.Open().IsGameOver);
        Assert.AreEqual(0.0, this.save.Open().NetWorth);
    }

    /// <summary>Rolls back partial order and daily writes, restores caches, and retries successfully.</summary>
    [TestMethod]
    public void ReloadsAfterDatabaseWriteFailure()
    {
        var engine = this.save.Open();
        var date = engine.CurrentDate;
        var changes = 0;
        engine.StateChanged += (_, _) => changes++;
        this.save.ExecuteSql("CREATE TRIGGER FailMerchant BEFORE UPDATE ON Merchant BEGIN SELECT RAISE(ABORT, 'test'); END");
        Assert.Throws<Exception>(() => engine.Buy(1, 100));
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.AreEqual(980L, engine.GetMaximumPurchase(1));
        Assert.IsEmpty(engine.GetPurchases());
        Assert.IsEmpty(engine.GetPortfolio());
        Assert.AreEqual(4, this.save.Adapter.Count<Bought>());
        this.save.ExecuteSql("DROP TRIGGER FailMerchant");

        this.save.ExecuteSql("CREATE TRIGGER FailHistory BEFORE INSERT ON StockHistory WHEN NEW.StockId = 2 BEGIN SELECT RAISE(ABORT, 'test'); END");
        Assert.Throws<Exception>(engine.AdvanceDay);
        Assert.AreEqual(date, engine.CurrentDate);
        Assert.AreEqual(180, engine.GetPriceHistory(1, int.MaxValue).Count);
        Assert.AreEqual(360, this.save.Adapter.Count<StockHistory>());
        Assert.IsEmpty(engine.GetNews());
        Assert.AreEqual(0, changes);
        this.save.ExecuteSql("DROP TRIGGER FailHistory");
        engine.AdvanceDay();
        Assert.AreEqual(date.AddDays(1), engine.CurrentDate);
        Assert.AreEqual(1, changes);
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        Assert.AreEqual(5L, this.save.Adapter.Get<Bought>().Max(row => row.Id));
    }
}

/// <summary>Owns a test database and generates a small, consistent market.</summary>
internal sealed class GameEngineTestSave : IDummyDataGenerator, IDisposable
{
    /// <summary>The number of stocks to generate.</summary>
    private readonly int stockCount;

    /// <summary>The unique database path.</summary>
    private readonly string databasePath = Path.Combine(AppContext.BaseDirectory, $"GameEngine_{Guid.NewGuid():N}.sqlite3");

    /// <summary>Creates a new database for the supplied market size.</summary>
    internal GameEngineTestSave(int stockCount = 2)
    {
        this.stockCount = stockCount;
        var languageManager = new LanguageManager();
        languageManager.SetCurrentLanguage("en-US");
        this.Adapter = new DatabaseAdapter(languageManager.GetCurrentLanguage(), this.databasePath);
    }

    /// <summary>Gets the adapter for test assertions and fixture setup.</summary>
    internal DatabaseAdapter Adapter { get; }

    /// <summary>Gets the last start date supplied by the engine.</summary>
    internal DateTime LastGeneratedDate { get; private set; }

    /// <inheritdoc />
    public void Dispose() => File.Delete(this.databasePath);

    /// <inheritdoc />
    public void GenerateDummyData(string playerName, DateTime gameDate)
    {
        this.LastGeneratedDate = gameDate;
        this.Adapter.Truncate<Bought>();
        this.Adapter.Truncate<Sold>();
        this.Adapter.Truncate<Taxes>();
        this.Adapter.Truncate<DummyCompany>();
        this.Adapter.Truncate<StockHistory>();
        this.Adapter.Truncate<Stock>();
        this.Adapter.Truncate<StockMarket>();
        this.Adapter.Truncate<Merchant>();

        this.Adapter.Insert(new StockMarket { Id = 1, Name = "Amsterdam", CreatedAt = gameDate });
        this.Adapter.Insert(new StockMarket { Id = 2, Name = "Berlin", CreatedAt = gameDate });
        for (var id = 1; id <= 5; id++)
        {
            this.Adapter.Insert(new Merchant
            {
                Id = id, Name = id == 1 ? playerName : $"Trader {id}",
                LiquidFundsInEuro = GameRules.StartCash, CreatedAt = gameDate
            });
            if (id > 1)
            {
                this.Adapter.Insert(new Bought
                {
                    Id = id - 1, StockId = 1, MerchantId = id, Amount = 5, ValuePerStockInEuro = 50,
                    DateBought = gameDate.AddDays(-1), CreatedAt = gameDate
                });
            }
        }

        for (var id = 1; id <= this.stockCount; id++)
        {
            this.Adapter.Insert(new Stock
            {
                Id = id, Name = $"Stock {id:D2}", StockMarketId = id % 2 == 1 ? 1 : 2,
                Total = 1_000, Used = id == 1 ? 20 : 0, CreatedAt = gameDate
            });
            for (var day = 0; day < 180; day++)
            {
                this.Adapter.Insert(new StockHistory
                {
                    Id = 180 * (id - 1) + day + 1, StockId = id, PriceDate = gameDate.AddDays(day - 179),
                    PricePerStock = 50 * id, CreatedAt = gameDate
                });
            }
        }
    }

    /// <summary>Loads the database into a fresh engine.</summary>
    internal GameEngine Open(Random random = null) => new(this.Adapter, this, random ?? new Random(17));

    /// <summary>Sets the persisted starting cash for a scenario.</summary>
    internal void SetCash(double cash)
    {
        var player = this.Adapter.Get<Merchant>(GameRules.PlayerMerchantId);
        player.LiquidFundsInEuro = cash;
        this.Adapter.Update(player);
    }

    /// <summary>Seeds an open claim for the player.</summary>
    internal void AddTax(long id, DateTime dueDate, double due, double paid = 0) => this.Adapter.Insert(new Taxes
    {
        Id = id, MerchantId = GameRules.PlayerMerchantId, DateTaxWasDue = dueDate, DueInEuro = due,
        PayedInEuro = paid, CreatedAt = DateTime.Now
    });

    /// <summary>Executes fixture SQL, such as a trigger that forces a write to fail.</summary>
    internal void ExecuteSql(string sql)
    {
        using var connection = new SQLiteConnection(this.Adapter.GetConnectionString());
        connection.Open();
        using var command = new SQLiteCommand(sql, connection);
        command.ExecuteNonQuery();
    }
}

/// <summary>Returns scripted draws and defaults to quiet market conditions.</summary>
internal sealed class GameEngineTestRandom(params double[] draws) : Random(0)
{
    /// <summary>The index of the next scripted draw.</summary>
    private int index;

    /// <inheritdoc />
    public override double NextDouble() => this.index < draws.Length ? draws[this.index++] : 0.5;
}
