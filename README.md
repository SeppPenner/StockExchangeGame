StockExchangeGame
====================================

StockExchangeGame is a game to simulate a stock market.
You start with 50,000 € and trade shares of 24 fictional companies on 4 markets until your net worth reaches 1,000,000 €.
The simulated prices have nothing to do with real markets. If you want to test trading, use a free test account from e.g. [eToro](https://content.etoro.com/lp/practice_account/).

[![Build status](https://ci.appveyor.com/api/projects/status/6b7shv4fa54mujbd?svg=true)](https://ci.appveyor.com/project/SeppPenner/stockexchangegame)
[![GitHub issues](https://img.shields.io/github/issues/SeppPenner/StockExchangeGame.svg)](https://github.com/SeppPenner/StockExchangeGame/issues)
[![GitHub forks](https://img.shields.io/github/forks/SeppPenner/StockExchangeGame.svg)](https://github.com/SeppPenner/StockExchangeGame/network)
[![GitHub stars](https://img.shields.io/github/stars/SeppPenner/StockExchangeGame.svg)](https://github.com/SeppPenner/StockExchangeGame/stargazers)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://raw.githubusercontent.com/SeppPenner/StockExchangeGame/master/License.txt)
[![Known Vulnerabilities](https://snyk.io/test/github/SeppPenner/StockExchangeGame/badge.svg)](https://snyk.io/test/github/SeppPenner/StockExchangeGame)
[![Blogger](https://img.shields.io/badge/Follow_me_on-blogger-orange)](https://franzhuber23.blogspot.de/)
[![Patreon](https://img.shields.io/badge/Patreon-F96854?logo=patreon&logoColor=white)](https://patreon.com/SeppPennerOpenSourceDevelopment)
[![PayPal](https://img.shields.io/badge/PayPal-00457C?logo=paypal&logoColor=white)](https://paypal.me/th070795)

![Market view](docs/market.png)

## How to play
Download `StockExchangeGame.exe` from the [latest release](https://github.com/SeppPenner/StockExchangeGame/releases/latest)
and start it (Windows x64, no .NET installation needed). Put it in its own folder, the save is created next to it.

To run it from source you need Windows and the .NET 11 SDK:

```powershell
dotnet run --project src/StockExchangeGame -c Release
```

* **Time**: "Start" runs the days automatically (1x, 2x, 5x), "Next day" advances a single one.
* **Market**: Filter, search and sort the stocks, look at the price history, buy and sell. An order costs 0.25 %, at least 5 €.
* **News**: Good or bad company news usually keep moving the price for a few more days. Rare crashes and booms hit all stocks.
* **Taxes**: 25 % of a realized profit are due after 30 days. Overdue taxes are collected with a penalty of 10 %.
* **Shell companies**: Money parked there earns daily interest, but an audit can cost 30 % of it.
* **Capital increase**: With a stake of at least 10 % you can issue new shares, which dilutes the price.
* **Ranking**: Six computer opponents trade on the same markets.
* **Game over**: You are bankrupt when your net worth falls below zero.

A new game starts with sample data: 180 days of price history, the opponents and their trades. The game is saved
automatically after every action in `StockGame.sqlite3` next to the executable. The language (German or English) can be
changed at any time.

<details>
<summary>Secret codes (spoiler)</summary>

Type a code anywhere in the main window (not in a text box), or press `Ctrl+Shift+C` and enter it in the console.

| Code | Effect |
|---|---|
| `GELDREGEN` | 10,000 € |
| `MOTHERLODE` | 50,000 € |
| `DAGOBERT` | 1,000,000 € |
| `STEUERFREI` | Clears all open taxes |
| `BULLRUN` | All prices rise by 20 % |
| `BAERENMARKT` | All prices fall by 20 % |

</details>

## Tests
```powershell
dotnet test src/StockExchangeGame.sln -c Release
```

Change history
--------------

See the [Changelog](https://github.com/SeppPenner/StockExchangeGame/blob/master/Changelog.md).