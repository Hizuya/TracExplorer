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
using System.Runtime.InteropServices;
using System.Web;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    [ComVisible(true)]
    [DefaultEvent("TicketQueryClick")]
    public partial class TracExplorerControl : UserControl
    {
        #region Node Types
        private abstract class TracNode : TreeNode
        {
            private ServerDetails serverDetails;

            public TracNode() : base()
            { }

            public TracNode(string text) : base(text)
            { }

            public TracNode(string text, TreeNode[] children) : base(text, children)
            { }

            public TracNode(string text, int imageIndex, int selectedImageIndex) : base(text, imageIndex, selectedImageIndex)
            { }

            public TracNode(string text, int imageIndex, int selectedImageIndex, TreeNode[] children) : base(text, imageIndex, selectedImageIndex, children)
            { }

            public ServerDetails ServerDetails
            {
                get { return this.serverDetails; }
                set { this.serverDetails = value; }
            }

            protected void ClearChildren()
            {
                SelectParentBeforeClearing(this);
                Nodes.Clear();
            }

            public virtual void Refresh()
            { }
        }

        private class ServerNode : TracNode
        {
            private WikiPagesNode nodeWikiPages;
            private TicketsNode nodeTickets;
            private AttributesNode nodeAttributes;
            private bool detailsLoaded;
            private readonly TracExplorerControl owner;
            private AuthenticationAttempt attempt;
            private bool handlingFailure;
            private Action retryRequests;

            public ServerNode(ServerDetails serverDetails, TracExplorerControl owner) : base(serverDetails.Server, 1, 1)
            {
                this.ServerDetails = serverDetails;
                this.owner = owner;

                try
                {
                    nodeWikiPages = new WikiPagesNode(serverDetails, this);
                    nodeTickets = new TicketsNode(serverDetails);
                    nodeAttributes = new AttributesNode(serverDetails, this);

                    this.Nodes.Add(nodeWikiPages);
                    this.Nodes.Add(nodeTickets);
                    this.Nodes.Add(nodeAttributes);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message);
                }
            }

            public bool DetailsLoaded 
            {
              get { return detailsLoaded; }
              set { detailsLoaded = value; }
            }

            public override void Refresh()
            {
                try { RefreshQueries(); }
                catch (Exception ex) { MessageBox.Show(owner, ex.Message); return; }
                StartRequests(current =>
                {
                    nodeWikiPages.Start(current);
                    nodeAttributes.Start(current);
                }, true);
            }

            public void RefreshQueries()
            {
                nodeTickets.LoadQueries(ReadLatest());
            }

            public void RefreshWikiPages() { StartRequests(nodeWikiPages.Start); }
            public void RefreshAttributes() { StartRequests(nodeAttributes.Start); }

            private ServerDetails ReadLatest()
            {
                return owner.environment.Configuration.ReadLatest().Servers.Find(x => x.Server == ServerDetails.Server);
            }

            private void StartRequests(Action<AuthenticationAttempt> start, bool loadDetails = false)
            {
                try
                {
                    var latest = ReadLatest();
                    if (latest == null || !owner.environment.PrepareRequest(owner, latest, out var next))
                    {
                        DetailsLoaded = false;
                        return;
                    }
                    attempt = next;
                    retryRequests = () => start(next);
                    retryRequests();
                    if (loadDetails) DetailsLoaded = true;
                }
                catch (Exception ex)
                {
                    DetailsLoaded = false;
                    MessageBox.Show(owner, ex.Message, CommonResources.GetString("Title_UnableToPrepareAuthentication"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            internal ITracOperations Operations { get { return owner.environment.Operations; } }

            internal IReadOnlyList<TicketField> LoadCustomFields(ServerDetails server)
            {
                return owner.environment.LoadCustomFields(server, true);
            }

            internal void RequestSucceeded(AuthenticationAttempt completed)
            {
                try
                {
                    if (TreeView != null && completed.Changed && !completed.SaveAfterSuccess())
                    {
                        completed.Changed = false;
                        MessageBox.Show(owner, TracExplorer.Common.CommonResources.GetString("Message_ServerSettingsChanged"),
                            TracExplorer.Common.CommonResources.GetString("Title_Authentication"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                catch (Exception ex) { MessageBox.Show(owner, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToSaveAuthentication"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }

            internal void RequestFailed(AuthenticationAttempt failed, Exception error)
            {
                if (TreeView == null || handlingFailure || failed != attempt) return;
                handlingFailure = true;
                try
                {
                    if (owner.environment.UsesServerAuthentication && attempt.OfferRetry(owner, error))
                    {
                        retryRequests();
                    }
                    else DetailsLoaded = false;
                }
                catch (Exception ex)
                {
                    DetailsLoaded = false;
                    MessageBox.Show(owner, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_Authentication"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { handlingFailure = false; }
            }
        }

        private class WikiPagesNode : TracNode
        {
            private BackgroundWorker bgWorker = new BackgroundWorker();
            private readonly ServerNode owner;
            private AuthenticationAttempt running, queued;

            public WikiPagesNode(ServerDetails serverDetails, ServerNode owner)
            {
                this.owner = owner;
                bgWorker.DoWork += bgWorker_DoWork;
                bgWorker.RunWorkerCompleted += bgWorker_RunWorkerCompleted;
                this.Text = Properties.Resources.Label_WikiPages;
                this.ImageIndex = this.SelectedImageIndex = 2;
                this.ServerDetails = serverDetails;
            }

            public void Start(AuthenticationAttempt attempt)
            {
                if (bgWorker.IsBusy) { queued = attempt; return; }
                running = attempt;
                this.Text = string.Format("{0} ({1})", Properties.Resources.Label_WikiPages, Properties.Resources.Status_Loading);
                bgWorker.RunWorkerAsync(AuthenticationAttempt.Copy(attempt.Server));
            }

            void bgWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
            {
                if (queued != null) { var next = queued; queued = null; Start(next); return; }
                ClearChildren();
                if (e.Result is Exception) owner.RequestFailed(running, (Exception)e.Result);
                else owner.RequestSucceeded(running);

                if ( e.Result is List<string> )
                {
                    List<string> wikiPages = (List<string>)e.Result;
                    foreach (string wikiPage in wikiPages)
                    {
                        this.Nodes.Add(new WikiPageNode(wikiPage));
                    }

                    this.Text = string.Format("{0} ({1})", Properties.Resources.Label_WikiPages, wikiPages.Count.ToString());
                }

                if (e.Result is Exception)
                {
                    Exception ex = (Exception)e.Result;
                    this.Text = string.Format("{0} ({1})", Properties.Resources.Label_WikiPages, ex.Message);
                }
            }

            void bgWorker_DoWork(object sender, DoWorkEventArgs e)
            {
                try
                {
                    string[] pages = owner.Operations.GetWikiPages((ServerDetails)e.Argument);
                    List<string> wikiPages = new List<string>(pages);
                    wikiPages.Sort();
                    e.Result = wikiPages;
                }
                catch (Exception ex)
                {
                    e.Result = ex;
                }
            }
        }

        private class WikiPageNode : TracNode
        {
            public WikiPageNode(string wikiPage) : base(wikiPage, 3, 3)
            { }
        }

        private class TicketsNode : TracNode
        {
            public TicketsNode(ServerDetails serverDetails)
            {
                this.Text = Properties.Resources.Label_Tickets;
                this.ImageIndex = this.SelectedImageIndex = 2;
                this.ServerDetails = serverDetails;

                this.Refresh();
            }

            public override void Refresh()
            {
                LoadQueries(ServerDetails);
            }

            public void LoadQueries(ServerDetails latest)
            {
                ClearChildren();
                if (latest == null) return;
                ServerDetails = latest;
                foreach (TicketQueryDefinition ticketQuery in latest.TicketQueries)
                {
                    TicketNode node = new TicketNode(ServerDetails, ticketQuery);
                    this.Nodes.Add(node);
                }
            }
        }

        private class TicketNode : TracNode
        {
            public TicketNode(ServerDetails serverDetails, TicketQueryDefinition ticketQueryDefinition)
            {
                this.Text = ticketQueryDefinition.Name;
                this.ImageIndex = this.SelectedImageIndex = 3;

                this.ServerDetails = serverDetails;
                this.TicketDefinition = ticketQueryDefinition;
            }

            private TicketQueryDefinition ticketDefinition;

            public TicketQueryDefinition TicketDefinition
            {
                get { return this.ticketDefinition; }
                set { this.ticketDefinition = value; }
            }

            public override void Refresh()
            {
                this.Text = this.TicketDefinition.Name;
            }
        }

        private class AttributesNode : TracNode
        {
            private BackgroundWorker bgWorker = new BackgroundWorker();
            private readonly ServerNode owner;
            private AuthenticationAttempt running, queued;

            public AttributesNode(ServerDetails serverDetails, ServerNode owner)
            {
                this.owner = owner;
                bgWorker.DoWork += bgWorker_DoWork;
                bgWorker.RunWorkerCompleted += bgWorker_RunWorkerCompleted;
                this.Text = Properties.Resources.Label_Attributes;
                this.ImageIndex = this.SelectedImageIndex = 2;
                this.ServerDetails = serverDetails;
            }

            public void Start(AuthenticationAttempt attempt)
            {
                if (bgWorker.IsBusy) { queued = attempt; return; }
                running = attempt;
                this.Text = string.Format("{0} ({1})", Properties.Resources.Label_Attributes, Properties.Resources.Status_Loading);
                bgWorker.RunWorkerAsync(AuthenticationAttempt.Copy(attempt.Server));
            }

            void bgWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
            {
                if (queued != null) { var next = queued; queued = null; Start(next); return; }
                if (e.Result is Exception)
                {
                    Exception ex = (Exception)e.Result;
                    owner.RequestFailed(running, ex);
                    this.Text = string.Format("{0} ({1})", Properties.Resources.Label_Attributes, ex.Message);
                    return;
                }

                if (e.Result is AttributesResult result)
                {
                    owner.RequestSucceeded(running);
                    ClearChildren();
                    this.Text = Properties.Resources.Label_Attributes;

                    var results = result.Standard;
                    AddAttributes(results["component"], "nodeComponents", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Component"));
                    AddAttributes(results["milestone"], "nodeMilestones", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Milestone"));
                    AddAttributes(results["severity"], "nodeSeverities", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Severity"));
                    AddAttributes(results["type"], "nodeTicketTypes", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Type"));
                    AddAttributes(results["priority"], "nodePriorities", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Priority"));
                    AddAttributes(results["status"], "nodeStatuses", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Status"));
                    AddAttributes(results["resolution"], "nodeResolutions", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Resolution"));
                    AddAttributes(results["version"], "nodeVersions", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Version"));
                    foreach (TicketField field in result.Custom)
                        if (field.IsChoice)
                            AddAttributes(field.Options, field.Name, field.Label);
                }
            }

            private sealed class AttributesResult
            {
                public IReadOnlyDictionary<string, string[]> Standard;
                public IReadOnlyList<TicketField> Custom;
            }

            private void AddAttributes(IReadOnlyList<string> values, string nodeName, string nodeText)
            {
                if (values.Count > 0)
                {
                    List<string> items = new List<string>(values);
                    items.Sort();

                    TreeNode node = this.Nodes.Add(nodeName, string.Format("{0} ({1})", nodeText, items.Count), 2, 2);

                    foreach (string item in items)
                    {
                        node.Nodes.Add(item, item, 3, 3);
                    }
                }
                else
                    this.Nodes.Add(nodeName, nodeText + " (0)", 2, 2);
            }

            void bgWorker_DoWork(object sender, DoWorkEventArgs e)
            {
                try
                {
                    var server = (ServerDetails)e.Argument;
                    var standard = owner.Operations.GetTicketAttributes(server);
                    IReadOnlyList<TicketField> custom;
                    try { custom = owner.LoadCustomFields(server); }
                    catch (Exception) { custom = Array.Empty<TicketField>(); }
                    e.Result = new AttributesResult { Standard = standard, Custom = custom };
                }
                catch (Exception ex)
                {
                    e.Result = ex;
                }
            }
        }
        
        #endregion

        #region Private Variables
        private Dictionary<Type, TreeNodeMouseClickEventHandler> doubleClickHandlers = new Dictionary<Type, TreeNodeMouseClickEventHandler>();
        private ITracConnect _tracConnect;
        private bool ticketsRootMode;
        private readonly ContextMenuStrip ctmWikiPages;
        private readonly ContextMenuStrip ctmAttributes;
        private string ticketsServerName;
        public bool ServerMissing { get; private set; }
        public ServerDetails ManagedServer { get; private set; }
        public event EventHandler<TicketQueryArgs> ManagedQueryOpen;

        public void ShowTicketsRoot(ServerDetails server)
        {
            ticketsRootMode = true;
            ticketsServerName = server.Server;
            ManagedServer = server;
            toolStrip1.Visible = false;
            treeTrac.Nodes.Clear();
            var root = new TicketsNode(server);
            treeTrac.Nodes.Add(root);
            root.Expand();
        }

        private void RefreshServers(CommonRoot root)
        {
            TreeNode servers = treeTrac.Nodes["nodeServers"];
            if (servers == null) return;
            SelectParentBeforeClearing(servers);
            servers.Nodes.Clear();
            foreach (ServerDetails server in root.Servers) servers.Nodes.Add(new ServerNode(server, this));
            servers.Expand();
            NotifySelectionChanged();
        }

        private void ApplyQueryChange(ServerDetails server, string oldName, TicketQueryDefinition query)
        {
            try
            {
                bool found;
                CommonRoot root = environment.Configuration.ChangeQuery(server.Server, oldName, query, out found);
                if (!found)
                {
                    MessageBox.Show(this, TracExplorer.Common.CommonResources.GetString("Message_ServerMissingForQuerySave"), "TracExplorer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    if (ticketsRootMode)
                    {
                        ServerMissing = true;
                        Form form = FindForm();
                        if (form != null) { form.DialogResult = DialogResult.Abort; form.Close(); }
                    }
                    else RefreshServers(root);
                    return;
                }
                if (ticketsRootMode)
                    ShowTicketsRoot(root.Servers.Find(x => x.Server == ticketsServerName));
                else RefreshServers(root);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToSaveQuery"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenTicketQuery(TicketNode node)
        {
            if (ticketsRootMode)
            {
                if (ManagedQueryOpen != null) ManagedQueryOpen(this, new TicketQueryArgs(node.ServerDetails, node.TicketDefinition));
            }
            else TracConnect.CreateTicketWindow(node.ServerDetails, node.TicketDefinition, null);
        }
        #endregion

        public delegate void TicketQueryClickEvent(object sender, TicketQueryArgs e);
        public event TicketQueryClickEvent TicketQueryClick;

        public event EventHandler SelectionChanged;

        public TicketQueryArgs SelectedTicketQuery
        {
            get
            {
                var node = treeTrac.SelectedNode as TicketNode;
                return node == null ? null : new TicketQueryArgs(node.ServerDetails, node.TicketDefinition);
            }
        }


        #region ctor
        private readonly TracEnvironment environment;

        public TracExplorerControl() : this(TracEnvironment.Default) { }

        public TracExplorerControl(TracEnvironment environment)
        {
            this.environment = environment ?? throw new ArgumentNullException(nameof(environment));
            InitializeComponent();
            treeTrac.AfterSelect += delegate { NotifySelectionChanged(); };
            AddRefreshMenuItem(ctmServers);
            AddRefreshMenuItem(ctmTickets);
            ctmServer.Items.Insert(1, new ToolStripSeparator());
            ctmWikiPages = new ContextMenuStrip(components);
            ctmAttributes = new ContextMenuStrip(components);
            AddRefreshMenuItem(ctmWikiPages);
            AddRefreshMenuItem(ctmAttributes);
            UpdateActionIcons();
            HandleCreated += delegate { UpdateActionIcons(); };
            DpiChangedAfterParent += delegate { UpdateActionIcons(); };
            SystemColorsChanged += delegate { UpdateActionIcons(); };
            toolStrip1.Font = Font;
            FontChanged += delegate { toolStrip1.Font = Font; };

            // Set handlers
            doubleClickHandlers.Add(typeof(WikiPageNode), WikiPageDoubleClick);
            doubleClickHandlers.Add(typeof(TicketNode), TicketDoubleClick);

            CommonRoot servers = environment.Configuration.ReadLatest();

            treeTrac.BeginUpdate();

            foreach (ServerDetails server in servers.Servers)
            {
                ServerNode nodeServer = new ServerNode(server, this);
                treeTrac.Nodes["nodeServers"].Nodes.Add(nodeServer);
            }

            treeTrac.Nodes["nodeServers"].Expand();

            treeTrac.EndUpdate();

            // captions
            btnServerDelete.Text = Properties.Resources.Menu_Delete;
            btnNewServer.Text = Properties.Resources.Menu_NewServer;
            btnNewTracServer.Text = btnNewTracServer.ToolTipText = CommonResources.GetString("Button_AddNewTracServer");
            btnServerRefresh.Text = btnServerRefresh.ToolTipText = Properties.Resources.Menu_Refresh;
        }
        #endregion

        private void UpdateActionIcons()
        {
            int dpi = DeviceDpi;
            int size = LucideIcons.DisplaySize(dpi);
            var imageSize = new System.Drawing.Size(size, size);
            toolStrip1.ImageScalingSize = imageSize;
            var refreshIcon = LucideIcons.Get("refresh-cw", dpi);
            foreach (var menu in new[] { ctmServers, ctmServer, ctmWikiPages, ctmTickets, ctmAttributes })
            {
                menu.ImageScalingSize = imageSize;
                menu.Items[0].Image = refreshIcon;
            }
            ctmTicket.ImageScalingSize = imageSize;
            btnNewServer.Image = btnNewTracServer.Image = LucideIcons.Get("server-plus", dpi);
            btnServerDelete.Image = btnDelQuery.Image = LucideIcons.Get("trash-2", dpi);
            btnRefreshTree.Image = refreshIcon;
            editToolStripMenuItem.Image = editToolStripMenuItem1.Image = LucideIcons.Get("pencil", dpi);
            btnQueryOpen.Image = LucideIcons.Get("list", dpi);
            btnAddTicketQuery.Image = btnNewTicketQuery.Image = LucideIcons.Get("list-plus", dpi);
        }

        #region Public Properties
        public void AddToolbarItems(params ToolStripItem[] items)
        {
            toolStrip1.Items.AddRange(items);
        }

        public ITracConnect TracConnect 
        {
            get { return _tracConnect; }
            set { _tracConnect = value; }
        }
        #endregion

        #region Event Handlers
        private void btnNewTracServer_Click(object sender, EventArgs e)
        {
            AddNewServerForm form = new AddNewServerForm(environment, null);
            if (form.ShowDialog() == DialogResult.OK)
            {
                try { RefreshServers(environment.Configuration.ReadLatest()); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
                
            }
        }

        private void treeView1_NodeMouseDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (doubleClickHandlers.ContainsKey(e.Node.GetType()))
                doubleClickHandlers[e.Node.GetType()](sender, e);
        }

        private void treeView1_AfterExpand(object sender, TreeViewEventArgs e)
        {
            if (e.Node is ServerNode)
            {
                ServerNode nodeServer = (ServerNode)e.Node;
                if (!nodeServer.DetailsLoaded)
                    nodeServer.Refresh();
            }
        }

        private void treeTrac_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                treeTrac.SelectedNode = e.Node;

                if (e.Node is ServerNode)
                {
                    ctmServer.Show(treeTrac, e.X, e.Y);
                    return;
                }

                if (e.Node is WikiPagesNode)
                {
                    ctmWikiPages.Show(treeTrac, e.X, e.Y);
                    return;
                }

                if (e.Node is AttributesNode)
                {
                    ctmAttributes.Show(treeTrac, e.X, e.Y);
                    return;
                }

                if (e.Node is TicketsNode)
                {
                    ctmTickets.Show(treeTrac, e.X, e.Y);
                    return;
                }

                if (e.Node is TicketNode)
                {
                    ctmTicket.Show(treeTrac, e.X, e.Y);
                    return;
                }
            }
            else if (e.Button == MouseButtons.Left)
            {
                if (e.Node is TicketNode)
                {
                    TicketNode ticketNode = e.Node as TicketNode;
                    if (TicketQueryClick != null)
                    {
                        TicketQueryClick(this, new TicketQueryArgs(ticketNode.ServerDetails, ticketNode.TicketDefinition));
                    }
                    return;
                }
            }

        }

        private void btnDelTracServer_Click(object sender, EventArgs e)
        {
            ServerNode node = treeTrac.SelectedNode as ServerNode;

            if (MessageBox.Show(string.Format(Properties.Resources.Confirm_DeleteTracServer, node.ServerDetails.Server), Properties.Resources.Title_ConfirmDelete, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try { RefreshServers(environment.Configuration.DeleteServer(node.ServerDetails.Server)); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToRemoveServer"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void AddRefreshMenuItem(ContextMenuStrip menu)
        {
            if (menu.Items.Count > 0) menu.Items.Insert(0, new ToolStripSeparator());
            menu.Items.Insert(0, new ToolStripMenuItem(Properties.Resources.Menu_Refresh, null, btnServerRefresh_Click));
        }

        private void NotifySelectionChanged()
        {
            btnAddTicketQuery.Enabled = FindServer(treeTrac.SelectedNode) != null;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private static void SelectParentBeforeClearing(TreeNode parent)
        {
            var tree = parent.TreeView;
            for (var node = tree?.SelectedNode?.Parent; node != null; node = node.Parent)
            {
                if (node != parent) continue;
                tree.SelectedNode = parent;
                return;
            }
        }

        private static ServerNode FindServer(TreeNode node)
        {
            for (; node != null; node = node.Parent)
                if (node is ServerNode server) return server;
            return null;
        }

        private void btnServerRefresh_Click(object sender, EventArgs e)
        {
            try
            {
                TreeNode selected = treeTrac.SelectedNode;
                if (ticketsRootMode)
                {
                    var latest = environment.Configuration.ReadLatest().Servers.Find(x => x.Server == ticketsServerName);
                    var root = (TicketsNode)treeTrac.Nodes[0];
                    root.LoadQueries(latest);
                    ManagedServer = latest;
                    ServerMissing = latest == null;
                    return;
                }

                ServerNode server = FindServer(selected);
                if (server == null)
                {
                    var latest = environment.Configuration.ReadLatest();
                    environment.ClearCustomFields();
                    RefreshServers(latest);
                    return;
                }

                TreeNode section = selected;
                while (section != server && section.Parent != server) section = section.Parent;
                switch (section)
                {
                    case TicketsNode _: server.RefreshQueries(); break;
                    case WikiPagesNode _: server.RefreshWikiPages(); break;
                    case AttributesNode _: server.RefreshAttributes(); break;
                    default: server.Refresh(); break;
                }
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private void btnNewTicketQuery_Click(object sender, EventArgs e)
        {
            ServerDetails server = FindServer(treeTrac.SelectedNode)?.ServerDetails;
            if (ticketsRootMode) server = ManagedServer;
            if (server == null) return;

            using (var form = new AddNewTicketQueryForm(this._tracConnect))
            {
                if (form.ShowDialog() == DialogResult.OK)
                    ApplyQueryChange(server, null, form.TicketDefinition);
            }
        }


        private void btnDelQuery_Click(object sender, EventArgs e)
        {
            TicketNode node = treeTrac.SelectedNode as TicketNode;
            ApplyQueryChange(node.ServerDetails, node.TicketDefinition.Name, null);
        }

        private void btnQueryOpen_Click(object sender, EventArgs e)
        {
            try
            {
                TicketNode node = treeTrac.SelectedNode as TicketNode;
                OpenTicketQuery(node);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message);
            }
        }
        #endregion

        #region Double Click Handlers
        private void WikiPageDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            try
            {
                WikiPageNode wikiPageNode = e.Node as WikiPageNode;
                ServerNode serverNode = e.Node.Parent.Parent as ServerNode;

                string UrlEncoded = HttpUtility.UrlPathEncode(wikiPageNode.Text);
                TracConnect.OpenBrowser(serverNode.ServerDetails.WikiPageUrl(UrlEncoded));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void TicketDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            try
            {
                TicketNode ticketNode = e.Node as TicketNode;
                OpenTicketQuery(ticketNode);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        #endregion


        private void mnuQueryEdit_Click(object sender, EventArgs e)
        {
            TicketNode node = treeTrac.SelectedNode as TicketNode;

            string oldName = node.TicketDefinition.Name;
            var copy = new TicketQueryDefinition(node.TicketDefinition.Name, node.TicketDefinition.Filter);
            AddNewTicketQueryForm form = new AddNewTicketQueryForm(this._tracConnect, copy);

            if (form.ShowDialog() == DialogResult.OK)
            {
                ApplyQueryChange(node.ServerDetails, oldName, form.TicketDefinition);
            }
        }

        private void mnuServerEdit_Click(object sender, EventArgs e)
        {
            ServerNode node = treeTrac.SelectedNode as ServerNode;

            AddNewServerForm form = new AddNewServerForm(environment, node.ServerDetails);
            if (form.ShowDialog() == DialogResult.OK)
            {
                try { RefreshServers(environment.Configuration.ReadLatest()); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            }
        }
    }
}
