// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PersonalView.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The player portfolio, activity and account actions.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

using Serilog;

using StockExchangeGame.Dialogs;
using StockExchangeGame.Game;

/// <summary>Shows the player's holdings, trade history, shell companies and taxes.</summary>
public partial class PersonalView : UserControl, IView
{
    /// <summary>The source of all player data and actions.</summary>
    private readonly IGameEngine engine;

    /// <summary>The language manager for the view.</summary>
    private readonly ILanguageManager languageManager;

    /// <summary>The active language.</summary>
    private ILanguage language;

    /// <summary>The display culture, including the euro symbol.</summary>
    private CultureInfo culture;

    /// <summary>The IDs of holdings eligible for a capital increase.</summary>
    private HashSet<long> eligibleStocks = new();

    /// <summary>The open tax claims from the most recent refresh.</summary>
    private IReadOnlyList<OpenTax> openTaxes = Array.Empty<OpenTax>();

    /// <summary>The purchases shown on the last refresh.</summary>
    private IReadOnlyList<TradeRecord> purchases = Array.Empty<TradeRecord>();

    /// <summary>The sales shown on the last refresh.</summary>
    private IReadOnlyList<TradeRecord> sales = Array.Empty<TradeRecord>();

    /// <summary>Indicates that grid selection events are part of a refresh.</summary>
    private bool refreshing;

    /// <summary>Initializes the personal view.</summary>
    /// <param name="engine">The game engine.</param>
    /// <param name="languageManager">The current language manager.</param>
    public PersonalView(IGameEngine engine, ILanguageManager languageManager)
    {
        this.engine = engine;
        this.languageManager = languageManager;
        this.InitializeComponent();
        this.portfolioGrid.SelectionChanged += (_, _) => this.UpdateSelectionActions();
        this.taxesGrid.SelectionChanged += (_, _) => this.UpdateSelectionActions();
        this.portfolioGrid.CellFormatting += this.FormatProfit;
        this.taxesGrid.CellFormatting += this.FormatTax;
        this.ApplyLanguage();
        this.RefreshData();
    }

    /// <inheritdoc/>
    public bool CanClose() => true;

    /// <inheritdoc/>
    public void ApplyLanguage()
    {
        this.language = this.languageManager.GetCurrentLanguage();
        this.culture = GameDisplay.Culture(this.language);
        this.ApplyControlLanguage(this);
        this.SetCash();
        this.taxActionLabel.Visible = false;
    }

    /// <inheritdoc/>
    public void RefreshData()
    {
        this.refreshing = true;
        try
        {
            var quotes = this.engine.GetQuotes();
            this.eligibleStocks = quotes.Where(quote => GameDisplay.MaximumIssue(quote) > 0)
                .Select(quote => quote.StockId).ToHashSet();
            this.openTaxes = this.engine.GetOpenTaxes();
            var companies = this.engine.GetDummyCompanies();
            this.SetCash();
            this.portfolioGrid.UpdateRows(this.engine.GetPortfolio().Select(position => new GridEntry(position.StockId,
                new object[] { position.Name, position.Amount, position.AveragePurchasePrice,
                    position.CurrentPrice, position.CurrentValue, position.Profit })));
            UpdateTrades(this.purchasesGrid, ref this.purchases, this.engine.GetPurchases());
            UpdateTrades(this.salesGrid, ref this.sales, this.engine.GetSales());
            this.companiesGrid.UpdateRows(companies.Select(company =>
                new GridEntry(company.Id, new object[] { company.Name, company.SumInEuro })));
            this.taxesGrid.UpdateRows(this.openTaxes.Select(tax =>
                new GridEntry(tax.Id, new object[] { tax.DueDate, tax.OpenAmount, tax.IsOverdue })));

            var active = !this.engine.IsGameOver;
            this.buyButton.Enabled = active && quotes.Any(quote => quote.AvailableShares > 0
                && this.engine.GetMaximumPurchase(quote.StockId) > 0);
            this.createCompanyButton.Enabled = active && this.engine.Cash >= GameRules.DummyCompanyFee;
            this.transferButton.Enabled = active && companies.Count > 0
                && (this.engine.Cash >= 0.01 || companies.Any(company => company.SumInEuro >= 0.01));
        }
        finally
        {
            this.refreshing = false;
        }

        this.UpdateSelectionActions();
    }

    /// <summary>Updates the actions that depend on the selected row.</summary>
    private void UpdateSelectionActions()
    {
        if (this.refreshing)
        {
            return;
        }

        var active = !this.engine.IsGameOver;
        this.sellButton.Enabled = active && this.portfolioGrid.SelectedId != null;
        this.capitalButton.Enabled = active && this.portfolioGrid.SelectedId is long stockId
            && this.eligibleStocks.Contains(stockId);
        this.payTaxButton.Enabled = active && this.taxesGrid.SelectedId is long taxId
            && this.openTaxes.Any(tax => tax.Id == taxId && tax.OpenAmount <= this.engine.Cash);
    }

