// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Program.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The StockExchangeGame Windows Forms entry point.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame;

using System;
using System.IO;
using System.Windows.Forms;

using Serilog;

using StockExchangeGame.Database.Generic;
using StockExchangeGame.Dialogs;

/// <summary>Starts the Windows Forms application.</summary>
public static class Program
{
    /// <summary>
    ///     Der Haupteinstiegspunkt für die Anwendung.
    /// </summary>
    [STAThread]
    public static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var languages = StockExchangeGame.Main.CreateLanguageManager();
        FileStream saveLock = null;
        Main window;
        try
        {
            saveLock = DatabaseAdapter.LockGameSave(DatabaseAdapter.DefaultDatabasePath);
            window = new Main(languages);
        }
        catch (Exception exception)
        {
            saveLock?.Dispose();
            Log.Error(exception, "The game could not be initialized.");
            const int sharingViolation = unchecked((int)0x80070020);
            var message = saveLock == null && exception is IOException { HResult: sharingViolation }
                ? "MainSaveInUse" : "MainStartupError";
            using var error = new PromptDialog(languages.GetCurrentLanguage(), "StartupError", "MainTitle",
                message, "MainClose");
            error.ShowDialog();
            return;
        }

        using (saveLock)
        using (window)
        {
            Application.Run(window);
        }
    }
}
