// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CheatConsole.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A prompt for entering a secret code.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using Languages.Interfaces;

/// <summary>Collects a secret code for the main window to apply.</summary>
internal sealed class CheatConsole : PromptDialog
{
    /// <summary>Initializes the code entry prompt.</summary>
    /// <param name="language">The current language.</param>
    internal CheatConsole(ILanguage language)
        : base(language, "CheatConsole", "CheatConsoleTitle", "CheatConsoleDescription", "CheatConsoleApply", "CheatConsoleCancel")
    {
        this.AddInput(language.GetWord("CheatConsoleCode"), "textBoxCheatCode", 128);
    }

    /// <summary>Gets the code entered by the player.</summary>
    internal string Code => this.Input.Text.Trim();
}
