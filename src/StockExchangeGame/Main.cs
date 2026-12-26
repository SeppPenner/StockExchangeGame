// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Main.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The game shell, playback controls and navigation.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

#nullable enable

namespace StockExchangeGame;

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

using Languages.Implementation;
using Languages.Interfaces;

using Serilog;

using StockExchangeGame.Database.Generic;
using StockExchangeGame.Dialogs;
using StockExchangeGame.DummyData;
using StockExchangeGame.Game;
using StockExchangeGame.Views;

/// <summary>Hosts the market, portfolio, merchant rankings and game news.</summary>
public partial class Main : Form
{
    /// <summary>The day interval for each playback speed.</summary>
    private static readonly int[] DayIntervals = [2000, 1000, 400];

    /// <summary>The game driving the window.</summary>
    private readonly IGameEngine engine;

    /// <summary>The current language source.</summary>
    private readonly ILanguageManager languageManager;

    /// <summary>The database adapter used by the production engine.</summary>
    private readonly DatabaseAdapter? database;

    /// <summary>The views that have been opened during this session.</summary>
    private readonly Dictionary<Button, UserControl> views = [];

    /// <summary>The localized outcomes to present after the current action.</summary>
    private readonly Queue<GameOutcome> pendingOutcomes = [];

    /// <summary>The code matcher for keyboard input.</summary>
    private CheatCodeBuffer cheatBuffer = new();

    /// <summary>The button corresponding to the visible view.</summary>
    private Button? activeNavigation;

    /// <summary>The visible view.</summary>
    private IView? activeView;

    /// <summary>The current formatting culture.</summary>
    private CultureInfo culture;

    /// <summary>The cheat result displayed in the status area.</summary>
    private CheatResult? cheatNotice;

    /// <summary>Whether the notice is reporting a failed save.</summary>
    private bool saveFailed;

    /// <summary>The number of open modal loops on the UI thread.</summary>
    private int modalDepth;

    /// <summary>Whether playback is requested.</summary>
    private bool playing;

    /// <summary>Whether a deferred outcome callback is already scheduled.</summary>
    private bool outcomePosted;

    /// <summary>Whether the game and UI subscriptions are attached.</summary>
    private bool eventsAttached;

    /// <summary>Initializes the production main window in the default language.</summary>
    public Main()
        : this(CreateLanguageManager())
    {
    }

    /// <summary>Initializes the main window with the supplied game and language source.</summary>
    /// <param name="engine">The current game.</param>
    /// <param name="languageManager">The language source.</param>
    public Main(IGameEngine engine, ILanguageManager languageManager)
    {
        this.engine = engine;
        this.languageManager = languageManager;
        this.culture = UiTheme.Culture(this.Language);
        this.InitializeComponent();

        foreach (var language in this.languageManager.GetLanguages())
        {
            this.comboBoxLanguage.Items.Add(language.Name);
        }

        this.comboBoxLanguage.SelectedItem = this.Language.Name;
        this.comboBoxLanguage.SelectedIndexChanged += (_, _) => this.ChangeLanguage();
        this.comboBoxSpeed.SelectedIndexChanged += (_, _) => this.UpdatePlayback();
        this.buttonPlayPause.EnabledChanged += (_, _) => UiTheme.StyleButton(this.buttonPlayPause, this.buttonPlayPause.Enabled);
        this.buttonPlayPause.Click += (_, _) => this.TogglePlayback();
        this.buttonNextDay.Click += (_, _) => this.AdvanceDay();
        this.buttonNewGame.Click += (_, _) => this.StartNewGame();
        this.buttonHelp.Click += (_, _) => this.ShowHelp();
        this.buttonMarketView.Click += (_, _) =>
            this.ShowView(this.buttonMarketView, () => new MarketView(this.engine, this.languageManager));
        this.buttonPersonalView.Click += (_, _) =>
            this.ShowView(this.buttonPersonalView, () => new PersonalView(this.engine, this.languageManager));
        this.buttonRankingView.Click += (_, _) =>
            this.ShowView(this.buttonRankingView, () => new RankingView(this.engine, this.languageManager));
        this.buttonNewsView.Click += (_, _) =>
            this.ShowView(this.buttonNewsView, () => new NewsView(this.engine, this.languageManager));
        this.timerDay.Tick += (_, _) => this.AdvanceDay();
        this.timerNotice.Tick += (_, _) => this.ClearCheatNotice();
        this.KeyPress += this.ReadCheatKey;

        this.ApplyLanguage();
        this.ShowView(this.buttonMarketView, () => new MarketView(this.engine, this.languageManager));
        this.engine.StateChanged += this.GameStateChanged;
        this.engine.GoalReached += this.GoalReached;
        this.engine.PlayerBankrupt += this.PlayerBankrupt;
        this.languageManager.OnLanguageChanged += this.LanguageChanged;
        Application.EnterThreadModal += this.EnterModal;
        Application.LeaveThreadModal += this.LeaveModal;
        this.eventsAttached = true;
    }

