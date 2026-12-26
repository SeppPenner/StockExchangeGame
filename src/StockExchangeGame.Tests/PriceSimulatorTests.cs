// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PriceSimulatorTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for daily price and market simulation.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Database.Models;
using StockExchangeGame.Game;

/// <summary>Tests the daily simulation and the persisted market over several years.</summary>
[TestClass]
public sealed class PriceSimulatorTests
{
    /// <summary>Checks market shocks and company news keys, arguments, and polarity.</summary>
    [TestMethod]
    [DataRow(0.001, 0.003, "NewsMarketCrash", "NewsCompanyGood", true)]
    [DataRow(0.003, 0.009, "NewsMarketBoom", "NewsCompanyBad", false)]
    public void AnnouncesCompanyAndMarketNews(double marketDraw, double stockDraw, string marketKey, string companyPrefix, bool good)
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom(marketDraw, 0.5, stockDraw, 0.5));
        var before = engine.GetQuotes();
        engine.AdvanceDay();
        var news = engine.GetNews();
        Assert.AreEqual(2, news.Count);
        Assert.AreEqual(marketKey, news[1].MessageKey);
        Assert.AreEqual(marketDraw > 0.002, news[1].IsPositive);
        Assert.IsTrue(news[0].MessageKey.StartsWith(companyPrefix, StringComparison.Ordinal));
        Assert.AreEqual(good, news[0].IsPositive);
        Assert.AreEqual(before[0].Name, news[0].Arguments[0]);
        Assert.AreEqual(12.0, news[0].Arguments[1]);
        Assert.AreEqual(engine.CurrentDate, news[0].Date);
        var after = engine.GetQuotes()[1];
        Assert.AreEqual(before[1].Price, after.PreviousPrice);
        Assert.AreEqual(marketDraw > 0.002, after.Price > after.PreviousPrice);
    }

    /// <summary>Company news keep moving the price for some days, then the effect ends.</summary>
    [TestMethod]
    public void NewsEffectLastsForSomeDays()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom(0.5, 0.5, 0.003, 0.5));
        engine.AdvanceDay();
        for (var day = 0; day < 5; day++)
        {
            engine.AdvanceDay();
            Assert.IsGreaterThan(1.0, engine.GetQuotes()[0].ChangePercent);
        }

        engine.AdvanceDay();
        Assert.IsLessThan(0.5, Math.Abs(engine.GetQuotes()[0].ChangePercent));
    }

    /// <summary>Restarting keeps the remaining price effect of an announcement.</summary>
    [TestMethod]
    [DataRow(0.003, 1)]
    [DataRow(0.009, -1)]
    public void NewsEffectContinuesAfterRestart(double newsDraw, int direction)
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom(0.5, 0.5, newsDraw, 0.5));
        engine.AdvanceDay();
        for (var day = 0; day < 5; day++)
        {
            engine = save.Open(new GameEngineTestRandom());
            engine.AdvanceDay();
            Assert.IsGreaterThan(1.0, direction * engine.GetQuotes()[0].ChangePercent);
        }

        engine = save.Open(new GameEngineTestRandom());
        engine.AdvanceDay();
        Assert.IsLessThan(0.5, Math.Abs(engine.GetQuotes()[0].ChangePercent));
    }

    /// <summary>Checks interest on funded companies, the audit penalty and its news.</summary>
    [TestMethod]
    public void CreditsInterestAndPersistsAudit()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom(0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.0));
        Assert.AreEqual(GameActionResult.Success, engine.CreateDummyCompany("Reserve"));
        var company = engine.GetDummyCompanies().Single();
        Assert.AreEqual(GameActionResult.Success, engine.DepositToCompany(company.Id, 10_000));
        engine.AdvanceDay();
        var afterAudit = 10_000 * (1 + GameRules.DummyCompanyDailyInterest) * (1 - GameRules.AuditPenaltyRate);
        Assert.AreEqual(afterAudit, engine.GetDummyCompanies().Single().SumInEuro, 1e-8);
        var audit = engine.GetNews().Single();
        Assert.AreEqual("NewsAudit", audit.MessageKey);
        Assert.AreEqual(false, audit.IsPositive);
        Assert.AreEqual(company.Name, audit.Arguments[0]);
        engine.AdvanceDay();
        Assert.AreEqual(afterAudit * (1 + GameRules.DummyCompanyDailyInterest),
            save.Open().GetDummyCompanies().Single().SumInEuro, 1e-8);
    }

    /// <summary>Checks the price floor and cash needed to cover a minimum fee on a tiny sale.</summary>
    [TestMethod]
    public void FloorsPricesAndRejectsSaleWhenCashCannotCoverFee()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        var row = save.Adapter.Get<StockHistory>().Single(price => price.StockId == 1 && price.PriceDate == engine.CurrentDate);
        row.PricePerStock = 0.01;
        save.Adapter.Update(row);
        save.SetCash(5.01);
        engine = save.Open(new GameEngineTestRandom(0.001, 0, 0.009, 1));
        Assert.AreEqual(1L, engine.GetMaximumPurchase(1));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 1));
        Assert.AreEqual(GameActionResult.InsufficientFunds, engine.Sell(1, 1));
        engine.ApplyCheat("BAERENMARKT");
        Assert.AreEqual(0.01, engine.GetQuotes()[0].Price);
        engine.AdvanceDay();
        Assert.AreEqual(0.01, engine.GetQuotes()[0].Price);
    }

    /// <summary>Verifies daily market invariants, history retention and timing over three years.</summary>
    [TestMethod]
    [DataRow(19)]
    [DataRow(73)]
    [DataRow(2026)]
    public void ThreeYearSimulationPreservesMarketInvariants(int seed)
    {
        using var save = new GameEngineTestSave(24);
        var engine = save.Open(new Random(seed));
        var start = engine.CurrentDate;
        const int days = 365 * 3;
        var stopwatch = new Stopwatch();
        var newsKeys = new HashSet<string>();
        using var connection = new SQLiteConnection(save.Adapter.GetConnectionString());
        connection.Open();
        using var invariants = new SQLiteCommand("""
            WITH Trades AS (
                SELECT MerchantId, StockId, Amount FROM Bought WHERE Deleted = 0
                UNION ALL
                SELECT MerchantId, StockId, -Amount FROM Sold WHERE Deleted = 0
            ), Holdings AS (
                SELECT MerchantId, StockId, SUM(Amount) AS Held FROM Trades GROUP BY MerchantId, StockId
            ), Totals AS (
                SELECT StockId, SUM(Held) AS UsedShares FROM Holdings GROUP BY StockId
            )
            SELECT (SELECT COUNT(*) FROM Stock LEFT JOIN Totals ON Totals.StockId = Stock.Id
                    WHERE Used < 0 OR Used > Total OR Used <> COALESCE(UsedShares, 0)) +
                   (SELECT COUNT(*) FROM Holdings WHERE Held < 0) +
                   (SELECT COUNT(*) FROM Merchant WHERE LiquidFundsInEuro < 0)
            """, connection);

        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        Assert.AreEqual(GameActionResult.Success, engine.CreateDummyCompany("Reserve"));
        Assert.AreEqual(GameActionResult.Success, engine.DepositToCompany(engine.GetDummyCompanies().Single().Id, 5_000));
        for (var day = 0; day < days; day++)
        {
            stopwatch.Start();
            engine.AdvanceDay();
            stopwatch.Stop();

            Assert.AreEqual(start.AddDays(day + 1), engine.CurrentDate);
            Assert.AreEqual(0L, Convert.ToInt64(invariants.ExecuteScalar()), $"Seed {seed}, day {day + 1}");
            Assert.IsTrue(engine.GetQuotes().All(quote => double.IsFinite(quote.Price) && quote.Price >= 0.01
                && quote.AvailableShares >= 0 && quote.AvailableShares <= quote.TotalShares));
            Assert.IsTrue(engine.Cash >= 0);
            foreach (var item in engine.GetNews().TakeWhile(item => item.Date == engine.CurrentDate))
            {
                newsKeys.Add(item.MessageKey);
            }
        }

        var average = stopwatch.Elapsed.TotalMilliseconds / days;
        Console.WriteLine($"Seed {seed}, 24 stocks, {days} days, {average:F2} ms per AdvanceDay.");
        Assert.IsLessThan(100.0, average);
        var cutoff = engine.CurrentDate.AddDays(-GameRules.HistoryDays);
        var rows = save.Adapter.Get<StockHistory>();
        Assert.AreEqual(24 * (GameRules.HistoryDays + 1), rows.Count);
        Assert.AreEqual(cutoff, rows.Min(row => row.PriceDate));
        Assert.HasCount(GameRules.HistoryDays + 1, engine.GetPriceHistory(1, int.MaxValue));
        Assert.AreEqual(cutoff, engine.GetPriceHistory(1, int.MaxValue)[0].Date);
        var purchases = save.Adapter.Get<Bought>().Where(row => row.DateBought >= start).ToLookup(row => row.MerchantId);
        var sales = save.Adapter.Get<Sold>().ToLookup(row => row.MerchantId);
        Assert.IsTrue(purchases.Any(group => group.Key != GameRules.PlayerMerchantId));
        Assert.IsTrue(sales.Any(group => group.Key != GameRules.PlayerMerchantId));
        foreach (var merchant in save.Adapter.Get<Merchant>().Where(merchant => merchant.Id != GameRules.PlayerMerchantId))
        {
            var spent = purchases[merchant.Id].Sum(row =>
            {
                var volume = row.Amount * row.ValuePerStockInEuro;
                return volume + engine.GetOrderFee(volume);
            });
            var earned = sales[merchant.Id].Sum(row =>
            {
                var volume = row.Amount * row.ValuePerStockInEuro;
                return volume - engine.GetOrderFee(volume);
            });
            Assert.AreEqual(GameRules.StartCash - spent + earned, merchant.LiquidFundsInEuro, 1e-8);
        }

        for (var variant = 1; variant <= 6; variant++)
        {
            Assert.Contains($"NewsCompanyGood{variant}", newsKeys);
            Assert.Contains($"NewsCompanyBad{variant}", newsKeys);
        }

        Assert.HasCount(100, engine.GetNews());
        Assert.IsTrue(engine.GetNews().SequenceEqual(engine.GetNews().OrderByDescending(news => news.Date)));
        var reopened = save.Open();
        Assert.AreEqual(engine.CurrentDate, reopened.CurrentDate);
        Assert.AreEqual(engine.NetWorth, reopened.NetWorth, 1e-8);
        CollectionAssert.AreEqual(engine.GetQuotes().ToArray(), reopened.GetQuotes().ToArray());
        Assert.IsEmpty(reopened.GetNews());
    }
}
