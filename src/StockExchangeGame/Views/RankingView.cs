// --------------------------------------------------------------------------------------------------------------------
// <copyright file="RankingView.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   The merchant ranking view.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Views;

using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;

/// <summary>Shows the merchant rankings and highlights the player.</summary>
public sealed class RankingView : UserControl, IView
{
    /// <summary>The game that provides the ranking.</summary>
    private readonly IGameEngine engine;

    /// <summary>The active language source.</summary>
    private readonly ILanguageManager languageManager;

    /// <summary>The ranking title.</summary>
    private readonly Label heading;

    /// <summary>The merchants table.</summary>
    private readonly DataGridView grid;

    /// <summary>The current ranking snapshot.</summary>
    private IReadOnlyList<RankingEntry> entries = [];

    /// <summary>The current formatting culture.</summary>
    private CultureInfo culture;

    /// <summary>Initializes the ranking view.</summary>
    /// <param name="engine">The current game.</param>
    /// <param name="languageManager">The language source.</param>
    public RankingView(IGameEngine engine, ILanguageManager languageManager)
    {
        this.engine = engine;
        this.languageManager = languageManager;
        this.Name = "RankingView";
        this.AutoScaleMode = AutoScaleMode.Inherit;
        UiTheme.UseFont(this, UiTheme.BodyFont);
        this.ForeColor = UiTheme.Text;
        this.BackColor = UiTheme.Surface;

        var layout = UiTheme.Table("tableLayoutPanelRanking");
        layout.Padding = new Padding(16, 8, 16, 16);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        this.heading = UiTheme.Label("labelRankingHeading", UiTheme.HeadingFont);
        this.grid = new UiTheme.BufferedGrid { Name = "gridRanking", Dock = DockStyle.Fill, VirtualMode = true };
        this.grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { Name = "columnRank", FillWeight = 15F, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn { Name = "columnTrader", FillWeight = 55F, SortMode = DataGridViewColumnSortMode.NotSortable },
            new DataGridViewTextBoxColumn
            {
                Name = "columnNetWorth", FillWeight = 30F, SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            });
        this.grid.Columns[2].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        this.grid.CellValueNeeded += this.ReadEntry;
        this.grid.CellFormatting += this.FormatEntry;
        layout.Controls.Add(this.heading, 0, 0);
        layout.Controls.Add(this.grid, 0, 1);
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
        this.heading.Text = language.GetWord("RankingTitle");
        this.grid.AccessibleName = this.heading.Text;
        this.grid.Columns[0].HeaderText = language.GetWord("RankingRank");
        this.grid.Columns[1].HeaderText = language.GetWord("RankingTrader");
        this.grid.Columns[2].HeaderText = language.GetWord("RankingNetWorth");
        this.RefreshData();
    }

    /// <inheritdoc />
    public void RefreshData()
    {
        this.entries = this.engine.GetRanking();
        if (this.grid.RowCount != this.entries.Count)
        {
            this.grid.RowCount = this.entries.Count;
        }

        this.grid.Invalidate();
    }

    /// <summary>Provides a value for a virtual ranking row.</summary>
    /// <param name="sender">The ranking table.</param>
    /// <param name="e">The requested cell.</param>
    private void ReadEntry(object sender, DataGridViewCellValueEventArgs e)
    {
        if ((uint)e.RowIndex >= (uint)this.entries.Count)
        {
            return;
        }

        var entry = this.entries[e.RowIndex];
        e.Value = e.ColumnIndex switch
        {
            0 => entry.Rank.ToString(this.culture),
            1 when entry.IsPlayer => string.Format(this.culture,
                this.languageManager.GetCurrentLanguage().GetWord("RankingPlayer"), entry.Name),
            1 => entry.Name,
            2 => UiTheme.Money(entry.NetWorth, this.culture),
            _ => null
        };
    }

    /// <summary>Highlights the player's entry.</summary>
    /// <param name="sender">The ranking table.</param>
    /// <param name="e">The formatted cell.</param>
    private void FormatEntry(object sender, DataGridViewCellFormattingEventArgs e)
    {
        if ((uint)e.RowIndex < (uint)this.entries.Count && this.entries[e.RowIndex].IsPlayer)
        {
            e.CellStyle.Font = UiTheme.EmphasisFont;
            e.CellStyle.ForeColor = UiTheme.Accent;
            e.CellStyle.SelectionForeColor = UiTheme.Accent;
            e.CellStyle.BackColor = UiTheme.Background;
        }
    }
}
