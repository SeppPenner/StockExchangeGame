// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CheatCodeBuffer.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Recognizes secret codes in typed input.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

#nullable enable

namespace StockExchangeGame.Game;

using System;
using System.Linq;

/// <summary>Recognizes cheat codes at the end of a stream of typed letters.</summary>
public sealed class CheatCodeBuffer
{
    /// <summary>The longest code that can currently be recognized.</summary>
    private static readonly int MaximumLength = CheatCodes.Entries.Keys.Max(code => code.Length);

    /// <summary>The most recent letters.</summary>
    private string letters = string.Empty;

    /// <summary>Appends a letter and clears the buffer if a code matches.</summary>
    /// <param name="c">The typed character. Characters other than letters are ignored.</param>
    /// <returns>The canonical code, or null until one matches.</returns>
    public string? Append(char c)
    {
        if (!char.IsLetter(c))
        {
            return null;
        }

        this.letters += c;
        if (this.letters.Length > MaximumLength)
        {
            this.letters = this.letters[^MaximumLength..];
        }

        foreach (var code in CheatCodes.Entries.Keys)
        {
            if (this.letters.EndsWith(code, StringComparison.OrdinalIgnoreCase))
            {
                this.letters = string.Empty;
                return code;
            }
        }

        return null;
    }
}
