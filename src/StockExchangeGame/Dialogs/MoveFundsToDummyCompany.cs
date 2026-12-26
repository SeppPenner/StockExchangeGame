// --------------------------------------------------------------------------------------------------------------------
// <copyright file="MoveFundsToDummyCompany.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The dialog for transferring money between cash and a shell company.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System;
using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Lets the player deposit or withdraw money from a shell company.</summary>
public sealed class MoveFundsToDummyCompany : Form
{
    /// <summary>Initializes the transfer dialog.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="language">The current language.</param>
    /// <param name="companyId">The optional initial company.</param>
    public MoveFundsToDummyCompany(IGameEngine engine, ILanguage language, long? companyId = null)
    {
        var layout = new DialogLayout(this, language, "TransferTitle");
        var companies = layout.Choose("companyChoice", "Company", engine.GetDummyCompanies(),
            company => company.Id == companyId, nameof(DummyCompanyInfo.Name));
        var directions = layout.Choose("directionChoice", "Direction",
            new[] { layout.Word("Deposit"), layout.Word("Withdraw") }, _ => false);
        if (engine.Cash < 0.01 && engine.GetDummyCompanies().Any(company => company.SumInEuro >= 0.01))
        {
            directions.SelectedIndex = 1;
        }

        double SourceBalance()
        {
            if (companies.SelectedItem is not DummyCompanyInfo selected)
            {
                return 0;
            }

            var company = engine.GetDummyCompanies().FirstOrDefault(item => item.Id == selected.Id);
            return company == null ? 0 : directions.SelectedIndex == 0 ? engine.Cash : company.SumInEuro;
        }

        decimal Maximum()
        {
            var funds = Math.Max(0, SourceBalance());
            if (funds >= (double)decimal.MaxValue)
            {
                return decimal.MaxValue;
            }

            var value = (decimal)funds;
            var cents = value > decimal.MaxValue / 100 ? value : decimal.Floor(value * 100) / 100;
            return (double)cents > funds && cents >= 0.01m ? cents - 0.01m : cents;
        }

        var amount = layout.AddAmount("TransferAmount", 2, "Maximum", Maximum);
        var available = layout.AddValue("availableValue", "Available");
        var remaining = layout.AddValue("remainingValue", "Remaining");
        layout.Finish(engine, () =>
        {
            var balance = SourceBalance();
            available.Text = layout.Money(balance);
            remaining.Text = amount.TryRead(out var sum) ? layout.Money(balance - (double)sum) : string.Empty;
        }, () =>
        {
            if (companies.SelectedItem is not DummyCompanyInfo company)
            {
                return GameActionResult.NotFound;
            }

            if (!amount.TryRead(out var sum) || sum <= 0)
            {
                return GameActionResult.InvalidSum;
            }

            return directions.SelectedIndex == 0
                ? engine.DepositToCompany(company.Id, (double)sum)
                : engine.WithdrawFromCompany(company.Id, (double)sum);
        }, companies, directions, amount);
    }
}
