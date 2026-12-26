// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SellStocks.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The dialog for selling shares.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System;
using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Lets the player sell shares from their portfolio.</summary>
public sealed class SellStocks : Form
{
    /// <summary>Initializes the sale dialog.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="language">The current language.</param>
    /// <param name="stockId">The optional initial stock.</param>
    public SellStocks(IGameEngine engine, ILanguage language, long? stockId = null)
    {
        var layout = new DialogLayout(this, language, "SellTitle");
        var stocks = layout.Choose("stockChoice", "Stock", engine.GetPortfolio()
            .Where(position => position.Amount > 0), position => position.StockId == stockId, nameof(PortfolioPosition.Name));

        PortfolioPosition SelectedPosition() => stocks.SelectedItem is PortfolioPosition selected
            ? engine.GetPortfolio().FirstOrDefault(item => item.StockId == selected.StockId)
            : null;

        var amount = layout.AddAmount("Shares", 0, "All", () => SelectedPosition()?.Amount ?? 0);
        amount.SetAmount(stocks.SelectedItem == null ? 0 : 1);
        var price = layout.AddValue("priceValue", "Price");
        var proceeds = layout.AddValue("proceedsValue", "Proceeds");
        var fee = layout.AddValue("feeValue", "Fee");
        var tax = layout.AddValue("taxValue", "EstimatedTax");
        layout.Finish(engine, () =>
        {
            var position = SelectedPosition();
            var shares = amount.TryRead(out var parsed) ? (double)parsed : 0;
            var volume = shares * (position?.CurrentPrice ?? 0);
            var orderFee = volume > 0 ? engine.GetOrderFee(volume) : 0;
            var profit = volume - shares * (position?.AveragePurchasePrice ?? 0);
            price.Text = position == null ? string.Empty : layout.Money(position.CurrentPrice);
            proceeds.Text = layout.Money(volume - orderFee);
            fee.Text = layout.Money(orderFee);
            tax.Text = layout.Money(Math.Max(0, profit) * GameRules.TaxRate);
        }, () =>
        {
            if (stocks.SelectedItem is not PortfolioPosition position)
            {
                return GameActionResult.NotFound;
            }

            return amount.TryRead(out var shares) && shares > 0
                ? engine.Sell(position.StockId, (long)shares)
                : GameActionResult.InvalidAmount;
        }, stocks, amount);
    }
}
