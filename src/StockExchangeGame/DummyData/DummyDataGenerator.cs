// --------------------------------------------------------------------------------------------------------------------
// <copyright file="DummyDataGenerator.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Generates the initial stock market and portfolios for a new game.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.DummyData;

using System;
using System.Collections.Generic;
using System.Linq;

using StockExchangeGame.Database.Generic;
using StockExchangeGame.Database.Models;
using StockExchangeGame.Game;

/// <summary>Replaces the saved game with a seeded market and opponent portfolios.</summary>
public class DummyDataGenerator : IDummyDataGenerator
{
    private const int HistoryDays = 180;
    private const double MinimumPrice = 2;
    private const double MaximumPrice = 600;

    private readonly IDatabaseAdapter databaseAdapter;
    private readonly Random random;

    /// <summary>Initializes a new instance of the <see cref="DummyDataGenerator"/> class.</summary>
    /// <param name="databaseAdapter">The database whose saved game will be replaced.</param>
    /// <param name="random">The random source for price movements and opponent portfolios.</param>
    public DummyDataGenerator(IDatabaseAdapter databaseAdapter, Random random)
    {
        this.databaseAdapter = databaseAdapter;
        this.random = random;
    }

    /// <inheritdoc />
    public void GenerateDummyData(string playerName, DateTime gameDate)
    {
        var date = gameDate.Date;
        var firstDate = date.AddDays(1 - HistoryDays);
        var player = new Merchant
        {
            Id = GameRules.PlayerMerchantId,
            Name = playerName.Trim(),
            LiquidFundsInEuro = GameRules.StartCash,
            CreatedAt = date
        };

        this.databaseAdapter.ExecuteInTransaction(() =>
        {
            this.TruncateTables();
            this.InsertLookupRows(firstDate);

            var listings = this.InsertMarketsAndCreateListings(firstDate, date);
            var (purchases, sales) = this.InsertMerchantsAndCreateTrades(player, firstDate, listings);
            this.databaseAdapter.Insert(listings.Select(listing => listing.Stock).ToList());
            this.databaseAdapter.Insert(listings.SelectMany(listing => listing.History).ToList());
            this.databaseAdapter.Insert(purchases);
            this.databaseAdapter.Insert(sales);
        });
    }

    /// <summary>Clears the saved game and lookup tables.</summary>
    private void TruncateTables()
    {
        this.databaseAdapter.Truncate<Bought>();
        this.databaseAdapter.Truncate<Sold>();
        this.databaseAdapter.Truncate<Taxes>();
        this.databaseAdapter.Truncate<DummyCompany>();
        this.databaseAdapter.Truncate<StockHistory>();
        this.databaseAdapter.Truncate<Stock>();
        this.databaseAdapter.Truncate<StockMarket>();
        this.databaseAdapter.Truncate<Merchant>();
        this.databaseAdapter.Truncate<Names>();
        this.databaseAdapter.Truncate<Surnames>();
        this.databaseAdapter.Truncate<CompanyNames>();
        this.databaseAdapter.Truncate<CompanyEndings>();
    }

    /// <summary>Populates the name and company ending tables.</summary>
    private void InsertLookupRows(DateTime createdAt)
    {
        this.InsertLookupRows(SampleData.Names, createdAt, name => new Names { Name = name });
        this.InsertLookupRows(SampleData.Surnames, createdAt, name => new Surnames { Name = name });
        this.InsertLookupRows(SampleData.CompanyNames, createdAt, name => new CompanyNames { Name = name });
        this.InsertLookupRows(SampleData.CompanyEndings, createdAt, name => new CompanyEndings { Name = name });
    }

    /// <summary>Inserts consecutive lookup rows in the order of the supplied names.</summary>
    private void InsertLookupRows<T>(string[] names, DateTime createdAt, Func<string, T> createRow)
        where T : AbstractEntity
    {
        var rows = new List<T>(names.Length);
        foreach (var name in names)
        {
            var row = createRow(name);
            row.Id = rows.Count + 1;
            row.CreatedAt = createdAt;
            rows.Add(row);
        }

        this.databaseAdapter.Insert(rows);
    }

    /// <summary>Inserts the markets and builds each listing with its price history.</summary>
    private List<(Stock Stock, StockHistory[] History)> InsertMarketsAndCreateListings(DateTime firstDate, DateTime date)
    {
        var listings = new List<(Stock Stock, StockHistory[] History)>();
        for (var index = 0; index < SampleData.Markets.Length; index++)
        {
            var market = SampleData.Markets[index];
            var marketId = index + 1;
            this.databaseAdapter.Insert(new StockMarket { Id = marketId, Name = market.Name, CreatedAt = firstDate });

            foreach (var profile in market.Listings)
            {
                var stock = new Stock
                {
                    Id = listings.Count + 1,
                    StockMarketId = marketId,
                    Name = profile.Name,
                    Total = profile.TotalShares,
                    CreatedAt = firstDate
                };
                listings.Add((stock, this.CreateHistory(stock.Id, profile, date)));
            }
        }

        return listings;
    }

