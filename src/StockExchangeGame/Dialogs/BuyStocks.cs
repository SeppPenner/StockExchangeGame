// --------------------------------------------------------------------------------------------------------------------
// <copyright file="BuyStocks.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The dialog for purchasing shares.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Lets the player choose and purchase shares.</summary>
public sealed class BuyStocks : Form
{
    /// <summary>Initializes the purchase dialog.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="language">The current language.</param>
    /// <param name="stockId">The optional initial stock.</param>
    public BuyStocks(IGameEngine engine, ILanguage language, long? stockId = null)
    {
        var layout = new DialogLayout(this, language, "BuyTitle");
        var stocks = layout.Choose("stockChoice", "Stock", engine.GetQuotes()
            .Where(quote => quote.AvailableShares > 0), quote => quote.StockId == stockId, nameof(StockQuote.Name));

        long Maximum() => stocks.SelectedItem is StockQuote stock ? engine.GetMaximumPurchase(stock.StockId) : 0;

        var amount = layout.AddAmount("Shares", 0, "Maximum", () => Maximum());
        amount.SetAmount(Maximum() > 0 ? 1 : 0);
        var price = layout.AddValue("priceValue", "Price");
        var fee = layout.AddValue("feeValue", "Fee");
        var total = layout.AddValue("totalValue", "Total");
        var cash = layout.AddValue("cashAfterValue", "CashAfter");
        layout.Finish(engine, () =>
        {
            var quote = stocks.SelectedItem is StockQuote selected
                ? engine.GetQuotes(selected.MarketId).FirstOrDefault(item => item.StockId == selected.StockId)
                : null;
            var volume = amount.TryRead(out var shares) ? (double)shares * (quote?.Price ?? 0) : 0;
            var orderFee = volume > 0 ? engine.GetOrderFee(volume) : 0;
            price.Text = quote == null ? string.Empty : layout.Money(quote.Price);
            fee.Text = layout.Money(orderFee);
            total.Text = layout.Money(volume + orderFee);
            cash.Text = layout.Money(engine.Cash - (volume + orderFee));
        }, () =>
        {
            if (stocks.SelectedItem is not StockQuote stock)
            {
                return GameActionResult.NotFound;
            }

            return amount.TryRead(out var shares) && shares > 0
                ? engine.Buy(stock.StockId, (long)shares)
                : GameActionResult.InvalidAmount;
        }, stocks, amount);
    }
}
