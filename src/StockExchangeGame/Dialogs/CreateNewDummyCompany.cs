// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CreateNewDummyCompany.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The dialog for creating a shell company.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Lets the player name and create a shell company.</summary>
public sealed class CreateNewDummyCompany : Form
{
    /// <summary>Initializes the company creation dialog.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="language">The current language.</param>
    public CreateNewDummyCompany(IGameEngine engine, ILanguage language)
    {
        var layout = new DialogLayout(this, language, "CreateTitle");
        var name = new TextBox { Name = "companyNameInput", MaxLength = GameRules.MaximumNameLength };
        layout.AddField("CompanyName", name);
        layout.AddValue("feeValue", "Fee").Text = layout.Money(GameRules.DummyCompanyFee);
        var cash = layout.AddValue("cashAfterValue", "CashAfterCompany");
        layout.AddNote("companyRulesNote", string.Format(layout.Culture, layout.Word("CompanyRules"),
            GameRules.DummyCompanyDailyInterest.ToString("P2", layout.Culture),
            GameRules.AuditProbability.ToString("P2", layout.Culture),
            GameRules.AuditPenaltyRate.ToString("P0", layout.Culture)));

        layout.Finish(engine, () => cash.Text = layout.Money(engine.Cash - GameRules.DummyCompanyFee),
            () => engine.CreateDummyCompany(name.Text.Trim()), name);
    }
}
