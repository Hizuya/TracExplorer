using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TracExplorer.Common;

namespace TracExplorer.CommonTest
{
    [TestClass]
    public class TicketColumnTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static T Field<T>(object target, string name)
        {
            return (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        }

        private static void Bind(TicketView view, SortableBindingList<Ticket> tickets)
        {
            view.GetType().GetMethod("BindTickets", PrivateInstance).Invoke(view, new object[] { tickets });
        }

        private static ToolStripMenuItem MenuItem(TicketView view, string text)
        {
            var menu = Field<ContextMenuStrip>(view, "columnMenu");
            view.GetType().GetMethod("ColumnMenu_Opening", PrivateInstance)
                .Invoke(view, new object[] { menu, new CancelEventArgs() });
            foreach (ToolStripItem item in menu.Items)
                if (item.Text == text) return (ToolStripMenuItem)item;
            Assert.Fail("Column menu item not found: " + text);
            return null;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        private static IntPtr Coordinates(int x, int y)
        {
            return new IntPtr((y << 16) | (x & 0xffff));
        }

        private static bool IsDoubleBuffered(Control control)
        {
            return (bool)typeof(Control).GetProperty("DoubleBuffered", PrivateInstance).GetValue(control, null);
        }

        [TestMethod]
        public void SelectionSurvivesAbsentResultsAndClearing()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var view = new TicketView())
                    {
                        view.SelectionItems = new SortableBindingList<string>();
                        view.SelectionItems.Add("fixes");
                        var replace = view.GetType().GetMethod("ReplaceTickets", PrivateInstance);
                        var initial = new SortableBindingList<Ticket>();
                        initial.Add(new Ticket { Id = 123, Selection = "fixes" });
                        view.GetType().GetField("allTickets", PrivateInstance).SetValue(view, initial);
                        var other = new SortableBindingList<Ticket>();
                        other.Add(new Ticket { Id = 456 });
                        replace.Invoke(view, new object[] { other });
                        Assert.AreEqual(0, view.SelectedTickets().Count);
                        var again = new SortableBindingList<Ticket>();
                        again.Add(new Ticket { Id = 123 });
                        replace.Invoke(view, new object[] { again });
                        Assert.AreEqual("fixes", again[0].Selection);
                        Assert.AreEqual(1, view.SelectedTickets().Count);
                        again[0].Selection = null;
                        replace.Invoke(view, new object[] { other });
                        var cleared = new SortableBindingList<Ticket>();
                        cleared.Add(new Ticket { Id = 123 });
                        replace.Invoke(view, new object[] { cleared });
                        Assert.IsTrue(string.IsNullOrEmpty(cleared[0].Selection));
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void QueryAndServerUpdatesUseLatestLockedFile()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            pathField.SetValue(null, Path.Combine(directory, "settings.xml"));
            try
            {
                var first = new ServerDetails("server-a");
                first.TicketQueries.Add(new TicketQueryDefinition("old", "status=new"));
                CommonRoot.SaveServer(null, first);
                CommonRoot.SaveServer(null, new ServerDetails("server-b"));
                bool found;
                CommonRoot.ChangeQuery("server-a", "old", new TicketQueryDefinition("new", "status=closed"), out found);
                Assert.IsTrue(found);
                var latest = CommonRoot.ReadLatest();
                Assert.AreEqual(2, latest.Servers.Count);
                Assert.AreEqual("status=closed", latest.Servers.Find(x => x.Server == "server-a").TicketQueries[0].Filter);
                CommonRoot.ChangeQuery("server-a", "missing", new TicketQueryDefinition("new", "status=assigned"), out found);
                Assert.AreEqual("status=assigned", CommonRoot.ReadLatest().Servers.Find(x => x.Server == "server-a").TicketQueries[0].Filter);
                var staleEdit = new ServerDetails("server-a") { Username = "edited" };
                staleEdit.TicketQueries.Add(new TicketQueryDefinition("stale", "status=new"));
                CommonRoot.SaveServer("server-a", staleEdit);
                var savedServer = CommonRoot.ReadLatest().Servers.Find(x => x.Server == "server-a");
                Assert.AreEqual("edited", savedServer.Username);
                Assert.AreEqual(1, savedServer.TicketQueries.Count);
                Assert.AreEqual("status=assigned", savedServer.TicketQueries[0].Filter);
                CommonRoot.ChangeQuery("server-a", "new", null, out found);
                Assert.AreEqual(0, CommonRoot.ReadLatest().Servers.Find(x => x.Server == "server-a").TicketQueries.Count);
                Exception concurrentFailure = null;
                var workers = new Thread[8];
                for (int i = 0; i < workers.Length; i++)
                {
                    int number = i;
                    workers[i] = new Thread(delegate()
                    {
                        try
                        {
                            bool serverFound;
                            CommonRoot.ChangeQuery("server-a", null, new TicketQueryDefinition("q" + number, "filter" + number), out serverFound);
                            if (!serverFound) throw new InvalidOperationException("Server unexpectedly missing.");
                        }
                        catch (Exception ex) { concurrentFailure = ex; }
                    });
                    workers[i].Start();
                }
                foreach (Thread worker in workers) worker.Join();
                if (concurrentFailure != null) Assert.Fail(concurrentFailure.ToString());
                Assert.AreEqual(workers.Length, CommonRoot.ReadLatest().Servers.Find(x => x.Server == "server-a").TicketQueries.Count);
                CommonRoot.DeleteServer("server-a");
                CommonRoot.ChangeQuery("server-a", null, new TicketQueryDefinition("x", "status=new"), out found);
                Assert.IsFalse(found);
                Assert.AreEqual(1, CommonRoot.ReadLatest().Servers.Count);
                CommonRoot.SaveServer("server-b", new ServerDetails("server-c"));
                Assert.AreEqual("server-c", CommonRoot.ReadLatest().Servers[0].Server);
            }
            finally
            {
                pathField.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void TicketViewKeepsItsOwnServerAndQuerySnapshot()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    var server = new ServerDetails("server");
                    var query = new TicketQueryDefinition("query", "status=new");
                    server.TicketQueries.Add(query);
                    using (var view = new TicketView { ServerDetails = server, TicketDefinition = query })
                    {
                        query.Filter = "status=closed";
                        server.TicketQueries.Clear();
                        Assert.AreEqual("status=new", view.TicketDefinition.Filter);
                        Assert.AreEqual(1, view.ServerDetails.TicketQueries.Count);
                        Assert.AreEqual("status=new", view.ServerDetails.TicketQueries[0].Filter);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void QueryChoicesUpdateWithoutChangingExecutingDefinition()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    var server = new ServerDetails("server");
                    server.TicketQueries.Add(new TicketQueryDefinition("first", "original"));
                    using (var view = new TicketView { ServerDetails = server, TicketDefinition = server.TicketQueries[0] })
                    {
                        var init = view.GetType().GetMethod("InitTicketQueries", PrivateInstance);
                        init.Invoke(view, null);
                        var choices = Field<ToolStripComboBox>(view, "cmbTicketQuery");
                        Assert.AreEqual("first", choices.SelectedItem);
                        view.ServerDetails.TicketQueries.Clear();
                        view.ServerDetails.TicketQueries.Add(new TicketQueryDefinition("first", "changed"));
                        init.Invoke(view, null);
                        Assert.AreEqual("first", choices.SelectedItem);
                        Assert.AreEqual("original", view.TicketDefinition.Filter);
                        view.ServerDetails.TicketQueries.Clear();
                        view.ServerDetails.TicketQueries.Add(new TicketQueryDefinition("other", "filter"));
                        init.Invoke(view, null);
                        Assert.AreEqual("other", choices.SelectedItem);
                        Assert.AreEqual("original", view.TicketDefinition.Filter);
                        view.ServerDetails.TicketQueries.Clear();
                        init.Invoke(view, null);
                        Assert.AreEqual(-1, choices.SelectedIndex);
                        Assert.AreEqual("original", view.TicketDefinition.Filter);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void TicketsRootOpensAndUpdatesQueries()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            pathField.SetValue(null, Path.Combine(directory, "settings.xml"));
            Exception failure = null;
            try
            {
                var server = new ServerDetails("server");
                server.TicketQueries.Add(new TicketQueryDefinition("first", "old"));
                CommonRoot.SaveServer(null, server);
                var thread = new Thread(delegate()
                {
                    try
                    {
                        using (var control = new TracExplorerControl())
                        {
                            control.ShowTicketsRoot(CommonRoot.ReadLatest().Servers[0]);
                            var tree = Field<TreeView>(control, "treeTrac");
                            Assert.AreEqual(1, tree.Nodes.Count);
                            Assert.AreEqual(1, tree.Nodes[0].Nodes.Count);
                            control.GetType().GetMethod("ApplyQueryChange", PrivateInstance).Invoke(control,
                                new object[] { control.ManagedServer, "first", new TicketQueryDefinition("second", "new") });
                            Assert.AreEqual("second", tree.Nodes[0].Nodes[0].Text);
                            Assert.AreEqual("new", control.ManagedServer.TicketQueries[0].Filter);
                            TicketQueryDefinition opened = null;
                            control.ManagedQueryOpen += delegate(object sender, TicketQueryArgs e) { opened = e.TicketQuery; };
                            tree.SelectedNode = tree.Nodes[0].Nodes[0];
                            control.GetType().GetMethod("btnQueryOpen_Click", PrivateInstance).Invoke(control, new object[] { control, EventArgs.Empty });
                            Assert.IsNotNull(opened);
                            Assert.AreEqual("second", opened.Name);
                        }
                    }
                    catch (Exception ex) { failure = ex; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (failure != null) Assert.Fail(failure.ToString());
            }
            finally
            {
                pathField.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void SearchBoxGrowsAndShrinksWithWindow()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 700 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        form.Show();
                        var search = Field<ToolStripTextBox>(view, "searchTextBox");
                        var server = Field<ToolStripTextBox>(view, "cmbServer");
                        server.Text = "https://trac.example.com/projects/example/";
                        view.GetType().GetMethod("UpdateServerWidth", PrivateInstance).Invoke(view, null);
                        Application.DoEvents();
                        int narrowWidth = search.Width;
                        form.Width = 1000;
                        Application.DoEvents();
                        int wideWidth = search.Width;
                        Assert.IsTrue(wideWidth > narrowWidth, "Search should grow as the window widens.");
                        form.Width = 700;
                        Application.DoEvents();
                        Assert.AreEqual(narrowWidth, search.Width);
                        Assert.IsTrue(search.Width > 0);
                        Assert.IsTrue(Field<Label>(view, "countLabel").Padding.Left > 0);
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void CountsStayInFrontWhenSearchChangesDigitCount()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 900 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        view.SelectionItems = new SortableBindingList<string>();
                        view.SelectionItems.Add("fixed");
                        form.Controls.Add(view);
                        form.Show();
                        var tickets = new SortableBindingList<Ticket>();
                        for (int i = 1; i <= 15; i++)
                            tickets.Add(new Ticket { Id = i, Summary = "Ticket", Selection = i == 1 ? "fixed" : null });
                        view.GetType().GetField("allTickets", PrivateInstance).SetValue(view, tickets);
                        var search = Field<ToolStripTextBox>(view, "searchTextBox");
                        search.Text = "#1";
                        Application.DoEvents();
                        var message = Field<Label>(view, "lblResults");
                        var count = Field<Label>(view, "countLabel");
                        Assert.IsTrue(count.Parent.Controls.GetChildIndex(count) < count.Parent.Controls.GetChildIndex(message));
                        int ticketRight = count.PointToScreen(System.Drawing.Point.Empty).X + count.Width;
                        Assert.AreEqual("Selected: 1   Tickets: 1/15", count.Text);
                        Field<ToolStripButton>(view, "clearSearchButton").PerformClick();
                        Application.DoEvents();
                        Assert.AreEqual("Selected: 1   Tickets: 15/15", count.Text);
                        Assert.AreEqual(ticketRight, count.PointToScreen(System.Drawing.Point.Empty).X + count.Width);
                        Assert.IsTrue(count.Parent.Controls.GetChildIndex(count) < count.Parent.Controls.GetChildIndex(message));
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void SearchRetainsSortAndHiddenSelectionsAcrossReload()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 900 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        view.SelectionItems = new SortableBindingList<string>();
                        view.SelectionItems.Add("fixes");
                        form.Controls.Add(view);
                        form.Show();
                        view.GetType().GetMethod("InitSelection", PrivateInstance).Invoke(view, null);
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        grid.DataError += delegate(object sender, DataGridViewDataErrorEventArgs e) { e.ThrowException = true; };
                        grid.AutoGenerateColumns = false;
                        var first = new Ticket { Id = 10, Summary = "alpha", Description = "Hidden Needle", Selection = "fixes" };
                        var second = new Ticket { Id = 20, Summary = "beta", Owner = "NEEDLE" };
                        var tickets = new SortableBindingList<Ticket>();
                        tickets.Add(first);
                        tickets.Add(second);
                        view.GetType().GetField("allTickets", PrivateInstance).SetValue(view, tickets);
                        Bind(view, tickets);
                        grid.Sort(grid.Columns["colId"], ListSortDirection.Descending);
                        var search = Field<ToolStripTextBox>(view, "searchTextBox");
                        search.Text = "needle";
                        Assert.AreEqual(2, grid.Rows.Count);
                        Assert.AreEqual(20, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual("Selected: 1   Tickets: 2/2", Field<Label>(view, "countLabel").Text);
                        var countLabel = Field<Label>(view, "countLabel");
                        Application.DoEvents();
                        var messagePanel = Field<Panel>(view, "panel3");
                        Assert.IsTrue(messagePanel.Height >= countLabel.Height, string.Format("The message strip must show the count label: panel={0}, label={1}, text={2}", messagePanel.Size, countLabel.Size, countLabel.Text));
                        Assert.IsTrue(countLabel.Height > 0 && countLabel.Bottom <= messagePanel.Height, "The ticket count must fit in the message strip.");
                        var message = Field<Label>(view, "lblResults");
                        message.Text = "Refreshing...";
                        Application.DoEvents();
                        Assert.IsTrue(message.Width > 0 && message.Height > 0, "The status message must have room to display.");
                        Assert.IsTrue(messagePanel.Controls.GetChildIndex(countLabel) < messagePanel.Controls.GetChildIndex(message),
                            "Counts must be in front of the status message.");
                        message.Text = "";
                        int right = countLabel.PointToScreen(System.Drawing.Point.Empty).X + countLabel.Width;
                        grid.Rows[1].Cells["colSelection"].Value = null;
                        Application.DoEvents();
                        Assert.AreEqual("Tickets: 2/2", countLabel.Text);
                        Assert.AreEqual(right, countLabel.PointToScreen(System.Drawing.Point.Empty).X + countLabel.Width);
                        grid.Rows[1].Cells["colSelection"].Value = "fixes";
                        Application.DoEvents();
                        Assert.AreEqual("Selected: 1   Tickets: 2/2", countLabel.Text);
                        Assert.AreEqual(right, countLabel.PointToScreen(System.Drawing.Point.Empty).X + countLabel.Width);
                        search.Text = "#20";
                        Assert.AreEqual(1, grid.Rows.Count);
                        Assert.AreEqual(20, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual(1, view.SelectedTickets().Count);
                        Assert.AreSame(first, view.SelectedTickets()[0]);
                        Assert.AreEqual("Selected: 1   Tickets: 1/2", countLabel.Text);
                        search.Text = "#999999999999999999999";
                        Assert.AreEqual(0, grid.Rows.Count);
                        search.Text = "#2x";
                        Assert.AreEqual(0, grid.Rows.Count);
                        search.Text = "fixes";
                        Assert.AreEqual(1, grid.Rows.Count);
                        Assert.AreSame(first, grid.Rows[0].DataBoundItem);
                        grid.Rows[0].Cells["colSelection"].Value = null;
                        Application.DoEvents();
                        Assert.AreEqual(0, grid.Rows.Count, "Editing Selection should remove a row that no longer matches.");
                        search.Text = "needle";
                        var reloaded = new SortableBindingList<Ticket>();
                        reloaded.Add(new Ticket { Id = 30, Summary = "needle" });
                        reloaded.Add(new Ticket { Id = 40, Description = "NEEDLE" });
                        view.GetType().GetMethod("bgwTickets_RunWorkerCompleted", PrivateInstance).Invoke(view,
                            new object[] { null, new RunWorkerCompletedEventArgs(reloaded, null, false) });
                        Assert.AreEqual("needle", search.Text);
                        Assert.AreEqual(2, grid.Rows.Count);
                        Assert.AreEqual(40, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual("Tickets: 2/2", countLabel.Text);
                        Field<ToolStripButton>(view, "clearSearchButton").PerformClick();
                        Assert.AreEqual("", search.Text);
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void GridRemainsUnbufferedDuringResizingAndHeaderInteractions()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 900, Height = 500 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        form.Show();
                        Application.DoEvents();
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        Assert.IsFalse(IsDoubleBuffered(grid));
                        Assert.IsTrue(grid.Columns["colSelection"].Frozen);
                        Assert.IsTrue(grid.Columns["colIcon"].Frozen);
                        Assert.IsTrue(grid.Columns["colId"].Frozen);
                        Assert.IsFalse(grid.Columns["colTicketType"].Frozen);
                        Assert.AreEqual(0, grid.Columns["colSelection"].DisplayIndex);
                        Assert.AreEqual(1, grid.Columns["colIcon"].DisplayIndex);
                        Assert.AreEqual(2, grid.Columns["colId"].DisplayIndex);
                        grid.AutoGenerateColumns = false;
                        var items = new SortableBindingList<Ticket>();
                        items.Add(new Ticket { Id = 2, Summary = "second" });
                        items.Add(new Ticket { Id = 1, Summary = "first" });
                        Bind(view, items);
                        var idLeft = grid.GetCellDisplayRectangle(grid.Columns["colId"].Index, -1, true).Left;
                        grid.FirstDisplayedScrollingColumnIndex = grid.Columns["colStatus"].Index;
                        Assert.AreEqual(idLeft, grid.GetCellDisplayRectangle(grid.Columns["colId"].Index, -1, true).Left);
                        grid.FirstDisplayedScrollingColumnIndex = grid.Columns["colTicketType"].Index;
                        grid.Width += 10;
                        Assert.IsFalse(IsDoubleBuffered(grid));
                        var header = grid.GetCellDisplayRectangle(grid.Columns["colId"].Index, -1, true);
                        int y = header.Top + header.Height / 2;
                        int[] positions = { header.Left + header.Width / 2, header.Right - 1 };
                        foreach (int x in positions)
                        {
                            grid.Width += 10;
                            Assert.IsFalse(IsDoubleBuffered(grid));
                            Assert.AreEqual(DataGridViewHitTestType.ColumnHeader, grid.HitTest(x, y).Type);
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(x, y));
                            Assert.IsFalse(grid.AllowUserToOrderColumns);
                            Assert.IsTrue(grid.AllowUserToResizeColumns);
                            Assert.IsFalse(IsDoubleBuffered(grid));
                            grid.Width += 1;
                            Assert.IsFalse(IsDoubleBuffered(grid));
                            SendMessage(grid.Handle, 0x0200, new IntPtr(1), Coordinates(x + 10, y));
                            Assert.IsFalse(IsDoubleBuffered(grid));
                            SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(x + 10, y));
                            Assert.IsTrue(grid.AllowUserToOrderColumns);
                            Assert.IsFalse(IsDoubleBuffered(grid));
                        }
                        SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(positions[0], y));
                        Assert.IsFalse(IsDoubleBuffered(grid));
                        grid.Capture = false;
                        Application.DoEvents();
                        Assert.IsTrue(grid.AllowUserToOrderColumns);
                        Assert.IsFalse(IsDoubleBuffered(grid));
                        grid.Sort(grid.Columns["colId"], ListSortDirection.Descending);
                        Assert.AreEqual(SortOrder.Descending, grid.SortOrder);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        var movable = grid.GetCellDisplayRectangle(grid.Columns["colTicketType"].Index, -1, true);
                        int movableX = movable.Left + movable.Width / 2;
                        SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(movableX, y));
                        Assert.IsTrue(grid.AllowUserToOrderColumns);
                        SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(movableX, y));
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void DescriptionDisplaysSingleLineAndPreservesNormalizedToolTip()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        form.Show();
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        grid.AutoGenerateColumns = false;
                        grid.Columns["colDescription"].Visible = true;
                        string[] source = { "A\r\nB", "A\rB", "A\nB", "A\r\r\nB", "\r\n\n\r", "", null };
                        string[] display = { "A B", "A B", "A B", "A  B", "   ", "", null };
                        string[] tooltip = { "A\r\nB", "A\r\nB", "A\r\nB", "A\r\n\r\nB", "\r\n\r\n\r\n", "", "" };
                        var tickets = new SortableBindingList<Ticket>();
                        for (int i = 0; i < source.Length; i++)
                            tickets.Add(new Ticket { Id = i + 1, Summary = "summary\nunchanged", Description = source[i] });
                        Bind(view, tickets);
                        for (int i = 0; i < source.Length; i++)
                        {
                            DataGridViewCell cell = grid.Rows[i].Cells["colDescription"];
                            Assert.AreEqual(source[i], cell.Value, "Original description changed at row " + i);
                            if (display[i] != null)
                                Assert.AreEqual(display[i], cell.FormattedValue, "Displayed description at row " + i);
                            Assert.AreEqual(tooltip[i], cell.ToolTipText, "Tooltip at row " + i);
                            Assert.AreEqual("summary\nunchanged", grid.Rows[i].Cells["colSummary"].Value);
                        }
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void ColumnSettingsAndDateSortSurviveFilteringAndReload()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                string path = Path.Combine(Path.GetTempPath(), "TracExplorer-column-test-" + Guid.NewGuid().ToString("N") + ".xml");
                try
                {
                    int expectedOrder = -1;
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        view.ConfigureColumnSettings(path);
                        form.Controls.Add(view);
                        form.Show();
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        grid.AutoGenerateColumns = false;
                        Assert.AreEqual(DataGridViewTriState.False, grid.ColumnHeadersDefaultCellStyle.WrapMode);
                        Assert.AreEqual(DataGridViewContentAlignment.MiddleRight, grid.Columns["colId"].DefaultCellStyle.Alignment);
                        Assert.AreNotEqual(DataGridViewContentAlignment.MiddleRight, grid.Columns["colSummary"].DefaultCellStyle.Alignment);
                        var tickets = new SortableBindingList<Ticket>();
                        tickets.Add(new Ticket { Id = 1, Summary = "apple older", Keywords = "example-keywords", Created = new DateTime(2020, 12, 31) });
                        tickets.Add(new Ticket { Id = 2, Summary = "apple newer", Created = new DateTime(2024, 1, 1) });
                        tickets.Add(new Ticket { Id = 3, Summary = "banana " + new string('W', 500), Created = new DateTime(2022, 5, 1) });
                        view.GetType().GetField("allTickets", PrivateInstance).SetValue(view, tickets);
                        Bind(view, tickets);
                        Application.DoEvents();
                        int maxWidth = (int)Math.Round(400.0 * grid.DeviceDpi / 96.0);
                        Assert.AreEqual(maxWidth, grid.Columns["colSummary"].Width);
                        Assert.IsTrue(grid.Columns["colStatus"].Width < maxWidth);
                        Assert.AreEqual(DataGridViewTriState.True, grid.Columns["colIcon"].Resizable);
                        MenuItem(view, "Keywords").PerformClick();
                        Application.DoEvents();
                        var finalized = Field<System.Collections.Generic.HashSet<string>>(view, "finalizedColumnWidths");
                        Assert.IsTrue(finalized.Contains("colKeywords"));
                        grid.Columns["colIcon"].Width = 42;
                        MenuItem(view, "Status").PerformClick();
                        Assert.IsFalse(grid.Columns["colStatus"].Visible);
                        grid.Columns["colSummary"].Width = 240;
                        grid.Columns["colSummary"].DisplayIndex = 3;
                        grid.Sort(grid.Columns["colCreated"], ListSortDirection.Ascending);
                        Assert.AreEqual(1, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        grid.Sort(grid.Columns["colCreated"], ListSortDirection.Descending);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        var search = Field<ToolStripTextBox>(view, "searchTextBox");
                        search.Text = "apple";
                        Assert.AreEqual(2, grid.Rows.Count);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        search.Text = "";
                        Assert.AreEqual(3, grid.Rows.Count);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Application.DoEvents();
                        Assert.AreEqual(240, grid.Columns["colSummary"].Width);
                        expectedOrder = grid.Columns["colSummary"].DisplayIndex;
                        Assert.AreEqual(3, expectedOrder);
                        view.SaveColumnSettings();
                        Assert.IsTrue(File.Exists(path));
                        form.Close();
                    }

                    // Simulate a profile saved before these columns became fixed.
                    TicketColumnSettings oldSettings;
                    var serializer = new System.Xml.Serialization.XmlSerializer(typeof(TicketColumnSettings));
                    using (var file = File.OpenRead(path)) oldSettings = (TicketColumnSettings)serializer.Deserialize(file);
                    var moved = oldSettings.Columns.Find(c => c.Name == "colSummary");
                    oldSettings.Columns.Remove(moved);
                    oldSettings.Columns.Insert(0, moved);
                    using (var file = new FileStream(path, FileMode.Create, FileAccess.Write)) serializer.Serialize(file, oldSettings);

                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        view.ConfigureColumnSettings(path);
                        form.Controls.Add(view);
                        form.Show();
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        grid.AutoGenerateColumns = false;
                        Assert.IsFalse(grid.Columns["colStatus"].Visible);
                        Assert.AreEqual(240, grid.Columns["colSummary"].Width);
                        Assert.AreEqual(42, grid.Columns["colIcon"].Width);
                        Assert.IsTrue(grid.Columns["colKeywords"].Visible);
                        Assert.AreEqual(0, grid.Columns["colSelection"].DisplayIndex);
                        Assert.AreEqual(1, grid.Columns["colIcon"].DisplayIndex);
                        Assert.AreEqual(2, grid.Columns["colId"].DisplayIndex);
                        Assert.IsTrue(grid.Columns["colId"].Frozen);
                        Assert.AreEqual(expectedOrder, grid.Columns["colSummary"].DisplayIndex);
                        var empty = new SortableBindingList<Ticket>();
                        Bind(view, empty);
                        Assert.IsTrue(((IBindingList)empty).IsSorted);
                        var single = new SortableBindingList<Ticket>();
                        single.Add(new Ticket { Id = 4, Summary = "one", Created = new DateTime(2023, 1, 1) });
                        Bind(view, single);
                        Assert.IsTrue(((IBindingList)single).IsSorted);
                        var reloaded = new SortableBindingList<Ticket>();
                        reloaded.Add(new Ticket { Id = 5, Summary = "older", Created = new DateTime(2019, 12, 1) });
                        reloaded.Add(new Ticket { Id = 6, Summary = "newer", Created = new DateTime(2025, 1, 1) });
                        Bind(view, reloaded);
                        Application.DoEvents();
                        Assert.AreEqual(240, grid.Columns["colSummary"].Width);
                        Assert.AreEqual(42, grid.Columns["colIcon"].Width);
                        Assert.AreEqual(6, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        grid.Columns["colCreated"].Visible = false;
                        Bind(view, reloaded);
                        Assert.AreEqual(6, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        MenuItem(view, "Reset columns").PerformClick();
                        Application.DoEvents();
                        Assert.IsTrue(grid.Columns["colStatus"].Visible);
                        Assert.IsFalse(grid.Columns["colKeywords"].Visible);
                        Assert.AreNotEqual(240, grid.Columns["colSummary"].Width);
                        Assert.AreEqual(6, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { if (File.Exists(path)) File.Delete(path); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }
    }
}
