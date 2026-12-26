// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SampleData.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The fictional names and stock listings for a new game.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.DummyData;

/// <summary>Contains the names and listing profiles used to seed a new game.</summary>
internal static class SampleData
{
    /// <summary>The listings at each market, in market and listing ID order.</summary>
    internal static readonly Market[] Markets =
    [
        new("Frankfurt",
        [
            new("Kieselkran Vermietung", 5_000, 3.20, 0.0007, 0.036),
            new("Kesselkompass Messtechnik", 27_000, 46, -0.0005, 0.021),
            new("Mohn & Mörtel Baustoffe", 62_000, 72, 0.0005, 0.017),
            new("Frostfink Kühlketten", 43_000, 29, -0.0007, 0.026),
            new("Drahtdachs Netztechnik", 109_000, 148, 0.0008, 0.015),
            new("Taktfalter Turbinen", 195_000, 425, 0.0005, 0.009)
        ]),
        new("New York",
        [
            new("Puddlebolt Irrigation", 6_000, 2.65, -0.0009, 0.040),
            new("Sideways Silo Software", 36_500, 94, 0.0015, 0.033),
            new("Loftbadger Diagnostics", 72_000, 67, -0.0008, 0.028),
            new("Tinwhistle Foods", 51_000, 18, 0.0006, 0.016),
            new("Pocket Quay Insurance", 130_000, 205, -0.0002, 0.010),
            new("Waffle Relay Semiconductors", 200_000, 510, 0.0010, 0.019)
        ]),
        new("Tokio",
        [
            new("Kumori Kettle Robotics", 7_000, 5.80, 0.0011, 0.035),
            new("Komorebi Parcel Systems", 39_000, 33, -0.0007, 0.023),
            new("Nami Lantern Optics", 67_000, 123, 0.0009, 0.020),
            new("Mikan Moth Interactive", 49_000, 54, -0.0013, 0.032),
            new("Kasa Grove Paperworks", 88_000, 84, 0.0003, 0.013),
            new("Tsuru Whisk Power", 158_000, 335, 0.0007, 0.011)
        ]),
        new("London",
        [
            new("Barrow Sprout Seeds", 8_500, 7.40, 0.0008, 0.034),
            new("Tidy Otter Waterworks", 56_000, 37, 0.0003, 0.012),
            new("Marmot & Spindle Textiles", 31_000, 23, -0.0009, 0.024),
            new("Velvet Rivet Batteries", 81_000, 112, 0.0011, 0.027),
            new("Bramble Gasket Rail", 125_000, 169, -0.0005, 0.014),
            new("Wrenford Undersea Cable", 180_000, 465, 0.0004, 0.008)
        ])
    ];

    /// <summary>The fictional rival traders.</summary>
    internal static readonly string[] Opponents =
    [
        "Mara Zinnwald", "Jonah Brackenwell", "Aya Komaginu",
        "Priya Flintshaw", "Leonie Falzkamm", "Felix Quillbarrow"
    ];

    /// <summary>The first names available to name generators.</summary>
    internal static readonly string[] Names =
    [
        "Hans", "Franz", "Detlev", "Mara", "Jonah", "Aya", "Priya", "Leonie",
        "Felix", "Amina", "Bruno", "Clara", "Daria", "Emil", "Farah", "Hugo",
        "Ines", "Jun", "Klara", "Luis", "Mina", "Noah", "Sofia", "Yuki"
    ];

    /// <summary>The surnames available to name generators.</summary>
    internal static readonly string[] Surnames =
    [
        "Meier", "Huber", "Winklmoser", "Zinnwald", "Brackenwell", "Komaginu",
        "Flintshaw", "Falzkamm", "Quillbarrow", "Birkensteg", "Cragmere",
        "Dornhagen", "Eichenort", "Farnquell", "Glasswick", "Hedgebrook",
        "Innberger", "Kieselrain", "Lindenried", "Moorsteg", "Northfen",
        "Rebenfeld", "Saffronby", "Weidenstich"
    ];

    /// <summary>The fictional names available for dummy companies.</summary>
    internal static readonly string[] CompanyNames =
    [
        "Amber Cup Services", "Aster Fileworks", "Birch Mantle", "Brass Acorn",
        "Cedar Ledger", "Chalk Finch", "Copper Thimble", "Docket Fern",
        "Eider Canvas", "Elm Parcel", "Fallow Inkwell", "Fennel Desk",
        "Glass Hazel", "Hollow Spool", "Ivy Crate", "Juniper Pocket",
        "Kite Mill", "Larch Envelope", "Maple Docket", "Ochre Nest",
        "Orchard Cloak", "Pebble Parchment", "Sparrow Drawer", "Willow Bracket"
    ];

    /// <summary>The legal forms used for the opponents' seed companies.</summary>
    internal static readonly string[] DummyCompanyEndings = ["GmbH", "UG", "KG", "AG", "GmbH & Co.KG"];

    /// <summary>The existing legal endings, in their original order.</summary>
    internal static readonly string[] CompanyEndings =
    [
        "e.K.", "e. Kfm.", "e. Kfr.", "OHG", "EWIV", "KG", "GmbH", "gGmbH",
        "UG", "AG", "SE", "VVaG", "eG", "SCE", "eGmbH", "eGmuH", "KGaA",
        " GmbH & Co.KG", "AG & Co.KG", "GmbH & Co.KGaA", "AG & Co.KGaA", "GbR",
        "SUP", "Limited & Co.KG", "Stiftung & Co.KG", "Stiftung GmbH & Co.KG",
        "UG(haftungsbeschränkt) & Co.KG", "Eigenbetrieb", "Einzelunternehmen",
        "e.V.", "AöR", "KöR", "Regiebetrieb", "Stiftung", "gAG", "InvAG", "KGaA",
        "GmbH & Co.OHG", "AG & Co.OHG", "Partenreederei", "PartG", "PartG mbB",
        "Stille Gesellschaft", "SE & Co.KGaA", "PartG mbB", "Stiftung & Co.KGaA",
        "REIT-AG"
    ];

    /// <summary>A market and its six listings.</summary>
    /// <param name="Name">The city name.</param>
    /// <param name="Listings">The listings on the market.</param>
    internal sealed record Market(string Name, Listing[] Listings);

    /// <summary>A stock listing and its price profile.</summary>
    /// <param name="Name">The fictional company name.</param>
    /// <param name="TotalShares">The total number of issued shares.</param>
    /// <param name="ReferencePrice">The price around which the latest quote is sampled.</param>
    /// <param name="DailyDrift">The average signed daily price change as a fraction.</param>
    /// <param name="DailyVolatility">The maximum daily deviation from the drift as a fraction.</param>
    internal sealed record Listing(
        string Name, long TotalShares, double ReferencePrice, double DailyDrift, double DailyVolatility);
}
