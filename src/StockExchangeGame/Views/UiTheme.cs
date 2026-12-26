// --------------------------------------------------------------------------------------------------------------------
// <copyright file="UiTheme.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Shared styling and formatting for the game UI.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

using Languages.Interfaces;

/// <summary>Provides the common palette, typography and control styles.</summary>
public static class UiTheme
{
    /// <summary>The shared display fonts for the DPI values used by the game windows.</summary>
    private static readonly ConcurrentDictionary<(Font Font, int Dpi), Font> ScaledFonts = new();

    /// <summary>Gets the application background color.</summary>
    public static Color Background { get; } = Color.FromArgb(239, 244, 250);

    /// <summary>Gets the color of panels and inputs.</summary>
    public static Color Surface { get; } = Color.White;

    /// <summary>Gets the primary text color.</summary>
    public static Color Text { get; } = Color.FromArgb(19, 34, 55);

    /// <summary>Gets the secondary text color.</summary>
    public static Color MutedText { get; } = Color.FromArgb(77, 95, 119);

    /// <summary>Gets the primary action color.</summary>
    public static Color Accent { get; } = Color.FromArgb(32, 85, 168);

    /// <summary>Gets the color for gains and positive news.</summary>
    public static Color Positive { get; } = Color.FromArgb(0, 110, 75);

    /// <summary>Gets the color for losses and negative news.</summary>
    public static Color Negative { get; } = Color.FromArgb(172, 37, 56);

    /// <summary>Gets the control border color.</summary>
    public static Color Border { get; } = Color.FromArgb(207, 218, 233);

    /// <summary>Gets the color of the main status panel.</summary>
    internal static Color Header { get; } = Color.FromArgb(19, 39, 67);

    /// <summary>Gets the default font.</summary>
    internal static Font BodyFont { get; } = new("Segoe UI", 10F);

    /// <summary>Gets the font for compact labels.</summary>
    internal static Font CaptionFont { get; } = new("Segoe UI", 9F);

    /// <summary>Gets the font for column headers and supporting values.</summary>
    internal static Font EmphasisFont { get; } = new("Segoe UI", 10F, FontStyle.Bold);

    /// <summary>Gets the font for the status values.</summary>
    internal static Font StatusFont { get; } = new("Segoe UI", 13F, FontStyle.Bold);

    /// <summary>Gets the font for view headings and quoted prices.</summary>
    internal static Font HeadingFont { get; } = new("Segoe UI", 18F, FontStyle.Bold);

