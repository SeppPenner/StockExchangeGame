// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GameModels.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The read models the game engine hands to the UI.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

using System;
using System.Collections.Generic;

/// <summary>The result of entering a cheat code.</summary>
/// <param name="Effect">The effect, <see cref="CheatEffect.None"/> if the code is unknown.</param>
/// <param name="AmountInEuro">The money the player received, 0 for other effects.</param>
public sealed record CheatResult(CheatEffect Effect, double AmountInEuro);

/// <summary>The current quote of a stock.</summary>
/// <param name="StockId">The stock identifier.</param>
/// <param name="Name">The name.</param>
/// <param name="MarketId">The stock market identifier.</param>
/// <param name="MarketName">The stock market name.</param>
/// <param name="Price">The current price in euro.</param>
/// <param name="PreviousPrice">The price of the previous day in euro.</param>
/// <param name="TotalShares">All shares of the company.</param>
/// <param name="AvailableShares">The shares that can be bought.</param>
/// <param name="OwnedShares">The shares the player owns.</param>
public sealed record StockQuote(
    long StockId,
    string Name,
    long MarketId,
    string MarketName,
    double Price,
    double PreviousPrice,
    long TotalShares,
    long AvailableShares,
    long OwnedShares)
{
    /// <summary>Gets the change to the previous day in percent.</summary>
    public double ChangePercent => this.PreviousPrice > 0 ? (this.Price / this.PreviousPrice - 1) * 100 : 0;

    /// <summary>Gets the total value of the company in euro, all shares at the current price.</summary>
    public double CompanyValue => this.TotalShares * this.Price;
}

/// <summary>A price at a date.</summary>
/// <param name="Date">The date.</param>
/// <param name="Price">The price in euro.</param>
public sealed record PricePoint(DateTime Date, double Price);

/// <summary>A position in the portfolio of the player.</summary>
/// <param name="StockId">The stock identifier.</param>
/// <param name="Name">The stock name.</param>
/// <param name="Amount">The amount of shares.</param>
/// <param name="AveragePurchasePrice">The average purchase price in euro.</param>
/// <param name="CurrentPrice">The current price in euro.</param>
public sealed record PortfolioPosition(long StockId, string Name, long Amount, double AveragePurchasePrice, double CurrentPrice)
{
    /// <summary>Gets the current value in euro.</summary>
    public double CurrentValue => this.Amount * this.CurrentPrice;

    /// <summary>Gets the unrealized profit in euro.</summary>
    public double Profit => this.Amount * (this.CurrentPrice - this.AveragePurchasePrice);
}

/// <summary>A purchase or sale of the player.</summary>
/// <param name="Date">The game date.</param>
/// <param name="StockName">The stock name.</param>
/// <param name="Amount">The amount of shares.</param>
/// <param name="PricePerShare">The price per share in euro.</param>
public sealed record TradeRecord(DateTime Date, string StockName, long Amount, double PricePerShare)
{
    /// <summary>Gets the total in euro without fees.</summary>
    public double Total => this.Amount * this.PricePerShare;
}

/// <summary>A dummy company of the player.</summary>
/// <param name="Id">The identifier.</param>
/// <param name="Name">The name.</param>
/// <param name="SumInEuro">The money in the company in euro.</param>
public sealed record DummyCompanyInfo(long Id, string Name, double SumInEuro);

/// <summary>An open tax claim against the player.</summary>
/// <param name="Id">The identifier.</param>
/// <param name="DueDate">The due date.</param>
/// <param name="OpenAmount">The amount that is still to pay in euro.</param>
/// <param name="IsOverdue">A value indicating whether the due date is over.</param>
public sealed record OpenTax(long Id, DateTime DueDate, double OpenAmount, bool IsOverdue);

/// <summary>An entry in the ranking of all merchants.</summary>
/// <param name="Rank">The rank, starting with 1.</param>
/// <param name="Name">The merchant name.</param>
/// <param name="NetWorth">The net worth in euro.</param>
/// <param name="IsPlayer">A value indicating whether this is the player.</param>
public sealed record RankingEntry(int Rank, string Name, double NetWorth, bool IsPlayer);

/// <summary>A news message. The text is the language word <paramref name="MessageKey"/> formatted with the arguments.</summary>
/// <param name="Date">The game date.</param>
/// <param name="MessageKey">The key in the language files, always starting with "News".</param>
/// <param name="Arguments">The format arguments.</param>
/// <param name="IsPositive">True for good news, false for bad news, null for neutral news.</param>
public sealed record GameNews(DateTime Date, string MessageKey, IReadOnlyList<object> Arguments, bool? IsPositive);
