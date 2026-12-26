// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PriceSimulator.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Simulates stock prices and market news.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

#nullable enable

namespace StockExchangeGame.Game;

using System;
using System.Collections.Generic;

/// <summary>Generates daily price changes and market news from the supplied random source.</summary>
internal sealed class PriceSimulator(Random random)
{
    /// <summary>The smallest quoted price.</summary>
    internal const double MinimumPrice = 0.01;

    /// <summary>Leaves room to value every stock at the largest supported share count and sum the results.</summary>
    private const double MaximumPrice = double.MaxValue / long.MaxValue / int.MaxValue / 4;

    /// <summary>The days a price keeps moving in the direction of company news, so players can react to them.</summary>
    internal const int NewsEffectDays = 5;

    /// <summary>The daily follow-up move relative to the logarithmic news jump.</summary>
    private const double NewsEffectRate = 0.12;

    /// <summary>The daily follow-up move and the remaining days by stock.</summary>
    private readonly Dictionary<long, (double LogChange, int Days)> newsEffects = [];

    /// <summary>Restores only follow-up effects that are still active on the next trading day.</summary>
    internal void RestoreNewsEffects(IEnumerable<(long StockId, double Jump, int DaysLeft)> effects)
    {
        this.newsEffects.Clear();
        foreach (var (stockId, jump, daysLeft) in effects)
        {
            this.SetNewsEffect(stockId, jump, daysLeft);
        }
    }

    /// <summary>Starts or restores the follow-up movement from a jump in price.</summary>
    private void SetNewsEffect(long stockId, double jump, int daysLeft) =>
        this.newsEffects[stockId] = (Math.Log(1 + jump) * NewsEffectRate, daysLeft);

    /// <summary>Draws the day's broad market change, with rare crashes and booms.</summary>
    /// <returns>A fractional price change, or zero on a normal day.</returns>
    internal double DrawMarketChange()
    {
        var draw = random.NextDouble();
        if (draw < 0.002)
        {
            return -0.15;
        }

        return draw < 0.004 ? 0.12 : 0;
    }

    /// <summary>Draws a stock's next price and an optional company announcement.</summary>
    /// <param name="stockId">The identifier used to derive the volatility.</param>
    /// <param name="currentPrice">The last price in euro.</param>
    /// <param name="referencePrice">The average price of the recent past the stock is slightly drawn to.</param>
    /// <param name="marketChange">The fractional change shared by all stocks.</param>
    /// <returns>The new price, the optional news key and the company news change in percent.</returns>
    internal (double Price, string? MessageKey, double NewsJump) NextPrice(
        long stockId, double currentPrice, double referencePrice, double marketChange)
    {
        var volatility = 0.012 + stockId % 19 * 0.0015;
        var logPrice = Math.Log(currentPrice);
        var reversion = 0.0015 * (Math.Log(referencePrice) - logPrice);
        var logChange = 0.0004 + reversion + (random.NextDouble() * 2 - 1) * volatility;

        if (this.newsEffects.Remove(stockId, out var effect))
        {
            logChange += effect.LogChange;
            if (effect.Days > 1)
            {
                this.newsEffects[stockId] = (effect.LogChange, effect.Days - 1);
            }
        }

        string? key = null;
        var jump = 0.0;
        var newsDraw = random.NextDouble();
        if (newsDraw < 0.012)
        {
            var positive = newsDraw < 0.006;
            jump = (0.06 + random.NextDouble() * 0.12) * (positive ? 1 : -1);
            this.SetNewsEffect(stockId, jump, NewsEffectDays);
            key = (positive ? "NewsCompanyGood" : "NewsCompanyBad") + random.Next(1, 7);
        }

        logChange += Math.Log(1 + marketChange) + Math.Log(1 + jump);
        return (KeepPriceFinite(Math.Exp(logPrice + logChange)), key, jump);
    }

    /// <summary>Constrains a computed price to a positive finite value.</summary>
    /// <param name="price">The computed price.</param>
    /// <returns>The usable quote.</returns>
    internal static double KeepPriceFinite(double price)
    {
        return double.IsNaN(price) ? MinimumPrice : Math.Clamp(price, MinimumPrice, MaximumPrice);
    }
}
