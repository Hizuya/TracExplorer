using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;
using TracExplorer.Common;

namespace TracExplorer.Desktop
{
    public sealed class DesktopSettings
    {
        public string Format { get; set; }
        public List<string> Items { get; set; }

        public DesktopSettings()
        {
            Format = "{0} #{1}: {2}\\n";
            Items = new List<string>();
        }

        public static DesktopSettings CreateDefault()
        {
            return new DesktopSettings { Items = new List<string> { "closed", "closes", "fix", "fixed", "fixes", "addresses", "re", "references", "refs", "see" } };
        }
    }

    internal sealed class ExplorerForm : Form, ITracConnect
    {
        private readonly TracEnvironment environment;
        private readonly string settingsPath;
        private readonly string placementPath;
        private DesktopSettings settings;

        public ExplorerForm() : this(TracEnvironment.Default) { }

        internal ExplorerForm(TracEnvironment environment) : this(environment,
            environment.SettingsPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TracExplorer", "TracExplorer.Desktop.selection.config")),
            environment.SettingsPath(UiSettingsPaths.ServerListWindowPath)) { }

        internal ExplorerForm(string settingsFile) : this(TracEnvironment.Default, settingsFile,
            Path.Combine(Path.GetDirectoryName(settingsFile), "TracExplorer.ServerList.window.config")) { }

        private ExplorerForm(string settingsFile, string windowFile)
            : this(TracEnvironment.Default, settingsFile, windowFile) { }

        private ExplorerForm(TracEnvironment environment, string settingsFile, string windowFile)
        {
            this.environment = environment;
            settingsPath = settingsFile;
            placementPath = windowFile;
            Icon = TracExplorerIcon.Value;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = SystemFonts.MessageBoxFont;
            Text = environment.UsesServerAuthentication ? "Trac Explorer" : "Trac Explorer - Sample Data";
            Width = 420;
            Height = 640;
            StartPosition = FormStartPosition.CenterScreen;
            try
            {
                if (File.Exists(settingsPath))
                    using (var stream = File.OpenRead(settingsPath))
                        settings = (DesktopSettings)new XmlSerializer(typeof(DesktopSettings)).Deserialize(stream);
                if (settings == null || settings.Items == null || settings.Format == null) settings = DesktopSettings.CreateDefault();
            }
            catch (Exception ex)
            {
                settings = DesktopSettings.CreateDefault();
                MessageBox.Show(this, ex.Message, Resources.Title_UnableToLoadSelectionSettings, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            var explorer = new TracExplorerControl(environment) { Dock = DockStyle.Fill, TracConnect = this };
            var settingsButton = new ToolStripButton
            {
                Name = "selectionSettingsButton",
                Text = Resources.Button_SelectionSettings,
                ToolTipText = Resources.ToolTip_SelectionSettings,
                AccessibleName = Resources.ToolTip_SelectionSettings,
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                Image = LucideIcons.Get("settings-2", explorer.DeviceDpi)
            };
            settingsButton.Click += EditSelectionSettings;
            explorer.AddToolbarItems(new ToolStripSeparator(), settingsButton);
            EventHandler updateSettingsIcon = delegate { settingsButton.Image = LucideIcons.Get("settings-2", explorer.DeviceDpi); };
            explorer.HandleCreated += updateSettingsIcon;
            explorer.DpiChangedAfterParent += updateSettingsIcon;
            explorer.SystemColorsChanged += updateSettingsIcon;
            Controls.Add(explorer);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            WindowPlacement.Restore(this, placementPath);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel) WindowPlacement.Save(this, placementPath);
        }

        public void OpenBrowser(string url)
        {
            if (environment.UsesServerAuthentication) Process.Start(url);
            else MessageBox.Show(this, url, Text);
        }

        public void CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, string guid)
        {
            var copy = new DesktopSettings { Format = settings.Format, Items = new List<string>(settings.Items) };
            new TicketForm(this, server, query, copy, environment).Show(this);
        }

