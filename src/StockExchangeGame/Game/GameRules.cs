// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GameRules.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The constants of the game rules.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

/// <summary>
/// The constants of the game rules.
/// </summary>
public static class GameRules
{
    /// <summary>The merchant identifier of the player, all other merchants are computer opponents.</summary>
    public const long PlayerMerchantId = 1;

    /// <summary>The cash the player starts with in euro.</summary>
    public const double StartCash = 50_000;

    /// <summary>The net worth in euro the player has to reach to win.</summary>
    public const double TargetNetWorth = 1_000_000;

    /// <summary>The order fee as share of the order volume.</summary>
    public const double OrderFeeRate = 0.0025;

    /// <summary>The minimum order fee in euro.</summary>
    public const double MinimumOrderFee = 5;

    /// <summary>The tax rate on realized profits.</summary>
    public const double TaxRate = 0.25;

    /// <summary>The days until a tax claim is due.</summary>
    public const int TaxDueDays = 30;

    /// <summary>The penalty on overdue taxes that is added when they are collected automatically.</summary>
    public const double TaxPenaltyRate = 0.1;

    /// <summary>The fee to create a dummy company in euro.</summary>
    public const double DummyCompanyFee = 1_000;

    /// <summary>The daily interest rate of money in dummy companies.</summary>
    public const double DummyCompanyDailyInterest = 0.0003;

    /// <summary>The daily probability of an audit for a dummy company that holds money.</summary>
    public const double AuditProbability = 0.004;

    /// <summary>The share of the company money that is lost in an audit.</summary>
    public const double AuditPenaltyRate = 0.3;

    /// <summary>The stake a player needs to push a capital increase through.</summary>
    public const double CapitalIncreaseMinimumStake = 0.1;

    /// <summary>The new shares of a capital increase relative to the existing shares at most.</summary>
    public const double CapitalIncreaseMaximumShare = 0.5;

    /// <summary>The days of price history that are kept.</summary>
    public const int HistoryDays = 365;

    /// <summary>The maximum length of player and company names.</summary>
    public const int MaximumNameLength = 40;
}
