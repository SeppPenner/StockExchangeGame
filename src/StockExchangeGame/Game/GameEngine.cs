// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GameEngine.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The in-memory game engine and saved game state.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

#nullable enable

namespace StockExchangeGame.Game;

using System;
using System.Collections.Generic;
using System.Linq;

using StockExchangeGame.Database.Generic;
using StockExchangeGame.Database.Models;
using StockExchangeGame.DummyData;

/// <summary>Runs a saved stock exchange game on the UI thread.</summary>
public sealed class GameEngine : IGameEngine
{
    /// <summary>The reserved due timestamp for the settled goal marker.</summary>
    private static readonly DateTime GoalMarkerDate = DateTime.MinValue.AddMilliseconds(1);

    /// <summary>The saved due time used to mark a claim whose overdue penalty was applied.</summary>
    private static readonly TimeSpan PenaltyApplied = new(0, 23, 59, 59, 999);

    /// <summary>The stock identifier reserved for date rows when there are no listed stocks.</summary>
    private const long UnlistedStockId = 0;

    /// <summary>The adapter used to load and save the game.</summary>
    private readonly IDatabaseAdapter databaseAdapter;

    /// <summary>The generator used to start a new game.</summary>
    private readonly IDummyDataGenerator dummyDataGenerator;

    /// <summary>The source of simulation randomness.</summary>
    private readonly Random random;

    /// <summary>The daily price simulator.</summary>
    private readonly PriceSimulator priceSimulator;

    /// <summary>The highest loaded or inserted identifier for each writable table, including deleted rows.</summary>
    private readonly Dictionary<Type, long> lastIds = [];

    /// <summary>The live share count and average cost, reconstructed from the trade ledger on load.</summary>
    private readonly Dictionary<(long MerchantId, long StockId), (long Amount, double Average)> positions = [];

    /// <summary>The most recent news, most recent first.</summary>
    private readonly List<GameNews> news = [];

    /// <summary>The active merchants by identifier.</summary>
    private Dictionary<long, Merchant> merchants = [];

    /// <summary>The active stocks by identifier.</summary>
    private Dictionary<long, Stock> stocks = [];

    /// <summary>The active markets by identifier.</summary>
    private Dictionary<long, StockMarket> markets = [];

    /// <summary>The history of each stock in ascending date order.</summary>
    private Dictionary<long, List<StockHistory>> history = [];

    /// <summary>The player's purchases.</summary>
    private List<Bought> purchases = [];

    /// <summary>The player's sales.</summary>
    private List<Sold> sales = [];

    /// <summary>The unchanged purchase and sale snapshots shared with the views between trades.</summary>
    private IReadOnlyList<TradeRecord>? purchaseSnapshot;
    private IReadOnlyList<TradeRecord>? saleSnapshot;

    /// <summary>The active companies of all merchants.</summary>
    private Dictionary<long, DummyCompany> companies = [];

    /// <summary>The open claims of all merchants.</summary>
    private Dictionary<long, Taxes> taxes = [];

    /// <summary>The last trade time, including the intraday sequence.</summary>
    private DateTime lastTradeTime;

    /// <summary>Whether the goal milestone was recorded in the save.</summary>
    private bool goalRecorded;

    /// <summary>Initializes the engine and loads the saved game or creates one on an empty database.</summary>
    /// <param name="databaseAdapter">The game database adapter.</param>
    /// <param name="dummyDataGenerator">The generator for a new game.</param>
    /// <param name="random">The random source for the simulation.</param>
    public GameEngine(IDatabaseAdapter databaseAdapter, IDummyDataGenerator dummyDataGenerator, Random random)
    {
        this.databaseAdapter = databaseAdapter;
        this.dummyDataGenerator = dummyDataGenerator;
        this.random = random;
        this.priceSimulator = new PriceSimulator(random);
        this.merchants = this.LoadRows<Merchant>().ToDictionary(merchant => merchant.Id);
        if (this.merchants.ContainsKey(GameRules.PlayerMerchantId))
        {
            this.LoadGameTables();
        }
        else
        {
            this.NewGame("Player");
        }
    }

    /// <inheritdoc />
    public event EventHandler? StateChanged;

    /// <inheritdoc />
    public event EventHandler? GoalReached;

    /// <inheritdoc />
    public event EventHandler? PlayerBankrupt;

    /// <inheritdoc />
    public DateTime CurrentDate { get; private set; }

    /// <inheritdoc />
    public string PlayerName => this.Player.Name;

    /// <inheritdoc />
    public double Cash => this.Player.LiquidFundsInEuro;

    /// <inheritdoc />
    public double PortfolioValue => this.GetShareValue(GameRules.PlayerMerchantId);

