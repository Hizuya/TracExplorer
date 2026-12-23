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
        private readonly string settingsPath;
        private readonly string placementPath;
        private DesktopSettings settings;

        public ExplorerForm() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TracExplorer", "TracExplorer.Desktop.selection.config"), UiSettingsPaths.ServerListWindowPath) { }

        internal ExplorerForm(string settingsFile) : this(settingsFile,
            Path.Combine(Path.GetDirectoryName(settingsFile), "TracExplorer.ServerList.window.config")) { }

        private ExplorerForm(string settingsFile, string windowFile)
        {
            settingsPath = settingsFile;
            placementPath = windowFile;
            Icon = TracExplorerIcon.Value;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = SystemFonts.MessageBoxFont;
            Text = "Trac Explorer";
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
                MessageBox.Show(this, ex.Message, "Unable to load selection settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            var explorer = new TracExplorerControl { Dock = DockStyle.Fill, TracConnect = this };
            var settingsButton = new ToolStripButton
            {
                Name = "selectionSettingsButton",
                Text = "Selection settings...",
                ToolTipText = "Selection settings",
                AccessibleName = "Selection settings",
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

        public void OpenBrowser(string url) { Process.Start(url); }

        public void CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, string guid)
        {
            var copy = new DesktopSettings { Format = settings.Format, Items = new List<string>(settings.Items) };
            new TicketForm(this, server, query, copy).Show(this);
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
                    MessageBox.Show(this, ex.Message, "Unable to save selection settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal sealed class TicketForm : Form
    {
        private readonly TicketView view;
        private readonly DesktopSettings settings;
        private readonly Label copyStatus;
        private readonly Button copy;
        private readonly FlowLayoutPanel buttonPanel;
        public TicketForm(ITracConnect connection, ServerDetails server, TicketQueryDefinition query, DesktopSettings settings)
        {
            this.settings = settings;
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
            view = new TicketView { Dock = DockStyle.Fill, TracConnect = connection, ServerDetails = server,
                TicketDefinition = query, SelectionItems = choices };
            view.ConfigureColumnSettings(UiSettingsPaths.TicketListColumnsPath);
            view.TicketQueryUpdate += delegate(object sender, TicketQueryArgs args) { Text = args.TicketQuery.Name; };
            copy = new Button { Text = "Copy", AutoSize = true, MinimumSize = new Size(75, 23), Size = new Size(75, 23) };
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
                    MessageBox.Show(this, "Select at least one ticket.", "Trac Explorer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (text.Length == 0)
                {
                    MessageBox.Show(this, "The selected format produced no text.", "Trac Explorer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Clipboard.SetText(text);
                copyStatus.Text = string.Format("Copied {0} ticket(s).", count);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Unable to copy tickets", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            TicketListPlacement.Restore(this);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                view.SaveColumnSettings();
                TicketListPlacement.Save(this);
            }
        }
    }

    internal sealed class SelectionSettingsForm : Form
    {
        private readonly TextBox items;
        private readonly TextBox format;
        public DesktopSettings Settings { get; private set; }

        public SelectionSettingsForm(DesktopSettings current)
        {
            Icon = TracExplorerIcon.Value;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Text = "Selection settings";
            StartPosition = FormStartPosition.CenterParent;
            Width = 430;
            Height = 390;
            MinimizeBox = false;
            MaximizeBox = false;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 5 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            items = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                Lines = current.Items.ToArray(), AcceptsReturn = true };
            format = new TextBox { Dock = DockStyle.Fill, Text = current.Format };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            var ok = new Button { Text = "OK", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += SaveSettings;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            layout.Controls.Add(new Label { Text = "Selection options (one per line):", AutoSize = true });
            layout.Controls.Add(items);
            layout.Controls.Add(new Label { Text = "Format: {0} Selection, {1} ID, {2} summary; \\n for newline. Applies to newly opened lists.", AutoSize = true, MaximumSize = new Size(380, 0) });
            layout.Controls.Add(format);
            layout.Controls.Add(buttons);
            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void SaveSettings(object sender, EventArgs e)
        {
            var result = new DesktopSettings { Format = format.Text, Items = new List<string>() };
            foreach (string line in items.Lines)
            {
                string item = line.Trim();
                if (item.Length == 0) continue;
                if (result.Items.Contains(item))
                {
                    MessageBox.Show(this, "Selection options must be unique.");
                    return;
                }
                result.Items.Add(item);
            }
            if (result.Items.Count == 0 || string.IsNullOrEmpty(result.Format))
            {
                MessageBox.Show(this, "Enter at least one selection option and a format.");
                return;
            }
            try { string.Format(result.Format.Replace("\\n", "\n"), "fixes", 123, "Summary"); }
            catch (FormatException ex) { MessageBox.Show(this, ex.Message, "Invalid format"); return; }
            Settings = result;
            DialogResult = DialogResult.OK;
        }
    }
}
