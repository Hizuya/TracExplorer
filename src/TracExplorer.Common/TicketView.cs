#region GPL Licence
/**********************************************************************
 TracExplorer - Trac Integration for Visual Studio and TortoiseSvn
 Copyright (C) 2008 Mladen Mihajlovic
 http://tracexplorer.devjavu.com/
 
 This program is free software: you can redistribute it and/or modify
 it under the terms of the GNU General Public License as published by
 the Free Software Foundation, either version 3 of the License, or
 (at your option) any later version.
 
 This program is distributed in the hope that it will be useful,
 but WITHOUT ANY WARRANTY; without even the implied warranty of
 MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 GNU General Public License for more details.
 
 You should have received a copy of the GNU General Public License
 along with this program.  If not, see <http://www.gnu.org/licenses/>.
**********************************************************************/
#endregion

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TracExplorer.Common.Properties;

namespace TracExplorer.Common
{

    [ComVisible(true)]
    [DefaultEvent("TicketQueryUpdate")]
    public partial class TicketView : UserControl
    {
        #region Private Variables
        private SortableBindingList<Ticket> allTickets = new SortableBindingList<Ticket>();
        private SortableBindingList<Ticket> searchTickets = new SortableBindingList<Ticket>();
        private readonly Dictionary<int, string> selectionsByTicketId = new Dictionary<int, string>();
        private ITracConnect _tracConnect;
        private ServerDetails serverDetails;
        private AuthenticationAttempt ticketAttempt;
        private bool refreshFields;
        private TicketQueryDefinition ticketDefinition;
        private SortableBindingList<string> selectionItems;
        private object parentWindow;
        private ToolStripButton clearSearchButton;
        private ToolStripButton manageQueriesButton;
        private bool updatingQueries;
        private Label countLabel;
        private ToolTip countToolTip;
        private bool selectionSearchPending;
        private bool updatingToolbarWidths;
        #endregion

        public delegate void TicketQueryUpdateEvent(object sender, TicketQueryArgs e);
        public event TicketQueryUpdateEvent TicketQueryUpdate;

        #region ctor
        private readonly TracEnvironment environment;

        public TicketView() : this(TracEnvironment.Default) { }

        public TicketView(TracEnvironment environment)
        {
            this.environment = environment ?? throw new ArgumentNullException(nameof(environment));
            InitializeComponent();
            UpdateToolbarFont();
            FontChanged += delegate { UpdateToolbarFont(); };
            DoubleBuffered = true;
            InitializeColumnCustomization();
            toolStrip1.DpiChangedAfterParent += delegate { UpdateServerWidth(); };
            InitializeSearchControls();
            InitializeQueryManagement();
            UpdateActionIcons();
            HandleCreated += delegate { UpdateActionIcons(); };
            DpiChangedAfterParent += delegate { UpdateActionIcons(); };
            SystemColorsChanged += delegate { UpdateActionIcons(); };
            dataGridView1.CellValueChanged += dataGridView1_CellValueChanged;
            dataGridView1.CurrentCellDirtyStateChanged += dataGridView1_CurrentCellDirtyStateChanged;
            dataGridView1.CellFormatting += dataGridView1_CellFormatting;
            dataGridView1.CellToolTipTextNeeded += dataGridView1_CellToolTipTextNeeded;
            bgwTickets.WorkerReportsProgress = true;
            bgwTickets.ProgressChanged += bgwTickets_ProgressChanged;
        } 
        #endregion

        private void UpdateToolbarFont()
        {
            toolStrip1.Font = Font;
            cmbServer.Font = Font;
            cmbTicketQuery.Font = Font;
            searchTextBox.Font = Font;
        }

        #region Public Properties
        public ITracConnect TracConnect
        {
            get { return _tracConnect; }
            set { _tracConnect = value; }
        }

        public ServerDetails ServerDetails
        {
            get { return serverDetails; }
            set
            {
                if (value == null) { serverDetails = null; return; }
                var copy = new ServerDetails(value.Server) { RequiredAuthentication = value.RequiredAuthentication,
                    Username = value.Username, CertificateThumbprint = value.CertificateThumbprint, EncryptPassword = value.EncryptPassword == null ? null : (byte[])value.EncryptPassword.Clone() };
                foreach (TicketQueryDefinition query in value.TicketQueries)
                    copy.TicketQueries.Add(new TicketQueryDefinition(query.Name, query.Filter));
                serverDetails = copy;
            }
        }

