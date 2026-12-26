// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PersonalView.Designer.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Layout for the personal portfolio and account activity.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System;
using System.Drawing;
using System.Windows.Forms;

/// <summary>Defines the layout and controls for the personal view.</summary>
public partial class PersonalView
{
    /// <summary>Builds the personal view with resizable layout panels.</summary>
    private void InitializeComponent()
    {
        this.SuspendLayout();
        this.Name = "PersonalView";
        this.AutoScaleDimensions = new SizeF(96, 96);
        this.AutoScaleMode = AutoScaleMode.Dpi;
        this.Font = new Font("Segoe UI", 10);
        this.BackColor = UiTheme.Background;
        this.ForeColor = UiTheme.Text;

        var layout = new TableLayoutPanel
        {
            Name = "personalLayout",
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(8, 6, 8, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));

        this.buyButton = NewButton("buyButton", "Buy", true, this.Buy);
        this.sellButton = NewButton("sellButton", "Sell", false, this.Sell);
        this.capitalButton = NewButton("capitalIncreaseButton", "CapitalIncrease", false, this.IncreaseCapital);
        this.cashLabel = new Label
        {
            Name = "cashLabel",
            AutoSize = true,
            Font = new Font(this.Font, FontStyle.Bold),
            Anchor = AnchorStyles.Left
        };
        var orderBar = NewBar("portfolioActions", this.buyButton, this.sellButton, this.capitalButton);
        var accountBar = new TableLayoutPanel
        {
            Name = "accountBar",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1
        };
        accountBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        accountBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        accountBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        accountBar.Controls.Add(orderBar, 0, 0);
        accountBar.Controls.Add(this.cashLabel, 1, 0);
        layout.Controls.Add(accountBar, 0, 0);

        this.portfolioGrid = NewGrid("portfolioGrid",
            Column("Stock", typeof(string), 1.65f),
            Column("Amount", typeof(long), 0.8f, "N0"),
            Column("AveragePrice", typeof(double), 0.9f, "C2"),
            Column("CurrentPrice", typeof(double), 0.9f, "C2"),
            Column("Value", typeof(double), 1.1f, "C2"),
            Column("Profit", typeof(double), 1.25f, "C2"));
        layout.Controls.Add(this.portfolioGrid, 0, 1);

        this.purchasesGrid = NewTradeGrid("purchasesGrid");
        this.salesGrid = NewTradeGrid("salesGrid");
        this.companiesGrid = NewGrid("companiesGrid",
            Column("Company", typeof(string), 2),
            Column("Balance", typeof(double), 1, "C2"));
        this.taxesGrid = NewGrid("taxesGrid",
            Column("DueDate", typeof(DateTime), 1, "d"),
            Column("TaxAmount", typeof(double), 1, "C2"),
            Column("TaxStatus", typeof(bool), 1));

        this.createCompanyButton = NewButton("createCompanyButton", "CreateCompany", true, this.CreateCompany);
        this.transferButton = NewButton("transferButton", "MoveFunds", false, this.Transfer);
        this.payTaxButton = NewButton("payTaxButton", "PayTax", true, this.PayTax);
        this.taxActionLabel = new Label
        {
            Name = "taxActionLabel",
            Dock = DockStyle.Fill,
            AutoSize = true,
            ForeColor = UiTheme.Negative,
            Visible = false
        };
        var tabs = new TabControl { Name = "activityTabs", Dock = DockStyle.Fill };
        AddTab(tabs, "Purchases", this.purchasesGrid);
        AddTab(tabs, "Sales", this.salesGrid);
        AddTab(tabs, "Companies", this.companiesGrid, NewBar("companyActions", this.createCompanyButton, this.transferButton));
        AddTab(tabs, "Taxes", this.taxesGrid, NewBar("taxActions", this.payTaxButton), this.taxActionLabel);
        layout.Controls.Add(tabs, 0, 2);

        this.Controls.Add(layout);
        this.ResumeLayout(true);
    }

    /// <summary>Creates a row of action buttons.</summary>
    private static FlowLayoutPanel NewBar(string name, params Control[] controls)
    {
        var bar = new FlowLayoutPanel
        {
            Name = name,
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false
        };
        bar.Controls.AddRange(controls);
        return bar;
    }

    /// <summary>Creates an action button tagged with its localization key.</summary>
    private static Button NewButton(string name, string key, bool primary, EventHandler click)
    {
        var button = new Button { Name = name, Tag = key };
        UiTheme.StyleButton(button, primary);
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(0, 28);
        button.Padding = new Padding(5, 0, 5, 0);
        button.Click += click;
        return button;
    }

    /// <summary>Adds a tab with a grid and any controls above it.</summary>
    private static void AddTab(TabControl tabs, string key, PersonalGrid grid, params Control[] controls)
    {
        var page = new TabPage { Name = key + "Tab", Tag = key, BackColor = UiTheme.Background };
        var layout = new TableLayoutPanel
        {
            Name = key + "Layout",
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = controls.Length + 1
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < controls.Length; index++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(controls[index], 0, index);
        }

        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(grid, 0, controls.Length);
        page.Controls.Add(layout);
        tabs.TabPages.Add(page);
    }

    /// <summary>Creates the common purchase and sales history columns.</summary>
    private static PersonalGrid NewTradeGrid(string name) => NewGrid(name,
        Column("Date", typeof(DateTime), 1, "d"),
        Column("Stock", typeof(string), 2),
        Column("Amount", typeof(long), 1, "N0"),
        Column("TradePrice", typeof(double), 1, "C2"),
        Column("Total", typeof(double), 1, "C2"));

    /// <summary>Creates a read-only grid with sortable columns.</summary>
    private static PersonalGrid NewGrid(string name, params DataGridViewColumn[] columns)
    {
        var grid = new PersonalGrid { Name = name, Dock = DockStyle.Fill };
        UiTheme.StyleGrid(grid);
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.Columns.AddRange(columns);
        return grid;
    }

    /// <summary>Creates a named, typed column tagged with its localization key.</summary>
    private static DataGridViewColumn Column(string key, Type type, float weight, string format = "")
    {
        var numeric = type == typeof(long) || type == typeof(double);
        return new DataGridViewTextBoxColumn
        {
            Name = key + "Column",
            Tag = key,
            ValueType = type,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.Automatic,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Format = format,
                Alignment = numeric ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft
            }
        };
    }

    /// <summary>The player's stock holdings.</summary>
    private PersonalGrid portfolioGrid;

    /// <summary>The purchase history.</summary>
    private PersonalGrid purchasesGrid;

    /// <summary>The sale history.</summary>
    private PersonalGrid salesGrid;

    /// <summary>The shell companies.</summary>
    private PersonalGrid companiesGrid;

    /// <summary>The open tax claims.</summary>
    private PersonalGrid taxesGrid;

    /// <summary>Opens the purchase dialog.</summary>
    private Button buyButton;

    /// <summary>Opens the sale dialog.</summary>
    private Button sellButton;

    /// <summary>Opens the capital increase dialog.</summary>
    private Button capitalButton;

    /// <summary>Opens the shell company creation dialog.</summary>
    private Button createCompanyButton;

    /// <summary>Opens the transfer dialog.</summary>
    private Button transferButton;

    /// <summary>Pays the selected tax claim.</summary>
    private Button payTaxButton;

    /// <summary>Displays the current cash balance.</summary>
    private Label cashLabel;

    /// <summary>Displays the result of a failed tax payment.</summary>
    private Label taxActionLabel;
}
