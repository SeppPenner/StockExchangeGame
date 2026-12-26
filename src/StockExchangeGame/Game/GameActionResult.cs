// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GameActionResult.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The possible results of a player action.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

/// <summary>
/// The possible results of a player action. The UI shows the language word "Result" + name, e.g. "ResultSuccess".
/// </summary>
public enum GameActionResult
{
    /// <summary>The action was executed.</summary>
    Success,

    /// <summary>The amount of shares is not positive or too large.</summary>
    InvalidAmount,

    /// <summary>The sum of money is not a positive finite number.</summary>
    InvalidSum,

    /// <summary>The name is empty, too long or already used.</summary>
    InvalidName,

    /// <summary>The player does not have enough cash.</summary>
    InsufficientFunds,

    /// <summary>The market does not have enough free shares.</summary>
    NotEnoughSharesAvailable,

    /// <summary>The player does not own enough shares.</summary>
    NotEnoughSharesOwned,

    /// <summary>The dummy company does not hold enough money.</summary>
    NotEnoughCompanyFunds,

    /// <summary>The stake in the company is too small for a capital increase.</summary>
    StakeTooSmall,

    /// <summary>The stock, company or tax entry does not exist.</summary>
    NotFound,

    /// <summary>The game is over, only a new game can be started.</summary>
    GameOver
}
