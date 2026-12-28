// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DatabaseAdapterTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for the database adapter.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.IO;

using Languages.Implementation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Database.Generic;
using StockExchangeGame.Database.Models;

/// <summary>
/// Tests for the database adapter.
/// </summary>
[TestClass]
public sealed class DatabaseAdapterTests
{
    private string databasePath = string.Empty;
    private DatabaseAdapter adapter = null!;

    /// <summary>Creates a new database.</summary>
    [TestInitialize]
    public void Initialize()
    {
        this.databasePath = Path.Combine(Path.GetTempPath(), $"StockGameTest_{Guid.NewGuid():N}.sqlite3");
        var languageManager = new LanguageManager();
        languageManager.SetCurrentLanguage("en-US");
        this.adapter = new DatabaseAdapter(languageManager.GetCurrentLanguage(), this.databasePath);
    }

    /// <summary>Tests that the save stays next to the executable, even if a single file is extracted elsewhere.</summary>
    /// <param name="processPath">The path of the running process.</param>
    /// <param name="expected">The expected folder.</param>
    [TestMethod]
    [DataRow(@"C:\Games\StockExchangeGame.exe", @"C:\Games")]
    [DataRow(@"C:\Games\StockExchangeGame (1).exe", @"C:\Games")]
    [DataRow(@"C:\Program Files\dotnet\dotnet.exe", @"C:\Temp\Extracted")]
    [DataRow(null, @"C:\Temp\Extracted")]
    public void SaveDirectoryIsTheExecutableFolder(string processPath, string expected)
    {
        Assert.AreEqual(expected, DatabaseAdapter.GetSaveDirectory(processPath, @"C:\Temp\Extracted"));
    }

    /// <summary>Tests that a change updates the timestamp once instead of recursing into a stack overflow.</summary>
    [TestMethod]
    public void ModifiedAtDoesNotRecurse()
    {
        var timestamp = new DateTime(2020, 1, 1);
        var merchant = new Merchant { ModifiedAt = timestamp };
        Assert.AreEqual(timestamp, merchant.ModifiedAt);

        var updates = 0;
        merchant.PropertyChanged += (_, e) => updates += e.PropertyName == nameof(Merchant.ModifiedAt) ? 1 : 0;
        merchant.Deleted = true;
        Assert.AreEqual(1, updates);
        Assert.IsGreaterThan(timestamp, merchant.ModifiedAt);
    }

    /// <summary>Removes the database.</summary>
    [TestCleanup]
    public void Cleanup()
    {
        File.Delete(this.databasePath);
    }

    /// <summary>All entity types survive an insert, read, update and delete.</summary>
    [TestMethod]
    public void AllEntitiesRoundTrip()
    {
        var date = new DateTime(2026, 3, 4);
        this.RoundTrip(new Merchant { Id = 1, Name = "Ö'Neil", LiquidFundsInEuro = 1234.56 }, m => m.LiquidFundsInEuro == 1234.56 && m.Name == "Ö'Neil");
        this.RoundTrip(new Stock { Id = 1, Name = "A", Total = 5000, Used = 3, StockMarketId = 2 }, s => s.Total == 5000 && s.Used == 3 && s.StockMarketId == 2);
        this.RoundTrip(new StockHistory { Id = 1, StockId = 4, PriceDate = date, PricePerStock = 0.123456 }, h => h.PriceDate == date && h.PricePerStock == 0.123456);
        this.RoundTrip(new StockMarket { Id = 1, Name = "M" }, m => m.Name == "M");
        this.RoundTrip(new Bought { Id = 1, StockId = 2, MerchantId = 3, Amount = 4, DateBought = date, ValuePerStockInEuro = 5.5 }, b => b.DateBought == date && b.Amount == 4 && b.ValuePerStockInEuro == 5.5);
        this.RoundTrip(new Sold { Id = 1, StockId = 2, MerchantId = 3, Amount = 4, DateSold = date, ValuePerStockInEuro = 5.5 }, s => s.DateSold == date && s.Amount == 4 && s.ValuePerStockInEuro == 5.5);
        this.RoundTrip(new Taxes { Id = 1, MerchantId = 2, DateTaxWasDue = date, DueInEuro = 10.5, PayedInEuro = 0.25 }, t => t.DateTaxWasDue == date && t.DueInEuro == 10.5 && t.PayedInEuro == 0.25);
        this.RoundTrip(new DummyCompany { Id = 1, Name = "D", MerchantId = 7, Active = true, SumInEuro = 9.5 }, d => d.Active && d.MerchantId == 7 && d.SumInEuro == 9.5);
        this.RoundTrip(new Names { Id = 1, Name = "N" }, n => n.Name == "N");
        this.RoundTrip(new Surnames { Id = 1, Name = "S" }, s => s.Name == "S");
        this.RoundTrip(new CompanyNames { Id = 1, Name = "C" }, c => c.Name == "C");
        this.RoundTrip(new CompanyEndings { Id = 1, Name = "AG" }, c => c.Name == "AG");
    }

    /// <summary>A failed transaction leaves no rows behind and the adapter stays usable.</summary>
    [TestMethod]
    public void FailedTransactionIsRolledBack()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => this.adapter.ExecuteInTransaction(() =>
        {
            this.adapter.Insert(new StockMarket { Id = 1, Name = "M" });
            throw new InvalidOperationException();
        }));

        Assert.AreEqual(0, this.adapter.Count<StockMarket>());
        this.adapter.ExecuteInTransaction(() => this.adapter.Insert(new StockMarket { Id = 1, Name = "M" }));
        Assert.AreEqual(1, this.adapter.Count<StockMarket>());
    }

    /// <summary>A failed command does not leave the connection open.</summary>
    [TestMethod]
    public void AdapterIsUsableAfterFailedInsert()
    {
        this.adapter.Insert(new StockMarket { Id = 1, Name = "M" });
        Assert.Throws<Exception>(() => this.adapter.Insert(new StockMarket { Id = 1, Name = "M" }));
        Assert.AreEqual(1, this.adapter.Count<StockMarket>());
    }

    /// <summary>Only the history before the date is purged.</summary>
    [TestMethod]
    public void PurgeKeepsNewerHistory()
    {
        var date = new DateTime(2026, 3, 4);
        this.adapter.Insert(new StockHistory { Id = 1, StockId = 1, PriceDate = date.AddDays(-1), PricePerStock = 1 });
        this.adapter.Insert(new StockHistory { Id = 2, StockId = 1, PriceDate = date, PricePerStock = 2 });
        Assert.AreEqual(1, this.adapter.PurgeStockHistory(date));
        Assert.AreEqual(2, this.adapter.Get<StockHistory>()[0].Id);
    }

    private void RoundTrip<T>(T entity, Func<T, bool> isEqual)
        where T : AbstractEntity
    {
        Assert.AreEqual(1, this.adapter.Insert(entity), typeof(T).Name);
        Assert.IsTrue(isEqual(this.adapter.Get<T>(entity.Id)), typeof(T).Name);
        Assert.AreEqual(1, this.adapter.Update(entity), typeof(T).Name);
        Assert.IsTrue(isEqual(this.adapter.Get<T>()[0]), typeof(T).Name);
        Assert.AreEqual(1, this.adapter.Delete(entity), typeof(T).Name);
        Assert.IsTrue(this.adapter.Get<T>(entity.Id).Deleted, typeof(T).Name);
        this.adapter.Truncate<T>();
        Assert.AreEqual(0, this.adapter.Count<T>(), typeof(T).Name);
    }
}
