// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Main.Designer.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Responsive layout for the main game window.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame;

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

using StockExchangeGame.Views;

/// <summary>Defines the main window layout and owns its timers.</summary>
public partial class Main
{
    /// <summary>Detaches the game events and disposes the owned components.</summary>
    /// <param name="disposing">Whether managed resources should be released.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.DetachEvents();
            this.components?.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Builds the shell, status panel, toolbar and view container.</summary>
    private void InitializeComponent()
    {
        this.SuspendLayout();
        var resources = new ComponentResourceManager(typeof(Main));
        this.components = new Container();
        this.timerDay = new Timer(this.components);
        this.timerNotice = new Timer(this.components) { Interval = 3600 };
        this.toolTip = new ToolTip(this.components);
        this.Name = "Main";
        this.Icon = (Icon)resources.GetObject("$this.Icon");
        this.AutoScaleDimensions = new SizeF(96F, 96F);
        this.AutoScaleMode = AutoScaleMode.Dpi;
        this.ClientSize = new Size(1184, 711);
        this.MinimumSize = new Size(1100, 700);
        this.StartPosition = FormStartPosition.CenterScreen;
        this.KeyPreview = true;
        this.Font = UiTheme.BodyFont;
        this.BackColor = UiTheme.Background;
        this.ForeColor = UiTheme.Text;

        var shell = UiTheme.Table("tableLayoutPanelShell");
        shell.Padding = new Padding(12);
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 39F));

        this.panelViews = new Panel
        {
            Name = "panelViews", Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 3
        };
        var status = this.CreateStatusPanel();
        status.TabIndex = 0;
        var toolbar = this.CreateToolbar();
        toolbar.TabIndex = 1;
        var navigation = CreateFlow("flowLayoutPanelNavigation");
        navigation.TabIndex = 2;
        navigation.Padding = new Padding(0, 2, 0, 0);
        this.buttonMarketView = UiTheme.Button("buttonMarketView");
        this.buttonPersonalView = UiTheme.Button("buttonPersonalView");
        this.buttonRankingView = UiTheme.Button("buttonRankingView");
        this.buttonNewsView = UiTheme.Button("buttonNewsView");
        navigation.Controls.AddRange(
            new Control[] { this.buttonMarketView, this.buttonPersonalView, this.buttonRankingView, this.buttonNewsView });

        shell.Controls.Add(status, 0, 0);
        shell.Controls.Add(toolbar, 0, 1);
        shell.Controls.Add(navigation, 0, 2);
        shell.Controls.Add(this.panelViews, 0, 3);
        shell.Controls.Add(this.CreateTicker(), 0, 4);
        this.Controls.Add(shell);
        this.ResumeLayout(false);
    }

    /// <summary>Creates the top status panel and target progress indicator.</summary>
    /// <returns>The status layout.</returns>
    private TableLayoutPanel CreateStatusPanel()
    {
        var summary = UiTheme.Table("tableLayoutPanelStatus", 6);
        summary.Padding = new Padding(16, 8, 12, 8);
        summary.BackColor = UiTheme.Header;
        foreach (float width in new[] { 17F, 14F, 15F, 16F, 16F, 22F })
        {
            summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, width));
        }

        summary.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        summary.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        summary.RowStyles.Add(new RowStyle(SizeType.Absolute, 11F));

        this.labelPlayerCaption = StatusCaption("labelPlayerCaption");
        this.labelDateCaption = StatusCaption("labelDateCaption");
        this.labelCashCaption = StatusCaption("labelCashCaption");
        this.labelPortfolioCaption = StatusCaption("labelPortfolioCaption");
        this.labelWorthCaption = StatusCaption("labelWorthCaption");
        this.labelGoalCaption = StatusCaption("labelGoalCaption");
        this.labelPlayer = StatusValue("labelPlayer");
        this.labelDate = StatusValue("labelDate");
        this.labelCash = StatusValue("labelCash");
        this.labelPortfolio = StatusValue("labelPortfolio");
        this.labelWorth = StatusValue("labelWorth");
        this.labelGoal = StatusValue("labelGoal", UiTheme.EmphasisFont);

        var playerCaption = UiTheme.Table("tableLayoutPanelPlayerBadge", 2);
        playerCaption.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        playerCaption.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        this.labelCheater = new Label
        {
            Name = "labelCheater", AutoSize = true, Anchor = AnchorStyles.Left, Visible = false,
            Padding = new Padding(5, 1, 5, 1), Margin = new Padding(0, 0, 12, 0),
            BackColor = Color.FromArgb(251, 224, 172), ForeColor = UiTheme.Header
        };
        UiTheme.UseFont(this.labelCheater, UiTheme.CaptionFont);
        playerCaption.Controls.Add(this.labelPlayerCaption, 0, 0);
        playerCaption.Controls.Add(this.labelCheater, 1, 0);

        this.progressGoal = new ProgressBar
        {
            Name = "progressGoal", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 4, 1),
            Maximum = 1000, Style = ProgressBarStyle.Continuous
        };
        summary.Controls.Add(playerCaption, 0, 0);
        summary.Controls.Add(this.labelDateCaption, 1, 0);
        summary.Controls.Add(this.labelCashCaption, 2, 0);
        summary.Controls.Add(this.labelPortfolioCaption, 3, 0);
        summary.Controls.Add(this.labelWorthCaption, 4, 0);
        summary.Controls.Add(this.labelGoalCaption, 5, 0);
        summary.Controls.Add(this.labelPlayer, 0, 1);
        summary.Controls.Add(this.labelDate, 1, 1);
        summary.Controls.Add(this.labelCash, 2, 1);
        summary.Controls.Add(this.labelPortfolio, 3, 1);
        summary.Controls.Add(this.labelWorth, 4, 1);
        summary.Controls.Add(this.labelGoal, 5, 1);
        summary.Controls.Add(this.progressGoal, 5, 2);
        return summary;
    }

    /// <summary>Creates the playback and language toolbar.</summary>
    /// <returns>The main toolbar.</returns>
    private TableLayoutPanel CreateToolbar()
    {
        var toolbar = UiTheme.Table("tableLayoutPanelToolbar", 2);
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.Padding = new Padding(0, 8, 0, 0);

        var gameControls = CreateFlow("flowLayoutPanelGameControls");
        this.buttonPlayPause = UiTheme.Button("buttonPlayPause", true);
        this.buttonPlayPause.MinimumSize = new Size(83, 0);
        this.buttonNextDay = UiTheme.Button("buttonNextDay");
        this.buttonNewGame = UiTheme.Button("buttonNewGame");
        this.labelSpeed = ToolbarLabel("labelSpeed");
        this.comboBoxSpeed = ToolbarCombo("comboBoxSpeed", 61, 6);
        gameControls.Controls.AddRange(
            new Control[] { this.buttonPlayPause, this.buttonNextDay, this.labelSpeed, this.comboBoxSpeed, this.buttonNewGame });

        var options = CreateFlow("flowLayoutPanelOptions");
        options.AutoSize = true;
        this.labelLanguage = ToolbarLabel("labelLanguage");
        this.comboBoxLanguage = ToolbarCombo("comboBoxLanguage", 124, 6);
        this.buttonHelp = UiTheme.Button("buttonHelp");
        this.buttonHelp.Margin = Padding.Empty;
        options.Controls.AddRange(new Control[] { this.labelLanguage, this.comboBoxLanguage, this.buttonHelp });
        toolbar.Controls.Add(gameControls, 0, 0);
        toolbar.Controls.Add(options, 1, 0);
        return toolbar;
    }

    /// <summary>Creates the latest-news line and transient notices.</summary>
    /// <returns>The bottom status area.</returns>
    private TableLayoutPanel CreateTicker()
    {
        var ticker = UiTheme.Table("tableLayoutPanelTicker", 2);
        ticker.BackColor = UiTheme.Background;
        ticker.Padding = new Padding(0, 8, 0, 0);
        ticker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        ticker.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        this.labelLatestNews = UiTheme.Label("labelLatestNews", UiTheme.CaptionFont);
        this.labelLatestNews.BackColor = UiTheme.Surface;
        this.labelLatestNews.ForeColor = UiTheme.Text;
        this.labelLatestNews.Padding = new Padding(10, 0, 8, 0);
        this.labelNotice = UiTheme.Label("labelNotice", UiTheme.EmphasisFont);
        this.labelNotice.AutoSize = true;
        this.labelNotice.MaximumSize = new Size(400, 0);
        this.labelNotice.Margin = new Padding(6, 0, 0, 0);
        this.labelNotice.Padding = new Padding(10, 0, 10, 0);
        this.labelNotice.BackColor = UiTheme.Header;
        this.labelNotice.ForeColor = UiTheme.Surface;
        this.labelNotice.Visible = false;
        ticker.Controls.Add(this.labelLatestNews, 0, 0);
        ticker.Controls.Add(this.labelNotice, 1, 0);
        return ticker;
    }

    /// <summary>Creates a caption for use on the dark status panel.</summary>
    /// <param name="name">The caption's automation name.</param>
    /// <returns>The status caption.</returns>
    private static Label StatusCaption(string name)
    {
        var label = UiTheme.Label(name, UiTheme.CaptionFont);
        label.ForeColor = Color.FromArgb(201, 218, 241);
        return label;
    }

    /// <summary>Creates a status value for use on the dark status panel.</summary>
    /// <param name="name">The value's automation name.</param>
    /// <param name="font">The optional display font.</param>
    /// <returns>The status value.</returns>
    private static Label StatusValue(string name, Font font = null)
    {
        var label = UiTheme.Label(name, font ?? UiTheme.StatusFont);
        label.Margin = new Padding(0, 0, 8, 0);
        label.ForeColor = UiTheme.Surface;
        return label;
    }

    /// <summary>Creates a horizontal row of controls for the toolbar.</summary>
    /// <param name="name">The row's automation name.</param>
    /// <returns>The named flow panel.</returns>
    private static FlowLayoutPanel CreateFlow(string name) =>
        new() { Name = name, Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };

    /// <summary>Creates a label for a toolbar selector.</summary>
    /// <param name="name">The caption's automation name.</param>
    /// <returns>The toolbar caption.</returns>
    private static Label ToolbarLabel(string name)
    {
        var label = new Label
        {
            UseMnemonic = false,
            Name = name, AutoSize = true, Anchor = AnchorStyles.Left,
            Margin = new Padding(7, 0, 6, 0), ForeColor = UiTheme.MutedText
        };
        UiTheme.UseFont(label, UiTheme.CaptionFont);
        return label;
    }

    /// <summary>Creates a toolbar combo box that accepts named choices only.</summary>
    /// <param name="name">The selector's automation name.</param>
    /// <param name="width">The selector width at 96 DPI.</param>
    /// <param name="rightMargin">The gap after the selector.</param>
    /// <returns>The toolbar selector.</returns>
    private static ComboBox ToolbarCombo(string name, int width, int rightMargin) =>
        new()
        {
            Name = name, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left,
            Width = width, Margin = new Padding(0, 0, rightMargin, 0)
        };

    /// <summary>The form-owned components.</summary>
    private IContainer components;

    /// <summary>The timer for automatic trading days.</summary>
    private Timer timerDay;

    /// <summary>The timeout for the nonblocking cheat notice.</summary>
    private Timer timerNotice;

    /// <summary>Shows full status text when it is truncated.</summary>
    private ToolTip toolTip;

    /// <summary>The container for the active view.</summary>
    private Panel panelViews;

    /// <summary>The label for the current player.</summary>
    private Label labelPlayerCaption;

    /// <summary>The label for the in-game date.</summary>
    private Label labelDateCaption;

    /// <summary>The label for the cash balance.</summary>
    private Label labelCashCaption;

    /// <summary>The label for the portfolio value.</summary>
    private Label labelPortfolioCaption;

    /// <summary>The label for net worth.</summary>
    private Label labelWorthCaption;

    /// <summary>The label for progress toward the goal.</summary>
    private Label labelGoalCaption;

    /// <summary>The current player name.</summary>
    private Label labelPlayer;

    /// <summary>The current game date.</summary>
    private Label labelDate;

    /// <summary>The player's cash balance.</summary>
    private Label labelCash;

    /// <summary>The current portfolio value.</summary>
    private Label labelPortfolio;

    /// <summary>The current net worth.</summary>
    private Label labelWorth;

    /// <summary>The current progress and target amount.</summary>
    private Label labelGoal;

    /// <summary>The progress bar for the target net worth.</summary>
    private ProgressBar progressGoal;

    /// <summary>The badge displayed when a cheat has been used.</summary>
    private Label labelCheater;

    /// <summary>The label for the day rate.</summary>
    private Label labelSpeed;

    /// <summary>The label for the language selector.</summary>
    private Label labelLanguage;

    /// <summary>The button that toggles automatic playback.</summary>
    private Button buttonPlayPause;

    /// <summary>The button that advances one trading day.</summary>
    private Button buttonNextDay;

    /// <summary>The button that starts a replacement game.</summary>
    private Button buttonNewGame;

    /// <summary>The button that opens the help.</summary>
    private Button buttonHelp;

    /// <summary>The market navigation button.</summary>
    private Button buttonMarketView;

    /// <summary>The portfolio navigation button.</summary>
    private Button buttonPersonalView;

    /// <summary>The ranking navigation button.</summary>
    private Button buttonRankingView;

    /// <summary>The news navigation button.</summary>
    private Button buttonNewsView;

    /// <summary>The day rate selector.</summary>
    private ComboBox comboBoxSpeed;

    /// <summary>The language selector.</summary>
    private ComboBox comboBoxLanguage;

    /// <summary>The most recent news headline.</summary>
    private Label labelLatestNews;

    /// <summary>The transient cheat result notice.</summary>
    private Label labelNotice;
}
