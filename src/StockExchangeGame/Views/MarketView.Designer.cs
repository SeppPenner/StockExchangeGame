// --------------------------------------------------------------------------------------------------------------------
// <copyright file="MarketView.Designer.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Layout for the market view.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System.Drawing;
using System.Windows.Forms;

/// <summary>Defines the market view layout.</summary>
public partial class MarketView
{
    /// <summary>Builds the responsive market view.</summary>
    private void InitializeComponent()
    {
        this.SuspendLayout();
        this.Name = "MarketView";
        this.AutoScaleMode = AutoScaleMode.Inherit;
        UiTheme.UseFont(this, UiTheme.BodyFont);
        this.ForeColor = UiTheme.Text;
        this.BackColor = UiTheme.Background;

        var layout = UiTheme.Table("tableLayoutPanelMarket", 2);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.Controls.Add(this.CreateQuoteList(), 0, 0);
        layout.Controls.Add(this.CreateQuoteDetails(), 1, 0);
        this.Controls.Add(layout);
        this.ResumeLayout(false);
    }

    /// <summary>Creates the market filters and the quote list.</summary>
    /// <returns>The left-hand market panel.</returns>
    private TableLayoutPanel CreateQuoteList()
    {
        var list = UiTheme.Table("tableLayoutPanelQuotes");
        list.BackColor = UiTheme.Surface;
        list.Margin = new Padding(0, 0, 12, 0);
        list.Padding = new Padding(12);
        list.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));
        list.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var filters = UiTheme.Table("tableLayoutPanelMarketFilters", 2);
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 21F));
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        this.labelMarkets = UiTheme.Label("labelMarkets", UiTheme.CaptionFont);
        this.labelSearch = UiTheme.Label("labelSearch", UiTheme.CaptionFont);
        this.comboBoxMarkets = new ComboBox
        {
            Name = "comboBoxMarkets", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 0, 10, 0), IntegralHeight = false, MaxDropDownItems = 12
        };
        this.textBoxSearch = new TextBox { Name = "textBoxSearch", Dock = DockStyle.Fill, Margin = Padding.Empty };
        filters.Controls.Add(this.labelMarkets, 0, 0);
        filters.Controls.Add(this.labelSearch, 1, 0);
        filters.Controls.Add(this.comboBoxMarkets, 0, 1);
        filters.Controls.Add(this.textBoxSearch, 1, 1);

        this.gridQuotes = new UiTheme.BufferedGrid
        {
            Name = "gridQuotes", Dock = DockStyle.Fill, Margin = Padding.Empty, VirtualMode = true
        };
        this.gridQuotes.Columns.AddRange(
            QuoteColumn("columnStockName", 24F, 120),
            QuoteColumn("columnMarketName", 15F, 72),
            QuoteColumn("columnPrice", 13F, 74, true),
            QuoteColumn("columnChange", 14F, 80, true),
            QuoteColumn("columnCompanyValue", 18F, 104, true),
            QuoteColumn("columnAvailable", 17F, 96, true),
            QuoteColumn("columnOwned", 14F, 81, true));

        this.labelEmptyQuotes = UiTheme.Label("labelEmptyQuotes");
        this.labelEmptyQuotes.TextAlign = ContentAlignment.MiddleCenter;
        this.labelEmptyQuotes.ForeColor = UiTheme.MutedText;
        var quoteBody = new Panel { Name = "panelQuoteList", Dock = DockStyle.Fill, Margin = Padding.Empty };
        quoteBody.Controls.Add(this.gridQuotes);
        quoteBody.Controls.Add(this.labelEmptyQuotes);
        list.Controls.Add(filters, 0, 0);
        list.Controls.Add(quoteBody, 0, 1);
        return list;
    }

    /// <summary>Creates a sortable quote column.</summary>
    /// <param name="name">The column's automation name.</param>
    /// <param name="weight">The relative width.</param>
    /// <param name="minWidth">The minimum width in pixels at 96 DPI.</param>
    /// <param name="numeric">Whether to align the cells on the right.</param>
    /// <returns>The column definition.</returns>
    private static DataGridViewTextBoxColumn QuoteColumn(string name, float weight, int minWidth, bool numeric = false) =>
        new()
        {
            Name = name,
            FillWeight = weight,
            MinimumWidth = minWidth,
            SortMode = DataGridViewColumnSortMode.Programmatic,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = numeric ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft
            }
        };

    /// <summary>Creates the selected quote, chart and order actions.</summary>
    /// <returns>The right-hand market panel.</returns>
    private TableLayoutPanel CreateQuoteDetails()
    {
        var detail = UiTheme.Table("tableLayoutPanelQuoteDetails");
        detail.BackColor = UiTheme.Surface;
        detail.Padding = new Padding(16, 10, 16, 14);
        foreach (float height in new[] { 33F, 21F, 43F, 36F })
        {
            detail.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        }

        detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        detail.RowStyles.Add(new RowStyle(SizeType.Absolute, 53F));
        detail.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));

        this.labelStockName = UiTheme.Label("labelStockName", UiTheme.HeadingFont);
        this.labelStockExchange = UiTheme.Label("labelStockExchange", UiTheme.CaptionFont);
        this.labelStockExchange.ForeColor = UiTheme.MutedText;
        this.labelStockPrice = UiTheme.Label("labelStockPrice", UiTheme.HeadingFont);
        this.labelStockChange = UiTheme.Label("labelStockChange", UiTheme.EmphasisFont);
        this.labelStockChange.TextAlign = ContentAlignment.MiddleRight;
        var quote = UiTheme.Table("tableLayoutPanelQuotePrice", 2);
        quote.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68F));
        quote.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
        quote.Controls.Add(this.labelStockPrice, 0, 0);
        quote.Controls.Add(this.labelStockChange, 1, 0);

        var historyToolbar = UiTheme.Table("tableLayoutPanelChartToolbar", 2);
        historyToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        historyToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108F));
        this.labelChart = UiTheme.Label("labelChart", UiTheme.EmphasisFont);
        this.comboBoxHistory = new ComboBox
        {
            Name = "comboBoxHistory", DropDownStyle = ComboBoxStyle.DropDownList,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty
        };
        historyToolbar.Controls.Add(this.labelChart, 0, 0);
        historyToolbar.Controls.Add(this.comboBoxHistory, 1, 0);
        this.chartPrice = new PriceChart
        {
            Name = "chartPrice", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 9)
        };

        var figures = UiTheme.Table("tableLayoutPanelShareFigures", 3);
        for (int index = 0; index < 3; index++)
        {
            figures.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3F));
        }

        figures.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
        figures.RowStyles.Add(new RowStyle(SizeType.Absolute, 23F));
        this.labelTotalShares = UiTheme.Label("labelTotalShares", UiTheme.CaptionFont);
        this.labelAvailableShares = UiTheme.Label("labelAvailableShares", UiTheme.CaptionFont);
        this.labelOwnedShares = UiTheme.Label("labelOwnedShares", UiTheme.CaptionFont);
        this.labelTotalShares.ForeColor = UiTheme.MutedText;
        this.labelAvailableShares.ForeColor = UiTheme.MutedText;
        this.labelOwnedShares.ForeColor = UiTheme.MutedText;
        this.labelTotalValue = UiTheme.Label("labelTotalValue", UiTheme.EmphasisFont);
        this.labelAvailableValue = UiTheme.Label("labelAvailableValue", UiTheme.EmphasisFont);
        this.labelOwnedValue = UiTheme.Label("labelOwnedValue", UiTheme.EmphasisFont);
        figures.Controls.Add(this.labelTotalShares, 0, 0);
        figures.Controls.Add(this.labelAvailableShares, 1, 0);
        figures.Controls.Add(this.labelOwnedShares, 2, 0);
        figures.Controls.Add(this.labelTotalValue, 0, 1);
        figures.Controls.Add(this.labelAvailableValue, 1, 1);
        figures.Controls.Add(this.labelOwnedValue, 2, 1);

        var actions = UiTheme.Table("tableLayoutPanelOrderActions", 2);
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        this.buttonBuy = UiTheme.Button("buttonBuy", true);
        this.buttonSell = UiTheme.Button("buttonSell");
        this.buttonBuy.AutoSize = false;
        this.buttonSell.AutoSize = false;
        this.buttonBuy.Dock = DockStyle.Fill;
        this.buttonSell.Dock = DockStyle.Fill;
        this.buttonSell.Margin = Padding.Empty;
        actions.Controls.Add(this.buttonBuy, 0, 0);
        actions.Controls.Add(this.buttonSell, 1, 0);

        detail.Controls.Add(this.labelStockName, 0, 0);
        detail.Controls.Add(this.labelStockExchange, 0, 1);
        detail.Controls.Add(quote, 0, 2);
        detail.Controls.Add(historyToolbar, 0, 3);
        detail.Controls.Add(this.chartPrice, 0, 4);
        detail.Controls.Add(figures, 0, 5);
        detail.Controls.Add(actions, 0, 6);
        return detail;
    }

    /// <summary>The market filter label.</summary>
    private Label labelMarkets;

    /// <summary>The market filter.</summary>
    private ComboBox comboBoxMarkets;

    /// <summary>The search label.</summary>
    private Label labelSearch;

    /// <summary>The company name search box.</summary>
    private TextBox textBoxSearch;

    /// <summary>The live quote table.</summary>
    private DataGridView gridQuotes;

    /// <summary>The message displayed when no quotes match.</summary>
    private Label labelEmptyQuotes;

    /// <summary>The name of the selected stock.</summary>
    private Label labelStockName;

    /// <summary>The market of the selected stock.</summary>
    private Label labelStockExchange;

    /// <summary>The price of the selected stock.</summary>
    private Label labelStockPrice;

    /// <summary>The daily change of the selected stock.</summary>
    private Label labelStockChange;

    /// <summary>The chart heading.</summary>
    private Label labelChart;

    /// <summary>The chart history range.</summary>
    private ComboBox comboBoxHistory;

    /// <summary>The price history chart.</summary>
    private PriceChart chartPrice;

    /// <summary>The total shares caption.</summary>
    private Label labelTotalShares;

    /// <summary>The available shares caption.</summary>
    private Label labelAvailableShares;

    /// <summary>The owned shares caption.</summary>
    private Label labelOwnedShares;

    /// <summary>The total number of shares.</summary>
    private Label labelTotalValue;

    /// <summary>The number of shares that can be bought.</summary>
    private Label labelAvailableValue;

    /// <summary>The number of shares held by the player.</summary>
    private Label labelOwnedValue;

    /// <summary>The buy order button.</summary>
    private Button buttonBuy;

    /// <summary>The sell order button.</summary>
    private Button buttonSell;
}
