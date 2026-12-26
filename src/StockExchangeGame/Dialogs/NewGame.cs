// --------------------------------------------------------------------------------------------------------------------
// <copyright file="NewGame.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   A localized confirmation and player name prompt.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Dialogs;

using System.Drawing;
using System.Windows.Forms;

using Languages.Interfaces;

using StockExchangeGame.Game;
using StockExchangeGame.Views;

/// <summary>Confirms a new game and collects the player's name.</summary>
internal sealed class NewGame : PromptDialog
{
    /// <summary>Initializes the confirmation form.</summary>
    /// <param name="language">The current language.</param>
    /// <param name="playerName">The suggested name.</param>
    internal NewGame(ILanguage language, string playerName)
        : base(language, "NewGame", "NewGameTitle", "NewGameDescription", "NewGameStart", "NewGameCancel")
    {
        this.AddInput(language.GetWord("NewGamePlayerName"), "textBoxPlayerName", GameRules.MaximumNameLength, playerName);
    }

    /// <summary>Gets the name entered by the player.</summary>
    internal string PlayerName => this.Input.Text.Trim();
}

/// <summary>A small localized modal dialog with optional input and cancellation.</summary>
internal class PromptDialog : Form
{
    /// <summary>The width available to the description and optional input.</summary>
    private const int ContentWidth = 420;

    /// <summary>The space around the prompt content.</summary>
    private const int Inset = 24;

    /// <summary>Holds the prompt and optional input.</summary>
    private readonly TableLayoutPanel layout;

    /// <summary>Holds the dialog actions.</summary>
    private readonly FlowLayoutPanel actions;

    /// <summary>The primary action of the dialog.</summary>
    private readonly Button confirm;

    /// <summary>Initializes the localized prompt.</summary>
    /// <param name="language">The current language.</param>
    /// <param name="name">The form's automation name.</param>
    /// <param name="titleKey">The title key.</param>
    /// <param name="bodyKey">The message key.</param>
    /// <param name="confirmKey">The primary action key.</param>
    /// <param name="cancelKey">The optional secondary action key.</param>
    internal PromptDialog(ILanguage language, string name, string titleKey, string bodyKey, string confirmKey, string cancelKey = null)
    {
        this.Name = name;
        this.Text = language.GetWord(titleKey);
        this.AutoScaleDimensions = new SizeF(96F, 96F);
        this.AutoScaleMode = AutoScaleMode.Dpi;
        this.Font = UiTheme.BodyFont;
        this.ForeColor = UiTheme.Text;
        this.BackColor = UiTheme.Surface;
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.StartPosition = FormStartPosition.CenterParent;
        this.ShowInTaskbar = false;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        this.AutoSize = true;
        this.Padding = new Padding(Inset);
        this.ClientSize = new Size(ContentWidth + 2 * Inset, 120);
        this.MinimumSize = this.SizeFromClientSize(new Size(ContentWidth + 2 * Inset, 0));
        this.layout = UiTheme.Table("tableLayoutPanelPrompt");
        this.layout.AutoSize = true;
        this.layout.Dock = DockStyle.Top;
        this.layout.MinimumSize = new Size(ContentWidth, 0);

        var message = UiTheme.Label("labelPromptMessage");
        message.AutoSize = true;
        message.MaximumSize = new Size(ContentWidth, 0);
        message.Margin = new Padding(0, 0, 0, 18);
        message.Text = language.GetWord(bodyKey);
        this.layout.Controls.Add(message, 0, 0);

        this.actions = new FlowLayoutPanel
        {
            Name = "flowLayoutPanelPromptActions",
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            TabIndex = 1
        };
        this.confirm = UiTheme.Button("buttonConfirm", true);
        this.confirm.Text = language.GetWord(confirmKey);
        this.confirm.EnabledChanged += (_, _) => UiTheme.StyleButton(this.confirm, this.confirm.Enabled);
        this.confirm.DialogResult = DialogResult.OK;
        this.confirm.Margin = Padding.Empty;
        this.actions.Controls.Add(this.confirm);
        this.AcceptButton = this.confirm;

        if (cancelKey != null)
        {
            var cancel = UiTheme.Button("buttonCancel");
            cancel.Text = language.GetWord(cancelKey);
            cancel.DialogResult = DialogResult.Cancel;
            this.actions.Controls.Add(cancel);
            this.CancelButton = cancel;
        }
        else
        {
            this.CancelButton = this.confirm;
        }

        this.layout.Controls.Add(this.actions, 0, 1);
        this.Controls.Add(this.layout);
    }

    /// <summary>Gets the input box when the prompt requests text.</summary>
    protected TextBox Input { get; private set; }

    /// <summary>Adds a labeled input to the prompt and enables confirmation for nonempty input.</summary>
    /// <param name="caption">The already localized label.</param>
    /// <param name="name">The input's automation name.</param>
    /// <param name="maxLength">The maximum number of characters.</param>
    /// <param name="value">The initial value.</param>
    protected void AddInput(string caption, string name, int maxLength, string value = "")
    {
        var entry = UiTheme.Table("tableLayoutPanelPromptInput");
        entry.AutoSize = true;
        entry.Margin = new Padding(0, 0, 0, 18);
        entry.TabIndex = 0;
        var label = UiTheme.Label("labelPromptInput", UiTheme.EmphasisFont);
        label.AutoSize = true;
        label.Margin = new Padding(0, 0, 0, 4);
        label.Text = caption;
        this.Input = new TextBox
        {
            Name = name,
            AccessibleName = caption,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            MaxLength = maxLength,
            Text = value,
            TabIndex = 1
        };
        this.Input.TextChanged += (_, _) => this.confirm.Enabled = !string.IsNullOrWhiteSpace(this.Input.Text);
        this.confirm.Enabled = !string.IsNullOrWhiteSpace(value);
        entry.Controls.Add(label, 0, 0);
        entry.Controls.Add(this.Input, 0, 1);
        this.layout.SetRow(this.actions, 2);
        this.layout.Controls.Add(entry, 0, 1);
    }

    /// <summary>Selects the initial input after the form is displayed.</summary>
    /// <param name="e">The event data.</param>
    protected override void OnShown(System.EventArgs e)
    {
        base.OnShown(e);
        if (this.Input != null)
        {
            this.Input.Focus();
            this.Input.SelectAll();
        }
    }
}
