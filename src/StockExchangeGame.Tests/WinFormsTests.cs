// --------------------------------------------------------------------------------------------------------------------
// <copyright file="WinFormsTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for the game windows and controls.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using Languages.Implementation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Dialogs;
using StockExchangeGame.Game;
using StockExchangeGame.Views;

/// <summary>Exercises the WinForms controls on an STA thread.</summary>
[TestClass]
public sealed class WinFormsTests
{
    /// <summary>Compares the capital increase preview with the order executed by the dialog.</summary>
    [STATestMethod]
    public void CapitalIncreasePreviewMatchesExecutedPrice()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        var languages = CreateLanguages();
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 101));
        using var dialog = new CapitalIncrease(engine, languages.GetCurrentLanguage(), 1);
        dialog.Show();
        ((Button)dialog.Controls.Find("maximumButton", true)[0]).PerformClick();
        var preview = dialog.Controls.Find("dilutedPriceValue", true)[0].Text;
        ((Button)dialog.Controls.Find("okButton", true)[0]).PerformClick();
        Assert.AreEqual(1_500, engine.GetQuotes(1)[0].TotalShares,
            $"Amount: {dialog.Controls.Find("amountInput", true)[0].Text}. Error: {dialog.Controls.Find("actionErrorLabel", true)[0].Text}");

        using var next = new BuyStocks(engine, languages.GetCurrentLanguage(), 1);
        Assert.AreEqual(next.Controls.Find("priceValue", true)[0].Text, preview);
    }

    /// <summary>Offers a capital increase to a player who holds exactly the required stake.</summary>
    [STATestMethod]
    public void CapitalIncreaseAllowsExactMinimumStake()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        using var dialog = new CapitalIncrease(engine, CreateLanguages().GetCurrentLanguage(), 1);
        Assert.AreEqual(1, ((ComboBox)dialog.Controls.Find("stockChoice", true)[0]).Items.Count);
    }

    /// <summary>Verifies that typing a code works while navigating the market controls.</summary>
    [STATestMethod]
    [DataRow("gridQuotes", false)]
    [DataRow("comboBoxMarkets", false)]
    [DataRow("comboBoxMarkets", true)]
    public void FocusedMarketControlAcceptsCheatTyping(string name, bool droppedDown)
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        var control = window.Controls.Find(name, true)[0];
        Assert.IsTrue(control.Focus());
        if (droppedDown)
        {
            ((ComboBox)control).DroppedDown = true;
        }

        foreach (var character in "geldregen")
        {
            Assert.IsTrue(PostMessage(GetFocus(), 0x0102, character, 1));
            Application.DoEvents();
        }

        Assert.AreEqual(GameRules.StartCash + 10_000, engine.Cash);
    }

    /// <summary>Shows the value of all shares of a company and sorts by it.</summary>
    [STATestMethod]
    public void MarketShowsAndSortsByCompanyValue()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        var grid = (DataGridView)window.Controls.Find("gridQuotes", true)[0];
        var column = grid.Columns["columnCompanyValue"]!.Index;
        var click = new DataGridViewCellMouseEventArgs(column, -1, 0, 0, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
        typeof(DataGridView).GetMethod("OnColumnHeaderMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(grid, [click]);

        var expected = engine.GetQuotes().OrderBy(quote => quote.TotalShares * quote.Price).ToArray();
        Assert.AreEqual(expected.Length, grid.RowCount);
        for (var row = 0; row < expected.Length; row++)
        {
            Assert.AreEqual(expected[row].Name, grid[0, row].Value);
            var digits = string.Concat(((string)grid[column, row].Value!).Where(char.IsDigit));
            Assert.AreEqual((expected[row].TotalShares * expected[row].Price).ToString("F0", CultureInfo.InvariantCulture), digits);
        }
    }

    /// <summary>Disables the buy button when there is no affordable order for the selected quote.</summary>
    [STATestMethod]
    public void MarketDisablesUnaffordableBuy()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        Assert.AreEqual(GameActionResult.Success, engine.Buy(2, 498));
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        Assert.AreEqual(1, engine.GetMaximumPurchase(1));
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 1));
        Assert.AreEqual(0, engine.GetMaximumPurchase(1));
        Assert.IsFalse(window.Controls.Find("buttonBuy", true)[0].Enabled);
    }

    /// <summary>A failed automatic day stops playback and leaves the window usable for a retry.</summary>
    [STATestMethod]
    public void FailedDayStopsPlaybackAndAllowsRetry()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        var date = engine.CurrentDate;
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        var play = (Button)window.Controls.Find("buttonPlayPause", true)[0];
        var next = (Button)window.Controls.Find("buttonNextDay", true)[0];
        play.PerformClick();
        save.ExecuteSql("CREATE TRIGGER FailHistory BEFORE INSERT ON StockHistory BEGIN SELECT RAISE(ABORT, 'test'); END");
        const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        var timer = (Timer)typeof(Main).GetField("timerDay", privateInstance)!.GetValue(window)!;
        Assert.IsTrue(timer.Enabled);
        typeof(Timer).GetMethod("OnTick", privateInstance)!.Invoke(timer, [EventArgs.Empty]);
        Assert.IsFalse(timer.Enabled);
        Assert.AreEqual(date, engine.CurrentDate);
        Assert.AreEqual(CreateLanguages().GetCurrentLanguage().GetWord("MainPlay"), play.Text);
        Assert.IsTrue(window.Controls.Find("labelNotice", true)[0].Visible);
        save.ExecuteSql("DROP TRIGGER FailHistory");
        next.PerformClick();
        Assert.AreEqual(date.AddDays(1), engine.CurrentDate);
        Assert.IsFalse(window.Controls.Find("labelNotice", true)[0].Visible);
    }

    /// <summary>Keeps the active save and permits retry when the new game cannot be written.</summary>
    [STATestMethod]
    public void FailedNewGameLeavesCurrentGamePlayable()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 200));
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        var newGame = (Button)window.Controls.Find("buttonNewGame", true)[0];
        void ConfirmNewGame() => window.BeginInvoke(() =>
        {
            var prompt = Application.OpenForms["NewGame"];
            prompt.Controls.Find("textBoxPlayerName", true)[0].Text = "Ada";
            ((Button)prompt.AcceptButton).PerformClick();
        });

        save.ExecuteSql("CREATE TRIGGER FailNewMarket BEFORE INSERT ON StockMarket BEGIN SELECT RAISE(ABORT, 'test'); END");
        ConfirmNewGame();
        newGame.PerformClick();
        Assert.AreEqual("Player", engine.PlayerName);
        Assert.HasCount(1, engine.GetPortfolio());
        Assert.IsTrue(window.Controls.Find("labelNotice", true)[0].Visible);
        save.ExecuteSql("DROP TRIGGER FailNewMarket");
        ConfirmNewGame();
        newGame.PerformClick();
        Assert.AreEqual("Ada", engine.PlayerName);
        Assert.IsEmpty(engine.GetPortfolio());
    }

    /// <summary>Keeps a buy dialog usable when the order fails to save.</summary>
    [STATestMethod]
    public void FailedOrderLeavesDialogOpenForRetry()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        using var dialog = new BuyStocks(engine, CreateLanguages().GetCurrentLanguage(), 1);
        dialog.Show();
        var buy = (Button)dialog.AcceptButton;
        var error = dialog.Controls.Find("actionErrorLabel", true)[0];
        save.ExecuteSql("CREATE TRIGGER FailOrder BEFORE INSERT ON Bought BEGIN SELECT RAISE(ABORT, 'test'); END");
        buy.PerformClick();
        Assert.AreEqual(DialogResult.None, dialog.DialogResult);
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.IsFalse(string.IsNullOrEmpty(error.Text));
        save.ExecuteSql("DROP TRIGGER FailOrder");
        buy.PerformClick();
        Assert.HasCount(1, engine.GetPortfolio());
    }

    /// <summary>Shows a failed manual tax payment without interrupting the portfolio view.</summary>
    [STATestMethod]
    public void FailedTaxPaymentLeavesClaimAvailableForRetry()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open();
        save.AddTax(1, engine.CurrentDate.AddDays(1), 200);
        engine = save.Open();
        using var window = new Main(engine, CreateLanguages());
        window.Show();
        ((Button)window.Controls.Find("buttonPersonalView", true)[0]).PerformClick();
        var tabs = (TabControl)window.Controls.Find("activityTabs", true)[0];
        tabs.SelectedTab = tabs.TabPages["TaxesTab"];
        var grid = (DataGridView)window.Controls.Find("taxesGrid", true)[0];
        grid.Rows[0].Selected = true;
        var pay = (Button)window.Controls.Find("payTaxButton", true)[0];
        Assert.IsTrue(pay.Enabled);
        save.ExecuteSql("CREATE TRIGGER FailTax BEFORE UPDATE ON Taxes BEGIN SELECT RAISE(ABORT, 'test'); END");
        pay.PerformClick();
        Assert.HasCount(1, engine.GetOpenTaxes());
        Assert.AreEqual(GameRules.StartCash, engine.Cash);
        Assert.IsTrue(window.Controls.Find("taxActionLabel", true)[0].Visible);
        save.ExecuteSql("DROP TRIGGER FailTax");
        pay.PerformClick();
        Assert.IsEmpty(engine.GetOpenTaxes());
        Assert.AreEqual(GameRules.StartCash - 200, engine.Cash);
    }

    /// <summary>Checks that daily market refresh can run through populated account tabs after a language change.</summary>
    [STATestMethod]
    public void LanguageChangeAndTickRefreshHiddenAndVisibleRows()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom());
        Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 100));
        Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 10));
        Assert.AreEqual(GameActionResult.Success, engine.CreateDummyCompany("Reserve"));
        save.AddTax(1, engine.CurrentDate.AddDays(1), 200);
        engine = save.Open(new GameEngineTestRandom());
        var languages = CreateLanguages();
        using var window = new Main(engine, languages);
        window.Show();
        ((Button)window.Controls.Find("buttonPersonalView", true)[0]).PerformClick();
        var tabs = (TabControl)window.Controls.Find("activityTabs", true)[0];
        foreach (TabPage page in tabs.TabPages)
        {
            tabs.SelectedTab = page;
            languages.SetCurrentLanguage("de-DE");
            engine.AdvanceDay();
            languages.SetCurrentLanguage("en-US");
            engine.AdvanceDay();
        }
    }

    /// <summary>Checks the cost of refreshing the portfolio with an unchanged trade history.</summary>
    [STATestMethod]
    public void UnchangedTradeHistoryKeepsPortfolioRefreshLightweight()
    {
        using var save = new GameEngineTestSave();
        var engine = save.Open(new GameEngineTestRandom());
        save.Adapter.ExecuteInTransaction(() =>
        {
            for (var index = 0; index < 4_000; index++)
            {
                Assert.AreEqual(GameActionResult.Success, engine.Buy(1, 1));
                Assert.AreEqual(GameActionResult.Success, engine.Sell(1, 1));
            }
        });

        var timer = Stopwatch.StartNew();
        using var view = new PersonalView(engine, CreateLanguages());
        Console.WriteLine($"Portfolio load: {timer.Elapsed.TotalMilliseconds:F0} ms");
        view.RefreshData();
        timer.Restart();
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 20; index++)
        {
            view.RefreshData();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Console.WriteLine($"20 refreshes: {timer.Elapsed.TotalMilliseconds:F0} ms, {allocated:N0} bytes");
        Assert.IsLessThan(2_000_000L, allocated);
    }

    /// <summary>Creates the language source used by the forms.</summary>
    private static LanguageManager CreateLanguages()
    {
        var languages = new LanguageManager();
        languages.SetCurrentLanguage("en-US");
        return languages;
    }

    /// <summary>Gets the keyboard focus window on this thread.</summary>
    [DllImport("user32.dll")]
    private static extern IntPtr GetFocus();

    /// <summary>Posts a character message to the normal Windows message loop.</summary>
    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr handle, uint message, nint wParam, nint lParam);
}
