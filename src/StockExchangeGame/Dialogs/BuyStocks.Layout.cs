// --------------------------------------------------------------------------------------------------------------------
// <copyright file="BuyStocks.Layout.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Shared controls and formatting for the game dialogs.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

using Languages.Interfaces;

using Serilog;

using StockExchangeGame.Game;
using StockExchangeGame.Views;

/// <summary>Formats game amounts using the active language and a euro symbol.</summary>
internal static class GameDisplay
{
    /// <summary>Gets the display culture with euro currency formatting.</summary>
    internal static CultureInfo Culture(ILanguage language)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(language.Identifier).Clone();
        culture.NumberFormat.CurrencySymbol = "€";
        return culture;
    }

    /// <summary>Formats a monetary amount with two decimals.</summary>
    internal static string Money(double amount, CultureInfo culture) => amount.ToString("C2", culture);

    /// <summary>Gets the maximum number of shares that can be issued without overflowing the total.</summary>
    internal static long MaximumIssue(StockQuote quote)
    {
        if (quote.TotalShares <= 0 || !GameEngine.HasCapitalIncreaseStake(quote.OwnedShares, quote.TotalShares))
        {
            return 0;
        }

        return Math.Min(long.MaxValue - quote.TotalShares,
            (long)(quote.TotalShares * (decimal)GameRules.CapitalIncreaseMaximumShare));
    }
}

/// <summary>Builds a consistent layout and handles action feedback for a game dialog.</summary>
internal sealed class DialogLayout
{
    /// <summary>The dialog that owns the controls.</summary>
    private readonly Form form;

    /// <summary>The language used for labels and action feedback.</summary>
    private readonly ILanguage language;

    /// <summary>The table that contains the inputs and preview.</summary>
    private readonly TableLayoutPanel table;

    /// <summary>Displays errors without closing the dialog.</summary>
    private Label error;

    /// <summary>Initializes the dialog and its layout panel.</summary>
    internal DialogLayout(Form form, ILanguage language, string title)
    {
        this.form = form;
        this.language = language;
        this.Culture = GameDisplay.Culture(language);
        this.form.Name = form.GetType().Name;
        this.form.Text = this.Word(title);
        this.form.SuspendLayout();
        this.form.AutoScaleDimensions = new SizeF(96, 96);
        this.form.AutoScaleMode = AutoScaleMode.Dpi;
        this.form.Font = new Font("Segoe UI", 9);
        this.form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        this.form.AutoSize = true;
        this.form.BackColor = UiTheme.Background;
        this.form.ForeColor = UiTheme.Text;
        this.form.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.form.MaximizeBox = false;
        this.form.MinimizeBox = false;
        this.form.ShowInTaskbar = false;
        this.form.StartPosition = FormStartPosition.CenterParent;

        this.table = new TableLayoutPanel
        {
            Name = "dialogLayout",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(14, 12, 14, 12),
            ColumnCount = 3
        };
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 164));
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 106));
        this.form.Controls.Add(this.table);
    }

    /// <summary>Gets the culture used for money and numeric input.</summary>
    internal CultureInfo Culture { get; }

    /// <summary>Looks up a localized dialog label.</summary>
    internal string Word(string key) => this.language.GetWord("Dialog" + key);

    /// <summary>Formats money in the active language.</summary>
    internal string Money(double amount) => GameDisplay.Money(amount, this.Culture);

    /// <summary>Adds a drop-down list and selects the requested item when available.</summary>
    internal ComboBox Choose<T>(string name, string label, IEnumerable<T> items, Func<T, bool> preselect, string displayMember = "")
    {
        var choice = new ComboBox
        {
            Name = name,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DisplayMember = displayMember
        };
        var selected = -1;
        foreach (var item in items)
        {
            var index = choice.Items.Add(item);
            if (preselect(item))
            {
                selected = index;
            }
        }

        choice.SelectedIndex = selected >= 0 ? selected : choice.Items.Count > 0 ? 0 : -1;
        this.AddField(label, choice);
        return choice;
    }

    /// <summary>Adds an input, optionally with a shortcut button.</summary>
    internal void AddField(string label, Control input, Button shortcut = null)
    {
        var row = this.NextRow();
        var caption = NewLabel(input.Name + "Label", this.Word(label));
        caption.Anchor = AnchorStyles.Left;
        this.table.Controls.Add(caption, 0, row);
        this.table.Controls.Add(input, 1, row);
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        if (shortcut == null)
        {
            this.table.SetColumnSpan(input, 2);
        }
        else
        {
            shortcut.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            this.table.Controls.Add(shortcut, 2, row);
        }
    }

    /// <summary>Adds a localized numeric input.</summary>
    internal LocalizedAmount AddAmount(string label, int decimals, string shortcutText = null, Func<decimal> maximum = null)
    {
        var input = new LocalizedAmount(this.Culture, decimals) { Name = "amountInput" };
        Button shortcut = null;
        if (shortcutText != null)
        {
            shortcut = this.NewButton("maximumButton", shortcutText, false);
            shortcut.Click += (_, _) => input.SetAmount(maximum());
        }

        this.AddField(label, input, shortcut);
        return input;
    }

    /// <summary>Adds a read-only value to the preview.</summary>
    internal Label AddValue(string name, string caption)
    {
        var value = NewLabel(name, string.Empty);
        this.AddField(caption, value);
        return value;
    }

    /// <summary>Adds a multi-line note that spans the width of the dialog.</summary>
    internal Label AddNote(string name, string message)
    {
        var label = NewLabel(name, message);
        var row = this.NextRow();
        label.Dock = DockStyle.Fill;
        this.table.Controls.Add(label, 0, row);
        this.table.SetColumnSpan(label, 3);
        return label;
    }

    /// <summary>Wires up preview, submission and cancellation.</summary>
    internal void Finish(IGameEngine engine, Action preview, Func<GameActionResult> submit, params Control[] inputs)
    {
        this.error = this.AddNote("actionErrorLabel", string.Empty);
        this.error.ForeColor = UiTheme.Negative;
        var buttons = new FlowLayoutPanel
        {
            Name = "dialogButtons",
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var cancel = this.NewButton("cancelButton", "Cancel", false);
        cancel.DialogResult = DialogResult.Cancel;
        var ok = this.NewButton("okButton", "OK", true);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        var row = this.NextRow();
        this.table.Controls.Add(buttons, 0, row);
        this.table.SetColumnSpan(buttons, 3);
        this.form.AcceptButton = ok;
        this.form.CancelButton = cancel;

        foreach (var input in inputs)
        {
            if (input is ComboBox choice)
            {
                choice.SelectedIndexChanged += (_, _) => this.InputChanged(preview);
            }
            else
            {
                input.TextChanged += (_, _) => this.InputChanged(preview);
            }
        }

        EventHandler stateChanged = (_, _) => preview();
        this.form.Shown += (_, _) => engine.StateChanged += stateChanged;
        this.form.FormClosed += (_, _) => engine.StateChanged -= stateChanged;
        this.form.Disposed += (_, _) => engine.StateChanged -= stateChanged;
        ok.Click += (_, _) =>
        {
            GameActionResult result;
            try
            {
                result = submit();
            }
            catch (SQLiteException exception)
            {
                Log.Error(exception, "Could not save the game action.");
                preview();
                this.error.Text = this.language.GetWord("GameSaveFailed");
                return;
            }

            if (result == GameActionResult.Success)
            {
                this.form.DialogResult = DialogResult.OK;
            }
            else
            {
                this.error.Text = this.language.GetWord("Result" + result);
            }
        };

        preview();
        this.form.ResumeLayout(true);
    }

    /// <summary>Updates the preview after an input edit and clears the previous action error.</summary>
    private void InputChanged(Action preview)
    {
        this.error.Text = string.Empty;
        preview();
    }

    /// <summary>Appends an automatically sized row.</summary>
    private int NextRow()
    {
        this.table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return this.table.RowCount++;
    }

    /// <summary>Creates a themed dialog button.</summary>
    private Button NewButton(string name, string key, bool primary)
    {
        var button = new Button { Name = name, Text = this.Word(key) };
        UiTheme.StyleButton(button, primary);
        button.AutoSize = true;
        button.MinimumSize = new Size(94, 30);
        return button;
    }

    /// <summary>Creates a label that sizes to its text.</summary>
    private static Label NewLabel(string name, string text) => new()
    {
        Name = name,
        Text = text,
        AutoSize = true,
        Margin = new Padding(3, 5, 3, 5)
    };
}

