// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CheatCodes.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The secret codes and their effects.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Game;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

/// <summary>Defines the secret codes and their effects.</summary>
public static class CheatCodes
{
    /// <summary>Gets the result of each code, indexed without regard to case.</summary>
    internal static IReadOnlyDictionary<string, CheatResult> Entries { get; } =
        new ReadOnlyDictionary<string, CheatResult>(new Dictionary<string, CheatResult>(StringComparer.OrdinalIgnoreCase)
        {
            ["GELDREGEN"] = new(CheatEffect.Money, 10_000),
            ["MOTHERLODE"] = new(CheatEffect.Money, 50_000),
            ["DAGOBERT"] = new(CheatEffect.Money, 1_000_000),
            ["STEUERFREI"] = new(CheatEffect.TaxesCleared, 0),
            ["BULLRUN"] = new(CheatEffect.BullMarket, 0),
            ["BAERENMARKT"] = new(CheatEffect.BearMarket, 0)
        });
}
