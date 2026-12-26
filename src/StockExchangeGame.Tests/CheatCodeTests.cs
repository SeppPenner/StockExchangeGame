// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CheatCodeTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for the cheat codes and the typed cheat buffer.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Game;

/// <summary>Tests the code buffer and persistent cheat effects.</summary>
[TestClass]
public sealed class CheatCodeTests
{
    /// <summary>Recognizes every code at the end of mixed-case input and clears after a match.</summary>
    [TestMethod]
    [DataRow("GELDREGEN")]
    [DataRow("MOTHERLODE")]
    [DataRow("DAGOBERT")]
    [DataRow("STEUERFREI")]
    [DataRow("BULLRUN")]
    [DataRow("BAERENMARKT")]
    public void BufferRecognizesCodes(string code)
    {
        var buffer = new CheatCodeBuffer();
        foreach (var character in new string('x', 1_000) + code.ToLowerInvariant()[..^1])
        {
            Assert.IsNull(buffer.Append(character));
        }

        Assert.IsNull(buffer.Append('2'));
        Assert.AreEqual(code, buffer.Append(code[^1]));
        Assert.IsNull(buffer.Append(code[^1]));
        foreach (var character in code[..^1])
        {
            Assert.IsNull(buffer.Append(character));
        }

        Assert.AreEqual(code, buffer.Append(code[^1]));
    }

    /// <summary>Credits each money cheat tax-free, with cash persisted and the session flag set.</summary>
    [TestMethod]
    [DataRow("  Geldregen ", 10_000.0)]
    [DataRow("motherlode", 50_000.0)]
    [DataRow("DAGOBERT", 1_000_000.0)]
    public void MoneyCheatsPersist(string code, double amount)
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        var changes = 0;
        engine.StateChanged += (_, _) => changes++;
        Assert.AreEqual(new CheatResult(CheatEffect.None, 0), engine.ApplyCheat("unknown"));
        Assert.IsFalse(engine.CheatsUsed);
        Assert.AreEqual(0, changes);
        Assert.AreEqual(new CheatResult(CheatEffect.Money, amount), engine.ApplyCheat(code));
        Assert.IsTrue(engine.CheatsUsed);
        Assert.AreEqual(1, changes);
        var reopened = save.Open();
        Assert.AreEqual(GameRules.StartCash + amount, reopened.Cash);
        Assert.IsEmpty(reopened.GetOpenTaxes());
        Assert.IsFalse(reopened.CheatsUsed);
    }

    /// <summary>Clears the player's outstanding claims without spending cash.</summary>
    [TestMethod]
    public void TaxesCheatForgetsOpenClaims()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        save.AddTax(1, engine.CurrentDate.AddDays(-1), 200, 30);
        save.AddTax(2, engine.CurrentDate.AddDays(1), 100);
        engine = save.Open();
        Assert.AreEqual(2, engine.GetOpenTaxes().Count);
        Assert.AreEqual(new CheatResult(CheatEffect.TaxesCleared, 0), engine.ApplyCheat("steuerfrei"));
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.IsEmpty(engine.GetOpenTaxes());
        Assert.IsEmpty(save.Open().GetOpenTaxes());
    }

    /// <summary>Changes every current quote and preserves the previous day's history.</summary>
    [TestMethod]
    [DataRow("BULLRUN", CheatEffect.BullMarket, 1.2)]
    [DataRow("BAERENMARKT", CheatEffect.BearMarket, 0.8)]
    public void PriceCheatsPersist(string code, CheatEffect effect, double multiplier)
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        var quotes = engine.GetQuotes();
        Assert.AreEqual(new CheatResult(effect, 0), engine.ApplyCheat(code));
        var reopened = save.Open();
        foreach (var quote in reopened.GetQuotes())
        {
            var before = quotes.Single(row => row.StockId == quote.StockId);
            Assert.AreEqual(before.Price * multiplier, quote.Price, 1e-10);
            Assert.AreEqual(before.PreviousPrice, quote.PreviousPrice, 1e-10);
            Assert.AreEqual(180, reopened.GetPriceHistory(quote.StockId, int.MaxValue).Count);
        }

        Assert.AreEqual(engine.CurrentDate, reopened.CurrentDate);
    }

    /// <summary>Extreme quotes reached through the price cheat keep the holdings finite and tradable.</summary>
    [TestMethod]
    public void ExtremeBullMarketKeepsHoldingsTradable()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        save.Adapter.ExecuteInTransaction(() =>
        {
            for (var index = 0; index < 3_900; index++)
            {
                engine.ApplyCheat("BULLRUN");
            }
        });

        engine = save.Open();
        Assert.IsTrue(double.IsFinite(engine.NetWorth));
        Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 100));
        Assert.IsTrue(double.IsFinite(engine.Cash));
    }

    /// <summary>Keeps billions in cheat proceeds usable for purchases and company transfers after restart.</summary>
    [TestMethod]
    public void RepeatedDagobertKeepsLargeCashBalancesUsable()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom());
        const int times = 5_000;
        save.Adapter.ExecuteInTransaction(() =>
        {
            for (var index = 0; index < times; index++)
            {
                engine.ApplyCheat("DAGOBERT");
            }
        });

        engine = save.Open(new GameEngineTestRandom());
        Assert.AreEqual(5_000_050_000d, engine.Cash);
        var maximum = engine.GetMaximumPurchase(1);
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, maximum));
        Assert.AreEqual(GameActionResult.Success, engine.CreateDummyCompany("Reserve"));
        var company = engine.GetDummyCompanies().Single();
        Assert.AreEqual(GameActionResult.Success, engine.DepositToCompany(company.Id, 4_000_000_000d));
        engine = save.Open(new GameEngineTestRandom());
        Assert.AreEqual(GameActionResult.Success, engine.WithdrawFromCompany(company.Id, 4_000_000_000d));
        engine.AdvanceDay();
        Assert.IsTrue(double.IsFinite(engine.NetWorth));
    }
}
