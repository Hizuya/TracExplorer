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
            SuspendLayout();
            this.environment = environment;
            settingsPath = settingsFile;
            placementPath = windowFile;
            Icon = TracExplorerIcon.Value;
            Font = SystemFonts.MessageBoxFont;
            Text = environment.UsesServerAuthentication ? "Trac Explorer" : "Trac Explorer - Sample Data";
            ClientSize = new Size(404, 601);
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
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(true);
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
            SuspendLayout();
            this.settings = settings;
            placementPath = environment.SettingsPath(UiSettingsPaths.TicketListWindowPath);
            Font = SystemFonts.MessageBoxFont;
            Icon = TracExplorerIcon.Value;
            Text = query.Name;
            ClientSize = new Size(984, 611);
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
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(true);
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

            int edge = DialogLayout.Scale(this, 12);
            int gap = DialogLayout.Scale(this, 8);
            buttonPanel.Padding = new Padding(0, edge + 2, edge, edge);
            copy.AutoSize = false;
            copy.FlatStyle = FlatStyle.System;
            copy.Margin = new Padding(gap, 0, 0, 0);
            copy.MinimumSize = Size.Empty;
            copy.Size = DialogLayout.ButtonSize(this);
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
        private readonly Label itemsNote;
        private readonly Label formatNote;
        private readonly Button ok;
        private readonly Button cancel;
        private readonly ErrorProvider errorProvider;
        public DesktopSettings Settings { get; private set; }

        public SelectionSettingsForm(DesktopSettings current)
        {
            SuspendLayout();
            Icon = TracExplorerIcon.Value;
            Font = SystemFonts.MessageBoxFont;
            Text = Resources.Title_SelectionSettings;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(AddNewTicketQueryForm.MinimumClientWidth, 300);
            MinimizeBox = false;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            SizeGripStyle = SizeGripStyle.Hide;

            itemsLabel = new Label { Text = Resources.Label_SelectionOptions, AutoSize = true };
            items = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Lines = current.Items.ToArray(), AcceptsReturn = true };
            formatLabel = new Label { Text = Resources.Label_SelectionFormat, AutoSize = true };
            format = new TextBox { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = current.Format };
            itemsNote = DialogLayout.CreateNote(CommonResources.GetString("Note_SelectionOptions"));
            formatNote = DialogLayout.CreateNote(CommonResources.GetString("Note_SelectionFormat"));
            ok = new Button { Text = TracExplorer.Common.CommonResources.GetString("Button_Confirm"), FlatStyle = FlatStyle.System, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            cancel = new Button { Text = TracExplorer.Common.CommonResources.GetString("Button_Cancel"), FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel,
                Anchor = AnchorStyles.Top | AnchorStyles.Right };
            errorProvider = new ErrorProvider { ContainerControl = this, BlinkStyle = ErrorBlinkStyle.NeverBlink };
            items.TextChanged += delegate
            {
                if (FieldValidation.GetError(items).Length != 0)
                    FieldValidation.SetError(errorProvider, items, ReadOptions(out _));
            };
            format.TextChanged += delegate
            {
                if (FieldValidation.GetError(format).Length != 0)
                    FieldValidation.SetError(errorProvider, format, FormatError());
            };
            ok.Click += SaveSettings;
            Controls.AddRange(new Control[] { itemsLabel, itemsNote, items, formatLabel, formatNote, format, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            int gap = DialogLayout.Scale(this, 8);
            int edge = DialogLayout.Scale(this, 12);
            Size buttonSize = DialogLayout.ButtonSize(this);
            int right = ClientSize.Width - edge;

            SuspendLayout();
            itemsLabel.Location = new Point(edge, edge);
            items.Location = new Point(edge, DialogLayout.PlaceNote(itemsLabel, itemsNote, right) + gap);
            items.Size = new Size(right - edge, Math.Max(DialogLayout.Scale(this, 70), Font.Height * 4));
            formatLabel.Location = new Point(edge, items.Bottom + gap * 2);
            format.Location = new Point(edge, DialogLayout.PlaceNote(formatLabel, formatNote, right) + gap);
            format.Width = items.Width;
            ok.Size = cancel.Size = buttonSize;
            cancel.Location = new Point(right - buttonSize.Width, format.Bottom + gap * 2);
            ok.Location = new Point(cancel.Left - gap - buttonSize.Width, cancel.Top);
            ClientSize = new Size(ClientSize.Width, cancel.Bottom + edge);
            ResumeLayout(false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && errorProvider != null)
                errorProvider.Dispose();
            base.Dispose(disposing);
        }

        private string FormatError()
        {
            return DialogLayout.FormatError(format.Text, Resources.Validation_FormatRequired);
        }

        private string ReadOptions(out List<string> options)
        {
            options = new List<string>();
            bool duplicate = false;
            foreach (string line in items.Lines)
            {
                string item = line.Trim();
                if (item.Length == 0) continue;
                if (options.Contains(item)) duplicate = true;
                else options.Add(item);
            }
            if (options.Count == 0) return Resources.Validation_SelectionOptionRequired;
            return duplicate ? Resources.Message_DuplicateSelectionOptions : "";
        }

        private void SaveSettings(object sender, EventArgs e)
        {
            string itemsError = ReadOptions(out var options);
            string formatError = FormatError();
            FieldValidation.SetError(errorProvider, items, itemsError);
            FieldValidation.SetError(errorProvider, format, formatError);
            if (itemsError.Length != 0 || formatError.Length != 0)
            {
                (itemsError.Length != 0 ? items : format).Select();
                return;
            }
            Settings = new DesktopSettings { Format = format.Text, Items = options };
            DialogResult = DialogResult.OK;
        }
    }
}