        private void EditSelectionSettings(object sender, EventArgs e)
        {
            using (var dialog = new SelectionSettingsForm(settings))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                    using (var stream = File.Create(settingsPath))
                        new XmlSerializer(typeof(DesktopSettings)).Serialize(stream, dialog.Settings);
                    settings = dialog.Settings;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Resources.Title_UnableToSaveSelectionSettings, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal sealed class TicketForm : Form
    {
        private readonly TicketView view;
        private readonly string placementPath;
        private readonly DesktopSettings settings;
        private readonly Label copyStatus;
        private readonly Button copy;
        private readonly FlowLayoutPanel buttonPanel;
        public TicketForm(ITracConnect connection, ServerDetails server, TicketQueryDefinition query, DesktopSettings settings)
            : this(connection, server, query, settings, TracEnvironment.Default) { }

        internal TicketForm(ITracConnect connection, ServerDetails server, TicketQueryDefinition query, DesktopSettings settings,
            TracEnvironment environment)
        {
            this.settings = settings;
            placementPath = environment.SettingsPath(UiSettingsPaths.TicketListWindowPath);
            Font = SystemFonts.MessageBoxFont;
            Icon = TracExplorerIcon.Value;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(6F, 13F);
            Text = query.Name;
            Width = 1000;
            Height = 650;
            StartPosition = FormStartPosition.CenterParent;
            var choices = new SortableBindingList<string>();
            choices.Add("");
            foreach (string item in settings.Items) choices.Add(item);
            view = new TicketView(environment) { Dock = DockStyle.Fill, TracConnect = connection, ServerDetails = server,
                TicketDefinition = query, SelectionItems = choices };
            view.ConfigureColumnSettings(environment.SettingsPath(UiSettingsPaths.TicketListColumnsPath));
            view.TicketQueryUpdate += delegate(object sender, TicketQueryArgs args) { Text = args.TicketQuery.Name; };
            copy = new Button { Text = Resources.Button_Copy, AutoSize = true, MinimumSize = new Size(75, 23), Size = new Size(75, 23) };
            copy.Click += CopySelected;
            buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false,
                FlowDirection = FlowDirection.RightToLeft };
            buttonPanel.Controls.Add(copy);
            copyStatus = new Label { AutoSize = true, Anchor = AnchorStyles.None };
            buttonPanel.Controls.Add(copyStatus);
            Controls.Add(view);
            Controls.Add(buttonPanel);
            Shown += delegate { view.RunQuery(); };
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateCopyButtonWidth();
        }

        private void UpdateCopyButtonWidth()
        {
            if (copy == null)
                return;

            if (buttonPanel == null)
                return;

            int gap = Math.Max(8, Font.Height / 2);
            buttonPanel.Padding = new Padding(0, gap + 2, gap, gap);
            copy.AutoSize = false;
            copy.FlatStyle = FlatStyle.System;
            copy.Margin = new Padding(gap, 0, 0, 0);
            copy.MinimumSize = Size.Empty;
            copy.Size = Gui.Wizard.Wizard.GetNavigationButtonSize(Font);
        }

        private void CopySelected(object sender, EventArgs e)
        {
            try
            {
                int count;
                string text = BuildCopyText(out count);
                if (count == 0)
                {
                    MessageBox.Show(this, Resources.Message_SelectTicket, "Trac Explorer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (text.Length == 0)
                {
                    MessageBox.Show(this, Resources.Message_EmptyFormattedText, "Trac Explorer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Clipboard.SetText(text);
                copyStatus.Text = string.Format(Resources.Status_CopiedTickets, count);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Resources.Title_UnableToCopyTickets, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private string BuildCopyText(out int count)
        {
            List<Ticket> tickets = view.SelectedTickets();
            count = tickets.Count;
            return TicketMessageFormatter.Format("", settings.Format, tickets);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateCopyButtonWidth();
            TicketListPlacement.Restore(this, placementPath);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                view.SaveColumnSettings();
                TicketListPlacement.Save(this, placementPath);
            }
        }
    }

    internal sealed class SelectionSettingsForm : Form
    {
        private readonly TextBox items;
        private readonly TextBox format;
        private readonly Label itemsLabel;
        private readonly Label formatLabel;
        private readonly Label formatErrorLabel;
        private readonly Button ok;
        private readonly Button cancel;
        private readonly ErrorProvider errorProvider;
        public DesktopSettings Settings { get; private set; }

        public SelectionSettingsForm(DesktopSettings current)
        {
            Icon = TracExplorerIcon.Value;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(6F, 13F);
            Text = Resources.Title_SelectionSettings;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 300);
            MinimizeBox = false;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            SizeGripStyle = SizeGripStyle.Hide;

            itemsLabel = new Label { Text = Resources.Label_SelectionOptions, AutoSize = true };
            items = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Lines = current.Items.ToArray(), AcceptsReturn = true };
            formatLabel = new Label { Text = Resources.Label_SelectionFormatHelp, AutoSize = true };
            format = new TextBox { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = current.Format };
            formatErrorLabel = new Label { AutoSize = true };
            ok = new Button { Text = TracExplorer.Common.CommonResources.GetString("Button_Confirm"), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cancel = new Button { Text = TracExplorer.Common.CommonResources.GetString("Button_Cancel"), FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel,
                Anchor = AnchorStyles.Top | AnchorStyles.Right };
            errorProvider = new ErrorProvider { ContainerControl = this, BlinkStyle = ErrorBlinkStyle.NeverBlink };
            errorProvider.SetIconAlignment(items, ErrorIconAlignment.MiddleLeft);
            errorProvider.SetIconAlignment(format, ErrorIconAlignment.MiddleLeft);
            ok.Click += SaveSettings;
            Controls.AddRange(new Control[] { itemsLabel, items, formatLabel, format, formatErrorLabel, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            int gap = Math.Max(6, Font.Height / 2);
            int edge = Math.Max(errorProvider.Icon.Width + gap, Math.Max(12, Font.Height));
            int inputLeft = edge + Math.Max(1, Font.Height / 6);
            int buttonGap = Math.Max(8, Font.Height / 2);
            Size buttonSize = Gui.Wizard.Wizard.GetNavigationButtonSize(Font);
            int labelWidth = ClientSize.Width - edge * 2;

            SuspendLayout();
            itemsLabel.Location = new Point(edge, edge);
            items.Location = new Point(inputLeft, itemsLabel.Bottom + gap);
            items.Size = new Size(ClientSize.Width - edge - inputLeft, Math.Max(70, Font.Height * 4));
            formatLabel.Location = new Point(edge, items.Bottom + gap * 2);
            formatLabel.MaximumSize = new Size(labelWidth, 0);
            format.Location = new Point(inputLeft, formatLabel.Bottom + gap);
            format.Width = items.Width;
            ok.Size = cancel.Size = buttonSize;
            formatErrorLabel.Location = new Point(inputLeft, format.Bottom + gap);
            cancel.Location = new Point(ClientSize.Width - edge - buttonSize.Width, formatErrorLabel.Top + Font.Height + gap);
            ok.Location = new Point(cancel.Left - buttonGap - buttonSize.Width, cancel.Top);
            ClientSize = new Size(ClientSize.Width, cancel.Bottom + edge);
            ResumeLayout(false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && errorProvider != null)
                errorProvider.Dispose();
            base.Dispose(disposing);
        }

        private void SaveSettings(object sender, EventArgs e)
        {
            var result = new DesktopSettings { Format = format.Text, Items = new List<string>() };
            bool duplicate = false;
            foreach (string line in items.Lines)
            {
                string item = line.Trim();
                if (item.Length == 0) continue;
                if (result.Items.Contains(item)) duplicate = true;
                else result.Items.Add(item);
            }
            bool missingItems = result.Items.Count == 0;
            bool missingFormat = string.IsNullOrWhiteSpace(result.Format);
            TracExplorer.Common.FieldValidation.SetError(errorProvider, items, itemsLabel,
                missingItems ? Resources.Validation_SelectionOptionRequired : "", Resources.Label_SelectionOptions);
            TracExplorer.Common.FieldValidation.SetError(errorProvider, format, formatErrorLabel,
                missingFormat ? Resources.Validation_FormatRequired : "");
            if (missingItems || missingFormat)
            {
                (missingItems ? items : format).Select();
                return;
            }
            if (duplicate)
            {
                MessageBox.Show(this, Resources.Message_DuplicateSelectionOptions);
                return;
            }
            try { string.Format(result.Format.Replace("\\n", "\n"), "fixes", 123, "Summary"); }
            catch (FormatException ex) { MessageBox.Show(this, ex.Message, Resources.Title_InvalidFormat); return; }
            Settings = result;
            DialogResult = DialogResult.OK;
        }
    }
}
