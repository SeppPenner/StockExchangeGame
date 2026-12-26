// --------------------------------------------------------------------------------------------------------------------
// <copyright file="CapitalIncrease.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The dialog for issuing new shares.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Lets eligible shareholders issue new shares.</summary>
public sealed class CapitalIncrease : Form
{
    /// <summary>Initializes the capital increase dialog.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="language">The current language.</param>
    /// <param name="stockId">The optional initial stock.</param>
    public CapitalIncrease(IGameEngine engine, ILanguage language, long? stockId = null)
    {
        var layout = new DialogLayout(this, language, "CapitalTitle");
        var stocks = layout.Choose("stockChoice", "Stock", engine.GetQuotes()
            .Where(quote => GameDisplay.MaximumIssue(quote) > 0), quote => quote.StockId == stockId, nameof(StockQuote.Name));

        StockQuote SelectedQuote() => stocks.SelectedItem is StockQuote selected
            ? engine.GetQuotes(selected.MarketId).FirstOrDefault(item => item.StockId == selected.StockId)
            : null;

        decimal Maximum() => SelectedQuote() is StockQuote quote ? GameDisplay.MaximumIssue(quote) : 0;

        var amount = layout.AddAmount("NewShares", 0, "Maximum", Maximum);
        amount.SetAmount(stocks.SelectedItem == null ? 0 : 1);
        var maximum = layout.AddValue("maximumSharesValue", "MaximumShares");
        var price = layout.AddValue("dilutedPriceValue", "DilutedPrice");
        var stake = layout.AddValue("stakeAfterValue", "StakeAfter");
        layout.AddNote("dilutionNote", layout.Word("Dilution"));
        layout.Finish(engine, () =>
        {
            var quote = SelectedQuote();
            var limit = quote == null ? 0 : GameDisplay.MaximumIssue(quote);
            maximum.Text = limit.ToString("N0", layout.Culture);
            if (quote == null || !amount.TryRead(out var shares) || shares > limit)
            {
                price.Text = string.Empty;
                stake.Text = string.Empty;
                return;
            }

            var newTotal = quote.TotalShares + (double)shares;
            price.Text = layout.Money(GameEngine.GetDilutedPrice(quote.Price, quote.TotalShares, (long)shares));
            stake.Text = (quote.OwnedShares / newTotal).ToString("P2", layout.Culture);
        }, () =>
        {
            if (stocks.SelectedItem is not StockQuote stock)
            {
                return GameActionResult.NotFound;
            }

            return amount.TryRead(out var shares) && shares > 0
                ? engine.IncreaseCapital(stock.StockId, (long)shares)
                : GameActionResult.InvalidAmount;
        }, stocks, amount);
    }
}