/// <summary>Accepts localized quantities up to the full range of the game models.</summary>
internal sealed class LocalizedAmount : NumericUpDown
{
    /// <summary>The locale used by the numeric editor.</summary>
    private readonly CultureInfo culture;

    /// <summary>Initializes an editor with grouping and the required precision.</summary>
    internal LocalizedAmount(CultureInfo culture, int decimals)
    {
        this.culture = culture;
        this.DecimalPlaces = decimals;
        this.ThousandsSeparator = true;
        this.Maximum = decimals == 0 ? long.MaxValue : decimal.MaxValue;
        this.Increment = 1;
        this.TextAlign = HorizontalAlignment.Right;
        foreach (Control child in this.Controls)
        {
            child.Name = child is TextBox ? "amountTextBox" : "amountSpinButtons";
        }
    }

    /// <summary>Reads the current edit without silently restoring a previous value.</summary>
    internal bool TryRead(out decimal value)
    {
        var styles = this.DecimalPlaces == 0 ? NumberStyles.Integer | NumberStyles.AllowThousands : NumberStyles.Number;
        return decimal.TryParse(this.Text, styles, this.culture, out value)
            && value >= this.Minimum && value <= this.Maximum
            && decimal.Round(value, this.DecimalPlaces) == value;
    }

    /// <summary>Sets the value and replaces any pending edit.</summary>
    internal void SetAmount(decimal amount)
    {
        this.UserEdit = false;
        this.Value = amount;
        this.UpdateEditText();
    }

    /// <inheritdoc/>
    public override void UpButton() => this.UseCulture(base.UpButton);

    /// <inheritdoc/>
    public override void DownButton() => this.UseCulture(base.DownButton);

    /// <inheritdoc/>
    protected override void OnTextBoxKeyPress(object source, KeyPressEventArgs e)
    {
        this.UseCulture(() => base.OnTextBoxKeyPress(source, e));
    }

    /// <inheritdoc/>
    protected override void UpdateEditText() => this.UseCulture(base.UpdateEditText);

    /// <inheritdoc/>
    protected override void ValidateEditText()
    {
        if (this.TryRead(out _))
        {
            this.UseCulture(base.ValidateEditText);
        }
    }

    /// <summary>Uses the chosen language for the built-in WinForms editing operation.</summary>
    private void UseCulture(Action action)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = this.culture ?? previous;
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
