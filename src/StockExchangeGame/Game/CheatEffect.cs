// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CheatEffect.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The effects of the secret cheat codes.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

/// <summary>
/// The effects of the secret cheat codes. The UI shows the language word "Cheat" + name, e.g. "CheatMoney".
/// </summary>
public enum CheatEffect
{
    /// <summary>The code is unknown.</summary>
    None,

    /// <summary>The player received money.</summary>
    Money,

    /// <summary>All open taxes were paid off for free.</summary>
    TaxesCleared,

    /// <summary>All prices went up.</summary>
    BullMarket,

    /// <summary>All prices went down.</summary>
    BearMarket
}
