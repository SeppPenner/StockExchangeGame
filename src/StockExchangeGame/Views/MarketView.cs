// --------------------------------------------------------------------------------------------------------------------
// <copyright file="MarketView.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The live quotes, price history and trading controls.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Dialogs;
using StockExchangeGame.Game;

/// <summary>Displays the market and opens order dialogs for the selected stock.</summary>
public partial class MarketView : UserControl, IView
{
    /// <summary>The available price history windows.</summary>
    private static readonly int[] HistoryWindows = [30, 90, 180, 365];

    /// <summary>The translation keys corresponding to the grid columns.</summary>
    private static readonly string[] ColumnKeys =
        ["MarketStockName", "MarketExchange", "MarketPrice", "MarketChange", "MarketCompanyValue", "MarketAvailable", "MarketOwned"];

    /// <summary>The game providing quotes and history.</summary>
    private readonly IGameEngine engine;

    /// <summary>The current language source.</summary>
    private readonly ILanguageManager languageManager;

    /// <summary>The current filtered, sorted quote snapshot.</summary>
    private StockQuote[] quotes = [];

    /// <summary>The currently displayed market options.</summary>
    private MarketOption[] marketOptions = [];

    /// <summary>The culture used by the current snapshot.</summary>
    private CultureInfo culture;

    /// <summary>The column by which rows are sorted.</summary>
    private int sortColumn;

    /// <summary>Whether the selected column is sorted in reverse.</summary>
    private bool descending;

    /// <summary>Whether controls are being updated as a batch.</summary>
    private bool refreshing;