    /// <inheritdoc />
    public double NetWorth => this.PlayerAssets - this.GetTaxBalance(GameRules.PlayerMerchantId);

    /// <inheritdoc />
    public bool IsGoalReached => this.goalRecorded || this.NetWorth >= GameRules.TargetNetWorth;

    /// <inheritdoc />
    public bool IsGameOver => this.PlayerAssets == 0 || this.NetWorth < 0;

    /// <inheritdoc />
    public bool CheatsUsed { get; private set; }

    /// <summary>The current player entity.</summary>
    private Merchant Player => this.merchants[GameRules.PlayerMerchantId];

    /// <summary>The total value of the player's assets before tax liabilities.</summary>
    private double PlayerAssets => this.Cash + this.PortfolioValue + this.GetCompanyBalance(GameRules.PlayerMerchantId);

    /// <inheritdoc />
    public GameActionResult NewGame(string playerName)
    {
        var name = playerName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > GameRules.MaximumNameLength)
        {
            return GameActionResult.InvalidName;
        }

        this.Commit(() =>
        {
            this.dummyDataGenerator.GenerateDummyData(name, DateTime.Today);
            this.Reload();
        }, newGame: true);
        return GameActionResult.Success;
    }

    /// <inheritdoc />
    public IReadOnlyList<StockMarket> GetMarkets()
    {
        return this.markets.Values.OrderBy(market => market.Name).Select(market => new StockMarket
        {
            Id = market.Id,
            Name = market.Name,
            CreatedAt = market.CreatedAt,
            ModifiedAt = market.ModifiedAt
        }).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<StockQuote> GetQuotes(long? marketId = null)
    {
        return this.stocks.Values.Where(stock => marketId == null || stock.StockMarketId == marketId)
            .OrderBy(stock => stock.Name).Select(stock =>
            {
                var prices = this.history[stock.Id];
                var previous = prices.Count > 1 ? prices[^2].PricePerStock : 0;
                var marketName = this.markets.GetValueOrDefault(stock.StockMarketId)?.Name ?? string.Empty;
                return new StockQuote(stock.Id, stock.Name, stock.StockMarketId, marketName, this.GetPrice(stock.Id),
                    previous, stock.Total, stock.Total - stock.Used, this.GetPlayerPosition(stock.Id).Amount);
            }).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<PricePoint> GetPriceHistory(long stockId, int maximumDays)
    {
        return maximumDays > 0 && this.history.TryGetValue(stockId, out var prices)
            ? prices.TakeLast(maximumDays).Select(price => new PricePoint(price.PriceDate.Date, price.PricePerStock)).ToArray()
            : [];
    }

    /// <inheritdoc />
    public IReadOnlyList<PortfolioPosition> GetPortfolio()
    {
        return this.stocks.Values.OrderBy(stock => stock.Name).Select(stock =>
        {
            var position = this.GetPlayerPosition(stock.Id);
            return new PortfolioPosition(stock.Id, stock.Name, position.Amount, position.Average, this.GetPrice(stock.Id));
        }).Where(position => position.Amount > 0).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<TradeRecord> GetPurchases()
    {
        return this.purchaseSnapshot ??= Array.AsReadOnly(
            this.purchases.OrderByDescending(row => row.DateBought).ThenByDescending(row => row.Id).Select(row =>
                new TradeRecord(row.DateBought.Date, this.GetStockName(row.StockId), row.Amount, row.ValuePerStockInEuro)).ToArray());
    }

    /// <inheritdoc />
    public IReadOnlyList<TradeRecord> GetSales()
    {
        return this.saleSnapshot ??= Array.AsReadOnly(
            this.sales.OrderByDescending(row => row.DateSold).ThenByDescending(row => row.Id).Select(row =>
                new TradeRecord(row.DateSold.Date, this.GetStockName(row.StockId), row.Amount, row.ValuePerStockInEuro)).ToArray());
    }

    /// <inheritdoc />
    public IReadOnlyList<DummyCompanyInfo> GetDummyCompanies()
    {
        return this.companies.Values.Where(company => company.MerchantId == GameRules.PlayerMerchantId)
            .OrderBy(company => company.Name).Select(company => new DummyCompanyInfo(company.Id, company.Name, company.SumInEuro)).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<OpenTax> GetOpenTaxes()
    {
        return this.GetTaxesInDueOrder().Where(tax => tax.MerchantId == GameRules.PlayerMerchantId).Select(tax =>
            new OpenTax(tax.Id, tax.DateTaxWasDue.Date, tax.DueInEuro - tax.PayedInEuro,
                tax.DateTaxWasDue.Date < this.CurrentDate)).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<RankingEntry> GetRanking()
    {
        return this.merchants.Values.Select(merchant => (Merchant: merchant, Worth: merchant.LiquidFundsInEuro
                + this.GetShareValue(merchant.Id) + this.GetCompanyBalance(merchant.Id) - this.GetTaxBalance(merchant.Id)))
            .OrderByDescending(entry => entry.Worth).ThenBy(entry => entry.Merchant.Id)
            .Select((entry, index) => new RankingEntry(index + 1, entry.Merchant.Name, entry.Worth,
                entry.Merchant.Id == GameRules.PlayerMerchantId)).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<GameNews> GetNews() => this.news.ToArray();

    /// <inheritdoc />
    public void AdvanceDay()
    {
        if (this.IsGameOver)
        {
            return;
        }

        var dayNews = new List<GameNews>();
        this.Commit(() =>
        {
            this.CurrentDate = this.CurrentDate.AddDays(1);
            this.SimulatePrices(dayNews);
            this.SimulateOpponents();
            this.SimulateCompanies(dayNews);
            this.CollectTaxes(dayNews);
        }, dayNews: dayNews);
    }

    /// <inheritdoc />
    public double GetOrderFee(double orderVolume) => double.IsFinite(orderVolume) && orderVolume >= 0
        ? Math.Max(GameRules.MinimumOrderFee, orderVolume * GameRules.OrderFeeRate)
        : 0;

    /// <inheritdoc />
    public long GetMaximumPurchase(long stockId)
    {
        return !this.IsGameOver && this.stocks.TryGetValue(stockId, out var stock)
            ? this.GetMaximumPurchase(this.Player, stock)
            : 0;
    }

    /// <inheritdoc />
    public GameActionResult Buy(long stockId, long amount) => this.PlacePlayerOrder(stockId, amount, true);

    /// <inheritdoc />
    public GameActionResult Sell(long stockId, long amount) => this.PlacePlayerOrder(stockId, amount, false);

    /// <inheritdoc />
    public GameActionResult PayTax(long taxId)
    {
        if (this.IsGameOver)
        {
            return GameActionResult.GameOver;
        }

        if (!this.taxes.TryGetValue(taxId, out var tax) || tax.MerchantId != GameRules.PlayerMerchantId)
        {
            return GameActionResult.NotFound;
        }

        var amount = tax.DueInEuro - tax.PayedInEuro;
        if (this.Cash < amount)
        {
            return GameActionResult.InsufficientFunds;
        }

        this.Commit(() =>
        {
            this.Player.LiquidFundsInEuro -= amount;
            this.UpdateRow(this.Player);
            this.SettleTax(tax);
        });
        return GameActionResult.Success;
    }

    /// <inheritdoc />
    public GameActionResult CreateDummyCompany(string name)
    {
        if (this.IsGameOver)
        {
            return GameActionResult.GameOver;
        }

        var trimmedName = name?.Trim();
        if (string.IsNullOrEmpty(trimmedName) || trimmedName.Length > GameRules.MaximumNameLength
            || this.companies.Values.Any(company => company.MerchantId == GameRules.PlayerMerchantId
                && string.Equals(company.Name, trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            return GameActionResult.InvalidName;
        }

        if (this.Cash < GameRules.DummyCompanyFee)
        {
            return GameActionResult.InsufficientFunds;
        }

        this.Commit(() =>
        {
            var company = new DummyCompany { Name = trimmedName, MerchantId = GameRules.PlayerMerchantId, Active = true };
            this.InsertRow(company);
            this.companies.Add(company.Id, company);
            this.Player.LiquidFundsInEuro -= GameRules.DummyCompanyFee;
            this.UpdateRow(this.Player);
        });
        return GameActionResult.Success;
    }

    /// <inheritdoc />
    public GameActionResult DepositToCompany(long companyId, double sumInEuro) =>
        this.TransferCompanyFunds(companyId, sumInEuro, true);

    /// <inheritdoc />
    public GameActionResult WithdrawFromCompany(long companyId, double sumInEuro) =>
        this.TransferCompanyFunds(companyId, sumInEuro, false);

    /// <inheritdoc />
    public GameActionResult IncreaseCapital(long stockId, long newShares)
    {
        if (this.IsGameOver)
        {
            return GameActionResult.GameOver;
        }

        if (!this.stocks.TryGetValue(stockId, out var stock))
        {
            return GameActionResult.NotFound;
        }

        if (newShares <= 0 || newShares > stock.Total * (decimal)GameRules.CapitalIncreaseMaximumShare
            || newShares > long.MaxValue - stock.Total)
        {
            return GameActionResult.InvalidAmount;
        }

        if (!HasCapitalIncreaseStake(this.GetPlayerPosition(stockId).Amount, stock.Total))
        {
            return GameActionResult.StakeTooSmall;
        }

        this.Commit(() =>
        {
            var price = GetDilutedPrice(this.GetPrice(stockId), stock.Total, newShares);
            stock.Total += newShares;
            this.UpdateRow(stock);
            this.ReplaceCurrentPrice(stockId, price);
        });
        return GameActionResult.Success;
    }

    /// <summary>Checks the stake at the decimal threshold without converting the share count to double.</summary>
    internal static bool HasCapitalIncreaseStake(long owned, long total) =>
        owned >= total * Math.Round((decimal)GameRules.CapitalIncreaseMinimumStake, 15);

    /// <summary>Calculates the price used by both the order and its preview, including the price floor.</summary>
    internal static double GetDilutedPrice(double price, long total, long issued) =>
        PriceSimulator.KeepPriceFinite(price * (total / (total + issued * 0.5)));

    /// <inheritdoc />
    public CheatResult ApplyCheat(string code)
    {
        if (this.IsGameOver || !CheatCodes.Entries.TryGetValue(code?.Trim() ?? string.Empty, out var result))
        {
            return new CheatResult(CheatEffect.None, 0);
        }

        this.Commit(() =>
        {
            switch (result.Effect)
            {
                case CheatEffect.Money:
                    this.Player.LiquidFundsInEuro += result.AmountInEuro;
                    this.UpdateRow(this.Player);
                    break;
                case CheatEffect.TaxesCleared:
                    foreach (var tax in this.taxes.Values.Where(tax => tax.MerchantId == GameRules.PlayerMerchantId).ToArray())
                    {
                        this.SettleTax(tax);
                    }

                    break;
                case CheatEffect.BullMarket:
                case CheatEffect.BearMarket:
                    var multiplier = result.Effect == CheatEffect.BullMarket ? 1.2 : 0.8;
                    foreach (var stock in this.stocks.Values)
                    {
                        this.ReplaceCurrentPrice(stock.Id, this.GetPrice(stock.Id) * multiplier);
                    }

                    break;
            }
        }, cheat: true);
        return result;
    }

    /// <summary>Reloads all game entities after a new game or transaction rollback.</summary>
    private void Reload()
    {
        this.merchants = this.LoadRows<Merchant>().ToDictionary(merchant => merchant.Id);
        this.LoadGameTables();
    }

    /// <summary>Loads game tables other than merchants and reconstructs derived state.</summary>
    private void LoadGameTables()
    {
        this.stocks = this.LoadRows<Stock>().ToDictionary(stock => stock.Id);
        this.markets = this.LoadRows<StockMarket>().ToDictionary(market => market.Id);
        var prices = this.LoadRows<StockHistory>();
        foreach (var row in prices)
        {
            row.PricePerStock = PriceSimulator.KeepPriceFinite(row.PricePerStock);
        }

        this.CurrentDate = prices.Select(price => price.PriceDate.Date).DefaultIfEmpty(DateTime.Today).Max();
        var pricesByStock = prices.ToLookup(price => price.StockId);
        this.history = this.stocks.Keys.ToDictionary(id => id,
            id => pricesByStock[id].OrderBy(price => price.PriceDate).ThenBy(price => price.Id).ToList());
        this.priceSimulator.RestoreNewsEffects(this.history.Values.Select(rows => rows.LastOrDefault(row =>
                (this.CurrentDate - row.PriceDate.Date).Days < PriceSimulator.NewsEffectDays && row.NewsJump != 0))
            .OfType<StockHistory>().Select(row => (row.StockId, row.NewsJump,
                PriceSimulator.NewsEffectDays - (this.CurrentDate - row.PriceDate.Date).Days)));

        var bought = this.LoadRows<Bought>();
        var sold = this.LoadRows<Sold>();
        this.purchases = bought.Where(row => row.MerchantId == GameRules.PlayerMerchantId).ToList();
        this.sales = sold.Where(row => row.MerchantId == GameRules.PlayerMerchantId).ToList();
        this.purchaseSnapshot = null;
        this.saleSnapshot = null;
        this.positions.Clear();
        this.lastTradeTime = DateTime.MinValue;
        var ledger = bought.Select(row => new LedgerTrade(row.DateBought, row.CreatedAt, row.Id, row.MerchantId,
                row.StockId, row.Amount, row.ValuePerStockInEuro, true))
            .Concat(sold.Select(row => new LedgerTrade(row.DateSold, row.CreatedAt, row.Id, row.MerchantId,
                row.StockId, row.Amount, row.ValuePerStockInEuro, false)));
        foreach (var trade in ledger.OrderBy(row => row.Date).ThenBy(row => row.CreatedAt).ThenBy(row => row.Id)
                     .ThenByDescending(row => row.IsPurchase))
        {
            this.lastTradeTime = trade.Date;
            this.RecordPosition(trade.MerchantId, trade.StockId, trade.Amount, trade.Price, trade.IsPurchase);
        }

        this.companies = this.LoadRows<DummyCompany>().Where(company => company.Active).ToDictionary(company => company.Id);
        var claims = this.LoadRows<Taxes>();
        this.goalRecorded = claims.Any(tax => tax.MerchantId == GameRules.PlayerMerchantId
            && tax.DateTaxWasDue == GoalMarkerDate && tax.DueInEuro == 0 && tax.PayedInEuro == 0);
        this.taxes = claims.Where(tax => tax.DueInEuro > tax.PayedInEuro).ToDictionary(tax => tax.Id);
    }

    /// <summary>Loads a table and keeps its highest identifier for later inserts.</summary>
    private List<T> LoadRows<T>() where T : AbstractEntity
    {
        var rows = this.databaseAdapter.Get<T>();
        this.lastIds[typeof(T)] = rows.Select(row => row.Id).DefaultIfEmpty(0).Max();
        return rows.Where(row => !row.Deleted).ToList();
    }

    /// <summary>Inserts an active row with the next explicit identifier.</summary>
    private void InsertRow<T>(T row) where T : AbstractEntity
    {
        row.Id = checked(this.lastIds[typeof(T)] + 1);
        row.CreatedAt = DateTime.Now;
        row.Deleted = false;
        EnsureOneRow(this.databaseAdapter.Insert(row));
        this.lastIds[typeof(T)] = row.Id;
    }

    /// <summary>Saves one modified row and treats a missed write as a transaction failure.</summary>
    private void UpdateRow<T>(T row) where T : AbstractEntity
    {
        EnsureOneRow(this.databaseAdapter.Update(row));
    }

    /// <summary>Verifies that a single-row write affected exactly one row.</summary>
    private static void EnsureOneRow(int affectedRows)
    {
        if (affectedRows != 1)
        {
            throw new InvalidOperationException();
        }
    }

    /// <summary>Saves one change and publishes its effects after the transaction commits.</summary>
    private void Commit(Action change, bool newGame = false, List<GameNews>? dayNews = null, bool cheat = false)
    {
        var wasOver = !newGame && this.IsGameOver;
        var wasAtGoal = !newGame && this.IsGoalReached;
        var reachedGoal = false;
        try
        {
            this.databaseAdapter.ExecuteInTransaction(() =>
            {
                change();
                if (!this.goalRecorded && (wasAtGoal || this.NetWorth >= GameRules.TargetNetWorth))
                {
                    // A settled zero claim at the reserved date stores the milestone without a schema change.
                    this.InsertRow(new Taxes { MerchantId = GameRules.PlayerMerchantId, DateTaxWasDue = GoalMarkerDate });
                    this.goalRecorded = true;
                    reachedGoal = !wasAtGoal;
                }
            });
        }
        catch
        {
            this.Reload();
            throw;
        }

        if (newGame)
        {
            this.news.Clear();
            this.CheatsUsed = false;
        }

        this.CheatsUsed |= cheat;
        if (dayNews != null)
        {
            dayNews.Reverse();
            this.news.InsertRange(0, dayNews);
            if (this.news.Count > 100)
            {
                this.news.RemoveRange(100, this.news.Count - 100);
            }
        }

        var wentBankrupt = !wasOver && this.IsGameOver;
        this.StateChanged?.Invoke(this, EventArgs.Empty);
        if (reachedGoal)
        {
            this.GoalReached?.Invoke(this, EventArgs.Empty);
        }

        if (wentBankrupt)
        {
            this.PlayerBankrupt?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Gets the last quote, using the minimum price when a stock has no history yet.</summary>
    private double GetPrice(long stockId)
    {
        var prices = this.history[stockId];
        return prices.Count > 0 ? prices[^1].PricePerStock : PriceSimulator.MinimumPrice;
    }

    /// <summary>Gets the stock's display name for a historical trade.</summary>
    private string GetStockName(long stockId) => this.stocks.GetValueOrDefault(stockId)?.Name ?? string.Empty;

    /// <summary>Gets the player's share count and average cost for a stock.</summary>
    private (long Amount, double Average) GetPlayerPosition(long stockId) =>
        this.positions.GetValueOrDefault((GameRules.PlayerMerchantId, stockId));

    /// <summary>Gets the merchant's marked-to-market share value.</summary>
    private double GetShareValue(long merchantId) =>
        this.stocks.Keys.Sum(id => this.positions.GetValueOrDefault((merchantId, id)).Amount * this.GetPrice(id));

    /// <summary>Gets the merchant's balance across active dummy companies.</summary>
    private double GetCompanyBalance(long merchantId) =>
        this.companies.Values.Where(company => company.MerchantId == merchantId).Sum(company => company.SumInEuro);

    /// <summary>Gets the merchant's total outstanding tax balance.</summary>
    private double GetTaxBalance(long merchantId) =>
        this.taxes.Values.Where(tax => tax.MerchantId == merchantId).Sum(tax => tax.DueInEuro - tax.PayedInEuro);

    /// <summary>Orders open claims by calendar due date then identifier.</summary>
    private IOrderedEnumerable<Taxes> GetTaxesInDueOrder() =>
        this.taxes.Values.OrderBy(tax => tax.DateTaxWasDue.Date).ThenBy(tax => tax.Id);

    /// <summary>Finds the largest affordable purchase using the same cost as order placement.</summary>
    private long GetMaximumPurchase(Merchant merchant, Stock stock)
    {
        var low = 0L;
        var high = stock.Total - stock.Used;
        var price = this.GetPrice(stock.Id);
        while (low < high)
        {
            var middle = low + (high - low) / 2 + 1;
            var volume = middle * price;
            if (volume + this.GetOrderFee(volume) <= merchant.LiquidFundsInEuro)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    /// <summary>Validates and persists a player's purchase or sale.</summary>
    private GameActionResult PlacePlayerOrder(long stockId, long amount, bool buy)
    {
        if (this.IsGameOver)
        {
            return GameActionResult.GameOver;
        }

        if (amount <= 0)
        {
            return GameActionResult.InvalidAmount;
        }

        if (!this.stocks.TryGetValue(stockId, out var stock))
        {
            return GameActionResult.NotFound;
        }

        var result = this.ValidateOrder(this.Player, stock, amount, buy);
        if (result == GameActionResult.Success)
        {
            this.Commit(() => this.ExecuteOrder(this.Player, stock, amount, buy));
        }

        return result;
    }

    /// <summary>Checks the market, holdings and purchase cost or sale proceeds.</summary>
    private GameActionResult ValidateOrder(Merchant merchant, Stock stock, long amount, bool buy)
    {
        if (buy && amount > stock.Total - stock.Used)
        {
            return GameActionResult.NotEnoughSharesAvailable;
        }

        if (!buy && amount > this.positions.GetValueOrDefault((merchant.Id, stock.Id)).Amount)
        {
            return GameActionResult.NotEnoughSharesOwned;
        }

        var volume = amount * this.GetPrice(stock.Id);
        if (!double.IsFinite(volume))
        {
            return GameActionResult.InvalidAmount;
        }

        var fee = this.GetOrderFee(volume);
        var cash = merchant.LiquidFundsInEuro;
        if (buy ? volume + fee > cash : volume - fee < -cash)
        {
            return GameActionResult.InsufficientFunds;
        }

        return !buy && !double.IsFinite(cash + (volume - fee))
            ? GameActionResult.InvalidAmount
            : GameActionResult.Success;
    }

    /// <summary>Writes a validated order inside the caller's transaction.</summary>
    private void ExecuteOrder(Merchant merchant, Stock stock, long amount, bool buy)
    {
        var price = this.GetPrice(stock.Id);
        var volume = amount * price;
        var fee = this.GetOrderFee(volume);
        var isPlayer = merchant.Id == GameRules.PlayerMerchantId;
        var tradeTime = this.NextTradeTime();
        if (buy)
        {
            var purchase = new Bought
            {
                StockId = stock.Id, MerchantId = merchant.Id, Amount = amount,
                ValuePerStockInEuro = price, DateBought = tradeTime
            };
            this.InsertRow(purchase);
            if (isPlayer)
            {
                this.purchases.Add(purchase);
                this.purchaseSnapshot = null;
            }

            stock.Used += amount;
            merchant.LiquidFundsInEuro -= volume + fee;
        }
        else
        {
            var sale = new Sold
            {
                StockId = stock.Id, MerchantId = merchant.Id, Amount = amount,
                ValuePerStockInEuro = price, DateSold = tradeTime
            };
            this.InsertRow(sale);
            if (isPlayer)
            {
                this.sales.Add(sale);
                this.saleSnapshot = null;
                var profit = amount * (price - this.GetPlayerPosition(stock.Id).Average);
                if (profit * GameRules.TaxRate > 0)
                {
                    var tax = new Taxes
                    {
                        MerchantId = merchant.Id,
                        DateTaxWasDue = this.CurrentDate.AddDays(GameRules.TaxDueDays),
                        DueInEuro = profit * GameRules.TaxRate
                    };
                    this.InsertRow(tax);
                    this.taxes.Add(tax.Id, tax);
                }
            }

            stock.Used -= amount;
            merchant.LiquidFundsInEuro += volume - fee;
        }

        this.RecordPosition(merchant.Id, stock.Id, amount, price, buy);
        this.UpdateRow(stock);
        this.UpdateRow(merchant);
    }

    /// <summary>Applies a trade to the running weighted average without capitalizing the order fee.</summary>
    private void RecordPosition(long merchantId, long stockId, long amount, double price, bool buy)
    {
        var key = (merchantId, stockId);
        var old = this.positions.GetValueOrDefault(key);
        if (buy)
        {
            var total = checked(old.Amount + amount);
            if (total > 0)
            {
                var average = old.Amount == 0 ? price : old.Average + (price - old.Average) * ((double)amount / total);
                this.positions[key] = (total, average);
            }
        }
        else if (amount >= old.Amount)
        {
            this.positions.Remove(key);
        }
        else
        {
            this.positions[key] = (old.Amount - amount, old.Average);
        }
    }

    /// <summary>Allocates a durable order within the trading day at the database's millisecond precision.</summary>
    private DateTime NextTradeTime()
    {
        var next = this.lastTradeTime < this.CurrentDate ? this.CurrentDate : this.lastTradeTime.AddMilliseconds(1);
        if (next.Date != this.CurrentDate)
        {
            throw new InvalidOperationException();
        }

        this.lastTradeTime = next;
        return next;
    }

    /// <summary>Transfers money between the player and one of the player's active companies.</summary>
    private GameActionResult TransferCompanyFunds(long companyId, double sum, bool deposit)
    {
        if (this.IsGameOver)
        {
            return GameActionResult.GameOver;
        }

        if (!double.IsFinite(sum) || sum <= 0)
        {
            return GameActionResult.InvalidSum;
        }

        if (!this.companies.TryGetValue(companyId, out var company) || company.MerchantId != GameRules.PlayerMerchantId)
        {
            return GameActionResult.NotFound;
        }

        if (deposit ? this.Cash < sum : company.SumInEuro < sum)
        {
            return deposit ? GameActionResult.InsufficientFunds : GameActionResult.NotEnoughCompanyFunds;
        }

        if (!double.IsFinite((deposit ? company.SumInEuro : this.Cash) + sum))
        {
            return GameActionResult.InvalidSum;
        }

        this.Commit(() =>
        {
            var transfer = deposit ? sum : -sum;
            this.Player.LiquidFundsInEuro -= transfer;
            company.SumInEuro += transfer;
            this.UpdateRow(company);
            this.UpdateRow(this.Player);
        });
        return GameActionResult.Success;
    }

    /// <summary>Closes an outstanding tax claim without removing its ledger entry.</summary>
    private void SettleTax(Taxes tax)
    {
        tax.PayedInEuro = tax.DueInEuro;
        this.UpdateRow(tax);
        this.taxes.Remove(tax.Id);
    }

    /// <summary>Changes today's price without changing the prior day's quote.</summary>
    private void ReplaceCurrentPrice(long stockId, double price)
    {
        var prices = this.history[stockId];
        if (prices.Count == 0 || prices[^1].PriceDate.Date != this.CurrentDate)
        {
            this.AppendPrice(stockId, price);
            return;
        }

        var current = prices[^1];
        current.PricePerStock = PriceSimulator.KeepPriceFinite(price);
        this.UpdateRow(current);
    }

    /// <summary>Adds today's quote to the price history.</summary>
    private void AppendPrice(long stockId, double price, double newsJump = 0)
    {
        var row = new StockHistory
        {
            StockId = stockId,
            PriceDate = this.CurrentDate,
            PricePerStock = PriceSimulator.KeepPriceFinite(price),
            NewsJump = newsJump
        };
        this.InsertRow(row);
        if (stockId != UnlistedStockId)
        {
            this.history[stockId].Add(row);
        }
    }

    /// <summary>Simulates the day's quotes and discards expired history.</summary>
    private void SimulatePrices(List<GameNews> dayNews)
    {
        var marketChange = this.priceSimulator.DrawMarketChange();
        if (marketChange != 0)
        {
            this.AddNews(dayNews, marketChange > 0 ? "NewsMarketBoom" : "NewsMarketCrash", marketChange > 0);
        }

        var cutoff = this.CurrentDate.AddDays(-GameRules.HistoryDays);
        if (this.stocks.Count == 0)
        {
            this.AppendPrice(UnlistedStockId, PriceSimulator.MinimumPrice);
        }

        foreach (var stock in this.stocks.Values)
        {
            var recentPrices = this.history[stock.Id];
            var referencePrice = recentPrices.Count == 0
                ? this.GetPrice(stock.Id)
                : Math.Exp(recentPrices.Average(price => Math.Log(price.PricePerStock)));
            var next = this.priceSimulator.NextPrice(stock.Id, this.GetPrice(stock.Id), referencePrice, marketChange);
            this.AppendPrice(stock.Id, next.Price, next.NewsJump);
            if (next.MessageKey != null)
            {
                AddNews(dayNews, next.MessageKey, next.NewsJump > 0,
                    stock.Name, Math.Round(Math.Abs(next.NewsJump) * 100, 1));
            }

            var prices = this.history[stock.Id];
            var expired = 0;
            while (expired < prices.Count && prices[expired].PriceDate < cutoff)
            {
                expired++;
            }

            prices.RemoveRange(0, expired);
        }

        this.databaseAdapter.PurgeStockHistory(cutoff);
    }

    /// <summary>Lets each opponent consider placing one order at the same quotes and fees as the player.</summary>
    private void SimulateOpponents()
    {
        if (this.stocks.Count == 0)
        {
            return;
        }

        var candidates = this.stocks.Values.ToArray();
        foreach (var merchant in this.merchants.Values)
        {
            if (merchant.Id == GameRules.PlayerMerchantId || this.random.NextDouble() >= 0.18)
            {
                continue;
            }

            var stock = candidates[this.random.Next(candidates.Length)];
            var owned = this.positions.GetValueOrDefault((merchant.Id, stock.Id)).Amount;
            var buy = owned == 0 || this.random.NextDouble() < 0.55;
            var limit = buy ? this.GetMaximumPurchase(merchant, stock) : owned;
            var amount = Math.Min(limit, this.random.Next(1, 21));
            if (amount > 0 && this.ValidateOrder(merchant, stock, amount, buy) == GameActionResult.Success)
            {
                this.ExecuteOrder(merchant, stock, amount, buy);
            }
        }
    }

    /// <summary>Credits interest to funded companies and applies occasional audits.</summary>
    private void SimulateCompanies(List<GameNews> dayNews)
    {
        foreach (var company in this.companies.Values)
        {
            if (company.SumInEuro <= 0)
            {
                continue;
            }

            company.SumInEuro = Math.Min(double.MaxValue, company.SumInEuro * (1 + GameRules.DummyCompanyDailyInterest));
            if (this.random.NextDouble() < GameRules.AuditProbability)
            {
                company.SumInEuro *= 1 - GameRules.AuditPenaltyRate;
                if (company.MerchantId == GameRules.PlayerMerchantId)
                {
                    AddNews(dayNews, "NewsAudit", false, company.Name);
                }
            }

            this.UpdateRow(company);
        }
    }

    /// <summary>Charges overdue claims in due order and warns the player three days before each due date.</summary>
    private void CollectTaxes(List<GameNews> dayNews)
    {
        foreach (var tax in this.GetTaxesInDueOrder().ToArray())
        {
            if (!this.merchants.TryGetValue(tax.MerchantId, out var merchant))
            {
                continue;
            }

            var isPlayer = merchant.Id == GameRules.PlayerMerchantId;
            var daysUntilDue = (tax.DateTaxWasDue.Date - this.CurrentDate).Days;
            if (daysUntilDue >= 0)
            {
                if (isPlayer && daysUntilDue == 3)
                {
                    AddNews(dayNews, "NewsTaxDueSoon", null);
                }

                continue;
            }

            var penalizedToday = tax.DateTaxWasDue.TimeOfDay != PenaltyApplied;
            if (penalizedToday)
            {
                var openAmount = tax.DueInEuro - tax.PayedInEuro;
                tax.DueInEuro = Math.Min(double.MaxValue, tax.DueInEuro + openAmount * GameRules.TaxPenaltyRate);
                // Keep the original calendar due date while recording that the one-time penalty was charged.
                tax.DateTaxWasDue = tax.DateTaxWasDue.Date.Add(PenaltyApplied);
            }

            var owed = tax.DueInEuro - tax.PayedInEuro;
            var payment = Math.Min(merchant.LiquidFundsInEuro, owed);
            if (payment > 0)
            {
                merchant.LiquidFundsInEuro -= payment;
                this.UpdateRow(merchant);
                if (payment == owed)
                {
                    this.SettleTax(tax);
                }
                else
                {
                    tax.PayedInEuro += payment;
                    this.UpdateRow(tax);
                }

                if (isPlayer)
                {
                    AddNews(dayNews, "NewsTaxCollected", false);
                }
            }
            else if (penalizedToday)
            {
                this.UpdateRow(tax);
            }
        }
    }

    /// <summary>Records a localized message for the day being simulated.</summary>
    private void AddNews(List<GameNews> dayNews, string key, bool? isPositive, params object[] arguments) =>
        dayNews.Add(new GameNews(this.CurrentDate, key, Array.AsReadOnly(arguments), isPositive));

    /// <summary>Represents one purchase or sale when replaying the saved ledger.</summary>
    private readonly record struct LedgerTrade(DateTime Date, DateTime CreatedAt, long Id, long MerchantId,
        long StockId, long Amount, double Price, bool IsPurchase);
}