    /// <summary>Initializes the production window with a prepared language source.</summary>
    /// <param name="languageManager">The language source.</param>
    internal Main(ILanguageManager languageManager)
        : this(CreateEngine(languageManager.GetCurrentLanguage()), languageManager)
    {
    }

    /// <summary>Connects the production database to the already initialized window.</summary>
    /// <param name="game">The game and its database adapter.</param>
    /// <param name="languageManager">The language source.</param>
    private Main((IGameEngine Engine, DatabaseAdapter Adapter) game, ILanguageManager languageManager)
        : this(game.Engine, languageManager)
    {
        this.database = game.Adapter;
    }

    /// <summary>Gets the language used by the window.</summary>
    private ILanguage Language => this.languageManager.GetCurrentLanguage();

    /// <summary>Loads the default game language.</summary>
    /// <returns>The initialized language source.</returns>
    internal static ILanguageManager CreateLanguageManager()
    {
        var manager = new LanguageManager();
        manager.SetCurrentLanguage("de-DE");
        return manager;
    }

    /// <summary>Creates the production game with the database and sample data generator.</summary>
    /// <param name="language">The language used for database messages.</param>
    /// <returns>The game engine and database adapter.</returns>
    private static (IGameEngine Engine, DatabaseAdapter Adapter) CreateEngine(ILanguage language)
    {
        var adapter = new DatabaseAdapter(language);
        return (new GameEngine(adapter, new DummyDataGenerator(adapter, new Random()), new Random()), adapter);
    }