        public TicketQueryDefinition TicketDefinition
        {
            get { return ticketDefinition; }
            set { ticketDefinition = value == null ? null : new TicketQueryDefinition(value.Name, value.Filter); }
        }

        public SortableBindingList<string> SelectionItems
        {
            get { return selectionItems; }
            set { selectionItems = value; }
        }

        public object ParentWindow
        {
            get { return parentWindow; }
            set { parentWindow = value; }
        }
        #endregion

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            RunQuery(true);
        }

        private void InitSelection()
        {
            if (SelectionItems != null)
            {
                colSelection.DataSource = SelectionItems;
                colSelection.Visible = true;
            }
        }

        private void InitTicketQueries()
        {
            if (ServerDetails == null) return;
            updatingQueries = true;
            try
            {
                cmbTicketQuery.Items.Clear();
                foreach (TicketQueryDefinition item in ServerDetails.TicketQueries)
                    cmbTicketQuery.Items.Add(item.Name);
                int index = TicketDefinition == null ? -1 : cmbTicketQuery.Items.IndexOf(TicketDefinition.Name);
                cmbTicketQuery.SelectedIndex = index >= 0 ? index : (cmbTicketQuery.Items.Count > 0 ? 0 : -1);
                cmbTicketQuery.ToolTipText = cmbTicketQuery.Text;
            }
            finally { updatingQueries = false; }
        }

        private void InitializeQueryManagement()
        {
            manageQueriesButton = new ToolStripButton { DisplayStyle = ToolStripItemDisplayStyle.Image,
                Image = LucideIcons.Get("list-filter", DeviceDpi), Text = TracExplorer.Common.CommonResources.GetString("Button_ManageQueries"), ToolTipText = TracExplorer.Common.CommonResources.GetString("ToolTip_ManageQueries") };
            manageQueriesButton.Click += ManageQueries_Click;
            toolStrip1.Items.Insert(toolStrip1.Items.IndexOf(cmbTicketQuery) + 1, manageQueriesButton);
            UpdateServerWidth();
        }

        private void UpdateActionIcons()
        {
            int dpi = DeviceDpi;
            int size = LucideIcons.DisplaySize(dpi);
            toolStrip1.ImageScalingSize = new System.Drawing.Size(size, size);
            btnRefresh.Image = LucideIcons.Get("refresh-cw", dpi);
            manageQueriesButton.Image = LucideIcons.Get("list-filter", dpi);
            clearSearchButton.Image = LucideIcons.Get("x", dpi);
            UpdateServerWidth();
        }

