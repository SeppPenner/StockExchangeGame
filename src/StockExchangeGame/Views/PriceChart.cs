// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PriceChart.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A double-buffered stock price history chart.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

#nullable enable

namespace StockExchangeGame.Views;

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

using StockExchangeGame.Game;

/// <summary>Draws a price series and reports the nearest observation on hover.</summary>
public sealed class PriceChart : Control
{
    /// <summary>The current set of finite prices, ordered by date.</summary>
    private PricePoint[] history = [];

    /// <summary>The culture used by the axes and hover readout.</summary>
    private CultureInfo culture = CultureInfo.InvariantCulture;

    /// <summary>The localized message for an empty series.</summary>
    private string emptyText = string.Empty;

    /// <summary>The current hover coordinates, if any.</summary>
    private Point? hover;

    /// <summary>Initializes a buffered chart control.</summary>
    public PriceChart()
    {
        this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        this.BackColor = UiTheme.Surface;
        this.ForeColor = UiTheme.Text;
        UiTheme.UseFont(this, UiTheme.CaptionFont);
        this.TabStop = false;
        this.AccessibleRole = AccessibleRole.Graphic;
    }

    /// <summary>Updates the history and its display language.</summary>
    /// <param name="points">The engine's price series, oldest first.</param>
    /// <param name="culture">The display culture and currency formatting.</param>
    /// <param name="emptyText">The localized empty state.</param>
    public void SetData(IReadOnlyList<PricePoint> points, CultureInfo culture, string emptyText)
    {
        this.history = points.Where(point => double.IsFinite(point.Price)).ToArray();
        this.culture = culture;
        this.emptyText = emptyText;
        this.Invalidate();
    }

    /// <summary>Draws the axes, the price series, and the optional hover readout.</summary>
    /// <param name="e">The paint event data.</param>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        if (this.history.Length == 0)
        {
            TextRenderer.DrawText(graphics, this.emptyText, this.Font, this.ClientRectangle, UiTheme.MutedText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }

        int inset = this.ScalePixels(5);
        int tickSpace = this.ScalePixels(7);
        int axisHeight = this.ScalePixels(22);
        double minimum = this.history.Min(point => point.Price);
        double maximum = this.history.Max(point => point.Price);
        double padding = Math.Max((maximum - minimum) * 0.09, 0.03);
        if (maximum == minimum)
        {
            padding = Math.Max(Math.Abs(maximum) * 0.025, padding);
        }

        minimum = minimum >= 0 ? Math.Max(0, minimum - padding) : minimum - padding;
        maximum += padding;
        var bounds = this.ClientRectangle;
        string[] prices = Enumerable.Range(0, 5)
            .Select(tick => UiTheme.Money(maximum - (maximum - minimum) * tick / 4, this.culture))
            .ToArray();
        int axisWidth = prices.Max(price => TextRenderer.MeasureText(graphics, price, this.Font).Width);
        var plot = Rectangle.FromLTRB(axisWidth + tickSpace, inset + axisHeight / 2,
            bounds.Right - inset - 1, bounds.Bottom - axisHeight - inset);
        if (plot.Width < this.ScalePixels(32) || plot.Height < this.ScalePixels(24))
        {
            return;
        }

        DateTime firstDate = this.history[0].Date;
        double span = (this.history[^1].Date - firstDate).TotalDays;
        var coordinates = this.history.Select(point => new PointF(
            span == 0 ? plot.Left + plot.Width / 2F : plot.Left + (float)((point.Date - firstDate).TotalDays / span * plot.Width),
            plot.Bottom - (float)((point.Price - minimum) / (maximum - minimum) * plot.Height))).ToArray();
        using var gridPen = new Pen(UiTheme.Background, this.ScalePixels(1));
        for (int tick = 0; tick < prices.Length; tick++)
        {
            int y = plot.Top + tick * plot.Height / 4;
            graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            TextRenderer.DrawText(graphics, prices[tick], this.Font,
                new Rectangle(0, y - axisHeight / 2, axisWidth, axisHeight), UiTheme.MutedText,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

        this.DrawDates(graphics, gridPen, plot, axisHeight);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var linePen = new Pen(UiTheme.Accent, this.ScalePixels(2))
        {
            LineJoin = LineJoin.Round
        };
        if (coordinates.Length > 1)
        {
            using var brush = new LinearGradientBrush(plot, Color.FromArgb(62, UiTheme.Accent),
                Color.FromArgb(5, UiTheme.Accent), LinearGradientMode.Vertical);
            PointF[] area = [.. coordinates, new(coordinates[^1].X, plot.Bottom), new(coordinates[0].X, plot.Bottom)];
            graphics.FillPolygon(brush, area);
            graphics.DrawLines(linePen, coordinates);
        }
        else
        {
            this.DrawPoint(graphics, coordinates[0]);
        }

        if (this.hover is { } location && location.X >= plot.Left && location.X <= plot.Right &&
            location.Y >= plot.Top && location.Y <= plot.Bottom)
        {
            this.DrawHover(graphics, plot, coordinates, location.X);
        }
    }

    /// <summary>Updates the hover readout as the pointer moves.</summary>
    /// <param name="e">The mouse event data.</param>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (this.hover != e.Location)
        {
            this.hover = e.Location;
            this.Invalidate();
        }
    }

    /// <summary>Clears the hover readout when the pointer leaves.</summary>
    /// <param name="e">The event data.</param>
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        this.hover = null;
        this.Invalidate();
    }