    /// <summary>Opens the help on the first launch of this game installation.</summary>
    /// <param name="e">The event data.</param>
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        this.ScheduleOutcomes();
        if (this.database != null)
        {
            string marker = Path.ChangeExtension(this.database.GetDatabasePath(), ".help-seen");
            if (!File.Exists(marker))
            {
                this.BeginInvoke(() => this.ShowFirstLaunchHelp(marker));
            }
        }
    }

    /// <summary>Opens the code console through the keyboard shortcut.</summary>
    /// <param name="msg">The Windows message.</param>
    /// <param name="keyData">The pressed keys and modifiers.</param>
    /// <returns>Whether the shortcut was handled.</returns>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Shift | Keys.C))
        {
            using var console = new CheatConsole(this.Language);
            if (console.ShowDialog(this) == DialogResult.OK)
            {
                this.ApplyCheat(console.Code);
            }

            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Removes the subscriptions owned by the window.</summary>
    private void DetachEvents()
    {
        if (this.eventsAttached)
        {
            this.engine.StateChanged -= this.GameStateChanged;
            this.engine.GoalReached -= this.GoalReached;
            this.engine.PlayerBankrupt -= this.PlayerBankrupt;
            this.languageManager.OnLanguageChanged -= this.LanguageChanged;
            Application.EnterThreadModal -= this.EnterModal;
            Application.LeaveThreadModal -= this.LeaveModal;
            this.eventsAttached = false;
        }
    }

    /// <summary>Switches views while keeping each view's filters and selection.</summary>
    /// <param name="navigation">The requested navigation button.</param>
    /// <param name="createView">The factory for an unopened view.</param>
    private void ShowView(Button navigation, Func<UserControl> createView)
    {
        if (this.activeNavigation == navigation || this.activeView?.CanClose() == false)
        {
            return;
        }

        if (!this.views.TryGetValue(navigation, out var view))
        {
            view = createView();
            view.Dock = DockStyle.Fill;
            view.Visible = false;
            this.views.Add(navigation, view);
            this.panelViews.Controls.Add(view);
        }

        if (this.activeNavigation != null)
        {
            UiTheme.StyleButton(this.activeNavigation, false);
            this.views[this.activeNavigation].Hide();
        }

        this.activeNavigation = navigation;
        this.activeView = (IView)view;
        UiTheme.StyleButton(navigation, true);
        view.Show();
        view.BringToFront();
        this.activeView.RefreshData();
    }

    /// <summary>Applies the selected language to the entire window.</summary>
    private void ChangeLanguage()
    {
        if (this.comboBoxLanguage.SelectedItem is string name && name != this.Language.Name)
        {
            this.languageManager.SetCurrentLanguageFromName(name);
        }
    }

    /// <summary>Updates the database, window and opened views for the new language.</summary>
    /// <param name="sender">The language source.</param>
    /// <param name="e">The event data.</param>
    private void LanguageChanged(object? sender, EventArgs e)
    {
        this.database?.SetCurrentLanguage(this.Language);
        this.ApplyLanguage();
        foreach (var view in this.views.Values)
        {
            ((IView)view).ApplyLanguage();
        }
    }

    /// <summary>Translates the window controls and reformats the live status.</summary>
    private void ApplyLanguage()
    {
        var language = this.Language;
        this.culture = UiTheme.Culture(language);
        this.SuspendLayout();
        try
        {
            this.Text = language.GetWord("MainTitle");
            this.labelPlayerCaption.Text = language.GetWord("MainPlayer");
            this.labelDateCaption.Text = language.GetWord("MainDate");
            this.labelCashCaption.Text = language.GetWord("MainCash");
            this.labelPortfolioCaption.Text = language.GetWord("MainPortfolio");
            this.labelWorthCaption.Text = language.GetWord("MainNetWorth");
            this.labelGoalCaption.Text = language.GetWord("MainGoal");
            this.labelCheater.Text = language.GetWord("MainCheater");
            this.buttonNextDay.Text = language.GetWord("MainNextDay");
            this.buttonNewGame.Text = language.GetWord("MainNewGame");
            this.buttonHelp.Text = language.GetWord("MainHelp");
            this.buttonMarketView.Text = language.GetWord("MainMarket");
            this.buttonPersonalView.Text = language.GetWord("MainPersonal");
            this.buttonRankingView.Text = language.GetWord("MainRanking");
            this.buttonNewsView.Text = language.GetWord("MainNews");
            this.labelSpeed.Text = language.GetWord("MainSpeed");
            this.comboBoxSpeed.AccessibleName = this.labelSpeed.Text;
            this.labelLanguage.Text = language.GetWord("MainLanguage");
            this.comboBoxLanguage.AccessibleName = this.labelLanguage.Text;
            this.comboBoxLanguage.SelectedItem = language.Name;

            int speed = Math.Max(0, this.comboBoxSpeed.SelectedIndex);
            this.comboBoxSpeed.Items.Clear();
            this.comboBoxSpeed.Items.AddRange(
                [language.GetWord("MainSpeedNormal")!, language.GetWord("MainSpeedDouble")!, language.GetWord("MainSpeedFast")!]);
            this.comboBoxSpeed.SelectedIndex = speed;
            this.RefreshStatus();
            this.RefreshNotice();
        }
        finally
        {
            this.ResumeLayout(true);
        }
    }

    /// <summary>Updates the status bar and the visible view after a state change.</summary>
    /// <param name="sender">The engine.</param>
    /// <param name="e">The event data.</param>
    private void GameStateChanged(object? sender, EventArgs e)
    {
        this.RefreshStatus();
        this.activeView?.RefreshData();
    }

    /// <summary>Updates the live game metrics and the latest headline.</summary>
    private void RefreshStatus()
    {
        var language = this.Language;
        this.labelPlayer.Text = this.engine.PlayerName;
        this.toolTip.SetToolTip(this.labelPlayer, this.labelPlayer.Text);
        this.labelDate.Text = this.engine.CurrentDate.ToString("d", this.culture);
        this.labelCash.Text = UiTheme.Money(this.engine.Cash, this.culture);
        this.labelPortfolio.Text = UiTheme.Money(this.engine.PortfolioValue, this.culture);
        this.labelWorth.Text = UiTheme.Money(this.engine.NetWorth, this.culture);
        double progress = this.engine.NetWorth / GameRules.TargetNetWorth;
        this.labelGoal.Text = string.Format(this.culture, language.GetWord("MainGoalProgress")!,
            Math.Max(0, progress), UiTheme.Money(GameRules.TargetNetWorth, this.culture));
        this.progressGoal.AccessibleName = this.labelGoalCaption.Text;
        this.progressGoal.AccessibleDescription = this.labelGoal.Text;
        this.progressGoal.Value = (int)Math.Round(Math.Clamp(progress, 0, 1) * this.progressGoal.Maximum);
        this.labelCheater.Visible = this.engine.CheatsUsed;
        var news = this.engine.GetNews();
        this.labelLatestNews.Text = news.Count == 0 ? language.GetWord("MainNoNews") :
            string.Format(this.culture, language.GetWord("MainLatestNews")!, UiTheme.NewsText(language, news[0]));
        this.toolTip.SetToolTip(this.labelLatestNews, this.labelLatestNews.Text);
        if (this.engine.IsGameOver)
        {
            this.playing = false;
        }

        this.UpdatePlayback();
    }

    /// <summary>Starts or pauses automatic trading days.</summary>
    private void TogglePlayback()
    {
        this.playing = !this.playing;
        this.UpdatePlayback();
    }

    /// <summary>Updates the timer and the playback controls.</summary>
    private void UpdatePlayback()
    {
        bool canPlay = !this.engine.IsGameOver;
        this.timerDay.Interval = DayIntervals[Math.Max(0, this.comboBoxSpeed.SelectedIndex)];
        this.timerDay.Enabled = this.playing && canPlay && this.modalDepth == 0;
        this.buttonPlayPause.Enabled = canPlay;
        this.buttonNextDay.Enabled = canPlay;
        this.comboBoxSpeed.Enabled = canPlay;
        this.buttonPlayPause.Text = this.Language.GetWord(this.playing ? "MainPause" : "MainPlay");
    }

    /// <summary>Advances the game when the window is free of modal prompts.</summary>
    private void AdvanceDay()
    {
        if (this.modalDepth == 0 && !this.engine.IsGameOver)
        {
            this.TrySave(this.engine.AdvanceDay);
        }
    }

    /// <summary>Pauses playback for any modal dialog on the game's UI thread.</summary>
    /// <param name="sender">The modal loop source.</param>
    /// <param name="e">The event data.</param>
    private void EnterModal(object? sender, EventArgs e)
    {
        this.modalDepth++;
        this.UpdatePlayback();
    }

    /// <summary>Resumes requested playback once all modal dialogs have closed.</summary>
    /// <param name="sender">The modal loop source.</param>
    /// <param name="e">The event data.</param>
    private void LeaveModal(object? sender, EventArgs e)
    {
        this.modalDepth = Math.Max(0, this.modalDepth - 1);
        this.UpdatePlayback();
        this.ScheduleOutcomes();
    }

    /// <summary>Queues the goal reached message.</summary>
    /// <param name="sender">The engine.</param>
    /// <param name="e">The event data.</param>
    private void GoalReached(object? sender, EventArgs e) => this.QueueOutcome(GameOutcome.Goal);

    /// <summary>Queues the bankruptcy message.</summary>
    /// <param name="sender">The engine.</param>
    /// <param name="e">The event data.</param>
    private void PlayerBankrupt(object? sender, EventArgs e) => this.QueueOutcome(GameOutcome.Bankruptcy);

    /// <summary>Pauses play and defers the outcome dialog to the UI message loop.</summary>
    /// <param name="outcome">The outcome to announce.</param>
    private void QueueOutcome(GameOutcome outcome)
    {
        this.playing = false;
        this.UpdatePlayback();
        this.pendingOutcomes.Enqueue(outcome);
        this.ScheduleOutcomes();
    }

    /// <summary>Posts the next dialog once the engine call and any open dialog can finish.</summary>
    private void ScheduleOutcomes()
    {
        if (!this.outcomePosted && this.pendingOutcomes.Count > 0 && this.modalDepth == 0 && this.IsHandleCreated)
        {
            this.outcomePosted = true;
            this.BeginInvoke(this.PresentOutcome);
        }
    }

    /// <summary>Shows one outcome outside the engine call stack.</summary>
    private void PresentOutcome()
    {
        try
        {
            if (this.modalDepth != 0 || !this.pendingOutcomes.TryDequeue(out var outcome))
            {
                return;
            }

            bool bankruptcy = outcome == GameOutcome.Bankruptcy;
            using var dialog = new PromptDialog(this.Language, bankruptcy ? "BankruptcyPrompt" : "GoalReachedPrompt",
                bankruptcy ? "MainBankruptTitle" : "MainGoalTitle", bankruptcy ? "MainBankruptMessage" : "MainGoalMessage",
                bankruptcy ? "MainNewGame" : "MainClose", bankruptcy ? "MainClose" : null);
            if (dialog.ShowDialog(this) == DialogResult.OK && bankruptcy)
            {
                this.StartNewGame();
            }
        }
        finally
        {
            this.outcomePosted = false;
            this.ScheduleOutcomes();
        }
    }

    /// <summary>Confirms a replacement game and submits the entered player name.</summary>
    private void StartNewGame()
    {
        using var dialog = new NewGame(this.Language, this.engine.PlayerName);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var result = GameActionResult.InvalidName;
        if (!this.TrySave(() => result = this.engine.NewGame(dialog.PlayerName)))
        {
            return;
        }

        if (result == GameActionResult.Success)
        {
            this.playing = false;
            this.pendingOutcomes.Clear();
            this.cheatBuffer = new CheatCodeBuffer();
            this.ClearCheatNotice();
            this.UpdatePlayback();
            return;
        }

        using var error = new PromptDialog(this.Language, "NewGameError", "NewGameTitle",
            result == GameActionResult.InvalidName ? "NewGameInvalidName" : "NewGameFailed", "MainClose");
        error.ShowDialog(this);
    }

    /// <summary>Opens the help with the basic game instructions.</summary>
    private void ShowHelp()
    {
        using var dialog = new PromptDialog(this.Language, "HelpPrompt", "MainHelpTitle", "MainHelpText", "MainClose");
        dialog.ShowDialog(this);
    }

    /// <summary>Shows first-launch help and records that it has been shown.</summary>
    /// <param name="marker">The path of the marker beside the game database.</param>
    private void ShowFirstLaunchHelp(string marker)
    {
        this.ShowHelp();
        try
        {
            using var stream = File.Create(marker);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning(exception, "Could not record that the game help was shown.");
        }
    }

    /// <summary>Feeds typed characters to the code matcher while focus is outside text inputs.</summary>
    /// <param name="sender">The main form.</param>
    /// <param name="e">The typed character.</param>
    private void ReadCheatKey(object? sender, KeyPressEventArgs e)
    {
        Control? focused = this.ActiveControl;
        while (focused is ContainerControl container && container.ActiveControl is { } child)
        {
            focused = child;
        }

        if (focused is TextBoxBase or UpDownBase)
        {
            this.cheatBuffer = new CheatCodeBuffer();
            return;
        }

        if (!char.IsControl(e.KeyChar) && this.cheatBuffer.Append(e.KeyChar) is { } code)
        {
            e.Handled = true;
            this.ApplyCheat(code);
        }
    }

    /// <summary>Applies a code and displays its result in the status area.</summary>
    /// <param name="code">The code sent to the game.</param>
    private void ApplyCheat(string code)
    {
        if (!this.TrySave(() => this.cheatNotice = this.engine.ApplyCheat(code)))
        {
            return;
        }

        this.RefreshNotice();
        this.timerNotice.Stop();
        this.timerNotice.Start();
    }

    /// <summary>Reports a database write failure and pauses playback so the player can retry.</summary>
    private bool TrySave(Action change)
    {
        try
        {
            change();
            if (this.saveFailed)
            {
                this.saveFailed = false;
                this.RefreshNotice();
            }

            return true;
        }
        catch (SQLiteException exception)
        {
            Log.Error(exception, "Could not save the game action.");
            this.playing = false;
            this.UpdatePlayback();
            this.cheatNotice = null;
            this.saveFailed = true;
            this.timerNotice.Stop();
            this.RefreshNotice();
            return false;
        }
    }

    /// <summary>Updates the short-lived cheat notice in the current language.</summary>
    private void RefreshNotice()
    {
        this.labelNotice.Text = this.cheatNotice is { } notice
            ? string.Format(this.culture, this.Language.GetWord("Cheat" + notice.Effect)!, UiTheme.Money(notice.AmountInEuro, this.culture))
            : this.saveFailed ? this.Language.GetWord("GameSaveFailed") : string.Empty;
        this.labelNotice.Visible = this.cheatNotice != null || this.saveFailed;
        this.toolTip.SetToolTip(this.labelNotice, this.labelNotice.Text);
    }

    /// <summary>Hides the notice when it expires or the game is reset.</summary>
    private void ClearCheatNotice()
    {
        this.timerNotice.Stop();
        this.cheatNotice = null;
        this.saveFailed = false;
        this.RefreshNotice();
    }

    /// <summary>The game outcomes shown in modal prompts.</summary>
    private enum GameOutcome
    {
        /// <summary>The player reached the required net worth.</summary>
        Goal,

        /// <summary>The player went bankrupt.</summary>
        Bankruptcy
    }
}
