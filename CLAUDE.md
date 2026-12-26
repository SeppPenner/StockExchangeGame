# Project rules for Claude

## What this is

StockExchangeGame is a Windows Forms game in .NET that simulates a stock market. It is an
application, not a NuGet package.

One solution `src/StockExchangeGame.sln`:

- `src/StockExchangeGame/StockExchangeGame.csproj`, `OutputType` `WinExe`, `UseWindowsForms`,
  `TargetFramework` `net11.0-windows`, `RuntimeIdentifiers` `win-x64`.
- `Game/`: the UI independent game engine. `IGameEngine` is the only way the UI reads or changes the
  game, `GameRules` holds all rule constants, `CheatCodes` the secret codes. The engine keeps the state
  in memory and writes every action in one transaction.
- `DummyData/`: the sample data a new game starts with.
- `Database/`: a hand written generic data layer, `Generic/` controllers, `Models/` entities,
  `Attributes/` and `Extensions/`. It uses `EntityFramework`, `sqlite-net` and `System.Data.SQLite`.
- `Views/` and `Dialogs/`: the Windows Forms UI. `Main.cs` is the main form, `Program.cs` the entry
  point.
- `src/StockExchangeGame.Tests`: MSTest tests for engine, database, sample data and language files.
- `languages/de-DE.xml` and `en-US.xml`: the UI strings, loaded through the
  `HaemmerElectronics.SeppPenner.Language` package and copied to the output directory.

## Build

```powershell
dotnet build src/StockExchangeGame.sln -c Release
```

- `TreatWarningsAsErrors` is on, `NuGetAudit` and `NuGetAuditMode=all` are on, `NU1803` is the one
  suppressed warning. Logging is on `Serilog`.
- Versions come from `GitVersion.MsBuild` out of the git tags. Never edit a version by hand.
- `dotnet test src/StockExchangeGame.sln -c Release` runs the tests. A UI change is also verified by
  running the application.

## Code conventions

- File header `<copyright ... company="Hämmer Electronics">` block, then a file-scoped namespace.
- XML doc comments on types and members. Follow `src/.editorconfig`.

## Known quirks

- **Some doc comments and UI text are German** (for example `Der Haupteinstiegspunkt` in
  `Program.cs`). That is the existing style, leave it. New code comments follow the English rule, but
  do not translate the existing German ones.
- **The data layer is hand rolled**, not a single ORM. The attributes in `Database/Attributes` drive
  the generic controllers, keep that shape when you touch the database code.
- **The UI is bilingual** through the two language XML files, a label change has to be made in both.
- **System.Data.SQLite is on 2.x, the native library comes from `SQLitePCLRaw.lib.e_sqlite3`.**
  1.0.118 and 1.0.119 are deprecated on nuget.org for critical bugs. The 2.x package is only the
  managed provider and P/Invokes `e_sqlite3`, it no longer brings `SQLite.Interop.dll`. Without the
  native package the build succeeds and the first `SQLiteConnection.Open` fails with
  `DllNotFoundException`. `System.Data.SQLite.Core` (1.0.x only) must not be referenced next to it,
  it would put a second, older `System.Data.SQLite.dll` into the graph.

## Releasing

1. Make the change.
2. Add an entry at the top of `Changelog.md` in the existing format:
   `* **Version 1.0.4.0 (2026-12-18)** : Short description.`
3. Commit that, tag the commit with the plain version number (no `v` prefix), push the commits and
   the tag.

## Git

- **Never amend a commit.** No `git commit --amend`, not for a typo in the message, not to add a
  forgotten file, not even when the commit is still local. Write a follow-up commit instead. The
  release tags sit on exact commits, so rewriting history moves the ground under a tag. Keep the
  history append-only.

## Writing style

- Commit messages are written **in English only**: short, precise subject line, explanatory body
  when needed.
- Code comments and comments in project or configuration files are **English**, regardless of the
  language used in the conversation.
- **No em dashes or en dashes**, neither in prose, commit messages, code comments nor documentation.
  Use a regular hyphen, comma, colon, parentheses or a separate sentence.
- German texts (documentation, chat replies) always use real umlauts and ß, never ASCII
  transliterations such as `ae`, `oe`, `ue` or `ss`. Identifiers, file names and configuration keys
  stay unchanged where umlauts are technically undesirable.