    /// <summary>Builds a price walk backward from the starting quote, keeping the rows in date order.</summary>
    private StockHistory[] CreateHistory(long stockId, SampleData.Listing profile, DateTime date)
    {
        var history = new StockHistory[HistoryDays];
        var price = profile.ReferencePrice * (0.95 + 0.10 * this.random.NextDouble());
        for (var day = HistoryDays - 1; day >= 0; day--)
        {
            history[day] = new StockHistory
            {
                Id = (stockId - 1) * HistoryDays + day + 1,
                StockId = stockId,
                PriceDate = date,
                PricePerStock = Math.Round(price, 2),
                CreatedAt = date
            };

            if (day > 0)
            {
                // Two samples make small price moves more common than large ones.
                var noise = this.random.NextDouble() - this.random.NextDouble();
                price /= 1 + profile.DailyDrift + noise * profile.DailyVolatility;

                // Reflect at the price limits so the walk can move again immediately.
                if (price < MinimumPrice)
                {
                    price = 2 * MinimumPrice - price;
                }
                else if (price > MaximumPrice)
                {
                    price = 2 * MaximumPrice - price;
                }

                date = date.AddDays(-1);
            }
        }

        return history;
    }

    /// <summary>Inserts merchants and their ancillary records and builds their historical trades.</summary>
    private (List<Bought> Purchases, List<Sold> Sales) InsertMerchantsAndCreateTrades(
        Merchant player, DateTime firstDate, List<(Stock Stock, StockHistory[] History)> listings)
    {
        this.databaseAdapter.Insert(player);
        var purchases = new List<Bought>();
        var sales = new List<Sold>();
        var portfolios = listings.ToArray();
        this.random.Shuffle(portfolios);
        var positionsPerOpponent = portfolios.Length / SampleData.Opponents.Length;

        var companyNames = SampleData.CompanyNames.ToArray();
        this.random.Shuffle(companyNames);
        var taxId = 0;
        for (var index = 0; index < SampleData.Opponents.Length; index++)
        {
            var merchantId = GameRules.PlayerMerchantId + index + 1;
            this.databaseAdapter.Insert(new Merchant
            {
                Id = merchantId,
                Name = SampleData.Opponents[index],
                LiquidFundsInEuro = this.random.Next(35_000, 180_001),
                CreatedAt = firstDate
            });

            for (var position = 0; position < positionsPerOpponent; position++)
            {
                var listing = portfolios[index * positionsPerOpponent + position];
                this.AddPosition(merchantId, listing, position % 2 == 0, purchases, sales);
            }

            var companyEndings = SampleData.DummyCompanyEndings;
            var ending = companyEndings[this.random.Next(companyEndings.Length)];
            this.databaseAdapter.Insert(new DummyCompany
            {
                Id = index + 1,
                MerchantId = merchantId,
                Name = $"{companyNames[index]} {ending}",
                SumInEuro = this.random.Next(2_000, 20_001),
                Active = true,
                CreatedAt = firstDate.AddDays(this.random.Next(HistoryDays))
            });

            if (index % 2 == 0)
            {
                var tax = this.random.Next(200, 3_001);
                var dueDate = firstDate.AddDays(this.random.Next(HistoryDays));
                this.databaseAdapter.Insert(new Taxes
                {
                    Id = ++taxId,
                    MerchantId = merchantId,
                    DueInEuro = tax,
                    PayedInEuro = tax,
                    DateTaxWasDue = dueDate,
                    CreatedAt = dueDate
                });
            }
        }

        return (purchases, sales);
    }

    /// <summary>Seeds a purchase and an optional later partial sale at their historical prices.</summary>
    private void AddPosition(long merchantId, (Stock Stock, StockHistory[] History) listing,
        bool hasSale, List<Bought> purchases, List<Sold> sales)
    {
        var (stock, history) = listing;
        var purchaseDay = this.random.Next(0, HistoryDays - 30);
        var purchase = history[purchaseDay];
        var budget = this.random.Next(4_000, 45_001);
        // Each listing is assigned once. A quarter of its shares plus a possible sale stays within 40%.
        var held = Math.Min(stock.Total / 4, (long)(budget / history[^1].PricePerStock));
        var sold = hasSale ? this.random.NextInt64(1, held / 2 + 1) : 0;
        purchases.Add(new Bought
        {
            Id = purchases.Count + 1,
            MerchantId = merchantId,
            StockId = stock.Id,
            Amount = held + sold,
            DateBought = purchase.PriceDate,
            CreatedAt = purchase.PriceDate,
            ValuePerStockInEuro = purchase.PricePerStock
        });

        if (hasSale)
        {
            var sale = history[this.random.Next(purchaseDay + 1, HistoryDays)];
            sales.Add(new Sold
            {
                Id = sales.Count + 1,
                MerchantId = merchantId,
                StockId = stock.Id,
                Amount = sold,
                DateSold = sale.PriceDate,
                CreatedAt = sale.PriceDate,
                ValuePerStockInEuro = sale.PricePerStock
            });
        }

        stock.Used = held;
    }
}