    /// <summary>Assigns localized text and formats to the named controls.</summary>
    private void ApplyControlLanguage(Control control)
    {
        if (control.Tag is string key)
        {
            control.Text = this.Word(key);
        }

        if (control is PersonalGrid grid)
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.HeaderText = this.Word((string)column.Tag);
                column.DefaultCellStyle.FormatProvider = this.culture;
            }

            grid.Invalidate();
        }

        foreach (Control child in control.Controls)
        {
            this.ApplyControlLanguage(child);
        }
    }

    /// <summary>Refreshes the displayed cash balance.</summary>
    private void SetCash()
    {
        this.cashLabel.Text = string.Format(this.culture, this.Word("Cash"), GameDisplay.Money(this.engine.Cash, this.culture));
    }

    /// <summary>Looks up a localized personal view label.</summary>
    private string Word(string key) => this.language.GetWord("Personal" + key);

    /// <summary>Colors the gain or loss on a portfolio position.</summary>
    private void FormatProfit(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex == this.portfolioGrid.Columns["ProfitColumn"].Index && e.Value is double profit && profit != 0)
        {
            var color = profit > 0 ? UiTheme.Positive : UiTheme.Negative;
            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;
        }
    }

    /// <summary>Highlights overdue claims and formats their status text.</summary>
    private void FormatTax(object sender, DataGridViewCellFormattingEventArgs e)
    {
        var row = this.taxesGrid.Rows[e.RowIndex];
        var overdue = row.Cells["TaxStatusColumn"].Value is true;
        if (overdue)
        {
            e.CellStyle.ForeColor = UiTheme.Negative;
            e.CellStyle.SelectionForeColor = UiTheme.Negative;
        }

        if (e.ColumnIndex == this.taxesGrid.Columns["TaxStatusColumn"].Index)
        {
            e.Value = overdue ? this.Word("Overdue") : string.Empty;
            e.FormattingApplied = true;
        }
    }

    /// <summary>Opens the purchase dialog.</summary>
    private void Buy(object sender, EventArgs e) =>
        this.RunDialog(new BuyStocks(this.engine, this.language, this.portfolioGrid.SelectedId));

    /// <summary>Opens the sale dialog.</summary>
    private void Sell(object sender, EventArgs e) =>
        this.RunDialog(new SellStocks(this.engine, this.language, this.portfolioGrid.SelectedId));

    /// <summary>Opens the capital increase dialog for the selected holding.</summary>
    private void IncreaseCapital(object sender, EventArgs e) =>
        this.RunDialog(new CapitalIncrease(this.engine, this.language, this.portfolioGrid.SelectedId));

    /// <summary>Opens the shell company creation dialog.</summary>
    private void CreateCompany(object sender, EventArgs e) =>
        this.RunDialog(new CreateNewDummyCompany(this.engine, this.language));

    /// <summary>Opens the two-way transfer dialog.</summary>
    private void Transfer(object sender, EventArgs e) =>
        this.RunDialog(new MoveFundsToDummyCompany(this.engine, this.language, this.companiesGrid.SelectedId));

    /// <summary>Pays the selected claim and reports failures in the tax tab.</summary>
    private void PayTax(object sender, EventArgs e)
    {
        if (this.taxesGrid.SelectedId is not long id)
        {
            return;
        }

        string error;
        try
        {
            var result = this.engine.PayTax(id);
            error = result == GameActionResult.Success ? string.Empty : this.language.GetWord("Result" + result);
        }
        catch (SQLiteException exception)
        {
            Log.Error(exception, "Could not save the tax payment.");
            error = this.language.GetWord("GameSaveFailed");
        }

        this.taxActionLabel.Text = error;
        this.taxActionLabel.Visible = error.Length > 0;
        this.RefreshData();
    }

    /// <summary>Shows an owned dialog and refreshes the account after a successful action.</summary>
    private void RunDialog(Form dialog)
    {
        using (dialog)
        {
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                this.RefreshData();
            }
        }
    }

    /// <summary>Updates a trade grid when its history changes.</summary>
    private static void UpdateTrades(PersonalGrid grid, ref IReadOnlyList<TradeRecord> previous, IReadOnlyList<TradeRecord> current)
    {
        if (!ReferenceEquals(previous, current) && !previous.SequenceEqual(current))
        {
            grid.UpdateRows(TradeEntries(current));
        }

        previous = current;
    }

    /// <summary>Identifies history rows, including identical trades executed on the same day.</summary>
    private static IEnumerable<GridEntry> TradeEntries(IReadOnlyList<TradeRecord> trades)
    {
        var occurrences = new Dictionary<TradeRecord, int>();
        var entries = new GridEntry[trades.Count];
        for (var index = trades.Count - 1; index >= 0; index--)
        {
            var trade = trades[index];
            occurrences.TryGetValue(trade, out var occurrence);
            occurrences[trade] = occurrence + 1;
            entries[index] = new GridEntry((trade, occurrence),
                new object[] { trade.Date, trade.StockName, trade.Amount, trade.PricePerShare, trade.Total });
        }

        return entries;
    }

    /// <summary>Contains a stable grid row identifier and its displayed values.</summary>
    private sealed record GridEntry(object Key, object[] Values);

    /// <summary>Updates grid rows in place and preserves the user's position in the data.</summary>
    private sealed class PersonalGrid : DataGridView
    {
        /// <summary>Enables buffering for frequent quote updates.</summary>
        internal PersonalGrid()
        {
            this.DoubleBuffered = true;
            this.HorizontalScrollBar.Name = "horizontalScrollBar";
            this.VerticalScrollBar.Name = "verticalScrollBar";
            this.SizeRowsForFont();
        }

        /// <summary>Gets the identifier of the selected holding, company or claim.</summary>
        internal long? SelectedId => this.SelectedRows.Count > 0 && this.SelectedRows[0].Tag is long id ? id : null;

        /// <inheritdoc/>
        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            this.SizeRowsForFont();
        }

        /// <summary>Sets the row height from the scaled font.</summary>
        private void SizeRowsForFont()
        {
            var height = (int)Math.Ceiling(this.Font.Height * 1.65);
            this.RowTemplate.Height = height;
            foreach (DataGridViewRow row in this.Rows)
            {
                row.Height = height;
            }
        }

        /// <summary>Updates changed values and restores selection and scroll when rows move.</summary>
        internal void UpdateRows(IEnumerable<GridEntry> source)
        {
            var entries = source.ToArray();
            var keys = entries.Select(entry => entry.Key).ToHashSet();
            var selected = this.CurrentCell;
            var selectedRow = selected?.OwningRow;
            var selectedColumn = selected?.ColumnIndex ?? 0;
            var wasSelected = selectedRow?.Selected == true;
            var topIndex = this.FirstDisplayedScrollingRowIndex;
            var topRow = topIndex >= 0 ? this.Rows[topIndex] : null;
            var horizontalOffset = this.HorizontalScrollingOffset;
            var sortedColumn = this.SortedColumn;
            var sortedIndex = sortedColumn?.Index ?? -1;
            var direction = this.SortOrder;
            var resort = false;
            var rows = new Dictionary<object, DataGridViewRow>();

            this.SuspendLayout();
            try
            {
                for (var index = this.Rows.Count - 1; index >= 0; index--)
                {
                    var row = this.Rows[index];
                    if (keys.Contains(row.Tag))
                    {
                        rows.Add(row.Tag, row);
                    }
                    else
                    {
                        this.Rows.RemoveAt(index);
                    }
                }

                for (var index = 0; index < entries.Length; index++)
                {
                    var entry = entries[index];
                    if (!rows.TryGetValue(entry.Key, out var row))
                    {
                        var inserted = sortedColumn == null ? index : this.Rows.Count;
                        this.Rows.Insert(inserted, entry.Values);
                        this.Rows[inserted].Tag = entry.Key;
                        resort = true;
                        continue;
                    }

                    for (var column = 0; column < entry.Values.Length; column++)
                    {
                        var cell = row.Cells[column];
                        if (!Equals(cell.Value, entry.Values[column]))
                        {
                            cell.Value = entry.Values[column];
                            resort |= column == sortedIndex;
                        }
                    }
                }

                if (resort && sortedColumn != null)
                {
                    this.Sort(sortedColumn, direction == SortOrder.Descending
                        ? ListSortDirection.Descending : ListSortDirection.Ascending);
                }

                if (selectedRow?.Index >= 0)
                {
                    if (this.CurrentCell != selected)
                    {
                        this.CurrentCell = selectedRow.Cells[selectedColumn];
                    }

                    if (selectedRow.Selected != wasSelected)
                    {
                        selectedRow.Selected = wasSelected;
                    }
                }

                var scrollIndex = topRow?.Index >= 0 ? topRow.Index : Math.Min(topIndex, this.Rows.Count - 1);
                if (scrollIndex >= 0 && this.FirstDisplayedScrollingRowIndex != scrollIndex)
                {
                    this.FirstDisplayedScrollingRowIndex = scrollIndex;
                }

                if (horizontalOffset != this.HorizontalScrollingOffset)
                {
                    this.HorizontalScrollingOffset = horizontalOffset;
                }
            }
            finally
            {
                this.ResumeLayout();
            }
        }
    }
}