    /// <summary>Applies the shared read-only grid style.</summary>
    /// <param name="grid">The grid to style.</param>
    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Surface;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Background;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Background,
            ForeColor = Text
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Surface,
            ForeColor = Text,
            SelectionBackColor = Color.FromArgb(219, 233, 255),
            SelectionForeColor = Text
        };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
        grid.RowHeadersVisible = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToOrderColumns = false;
        grid.AllowUserToResizeRows = false;
        grid.ColumnAdded -= AlignHeader;
        grid.ColumnAdded += AlignHeader;
        grid.HandleCreated -= RefreshGridMetrics;
        grid.HandleCreated += RefreshGridMetrics;
        grid.DpiChangedAfterParent -= RefreshGridMetrics;
        grid.DpiChangedAfterParent += RefreshGridMetrics;
        RefreshGridMetrics(grid, EventArgs.Empty);
    }

    /// <summary>Aligns a column header like the values below it.</summary>
    /// <param name="sender">The grid.</param>
    /// <param name="e">The added column.</param>
    private static void AlignHeader(object sender, DataGridViewColumnEventArgs e) =>
        e.Column.HeaderCell.Style.Alignment = e.Column.DefaultCellStyle.Alignment;

    /// <summary>Applies the primary or secondary action style to a button.</summary>
    /// <param name="button">The button to style.</param>
    /// <param name="primary">Whether to use the primary action style.</param>
    public static void StyleButton(Button button, bool primary)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(25, 68, 139) : Background;
        button.FlatAppearance.MouseDownBackColor = button.FlatAppearance.MouseOverBackColor;
        button.UseVisualStyleBackColor = false;
        button.BackColor = primary ? Accent : Surface;
        button.ForeColor = primary ? Color.White : Text;
        button.Cursor = Cursors.Hand;
    }

    /// <summary>Gets the current language culture with a euro currency symbol.</summary>
    /// <param name="language">The current language.</param>
    /// <returns>The culture to use for display formatting.</returns>
    internal static CultureInfo Culture(ILanguage language)
    {
        var culture = (CultureInfo)language.GetCulture().Clone();
        culture.NumberFormat.CurrencySymbol = "€";
        return culture;
    }

    /// <summary>Formats a euro amount with two decimals.</summary>
    /// <param name="amount">The amount in euro.</param>
    /// <param name="culture">The display culture.</param>
    /// <returns>The formatted currency amount.</returns>
    internal static string Money(double amount, CultureInfo culture) => amount.ToString("C2", culture);

    /// <summary>Formats a change expressed in percentage points.</summary>
    /// <param name="change">The change in percentage points.</param>
    /// <param name="culture">The display culture.</param>
    /// <returns>The signed change.</returns>
    internal static string Change(double change, CultureInfo culture) =>
        change.ToString("+0.00'%';-0.00'%';0.00'%'", culture);

    /// <summary>Formats a news item from its language key and arguments.</summary>
    /// <param name="language">The current language.</param>
    /// <param name="news">The item to format.</param>
    /// <returns>The localized news text.</returns>
    internal static string NewsText(ILanguage language, Game.GameNews news) =>
        string.Format(Culture(language), language.GetWord(news.MessageKey), news.Arguments.ToArray());

    /// <summary>Creates a fill-docked table with named columns.</summary>
    /// <param name="name">The name used for automation.</param>
    /// <param name="columns">The number of columns.</param>
    /// <returns>The layout table.</returns>
    internal static TableLayoutPanel Table(string name, int columns = 1)
    {
        var table = new TableLayoutPanel { Name = name, ColumnCount = columns, Dock = DockStyle.Fill, Margin = Padding.Empty };
        if (columns == 1)
        {
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        }

        return table;
    }

    /// <summary>Creates a fill-docked label with ellipsis for overflow.</summary>
    /// <param name="name">The name used for automation.</param>
    /// <param name="font">The optional label font.</param>
    /// <returns>The label.</returns>
    internal static Label Label(string name, Font font = null)
    {
        var label = new Label
        {
            UseMnemonic = false,
            Name = name,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        UseFont(label, font ?? BodyFont);
        return label;
    }

    /// <summary>Applies an explicit theme font at the control's current display DPI.</summary>
    /// <param name="control">The control using the font.</param>
    /// <param name="font">The theme font at 96 DPI.</param>
    internal static void UseFont(Control control, Font font)
    {
        void UpdateFont(object sender, EventArgs e) => control.Font = FontForDpi(font, control.DeviceDpi);

        UpdateFont(control, EventArgs.Empty);
        control.HandleCreated += UpdateFont;
        control.DpiChangedAfterParent += UpdateFont;
    }

    /// <summary>Returns a shared font that draws at the requested display DPI.</summary>
    /// <param name="font">The theme font.</param>
    /// <param name="dpi">The current display DPI.</param>
    /// <returns>The display font.</returns>
    private static Font FontForDpi(Font font, int dpi) => dpi == 96
        ? font
        : ScaledFonts.GetOrAdd((font, dpi), static key =>
            new Font(key.Font.FontFamily, key.Font.SizeInPoints * key.Dpi / 72F, key.Font.Style, GraphicsUnit.Pixel));

    /// <summary>Resizes grid headers and rows when a grid moves to another display.</summary>
    /// <param name="sender">The grid that changed its display DPI.</param>
    /// <param name="e">The event data.</param>
    private static void RefreshGridMetrics(object sender, EventArgs e)
    {
        var grid = (DataGridView)sender;
        grid.ColumnHeadersHeight = grid.LogicalToDeviceUnits(38);
        grid.ColumnHeadersDefaultCellStyle.Font = FontForDpi(EmphasisFont, grid.DeviceDpi);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(grid.LogicalToDeviceUnits(4), 0, grid.LogicalToDeviceUnits(2), 0);
        grid.DefaultCellStyle.Padding = new Padding(grid.LogicalToDeviceUnits(6), 0, grid.LogicalToDeviceUnits(4), 0);
        int height = grid.LogicalToDeviceUnits(34);
        grid.RowTemplate.Height = height;
        if (grid.AutoSizeRowsMode == DataGridViewAutoSizeRowsMode.None)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                row.Height = height;
            }
        }
    }

    /// <summary>Creates a button sized to its localized caption.</summary>
    /// <param name="name">The name used for automation.</param>
    /// <param name="primary">Whether to use the primary style.</param>
    /// <returns>The styled button.</returns>
    internal static Button Button(string name, bool primary = false)
    {
        var button = new Button
        {
            Name = name,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 0, 6, 0)
        };
        StyleButton(button, primary);
        return button;
    }

    /// <summary>A grid with buffered painting for live market updates.</summary>
    internal sealed class BufferedGrid : DataGridView
    {
        /// <summary>Initializes a buffered read-only grid.</summary>
        internal BufferedGrid()
        {
            this.DoubleBuffered = true;
            StyleGrid(this);
        }
    }
}
