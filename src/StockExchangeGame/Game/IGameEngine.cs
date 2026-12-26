// --------------------------------------------------------------------------------------------------------------------
// <copyright file="IGameEngine.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The interface of the game engine.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

using System;
using System.Collections.Generic;

using StockExchangeGame.Database.Models;

/// <summary>
/// The game engine. It is not thread safe and is only used from the UI thread. All changes are written to the database.
/// </summary>
public interface IGameEngine
{
    /// <summary>Raised after every change of the game state.</summary>
    event EventHandler StateChanged;

    /// <summary>Raised once when the player reaches the target net worth.</summary>
    event EventHandler GoalReached;

    /// <summary>Raised once when the player goes bankrupt.</summary>
    event EventHandler PlayerBankrupt;

    /// <summary>Gets the current game date.</summary>
    DateTime CurrentDate { get; }

    /// <summary>Gets the player name.</summary>
    string PlayerName { get; }

    /// <summary>Gets the cash of the player in euro.</summary>
    double Cash { get; }

    /// <summary>Gets the value of all shares of the player in euro.</summary>
    double PortfolioValue { get; }

    /// <summary>Gets cash plus shares plus dummy company money minus open taxes in euro.</summary>
    double NetWorth { get; }

    /// <summary>Gets a value indicating whether the target net worth was reached.</summary>
    bool IsGoalReached { get; }

    /// <summary>Gets a value indicating whether the player is bankrupt.</summary>
    bool IsGameOver { get; }

    /// <summary>Gets a value indicating whether a cheat was used since the engine was started or a new game began.</summary>
    bool CheatsUsed { get; }

    /// <summary>Deletes the running game and starts a new one with fresh sample data.</summary>
    /// <param name="playerName">The player name.</param>
    /// <returns><see cref="GameActionResult.Success"/> or <see cref="GameActionResult.InvalidName"/>.</returns>
    GameActionResult NewGame(string playerName);

    /// <summary>Simulates one trading day. Does nothing when the game is over.</summary>
    void AdvanceDay();

    /// <summary>Gets all stock markets.</summary>
    /// <returns>The markets.</returns>
    IReadOnlyList<StockMarket> GetMarkets();

    /// <summary>Gets the quotes ordered by name.</summary>
    /// <param name="marketId">The market or null for all markets.</param>
    /// <returns>The quotes.</returns>
    IReadOnlyList<StockQuote> GetQuotes(long? marketId = null);

    /// <summary>Gets the price history of a stock, oldest first, the current price is the last entry.</summary>
    /// <param name="stockId">The stock identifier.</param>
    /// <param name="maximumDays">The maximum number of entries.</param>
    /// <returns>The history, empty if the stock is unknown.</returns>
    IReadOnlyList<PricePoint> GetPriceHistory(long stockId, int maximumDays);

    /// <summary>Gets the portfolio of the player.</summary>
    /// <returns>The positions with at least one share.</returns>
    IReadOnlyList<PortfolioPosition> GetPortfolio();

    /// <summary>Gets the purchases of the player, newest first.</summary>
    /// <returns>The purchases.</returns>
    IReadOnlyList<TradeRecord> GetPurchases();

    /// <summary>Gets the sales of the player, newest first.</summary>
    /// <returns>The sales.</returns>
    IReadOnlyList<TradeRecord> GetSales();

    /// <summary>Gets the active dummy companies of the player.</summary>
    /// <returns>The dummy companies.</returns>
    IReadOnlyList<DummyCompanyInfo> GetDummyCompanies();

    /// <summary>Gets the unpaid taxes of the player, earliest due date first.</summary>
    /// <returns>The open taxes.</returns>
    IReadOnlyList<OpenTax> GetOpenTaxes();

    /// <summary>Gets the ranking of the player and all computer opponents.</summary>
    /// <returns>The ranking.</returns>
    IReadOnlyList<RankingEntry> GetRanking();

    /// <summary>Gets the latest news of this session, newest first, at most 100.</summary>
    /// <returns>The news.</returns>
    IReadOnlyList<GameNews> GetNews();

    /// <summary>Gets the fee for an order.</summary>
    /// <param name="orderVolume">The order volume in euro.</param>
    /// <returns>The fee in euro.</returns>
    double GetOrderFee(double orderVolume);

    /// <summary>Gets the amount of shares the player can buy at most, limited by cash including the fee and free shares.</summary>
    /// <param name="stockId">The stock identifier.</param>
    /// <returns>The amount.</returns>
    long GetMaximumPurchase(long stockId);

    /// <summary>Buys shares.</summary>
    /// <param name="stockId">The stock identifier.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The result.</returns>
    GameActionResult Buy(long stockId, long amount);

    /// <summary>Sells shares. A profit against the average purchase price creates a tax claim.</summary>
    /// <param name="stockId">The stock identifier.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The result.</returns>
    GameActionResult Sell(long stockId, long amount);

    /// <summary>Pays an open tax claim completely.</summary>
    /// <param name="taxId">The tax identifier.</param>
    /// <returns>The result.</returns>
    GameActionResult PayTax(long taxId);

    /// <summary>Creates a dummy company for <see cref="GameRules.DummyCompanyFee"/>.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The result.</returns>
    GameActionResult CreateDummyCompany(string name);

    /// <summary>Moves cash of the player to a dummy company.</summary>
    /// <param name="companyId">The company identifier.</param>
    /// <param name="sumInEuro">The sum in euro.</param>
    /// <returns>The result.</returns>
    GameActionResult DepositToCompany(long companyId, double sumInEuro);

    /// <summary>Moves money of a dummy company back to the player.</summary>
    /// <param name="companyId">The company identifier.</param>
    /// <param name="sumInEuro">The sum in euro.</param>
    /// <returns>The result.</returns>
    GameActionResult WithdrawFromCompany(long companyId, double sumInEuro);

    /// <summary>Issues new shares of a company the player has a stake in. The new shares are free on the market, the price is diluted.</summary>
    /// <param name="stockId">The stock identifier.</param>
    /// <param name="newShares">The amount of new shares.</param>
    /// <returns>The result.</returns>
    GameActionResult IncreaseCapital(long stockId, long newShares);

    /// <summary>Applies a secret cheat code, upper and lower case and surrounding spaces do not matter.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The effect.</returns>
    CheatResult ApplyCheat(string code);
}