    /// <summary>Draws date ticks at positions that give the labels room to fit.</summary>
    /// <param name="graphics">The graphics surface.</param>
    /// <param name="pen">The grid pen.</param>
    /// <param name="plot">The plot area.</param>
    /// <param name="axisHeight">The date label row height.</param>
    private void DrawDates(Graphics graphics, Pen pen, Rectangle plot, int axisHeight)
    {
        var first = this.history[0].Date;
        var last = this.history[^1].Date;
        var span = (last - first).TotalDays;
        int widestDate = TextRenderer.MeasureText(graphics, last.ToString("d", this.culture), this.Font).Width;
        int maximumDivisions = Math.Clamp((int)Math.Ceiling(span), 1, 4);
        int divisions = Math.Clamp(plot.Width / (widestDate + this.ScalePixels(12)) - 1, 1, maximumDivisions);
        if (span == 0 || plot.Width < widestDate * 2)
        {
            TextRenderer.DrawText(graphics, last.ToString("d", this.culture), this.Font,
                new Rectangle(plot.Left, plot.Bottom, plot.Width, axisHeight), UiTheme.MutedText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }

        for (int tick = 0; tick <= divisions; tick++)
        {
            var date = first.AddDays(span * tick / divisions);
            int x = plot.Left + plot.Width * tick / divisions;
            string label = date.ToString("d", this.culture);
            int width = TextRenderer.MeasureText(graphics, label, this.Font).Width;
            int left = Math.Clamp(x - width / 2, plot.Left, Math.Max(plot.Left, plot.Right - width));
            graphics.DrawLine(pen, x, plot.Top, x, plot.Bottom);
            TextRenderer.DrawText(graphics, label, this.Font, new Rectangle(left, plot.Bottom, width, axisHeight),
                UiTheme.MutedText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Draws a crosshair and price readout for the closest observation.</summary>
    /// <param name="graphics">The graphics surface.</param>
    /// <param name="plot">The plot area.</param>
    /// <param name="coordinates">The plotted coordinates.</param>
    /// <param name="pointerX">The pointer's horizontal position.</param>
    private void DrawHover(Graphics graphics, Rectangle plot, PointF[] coordinates, int pointerX)
    {
        int nearest = 0;
        for (int index = 1; index < coordinates.Length; index++)
        {
            if (Math.Abs(coordinates[index].X - pointerX) < Math.Abs(coordinates[nearest].X - pointerX))
            {
                nearest = index;
            }
        }

        var point = coordinates[nearest];
        using var pen = new Pen(UiTheme.MutedText, this.ScalePixels(1)) { DashStyle = DashStyle.Dash };
        graphics.DrawLine(pen, point.X, plot.Top, point.X, plot.Bottom);
        graphics.DrawLine(pen, plot.Left, point.Y, plot.Right, point.Y);
        this.DrawPoint(graphics, point);

        var price = this.history[nearest];
        string label = $"{price.Date.ToString("d", this.culture)}   {UiTheme.Money(price.Price, this.culture)}";
        var textSize = TextRenderer.MeasureText(graphics, label, this.Font);
        int inset = this.ScalePixels(7);
        int width = Math.Min(textSize.Width + inset * 2, this.ClientSize.Width);
        int left = (int)point.X + inset;
        if (left + width > this.ClientSize.Width)
        {
            left = Math.Max(0, (int)point.X - inset - width);
        }

        var readout = new Rectangle(left, plot.Top, width, textSize.Height + inset);
        using var brush = new SolidBrush(UiTheme.Header);
        graphics.FillRectangle(brush, readout);
        TextRenderer.DrawText(graphics, label, this.Font, readout, UiTheme.Surface,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    /// <summary>Marks an observed price.</summary>
    /// <param name="graphics">The graphics surface.</param>
    /// <param name="point">The observed coordinate.</param>
    private void DrawPoint(Graphics graphics, PointF point)
    {
        int radius = this.ScalePixels(4);
        using var brush = new SolidBrush(UiTheme.Accent);
        graphics.FillEllipse(brush, point.X - radius, point.Y - radius, radius * 2, radius * 2);
    }

    /// <summary>Converts a logical measurement to display pixels.</summary>
    /// <param name="value">The measurement at 96 DPI.</param>
    /// <returns>The scaled measurement.</returns>
    private int ScalePixels(int value) => (int)Math.Round(value * this.DeviceDpi / 96.0);
}
