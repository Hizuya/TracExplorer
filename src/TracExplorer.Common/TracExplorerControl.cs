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
                try
                {
                    var latest = CommonRoot.ReadLatest().Servers.Find(x => x.Server == ServerDetails.Server) ?? ServerDetails;
                    attempt = new AuthenticationAttempt(latest);
                    if (!attempt.Prepare(owner)) { DetailsLoaded = false; return; }
                    nodeTickets.Refresh();
                    StartRequests();
                    this.Text = this.ServerDetails.Server;
                    DetailsLoaded = true;
                }
                catch (Exception ex)
                {
                    DetailsLoaded = false;
                    MessageBox.Show(owner, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToPrepareAuthentication"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            private void StartRequests()
            {
                nodeWikiPages.Start(attempt);
                nodeAttributes.Start(attempt);
            }

            internal void RequestSucceeded(AuthenticationAttempt completed)
            {
                try
                {
                    if (completed.Changed && !completed.SaveAfterSuccess())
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
                if (handlingFailure || failed != attempt) return;
                handlingFailure = true;
                try
                {
                    if (attempt.OfferRetry(owner, error))
                    {
                        StartRequests();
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
                this.Nodes.Clear();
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
                    ITrac trac = TracCommon.GetTrac((ServerDetails)e.Argument);
                    string[] pages = trac.getAllPages();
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
                List<TicketQueryDefinition> ticketQueries = ServerDetails.TicketQueries;

                this.Nodes.Clear();
                foreach (TicketQueryDefinition ticketQuery in ticketQueries)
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

                if (e.Result is object[])
                {
                    owner.RequestSucceeded(running);
                    this.Nodes.Clear();
                    this.Text = Properties.Resources.Label_Attributes;

                    object[] results = (object[])e.Result;

                    object[] methodResults = (object[])results[0];
                    AddAttributes(methodResults, "nodeComponents", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Component"));

                    methodResults = (object[])results[1];
                    AddAttributes(methodResults, "nodeMilestones", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Milestone"));

                    methodResults = (object[])results[2];
                    AddAttributes(methodResults, "nodeSeverities", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Severity"));

                    methodResults = (object[])results[3];
                    AddAttributes(methodResults, "nodeTicketTypes", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Type"));

                    methodResults = (object[])results[4];
                    AddAttributes(methodResults, "nodePriorities", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Priority"));

                    methodResults = (object[])results[5];
                    AddAttributes(methodResults, "nodeStatuses", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Status"));

                    methodResults = (object[])results[6];
                    AddAttributes(methodResults, "nodeResolutions", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Resolution"));

                    methodResults = (object[])results[7];
                    AddAttributes(methodResults, "nodeVersions", TracExplorer.Common.CommonResources.GetString("TicketFieldList_Version"));


                }
            }

            private void AddAttributes(object[] methodResults, string nodeName, string nodeText)
            {
                if (methodResults.Length > 0 && ((object[])methodResults[0]).Length > 0)
                {
                    List<string> items = new List<string>((string[])(object[])methodResults[0]);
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
                    ITrac trac = TracCommon.GetTrac((ServerDetails)e.Argument);

                    //TODO: Multicall
                    List<MulticallItem> attributes = new List<MulticallItem>();
                    attributes.Add(new MulticallItem("ticket.component.getAll", new string[] { }));
                    attributes.Add(new MulticallItem("ticket.milestone.getAll", new string[] {}));
                    attributes.Add(new MulticallItem("ticket.severity.getAll", new string[] {}));
                    attributes.Add(new MulticallItem("ticket.type.getAll", new string[] {}));
                    attributes.Add(new MulticallItem("ticket.priority.getAll", new string[] { }));
                    attributes.Add(new MulticallItem("ticket.status.getAll", new string[] { }));
                    attributes.Add(new MulticallItem("ticket.resolution.getAll", new string[] { }));
                    attributes.Add(new MulticallItem("ticket.version.getAll", new string[] { }));

                    object[] result = trac.multicall(attributes.ToArray());

                    e.Result = result;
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
            servers.Nodes.Clear();
            foreach (ServerDetails server in root.Servers) servers.Nodes.Add(new ServerNode(server, this));
            servers.Expand();
        }

        private void ApplyQueryChange(ServerDetails server, string oldName, TicketQueryDefinition query)
        {
            try
            {
                bool found;
                CommonRoot root = CommonRoot.ChangeQuery(server.Server, oldName, query, out found);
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

        public TicketQueryArgs SelectedTicketQuery
        {
            get
            {
                var node = treeTrac.SelectedNode as TicketNode;
                return node == null ? null : new TicketQueryArgs(node.ServerDetails, node.TicketDefinition);
            }
        }


        #region ctor
        public TracExplorerControl()
        {
            InitializeComponent();
            UpdateActionIcons();
            HandleCreated += delegate { UpdateActionIcons(); };
            DpiChangedAfterParent += delegate { UpdateActionIcons(); };
            SystemColorsChanged += delegate { UpdateActionIcons(); };
            toolStrip1.Font = Font;
            FontChanged += delegate { toolStrip1.Font = Font; };

            // Set handlers
            doubleClickHandlers.Add(typeof(WikiPageNode), WikiPageDoubleClick);
            doubleClickHandlers.Add(typeof(TicketNode), TicketDoubleClick);

            CommonRoot servers = CommonRoot.Instance;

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
            btnDelTracServer.Text = btnDelTracServer.ToolTipText = CommonResources.GetString("Button_Remove");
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
            ctmServers.ImageScalingSize = imageSize;
            ctmServer.ImageScalingSize = imageSize;
            ctmTickets.ImageScalingSize = imageSize;
            ctmTicket.ImageScalingSize = imageSize;
            btnNewServer.Image = btnNewTracServer.Image = LucideIcons.Get("server-plus", dpi);
            btnServerDelete.Image = btnDelTracServer.Image = btnDelQuery.Image = LucideIcons.Get("trash-2", dpi);
            btnServerRefresh.Image = LucideIcons.Get("refresh-cw", dpi);
            editToolStripMenuItem.Image = editToolStripMenuItem1.Image = LucideIcons.Get("pencil", dpi);
            btnQueryOpen.Image = LucideIcons.Get("list", dpi);
            btnNewTicketQuery.Image = LucideIcons.Get("list-plus", dpi);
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
            AddNewServerForm form = new AddNewServerForm();
            if (form.ShowDialog() == DialogResult.OK)
            {
                try { RefreshServers(CommonRoot.ReadLatest()); }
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
            btnDelTracServer.Enabled = (e.Node is ServerNode);

            if (e.Button == MouseButtons.Right)
            {
                treeTrac.SelectedNode = e.Node;

                if (e.Node is ServerNode)
                {
                    ctmServer.Show(treeTrac, e.X, e.Y);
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
                try { RefreshServers(CommonRoot.DeleteServer(node.ServerDetails.Server)); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToRemoveServer"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void btnServerRefresh_Click(object sender, EventArgs e)
        {
            ServerNode node = treeTrac.SelectedNode as ServerNode;

            try { RefreshServers(CommonRoot.ReadLatest()); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private void btnNewTicketQuery_Click(object sender, EventArgs e)
        {
            TicketsNode node = treeTrac.SelectedNode as TicketsNode;

            AddNewTicketQueryForm form = new AddNewTicketQueryForm(this._tracConnect);

            if (form.ShowDialog() == DialogResult.OK)
            {
                ApplyQueryChange(node.ServerDetails, null, form.TicketDefinition);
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

            AddNewServerForm form = new AddNewServerForm(node.ServerDetails);
            if (form.ShowDialog() == DialogResult.OK)
            {
                try { RefreshServers(CommonRoot.ReadLatest()); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            }
        }
    }
}