    /// <summary>Initializes the market view.</summary>
    /// <param name="engine">The current game.</param>
    /// <param name="languageManager">The language source.</param>
    public MarketView(IGameEngine engine, ILanguageManager languageManager)
    {
        this.engine = engine;
        this.languageManager = languageManager;
        this.InitializeComponent();
        this.gridQuotes.CellValueNeeded += this.ReadQuoteCell;
        this.gridQuotes.CellFormatting += this.FormatQuoteCell;
        this.gridQuotes.ColumnHeaderMouseClick += this.SortQuotes;
        this.gridQuotes.CurrentCellChanged += (_, _) => this.RefreshDetails();
        this.gridQuotes.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                this.OpenOrder(true);
            }
        };
        this.comboBoxMarkets.SelectedIndexChanged += (_, _) =>
        {
            if (!this.refreshing)
            {
                this.RefreshQuotes(false);
            }
        };
        this.textBoxSearch.TextChanged += (_, _) => this.RefreshQuotes(false);
        this.comboBoxHistory.SelectedIndexChanged += (_, _) => this.RefreshDetails();
        this.buttonBuy.EnabledChanged += (_, _) => UiTheme.StyleButton(this.buttonBuy, this.buttonBuy.Enabled);
        this.buttonBuy.Click += (_, _) => this.OpenOrder(true);
        this.buttonSell.Click += (_, _) => this.OpenOrder(false);
        this.ApplyLanguage();
    }

    /// <summary>Gets the current language.</summary>
    private ILanguage Language => this.languageManager.GetCurrentLanguage();

    /// <summary>Gets the quote for the current row.</summary>
    private StockQuote SelectedQuote
    {
        get
        {
            int index = this.gridQuotes.CurrentCell?.RowIndex ?? -1;
            return index >= 0 && index < this.quotes.Length ? this.quotes[index] : null;
        }
    }

    /// <inheritdoc />
    public bool CanClose() => true;

    /// <inheritdoc />
    public void ApplyLanguage()
    {
        var language = this.Language;
        this.culture = UiTheme.Culture(language);
        this.labelMarkets.Text = language.GetWord("MarketExchange");
        this.comboBoxMarkets.AccessibleName = this.labelMarkets.Text;
        this.labelSearch.Text = language.GetWord("MarketSearch");
        this.textBoxSearch.AccessibleName = this.labelSearch.Text;
        this.labelEmptyQuotes.Text = language.GetWord("MarketNoQuotes");
        this.labelChart.Text = language.GetWord("MarketPriceHistory");
        this.chartPrice.AccessibleName = this.labelChart.Text;
        this.comboBoxHistory.AccessibleName = language.GetWord("MarketHistoryRange");
        this.labelTotalShares.Text = language.GetWord("MarketTotalShares");
        this.labelAvailableShares.Text = language.GetWord("MarketAvailable");
        this.labelOwnedShares.Text = language.GetWord("MarketOwned");
        this.buttonBuy.Text = language.GetWord("MarketBuy");
        this.buttonSell.Text = language.GetWord("MarketSell");
        for (int index = 0; index < ColumnKeys.Length; index++)
        {
            this.gridQuotes.Columns[index].HeaderText = language.GetWord(ColumnKeys[index]);
        }

        int range = Math.Max(0, this.comboBoxHistory.SelectedIndex);
        this.refreshing = true;
        try
        {
            this.comboBoxHistory.Items.Clear();
            this.comboBoxHistory.Items.AddRange(HistoryWindows
                .Select(days => string.Format(this.culture, language.GetWord("MarketHistoryDays"), days)).ToArray());
            this.comboBoxHistory.SelectedIndex = range;
        }
        finally
        {
            this.refreshing = false;
        }

        this.RefreshData();
    }

    /// <inheritdoc />
    public void RefreshData() => this.RefreshQuotes(true);

    /// <summary>Updates the virtual grid and retains the current quote when it remains visible.</summary>
    /// <param name="preserveScroll">Whether to retain the viewport during a background refresh.</param>
    private void RefreshQuotes(bool preserveScroll)
    {
        long? stockId = this.SelectedQuote?.StockId;
        int firstRow = this.gridQuotes.FirstDisplayedScrollingRowIndex;
        int horizontalOffset = this.gridQuotes.HorizontalScrollingOffset;
        int currentColumn = this.gridQuotes.CurrentCell?.ColumnIndex ?? 0;
        this.refreshing = true;
        this.gridQuotes.SuspendLayout();
        try
        {
            this.RefreshMarkets();
            var market = this.comboBoxMarkets.SelectedItem as MarketOption;
            string search = this.textBoxSearch.Text.Trim();
            var comparison = Comparer<StockQuote>.Create(this.CompareQuotes);
            var filtered = this.engine.GetQuotes(market?.Id)
                .Where(quote => this.culture.CompareInfo.IndexOf(quote.Name, search, CompareOptions.IgnoreCase) >= 0);
            this.quotes = (this.descending ? filtered.OrderDescending(comparison) : filtered.Order(comparison)).ToArray();
            if (this.gridQuotes.RowCount != this.quotes.Length)
            {
                this.gridQuotes.RowCount = this.quotes.Length;
            }

            this.labelEmptyQuotes.Visible = this.quotes.Length == 0;
            this.gridQuotes.Visible = this.quotes.Length > 0;
            if (this.quotes.Length > 0)
            {
                int selected = Math.Max(0, Array.FindIndex(this.quotes, quote => quote.StockId == stockId));
                var cell = this.gridQuotes.Rows[selected].Cells[currentColumn];
                if (this.gridQuotes.CurrentCell != cell)
                {
                    this.gridQuotes.CurrentCell = cell;
                }

                if (preserveScroll && firstRow >= 0)
                {
                    this.gridQuotes.FirstDisplayedScrollingRowIndex = Math.Min(firstRow, this.quotes.Length - 1);
                    this.gridQuotes.HorizontalScrollingOffset = horizontalOffset;
                }
            }

            this.gridQuotes.Columns[this.sortColumn].HeaderCell.SortGlyphDirection =
                this.descending ? SortOrder.Descending : SortOrder.Ascending;
        }
        finally
        {
            this.refreshing = false;
            this.gridQuotes.ResumeLayout();
            this.gridQuotes.Invalidate();
        }

        this.RefreshDetails();
    }

    /// <summary>Updates the market list while preserving the chosen market.</summary>
    private void RefreshMarkets()
    {
        MarketOption[] updated =
        [
            new(null, this.Language.GetWord("MarketAllMarkets")),
            .. this.engine.GetMarkets().Select(market => new MarketOption(market.Id, market.Name))
        ];
        if (updated.SequenceEqual(this.marketOptions))
        {
            return;
        }

        var current = this.comboBoxMarkets.SelectedItem as MarketOption;
        this.marketOptions = updated;
        this.comboBoxMarkets.BeginUpdate();
        try
        {
            this.comboBoxMarkets.Items.Clear();
            this.comboBoxMarkets.Items.AddRange(updated);
            this.comboBoxMarkets.SelectedIndex = Math.Max(0, Array.FindIndex(updated, market => market.Id == current?.Id));
        }
        finally
        {
            this.comboBoxMarkets.EndUpdate();
        }
    }

    /// <summary>Compares two quotes using the active column and language.</summary>
    /// <param name="left">The first quote.</param>
    /// <param name="right">The second quote.</param>
    /// <returns>The sort comparison result.</returns>
    private int CompareQuotes(StockQuote left, StockQuote right)
    {
        int comparison = this.sortColumn switch
        {
            1 => this.culture.CompareInfo.Compare(left.MarketName, right.MarketName, CompareOptions.IgnoreCase),
            2 => left.Price.CompareTo(right.Price),
            3 => left.ChangePercent.CompareTo(right.ChangePercent),
            4 => left.CompanyValue.CompareTo(right.CompanyValue),
            5 => left.AvailableShares.CompareTo(right.AvailableShares),
            6 => left.OwnedShares.CompareTo(right.OwnedShares),
            _ => this.culture.CompareInfo.Compare(left.Name, right.Name, CompareOptions.IgnoreCase)
        };
        return comparison == 0 ? left.StockId.CompareTo(right.StockId) : comparison;
    }

    /// <summary>Changes or reverses the sort when the player clicks a header.</summary>
    /// <param name="sender">The quote grid.</param>
    /// <param name="e">The header click data.</param>
    private void SortQuotes(object sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || e.ColumnIndex < 0)
        {
            return;
        }

        this.descending = this.sortColumn == e.ColumnIndex && !this.descending;
        this.gridQuotes.Columns[this.sortColumn].HeaderCell.SortGlyphDirection = SortOrder.None;
        this.sortColumn = e.ColumnIndex;
        this.RefreshQuotes(false);
    }

    /// <summary>Provides the values for virtual quote rows.</summary>
    /// <param name="sender">The quote grid.</param>
    /// <param name="e">The requested cell.</param>
    private void ReadQuoteCell(object sender, DataGridViewCellValueEventArgs e)
    {
        if ((uint)e.RowIndex >= (uint)this.quotes.Length)
        {
            return;
        }

        var quote = this.quotes[e.RowIndex];
        e.Value = e.ColumnIndex switch
        {
            0 => quote.Name,
            1 => quote.MarketName,
            2 => UiTheme.Money(quote.Price, this.culture),
            3 => UiTheme.Change(quote.ChangePercent, this.culture),
            4 => quote.CompanyValue.ToString("C0", this.culture),
            5 => quote.AvailableShares.ToString("N0", this.culture),
            6 => quote.OwnedShares.ToString("N0", this.culture),
            _ => null
        };
    }

    /// <summary>Sets the color of gains and losses.</summary>
    /// <param name="sender">The quote grid.</param>
    /// <param name="e">The formatted cell.</param>
    private void FormatQuoteCell(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex == 3 && (uint)e.RowIndex < (uint)this.quotes.Length)
        {
            var color = ChangeColor(this.quotes[e.RowIndex].ChangePercent);
            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;
        }
    }

    /// <summary>Resolves the display color for a price change.</summary>
    /// <param name="change">The change in percentage points.</param>
    /// <returns>The gain, loss or neutral color.</returns>
    private static Color ChangeColor(double change) =>
        change > 0 ? UiTheme.Positive : change < 0 ? UiTheme.Negative : UiTheme.MutedText;

    /// <summary>Refreshes the chart, figures and actions for the current quote.</summary>
    private void RefreshDetails()
    {
        if (this.refreshing)
        {
            return;
        }

        var quote = this.SelectedQuote;
        var language = this.Language;
        this.labelStockName.Text = quote?.Name ?? language.GetWord("MarketNoSelection");
        this.labelStockExchange.Text = quote?.MarketName ?? string.Empty;
        this.labelStockPrice.Text = quote == null ? string.Empty : UiTheme.Money(quote.Price, this.culture);
        this.labelStockChange.Text = quote == null ? string.Empty : UiTheme.Change(quote.ChangePercent, this.culture);
        this.labelStockChange.ForeColor = ChangeColor(quote?.ChangePercent ?? 0);
        this.labelTotalValue.Text = quote?.TotalShares.ToString("N0", this.culture) ?? string.Empty;
        this.labelAvailableValue.Text = quote?.AvailableShares.ToString("N0", this.culture) ?? string.Empty;
        this.labelOwnedValue.Text = quote?.OwnedShares.ToString("N0", this.culture) ?? string.Empty;
        this.buttonBuy.Enabled = quote != null && this.engine.GetMaximumPurchase(quote.StockId) > 0;
        this.buttonSell.Enabled = !this.engine.IsGameOver && quote?.OwnedShares > 0;
        this.comboBoxHistory.Enabled = quote != null;
        int window = HistoryWindows[Math.Max(0, this.comboBoxHistory.SelectedIndex)];
        this.chartPrice.SetData(quote == null ? [] : this.engine.GetPriceHistory(quote.StockId, window),
            this.culture, language.GetWord("MarketNoHistory"));
    }

    /// <summary>Opens the appropriate order dialog for the current quote.</summary>
    /// <param name="buy">Whether to open a buy order.</param>
    private void OpenOrder(bool buy)
    {
        if ((buy ? this.buttonBuy.Enabled : this.buttonSell.Enabled) && this.SelectedQuote is { } quote)
        {
            using Form order = buy
                ? new BuyStocks(this.engine, this.Language, quote.StockId)
                : new SellStocks(this.engine, this.Language, quote.StockId);
            order.ShowDialog(this);
        }
    }

    /// <summary>Identifies a market in the filter list.</summary>
    /// <param name="Id">The market identifier, or null for all markets.</param>
    /// <param name="Name">The displayed market name.</param>
    private sealed record MarketOption(long? Id, string Name)
    {
        /// <inheritdoc />
        public override string ToString() => this.Name;
    }
}