        private void ManageQueries_Click(object sender, EventArgs e)
        {
            try
            {
                CommonRoot latest = environment.Configuration.ReadLatest();
                ServerDetails server = latest.Servers.Find(x => x.Server == ServerDetails.Server);
                if (server == null)
                {
                    MessageBox.Show(this, TracExplorer.Common.CommonResources.GetString("Message_ServerMissingForQueryManagement"), "TracExplorer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                using (var dialog = new Form { Text = TracExplorer.Common.CommonResources.GetString("Title_ManageQueries"), Icon = TracExplorerIcon.Value, Font = Font, StartPosition = FormStartPosition.CenterParent,
                    MinimizeBox = false, MaximizeBox = false })
                using (var control = new TracExplorerControl(environment) { Dock = DockStyle.Fill, Font = Font, TracConnect = TracConnect })
                {
                    dialog.SuspendLayout();
                    dialog.ClientSize = new System.Drawing.Size(404, 361);
                    TicketQueryDefinition opened = null;
                    control.ShowTicketsRoot(server);
                    control.ManagedQueryOpen += delegate(object eventSender, TicketQueryArgs args)
                    {
                        opened = new TicketQueryDefinition(args.TicketQuery.Name, args.TicketQuery.Filter);
                        dialog.DialogResult = DialogResult.OK;
                        dialog.Close();
                    };
                    var close = new Button { Text = CommonResources.GetString("Button_Close"),
                        FlatStyle = FlatStyle.System, Margin = Padding.Empty };
                    var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true,
                        AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
                    EventHandler layoutFooter = delegate
                    {
                        int edge = DialogLayout.Scale(footer, 12);
                        footer.Padding = new Padding(0, edge, edge, edge);
                        close.Size = DialogLayout.ButtonSize(footer);
                    };
                    dialog.Load += layoutFooter;
                    footer.DpiChangedAfterParent += layoutFooter;
                    close.Click += delegate { dialog.Close(); };
                    footer.Controls.Add(close);
                    dialog.Controls.Add(control);
                    dialog.Controls.Add(footer);
                    dialog.CancelButton = close;
                    dialog.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
                    dialog.AutoScaleMode = AutoScaleMode.Dpi;
                    dialog.ResumeLayout(true);
                    DialogResult result = dialog.ShowDialog(this);
                    if (result == DialogResult.Abort || control.ServerMissing) return;
                    ServerDetails.TicketQueries = control.ManagedServer.TicketQueries;
                    InitTicketQueries();
                    if (opened != null)
                    {
                        TicketDefinition = opened;
                        InitTicketQueries();
                        if (TicketQueryUpdate != null) TicketQueryUpdate(this, new TicketQueryArgs(ServerDetails, TicketDefinition));
                        RunQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToManageQueries"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void RunQuery() { RunQuery(false); }

        private void RunQuery(bool refreshFields)
        {
            if (bgwTickets.IsBusy) return;
            this.refreshFields = refreshFields;
            try
            {
                var latest = environment.Configuration.ReadLatest().Servers.Find(x => x.Server == serverDetails.Server) ?? serverDetails;
                if (!environment.PrepareRequest(this, latest, out ticketAttempt)) return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToPrepareAuthentication"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            dataGridView1.EndEdit();
            InitTicketQueries();
            InitSelection();

            cmbServer.ToolTipText = cmbServer.Text = serverDetails.ToString();
            UpdateServerWidth();
            cmbTicketQuery.ToolTipText = cmbTicketQuery.Text;

            lblResults.Text = TracExplorer.Common.CommonResources.GetString("Status_Refreshing");
            cmbTicketQuery.Enabled = false;
            manageQueriesButton.Enabled = false;
            searchLabel.Enabled = false;
            searchTextBox.Enabled = false;
            clearSearchButton.Enabled = false;
            btnRefresh.Enabled = false;
            if (!bgwTickets.IsBusy) 
 	        {
                bgwTickets.RunWorkerAsync(refreshFields);
            }
        }

        private void toolStrip1_SizeChanged(object sender, EventArgs e)
        {
            UpdateServerWidth();
        }

        private void UpdateServerWidth()
        {
            if (updatingToolbarWidths) return;
            updatingToolbarWidths = true;
            try
            {
                int desiredServerWidth = TextRenderer.MeasureText(cmbServer.Text, cmbServer.Font).Width + 20;
                int minimumServerWidth = TextRenderer.MeasureText("MMMMMMMM", cmbServer.Font).Width;
                int maximumServerWidth = TextRenderer.MeasureText("MMMMMMMMMMMMMMMMMMMM", cmbServer.Font).Width;
                int minimumSearchWidth = (int)Math.Round(100.0 * toolStrip1.DeviceDpi / 96.0);
                int availableWidth = toolStrip1.ClientSize.Width - btnRefresh.Width - toolStripSeparator1.Width
                    - cmbTicketQuery.Width - (manageQueriesButton == null ? 0 : manageQueriesButton.Width) - searchLabel.Width - (clearSearchButton == null ? 0 : clearSearchButton.Width) - (int)Math.Ceiling(35.0 * toolStrip1.DeviceDpi / 96.0);
                int serverWidth = Math.Max(minimumServerWidth, Math.Min(Math.Min(desiredServerWidth, maximumServerWidth),
                    availableWidth - minimumSearchWidth));
                int searchWidth = Math.Max(minimumSearchWidth, availableWidth - serverWidth);
                toolStrip1.SuspendLayout();
                try
                {
                    if (cmbServer.Width != serverWidth) cmbServer.Width = serverWidth;
                    if (searchTextBox.Width != searchWidth) searchTextBox.Width = searchWidth;
                }
                finally { toolStrip1.ResumeLayout(true); }
            }
            finally { updatingToolbarWidths = false; }
        }

        public List<Ticket> SelectedTickets()
        {
            dataGridView1.EndEdit();
            List<Ticket> tickets = new List<Ticket>();
            foreach (Ticket ticket in allTickets)
                if (!string.IsNullOrEmpty(ticket.Selection)) tickets.Add(ticket);
            return tickets;
        }

        private void OpenInBrowser(int id)
        {
            try
            {
                if (TracConnect != null)
                {
                    TracConnect.OpenBrowser(ServerDetails.TicketUrl(id));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void bgwTickets_DoWork(object sender, DoWorkEventArgs e)
        {
            var server = ticketAttempt.Server;
            IReadOnlyList<TicketField> fields;
            try { fields = environment.LoadCustomFields(server, (bool)e.Argument); }
            catch (Exception) { fields = Array.Empty<TicketField>(); }

            var tickets = environment.Operations.QueryTickets(server, TicketDefinition,
                ((BackgroundWorker)sender).ReportProgress);
            e.Result = new TicketQueryResult(fields, tickets);
        }

        private sealed class TicketQueryResult
        {
            internal TicketQueryResult(IReadOnlyList<TicketField> fields, SortableBindingList<Ticket> tickets)
            {
                Fields = fields;
                Tickets = tickets;
            }

            internal IReadOnlyList<TicketField> Fields { get; }
            internal SortableBindingList<Ticket> Tickets { get; }
        }

        private void bgwTickets_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            lblResults.Text = e.ProgressPercentage == 0 ? TracExplorer.Common.CommonResources.GetString("Status_Searching") : TracExplorer.Common.CommonResources.GetString("Status_LoadingDetails");
        }
        private void bgwTickets_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                lblResults.Text = TracExplorer.Common.CommonResources.GetString("Status_RefreshFailed");
                try
                {
                    if (environment.UsesServerAuthentication && ticketAttempt != null &&
                        (ticketAttempt.Server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication ||
                         ticketAttempt.Server.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication))
                    {
                        if (ticketAttempt.OfferRetry(this, e.Error))
                        {
                            bgwTickets.RunWorkerAsync(refreshFields);
                            return;
                        }
                    }
                    else MessageBox.Show(this, e.Error.Message, TracExplorer.Common.CommonResources.GetString("Title_Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_Authentication"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else if (e.Result != null)
            {
                try
                {
                    if (ticketAttempt != null && ticketAttempt.Changed)
                    {
                        if (ticketAttempt.SaveAfterSuccess())
                        {
                            serverDetails.Username = ticketAttempt.Server.Username;
                            serverDetails.CertificateThumbprint = ticketAttempt.Server.CertificateThumbprint;
                            serverDetails.EncryptPassword = null;
                        }
                        else MessageBox.Show(this, TracExplorer.Common.CommonResources.GetString("Message_ServerSettingsChanged"),
                            TracExplorer.Common.CommonResources.GetString("Title_Authentication"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToSaveAuthentication"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                dataGridView1.EndEdit();
                var result = (TicketQueryResult)e.Result;
                SetCustomColumns(result.Fields);
                ReplaceTickets(new TicketBindingList(result.Tickets, customProperties));
                ApplySearch();
                lblResults.Text = "";
            }
            else
            {
                lblResults.Text = TracExplorer.Common.CommonResources.GetString("Status_RefreshFailed");
            }

            cmbTicketQuery.Enabled = true;
            manageQueriesButton.Enabled = true;
            searchLabel.Enabled = true;
            searchTextBox.Enabled = true;
            clearSearchButton.Enabled = true;
            btnRefresh.Enabled = true;
        }

        private void ReplaceTickets(SortableBindingList<Ticket> tickets)
        {
            RememberSelections();
            allTickets = tickets;
            foreach (Ticket ticket in allTickets)
            {
                ticket.Icon = string.IsNullOrEmpty(ticket.Resolution) ? Resources.newticket : Resources.closedticket;
                string selection;
                if (selectionsByTicketId.TryGetValue(ticket.Id, out selection))
                    ticket.Selection = selection;
            }
        }

        private void RememberSelections()
        {
            if (SelectionItems == null) return;
            foreach (Ticket ticket in allTickets)
            {
                if (string.IsNullOrEmpty(ticket.Selection))
                    selectionsByTicketId.Remove(ticket.Id);
                else
                    selectionsByTicketId[ticket.Id] = ticket.Selection;
            }
        }

        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex >= 0 && dataGridView1.Columns[e.ColumnIndex].Tag is TicketField field)
            {
                e.Value = field.DisplayValue(e.Value);
                e.FormattingApplied = true;
                return;
            }

            if (e.RowIndex < 0 || e.ColumnIndex != colDescription.Index || !(e.Value is string))
                return;

            string text = (string)e.Value;
            e.Value = text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            e.FormattingApplied = true;
        }

        private void dataGridView1_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colDescription.Index)
                return;

            string text = dataGridView1.Rows[e.RowIndex].Cells[e.ColumnIndex].Value as string;
            if (text != null)
                e.ToolTipText = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
        }

        private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex != -1)
            {
                Ticket ticket = (Ticket)dataGridView1.Rows[e.RowIndex].DataBoundItem;
                OpenInBrowser(ticket.Id);
            }
        }

        private void cmbTicketQuery_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (updatingQueries || serverDetails == null || cmbTicketQuery.SelectedItem == null) return;
            TicketQueryDefinition selected = serverDetails.TicketQueries.Find(x => x.Name == cmbTicketQuery.SelectedItem.ToString());
            if (selected == null) return;
            TicketDefinition = selected;
            if (TicketQueryUpdate != null) TicketQueryUpdate(this, new TicketQueryArgs(ServerDetails, TicketDefinition));
            RunQuery();
        }

        private void InitializeSearchControls()
        {
            string searchHint = TracExplorer.Common.CommonResources.GetString("ToolTip_SearchHelp");
            searchTextBox.AutoSize = false;
            searchTextBox.ToolTipText = searchHint;
            searchLabel.ToolTipText = searchHint;
            clearSearchButton = new ToolStripButton { DisplayStyle = ToolStripItemDisplayStyle.Image, AccessibleName = TracExplorer.Common.CommonResources.GetString("Button_ClearSearch") };
            clearSearchButton.Alignment = ToolStripItemAlignment.Right;
            clearSearchButton.ToolTipText = TracExplorer.Common.CommonResources.GetString("Button_ClearSearch");
            clearSearchButton.Click += delegate { searchTextBox.Clear(); searchTextBox.Focus(); };
            toolStrip1.Items.Insert(toolStrip1.Items.IndexOf(searchTextBox), clearSearchButton);

            countLabel = new Label { AutoSize = true, Dock = DockStyle.Right, TextAlign = System.Drawing.ContentAlignment.MiddleRight,
                BackColor = panel3.BackColor, Padding = new Padding(16, 3, 4, 3) };
            panel3.Controls.Add(countLabel);
            countLabel.BringToFront();
            lblResults.AutoSize = false;
            lblResults.Dock = DockStyle.Fill;
            lblResults.AutoEllipsis = true;
            lblResults.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            lblResults.Padding = new Padding(4, 3, 0, 3);
            lblResults.Text = "";
            lblResults.FontChanged += delegate { UpdateStatusHeight(); };
            lblResults.TextChanged += delegate { UpdateStatusHeight(); };
            countLabel.FontChanged += delegate { UpdateStatusHeight(); };
            DpiChangedAfterParent += delegate { UpdateStatusHeight(); };
            UpdateStatusHeight();
            countToolTip = new ToolTip();
            countToolTip.SetToolTip(countLabel, TracExplorer.Common.CommonResources.GetString("ToolTip_TicketCounts"));
            UpdateCounts();
            UpdateServerWidth();
        }

        private void searchTextBox_TextChanged(object sender, EventArgs e)
        {
            ApplySearch();
        }

        private void ApplySearch()
        {
            string searchText = searchTextBox.Text;
            if (searchText.Length == 0)
            {
                BindTickets(allTickets);
            }
            else
            {
                bool idSearch = searchText.Length > 1 && searchText[0] == '#';
                for (int i = 1; idSearch && i < searchText.Length; i++)
                    idSearch = searchText[i] >= '0' && searchText[i] <= '9';
                int id = 0;
                bool validId = idSearch && int.TryParse(searchText.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out id);
                var properties = TypeDescriptor.GetProperties(typeof(Ticket));
                var textProperties = new List<PropertyDescriptor>();
                foreach (DataGridViewColumn column in dataGridView1.Columns)
                {
                    PropertyDescriptor property = properties.Find(column.DataPropertyName, false);
                    if (property != null && property.PropertyType == typeof(string)) textProperties.Add(property);
                }
                var matches = new TicketBindingList(Array.Empty<Ticket>(), customProperties);
                foreach (Ticket ticket in allTickets)
                {
                    bool match = idSearch && validId && ticket.Id == id;
                    if (!idSearch)
                        foreach (PropertyDescriptor property in textProperties)
                        {
                            string value = property.GetValue(ticket) as string;
                            if (value != null && value.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                match = true;
                                break;
                            }
                        }
                    if (!idSearch && !match)
                        foreach (var property in customProperties)
                        {
                            string value = property.Field.DisplayValue(property.GetValue(ticket));
                            if (value.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            match = true;
                            break;
                        }
                    if (match) matches.Add(ticket);
                }
                searchTickets = matches;
                BindTickets(searchTickets);
            }
            UpdateCounts();
        }

        private void UpdateStatusHeight()
        {
            int messageHeight = TextRenderer.MeasureText(lblResults.Text, lblResults.Font,
                System.Drawing.Size.Empty, TextFormatFlags.SingleLine).Height + lblResults.Padding.Vertical;
            panel3.Height = Math.Max(messageHeight, countLabel.PreferredHeight);
        }

        private void UpdateCounts()
        {
            if (countLabel == null) return;
            var displayed = dataGridView1.DataSource as SortableBindingList<Ticket>;
            int selected = 0;
            if (SelectionItems != null)
                foreach (Ticket ticket in allTickets)
                    if (!string.IsNullOrEmpty(ticket.Selection)) selected++;
            string tickets = string.Format(TracExplorer.Common.CommonResources.GetString("Status_TicketCount"), displayed == null ? 0 : displayed.Count, allTickets.Count);
            countLabel.Text = selected > 0 ? string.Format(TracExplorer.Common.CommonResources.GetString("Status_SelectedCount"), selected, tickets) : tickets;
            UpdateStatusHeight();
        }

        private void dataGridView1_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (dataGridView1.IsCurrentCellDirty && dataGridView1.CurrentCell != null &&
                dataGridView1.CurrentCell.OwningColumn == colSelection)
                dataGridView1.CommitEdit(DataGridViewDataErrorContexts.Commit);
        }

        private bool MatchesCurrentSearch(Ticket ticket)
        {
            string search = searchTextBox.Text;
            if (search.Length == 0) return true;
            bool idSearch = search.Length > 1 && search[0] == '#';
            for (int i = 1; idSearch && i < search.Length; i++)
                idSearch = search[i] >= '0' && search[i] <= '9';
            if (idSearch)
            {
                int id;
                return int.TryParse(search.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out id) && ticket.Id == id;
            }
            var properties = TypeDescriptor.GetProperties(typeof(Ticket));
            foreach (DataGridViewColumn column in dataGridView1.Columns)
            {
                PropertyDescriptor property = properties.Find(column.DataPropertyName, false);
                if (property == null || property.PropertyType != typeof(string)) continue;
                string value = property.GetValue(ticket) as string;
                if (value != null && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private void dataGridView1_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colSelection.Index || rebindingTickets) return;
            UpdateCounts();
            var ticket = dataGridView1.Rows[e.RowIndex].DataBoundItem as Ticket;
            if (ticket == null || MatchesCurrentSearch(ticket) || selectionSearchPending || !IsHandleCreated) return;
            selectionSearchPending = true;
            BeginInvoke((MethodInvoker)delegate
            {
                selectionSearchPending = false;
                if (IsDisposed || Disposing || bgwTickets.IsBusy || MatchesCurrentSearch(ticket)) return;
                if (dataGridView1.DataSource != searchTickets || !searchTickets.Contains(ticket)) return;
                dataGridView1.EndEdit();
                dataGridView1.CurrentCell = null;
                ApplySearch();
            });
        }

    }

    internal sealed class TicketColumnGrid : DataGridView
    {
        private bool restoreColumnOrdering;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            DataGridView.HitTestInfo hit = HitTest(e.X, e.Y);
            if (e.Button == MouseButtons.Left && hit.Type == DataGridViewHitTestType.ColumnHeader &&
                hit.ColumnIndex >= 0 && Columns[hit.ColumnIndex].Frozen && AllowUserToOrderColumns)
            {
                restoreColumnOrdering = true;
                AllowUserToOrderColumns = false;
            }
            try { base.OnMouseDown(e); }
            catch
            {
                RestoreColumnOrdering();
                throw;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            try { base.OnMouseUp(e); }
            finally { RestoreColumnOrdering(); }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) RestoreColumnOrdering();
        }

        private void RestoreColumnOrdering()
        {
            if (!restoreColumnOrdering) return;
            restoreColumnOrdering = false;
            AllowUserToOrderColumns = true;
        }
    }

}
