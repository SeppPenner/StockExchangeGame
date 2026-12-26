// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LanguageFileTests.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Tests for the language files.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockExchangeGame.Game;

/// <summary>
/// Tests for the language files.
/// </summary>
[TestClass]
public sealed class LanguageFileTests
{
    /// <summary>Both languages have the same keys, no empty text and the same placeholders.</summary>
    [TestMethod]
    public void LanguagesMatch()
    {
        var german = Load("de-DE");
        var english = Load("en-US");
        CollectionAssert.AreEquivalent(german.Keys, english.Keys);

        foreach (var (key, text) in german)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(english[key]), key);
            Assert.AreEqual(Placeholders(text), Placeholders(english[key]), key);
        }
    }

    /// <summary>Every action result and cheat effect has a text.</summary>
    [TestMethod]
    public void ResultsAndCheatsAreTranslated()
    {
        var words = Load("de-DE");
        var keys = Enum.GetNames<GameActionResult>().Select(name => "Result" + name)
            .Concat(Enum.GetNames<CheatEffect>().Select(name => "Cheat" + name));

        foreach (var key in keys)
        {
            Assert.IsTrue(words.ContainsKey(key), key);
        }
    }

    private static Dictionary<string, string> Load(string language)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "languages", language + ".xml");
        return XDocument.Load(path).Descendants("Word").ToDictionary(word => word.Element("Key")!.Value, word => word.Element("Value")!.Value);
    }

    private static string Placeholders(string text)
    {
        return string.Join(",", Regex.Matches(text, @"\{\d[^}]*\}").Select(match => match.Value).Distinct().Order());
    }
}
