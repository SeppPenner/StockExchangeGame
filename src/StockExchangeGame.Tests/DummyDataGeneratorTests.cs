// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DummyDataGeneratorTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   SQLite integration tests for new game data.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Languages.Implementation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Database.Generic;
using StockExchangeGame.Database.Models;
using StockExchangeGame.DummyData;
using StockExchangeGame.Game;

/// <summary>Verifies the data and transaction used to start a new game.</summary>
[TestClass]
public sealed class DummyDataGeneratorTests
{
    private static readonly DateTime GameDate = new(2028, 3, 10, 14, 30, 0);
    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                typeInfo =>
                {
                    if (typeof(AbstractEntity).IsAssignableFrom(typeInfo.Type))
                    {
                        var timestamp = typeInfo.Properties.Single(property => property.Name == nameof(AbstractEntity.ModifiedAt));
                        typeInfo.Properties.Remove(timestamp);
                    }
                }
            }
        }
    };

    private string databasePath = string.Empty;
    private DatabaseAdapter adapter = null!;

    /// <summary>Gets the test context used to report the generation time.</summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>Creates a temporary SQLite database.</summary>
    [TestInitialize]
    public void Initialize()
    {
        this.databasePath = Path.Combine(Path.GetTempPath(), $"StockGameSeedTest_{Guid.NewGuid():N}.sqlite3");
        var languages = new LanguageManager();
        languages.SetCurrentLanguage("en-US");
        this.adapter = new DatabaseAdapter(languages.GetCurrentLanguage(), this.databasePath);
    }

    /// <summary>Removes the test database.</summary>
    [TestCleanup]
    public void Cleanup()
    {
        File.Delete(this.databasePath);
    }

    /// <summary>Several random seeds create complete and playable games within three seconds.</summary>
    /// <param name="seed">The random seed for the new game.</param>
    [TestMethod]
    [DataRow(0)]
    [DataRow(42)]
    [DataRow(-427)]
    [DataRow(int.MaxValue)]
    public void GeneratesPlayableData(int seed)
    {
        var generator = new DummyDataGenerator(this.adapter, new Random(seed));
        var timer = Stopwatch.StartNew();
        generator.GenerateDummyData("  Zoë O'Neil  ", GameDate);
        timer.Stop();
        this.TestContext.WriteLine($"Seed {seed} generated in {timer.Elapsed.TotalMilliseconds:F0} ms.");
        Assert.IsLessThan(TimeSpan.FromSeconds(3), timer.Elapsed);

        var stocks = this.ReadRows<Stock>();
        var history = this.ReadRows<StockHistory>();
        var currentPrices = this.AssertMarketsAndHistory(stocks, history);
        this.AssertMerchantPortfolios(stocks, history, currentPrices);

        Assert.HasCount(6, this.ReadRows<DummyCompany>());
        Assert.HasCount(3, this.ReadRows<Taxes>());
        Assert.IsGreaterThanOrEqualTo(20, this.ReadRows<Names>().Select(row => row.Name).Distinct().Count());
        Assert.IsGreaterThanOrEqualTo(20, this.ReadRows<Surnames>().Select(row => row.Name).Distinct().Count());
        Assert.IsGreaterThanOrEqualTo(20, this.ReadRows<CompanyNames>().Select(row => row.Name).Distinct().Count());

        var endings = this.ReadRows<CompanyEndings>().Select(row => row.Name).ToArray();
        CollectionAssert.AreEqual(
            new[]
            {
                "e.K.", "e. Kfm.", "e. Kfr.", "OHG", "EWIV", "KG", "GmbH", "gGmbH", "UG", "AG", "SE",
                "VVaG", "eG", "SCE", "eGmbH", "eGmuH", "KGaA", " GmbH & Co.KG", "AG & Co.KG",
                "GmbH & Co.KGaA", "AG & Co.KGaA", "GbR", "SUP", "Limited & Co.KG", "Stiftung & Co.KG",
                "Stiftung GmbH & Co.KG", "UG(haftungsbeschränkt) & Co.KG", "Eigenbetrieb", "Einzelunternehmen",
                "e.V.", "AöR", "KöR", "Regiebetrieb", "Stiftung", "gAG", "InvAG", "KGaA", "GmbH & Co.OHG",
                "AG & Co.OHG", "Partenreederei", "PartG", "PartG mbB", "Stille Gesellschaft", "SE & Co.KGaA",
                "PartG mbB", "Stiftung & Co.KGaA", "REIT-AG"
            },
            endings);
    }

    /// <summary>Two fresh random sources with the same seed produce the same game data.</summary>
    [TestMethod]
    public void SameSeedRecreatesAllGameData()
    {
        new DummyDataGenerator(this.adapter, new Random(73)).GenerateDummyData("Taylor", GameDate);
        var original = this.GetSnapshot();

        new DummyDataGenerator(this.adapter, new Random(73)).GenerateDummyData("Taylor", GameDate);
        CollectionAssert.AreEqual(original, this.GetSnapshot());

        new DummyDataGenerator(this.adapter, new Random(74)).GenerateDummyData("Taylor", GameDate);
        CollectionAssert.AreNotEqual(original, this.GetSnapshot());
    }

    /// <summary>Calling the same generator twice removes old rows from all 12 tables.</summary>
    [TestMethod]
    public void ReplacesEveryTableOnSecondCall()
    {
        var generator = new DummyDataGenerator(this.adapter, new Random(83));
        generator.GenerateDummyData("First player", GameDate);
        this.AddStaleRow<Bought>();
        this.AddStaleRow<Sold>();
        this.AddStaleRow<Taxes>();
        this.AddStaleRow<DummyCompany>();
        this.AddStaleRow<StockHistory>();
        this.AddStaleRow<Stock>();
        this.AddStaleRow<StockMarket>();
        this.AddStaleRow<Merchant>();
        this.AddStaleRow<Names>();
        this.AddStaleRow<Surnames>();
        this.AddStaleRow<CompanyNames>();
        this.AddStaleRow<CompanyEndings>();

        var nextGameDate = GameDate.AddYears(2);
        generator.GenerateDummyData("Second player", nextGameDate);
        Assert.AreEqual("Second player", this.adapter.Get<Merchant>(GameRules.PlayerMerchantId).Name);
        var history = this.ReadRows<StockHistory>();
        Assert.AreEqual(nextGameDate.Date.AddDays(-179), history.Min(row => row.PriceDate));
        Assert.AreEqual(nextGameDate.Date, history.Max(row => row.PriceDate));
        // Reading the snapshot checks that every table is free of stale IDs and deleted rows.
        this.GetSnapshot();
    }

    /// <summary>A failed write near the end of generation restores the previous game.</summary>
    [TestMethod]
    public void FailedGenerationRestoresPreviousGame()
    {
        var generator = new DummyDataGenerator(this.adapter, new Random(91));
        generator.GenerateDummyData("Original player", GameDate);
        var original = this.GetSnapshot();
        using (var connection = new SQLiteConnection(this.adapter.GetConnectionString()))
        {
            connection.Open();
            using var command = new SQLiteCommand(
                "CREATE TRIGGER RejectSeedSale BEFORE INSERT ON Sold " +
                "BEGIN SELECT RAISE(ABORT, 'Seed sale rejected'); END", connection);
            command.ExecuteNonQuery();
        }

        Assert.ThrowsExactly<SQLiteException>(() => generator.GenerateDummyData("Replacement player", GameDate.AddDays(1)));
        CollectionAssert.AreEqual(original, this.GetSnapshot());
    }

    /// <summary>Checks market composition, the price paths, and what the player can afford.</summary>
    private Dictionary<long, double> AssertMarketsAndHistory(Stock[] stocks, StockHistory[] history)
    {
        var markets = this.ReadRows<StockMarket>();
        CollectionAssert.AreEqual(new[] { "Frankfurt", "New York", "Tokio", "London" }, markets.Select(row => row.Name).ToArray());
        Assert.HasCount(24, stocks);
        Assert.HasCount(24, stocks.Select(stock => stock.Name).Distinct());
        Assert.HasCount(24 * 180, history);
        foreach (var market in markets)
        {
            Assert.HasCount(6, stocks.Where(stock => stock.StockMarketId == market.Id));
        }

        var volatility = new List<double>();
        var trends = new List<double>();
        var currentPrices = new Dictionary<long, double>();
        var firstDate = GameDate.Date.AddDays(-179);
        foreach (var stock in stocks)
        {
            Assert.IsInRange(5_000L, 200_000L, stock.Total);
            var series = history.Where(row => row.StockId == stock.Id).OrderBy(row => row.PriceDate).ToArray();
            Assert.HasCount(180, series);
            var changes = new List<double>();
            for (var day = 0; day < series.Length; day++)
            {
                Assert.AreEqual(firstDate.AddDays(day), series[day].PriceDate);
                Assert.IsInRange(2.0, 600.0, series[day].PricePerStock);
                if (day > 0)
                {
                    var dailyChange = Math.Abs(series[day].PricePerStock / series[day - 1].PricePerStock - 1);
                    Assert.IsLessThan(0.05, dailyChange, stock.Name);
                    changes.Add(dailyChange);
                }
            }

            Assert.IsGreaterThan(30, series.Select(row => row.PricePerStock).Distinct().Count(), stock.Name);
            volatility.Add(changes.Average());
            trends.Add(series[^1].PricePerStock / series[0].PricePerStock - 1);
            currentPrices.Add(stock.Id, series[^1].PricePerStock);
        }

        Assert.IsGreaterThan(volatility.Min() * 2, volatility.Max());
        Assert.IsLessThan(-0.02, trends.Min());
        Assert.IsGreaterThan(0.02, trends.Max());
        Assert.IsLessThan(5.0, currentPrices.Values.Min());
        Assert.IsGreaterThan(400.0, currentPrices.Values.Max());
        Assert.IsTrue(stocks.All(stock => currentPrices[stock.Id] + GameRules.MinimumOrderFee <= GameRules.StartCash));
        var affordableStakes = stocks.Count(stock =>
        {
            var shares = (long)Math.Ceiling(stock.Total * GameRules.CapitalIncreaseMinimumStake);
            var price = shares * currentPrices[stock.Id];
            var fee = Math.Max(GameRules.MinimumOrderFee, price * GameRules.OrderFeeRate);
            return shares <= stock.Total - stock.Used && price + fee <= GameRules.StartCash;
        });
        Assert.IsGreaterThanOrEqualTo(3, affordableStakes);
        return currentPrices;
    }

    /// <summary>Checks the ledger, holdings, current wealth, and ancillary records.</summary>
    private void AssertMerchantPortfolios(Stock[] stocks, StockHistory[] history, Dictionary<long, double> currentPrices)
    {
        var merchants = this.ReadRows<Merchant>();
        var purchases = this.ReadRows<Bought>();
        var sales = this.ReadRows<Sold>();
        var companies = this.ReadRows<DummyCompany>();
        var taxes = this.ReadRows<Taxes>();
        var player = merchants.Single(merchant => merchant.Id == GameRules.PlayerMerchantId);
        var opponents = merchants.Where(merchant => merchant.Id != player.Id).ToArray();
        var opponentIds = opponents.Select(merchant => merchant.Id).ToHashSet();
        Assert.AreEqual("Zoë O'Neil", player.Name);
        Assert.AreEqual(GameRules.StartCash, player.LiquidFundsInEuro);
        Assert.HasCount(6, opponents);
        Assert.HasCount(6, opponents.Select(merchant => merchant.Name).Distinct());
        Assert.IsNotEmpty(purchases);
        Assert.IsNotEmpty(sales);
        Assert.IsTrue(companies.All(row => opponentIds.Contains(row.MerchantId) && row.Active &&
            row.SumInEuro > 0 && row.Name.Length <= GameRules.MaximumNameLength));
        Assert.IsTrue(taxes.All(row => opponentIds.Contains(row.MerchantId) && row.DueInEuro > 0 &&
            row.PayedInEuro == row.DueInEuro && row.DateTaxWasDue <= GameDate.Date));

        var historicPrices = history.ToDictionary(row => (row.StockId, row.PriceDate), row => row.PricePerStock);
        var trades = purchases.Select(row => (row.MerchantId, row.StockId, Date: row.DateBought, Change: row.Amount, row.ValuePerStockInEuro))
            .Concat(sales.Select(row => (row.MerchantId, row.StockId, Date: row.DateSold, Change: -row.Amount, row.ValuePerStockInEuro)))
            .OrderBy(trade => trade.Date)
            .ThenBy(trade => trade.Change)
            .ToArray();

        Assert.IsTrue(purchases.All(row => row.Amount > 0));
        Assert.IsTrue(sales.All(row => row.Amount > 0));
        var holdings = new Dictionary<(long MerchantId, long StockId), long>();
        foreach (var trade in trades)
        {
            Assert.Contains(trade.MerchantId, opponentIds);
            Assert.AreEqual(historicPrices[(trade.StockId, trade.Date)], trade.ValuePerStockInEuro);
            var position = (trade.MerchantId, trade.StockId);
            var balance = holdings.GetValueOrDefault(position) + trade.Change;
            Assert.IsGreaterThanOrEqualTo(0L, balance);
            holdings[position] = balance;
        }

        foreach (var opponent in opponents)
        {
            Assert.HasCount(1, companies.Where(company => company.MerchantId == opponent.Id));
            var portfolioValue = holdings.Where(pair => pair.Key.MerchantId == opponent.Id)
                .Sum(pair => pair.Value * currentPrices[pair.Key.StockId]);
            Assert.IsGreaterThan(0.0, portfolioValue);
            Assert.IsGreaterThan(0.0, opponent.LiquidFundsInEuro);
            Assert.IsInRange(40_000.0, 400_000.0, opponent.LiquidFundsInEuro + portfolioValue);
        }

        foreach (var stock in stocks)
        {
            Assert.AreEqual(holdings.Where(pair => pair.Key.StockId == stock.Id).Sum(pair => pair.Value), stock.Used);
            Assert.IsInRange(0.0, stock.Total * 0.4, (double)stock.Used);
        }
    }

    /// <summary>Reads all rows and checks the metadata shared by every seeded table.</summary>
    private T[] ReadRows<T>()
        where T : AbstractEntity
    {
        var rows = this.adapter.Get<T>().OrderBy(row => row.Id).ToArray();
        Assert.IsNotEmpty(rows, typeof(T).Name);
        for (var index = 0; index < rows.Length; index++)
        {
            Assert.AreEqual(index + 1L, rows[index].Id, typeof(T).Name);
            Assert.AreNotEqual(default, rows[index].CreatedAt, typeof(T).Name);
            Assert.IsFalse(rows[index].Deleted, typeof(T).Name);
        }

        return rows;
    }

    /// <summary>Inserts a deleted row at an ID outside the seeded range.</summary>
    private void AddStaleRow<T>()
        where T : AbstractEntity
    {
        var row = this.adapter.Get<T>(1);
        row.Id = 10_000;
        row.Deleted = true;
        this.adapter.Insert(row);
    }

    /// <summary>Captures the game data from every table in ID order.</summary>
    private string[] GetSnapshot() =>
    [
        this.SnapshotTable<Bought>(), this.SnapshotTable<Sold>(), this.SnapshotTable<Taxes>(),
        this.SnapshotTable<DummyCompany>(), this.SnapshotTable<StockHistory>(), this.SnapshotTable<Stock>(),
        this.SnapshotTable<StockMarket>(), this.SnapshotTable<Merchant>(), this.SnapshotTable<Names>(),
        this.SnapshotTable<Surnames>(), this.SnapshotTable<CompanyNames>(), this.SnapshotTable<CompanyEndings>()
    ];

    /// <summary>Serializes a table with database-managed modification timestamps excluded.</summary>
    private string SnapshotTable<T>()
        where T : AbstractEntity
    {
        return JsonSerializer.Serialize(this.ReadRows<T>(), SnapshotOptions);
    }
}
