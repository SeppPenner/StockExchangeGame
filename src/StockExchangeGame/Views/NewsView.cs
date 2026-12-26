// --------------------------------------------------------------------------------------------------------------------
// <copyright file="NewsView.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The session news view.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Shows the latest trading news from the current session.</summary>
public sealed class NewsView : UserControl, IView
{
    /// <summary>The game that supplies news.</summary>
    private readonly IGameEngine engine;

    /// <summary>The active language source.</summary>
    private readonly ILanguageManager languageManager;

    /// <summary>The news title.</summary>
    private readonly Label heading;

    /// <summary>The empty news message.</summary>
    private readonly Label empty;

    /// <summary>The news table.</summary>
    private readonly DataGridView grid;

    /// <summary>The current news snapshot.</summary>
    private IReadOnlyList<GameNews> entries = [];

    /// <summary>The current formatting culture.</summary>
    private CultureInfo culture;

    /// <summary>Initializes the news view.</summary>
    /// <param name="engine">The current game.</param>
    /// <param name="languageManager">The language source.</param>
    public NewsView(IGameEngine engine, ILanguageManager languageManager)
    {
        this.engine = engine;
        this.languageManager = languageManager;
        this.Name = "NewsView";
        this.AutoScaleMode = AutoScaleMode.Inherit;
        UiTheme.UseFont(this, UiTheme.BodyFont);
        this.ForeColor = UiTheme.Text;
        this.BackColor = UiTheme.Surface;

        var layout = UiTheme.Table("tableLayoutPanelNews");
        layout.Padding = new Padding(16, 8, 16, 16);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        this.heading = UiTheme.Label("labelNewsHeading", UiTheme.HeadingFont);
        this.empty = UiTheme.Label("labelEmptyNews");
        this.empty.TextAlign = ContentAlignment.MiddleCenter;
        this.empty.ForeColor = UiTheme.MutedText;
        this.grid = new UiTheme.BufferedGrid { Name = "gridNews", Dock = DockStyle.Fill, VirtualMode = true };
        this.grid.Columns.AddRange(
            new DataGridViewTextBoxColumn
            {
                Name = "columnNewsDate", FillWeight = 14F, MinimumWidth = 100,
                SortMode = DataGridViewColumnSortMode.NotSortable
            },
            new DataGridViewTextBoxColumn
            {
                Name = "columnNewsMessage", FillWeight = 86F, SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    WrapMode = DataGridViewTriState.True,
                    Padding = new Padding(6, 8, 4, 8)
                }
            });
        this.grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        this.grid.CellValueNeeded += this.ReadEntry;
        this.grid.CellFormatting += this.FormatEntry;
        var body = new Panel { Name = "panelNewsList", Dock = DockStyle.Fill };
        body.Controls.Add(this.grid);
        body.Controls.Add(this.empty);
        layout.Controls.Add(this.heading, 0, 0);
        layout.Controls.Add(body, 0, 1);
        this.Controls.Add(layout);
        this.ApplyLanguage();
    }

    /// <inheritdoc />
    public bool CanClose() => true;

    /// <inheritdoc />
    public void ApplyLanguage()
    {
        var language = this.languageManager.GetCurrentLanguage();
        this.culture = UiTheme.Culture(language);
        this.heading.Text = language.GetWord("NewsViewTitle");
        this.empty.Text = language.GetWord("NewsViewEmpty");
        this.grid.AccessibleName = this.heading.Text;
        this.grid.Columns[0].HeaderText = language.GetWord("NewsViewDate");
        this.grid.Columns[1].HeaderText = language.GetWord("NewsViewHeadline");
        this.RefreshData();
    }

    /// <inheritdoc />
    public void RefreshData()
    {
        int first = this.grid.FirstDisplayedScrollingRowIndex;
        var anchor = first > 0 && first < this.entries.Count ? this.entries[first] : null;
        this.entries = this.engine.GetNews();
        if (this.grid.RowCount != this.entries.Count)
        {
            this.grid.RowCount = this.entries.Count;
        }

        for (int index = 0; anchor != null && index < this.entries.Count; index++)
        {
            if (this.entries[index] == anchor)
            {
                this.grid.FirstDisplayedScrollingRowIndex = index;
                break;
            }
        }

        this.empty.Visible = this.entries.Count == 0;
        this.grid.Visible = this.entries.Count > 0;
        this.grid.AutoResizeRows(DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders);
        this.grid.Invalidate();
    }

    /// <summary>Provides a value for a virtual news row.</summary>
    /// <param name="sender">The news table.</param>
    /// <param name="e">The requested cell.</param>
    private void ReadEntry(object sender, DataGridViewCellValueEventArgs e)
    {
        if ((uint)e.RowIndex >= (uint)this.entries.Count)
        {
            return;
        }

        var entry = this.entries[e.RowIndex];
        e.Value = e.ColumnIndex == 0 ? entry.Date.ToString("d", this.culture) :
            UiTheme.NewsText(this.languageManager.GetCurrentLanguage(), entry);
    }

    /// <summary>Colors the message according to its impact.</summary>
    /// <param name="sender">The news table.</param>
    /// <param name="e">The formatted cell.</param>
    private void FormatEntry(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.ColumnIndex == 1 && (uint)e.RowIndex < (uint)this.entries.Count)
        {
            var color = this.entries[e.RowIndex].IsPositive switch
            {
                true => UiTheme.Positive,
                false => UiTheme.Negative,
                null => UiTheme.Text
            };
            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;
        }
    }
}
