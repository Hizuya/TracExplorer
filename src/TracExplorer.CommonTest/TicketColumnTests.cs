using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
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

        private static void CompleteQuery(TicketView view, TicketField[] fields, SortableBindingList<Ticket> tickets)
        {
            var resultType = typeof(TicketView).GetNestedType("TicketQueryResult", BindingFlags.NonPublic);
            var result = Activator.CreateInstance(resultType, PrivateInstance, null, new object[] { fields, tickets }, null);
            view.GetType().GetMethod("bgwTickets_RunWorkerCompleted", PrivateInstance).Invoke(view,
                new object[] { null, new RunWorkerCompletedEventArgs(result, null, false) });
        }

        [TestMethod]
        public void CustomColumnsSortSearchAndRestoreAfterMissingDefinitions()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var view = new TicketView { Dock = DockStyle.Fill, ServerDetails = new ServerDetails("https://example.invalid/") })
                    {
                        form.Controls.Add(view);
                        view.ConfigureColumnSettings(Path.Combine(directory, "columns.xml"));
                        form.Show();
                        var grid = Field<DataGridView>(view, "dataGridView1");
                        var search = Field<ToolStripTextBox>(view, "searchTextBox");
                        var fields = new[] { new TicketField("reviewdate", "Review date", "time", 1),
                            new TicketField("reviewed", "Reviewed", "checkbox", 2),
                            new TicketField("reference", "Reference", "text", 3) };
                        var tickets = new SortableBindingList<Ticket>
                        {
                            new Ticket { Id = 1, Attributes = new System.Collections.Hashtable
                                { ["reviewdate"] = new DateTime(2026, 10, 1), ["reviewed"] = "1", ["reference"] = "Alpha" } },
                            new Ticket { Id = 2, Attributes = new System.Collections.Hashtable
                                { ["reviewdate"] = new DateTime(2026, 2, 1), ["reviewed"] = false, ["reference"] = "Beta" } }
                        };
                        CompleteQuery(view, fields, tickets);
                        var date = grid.Columns["custom:reviewdate"];
                        grid.Sort(date, ListSortDirection.Ascending);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual(false, grid.Rows[0].Cells["custom:reviewed"].Value);
                        grid.Columns["custom:reference"].Visible = false;
                        search.Text = "Alpha";
                        Assert.AreEqual(1, grid.Rows.Count);
                        Assert.AreEqual(1, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        search.Text = "";
                        view.SaveColumnSettings();
                        CompleteQuery(view, Array.Empty<TicketField>(), tickets);
                        Assert.IsFalse(grid.Columns.Contains("custom:reviewdate"));
                        Assert.AreEqual(2, grid.Rows.Count);
                        CompleteQuery(view, fields, tickets);
                        Assert.IsFalse(grid.Columns["custom:reference"].Visible);
                        Assert.AreEqual(2, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void DirectTicketListRetriesMissingDefinitionsAndRefreshesCachedDefinitions()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    var credentials = TracEnvironment.Default.Credentials;
                    var config = new XmlTracConfigurationStore(Path.Combine(directory, "servers.xml"), credentials, null);
                    var operations = new RecordingTracOperations { FieldsUnavailable = true };
                    var environment = new TracEnvironment(operations, config, credentials, directory, false);
                    var server = new ServerDetails("https://example.invalid/");
                    server.TicketQueries.Add(new TicketQueryDefinition("One", "status=new"));
                    server.TicketQueries.Add(new TicketQueryDefinition("Two", "status=closed"));
                    config.SaveServer(null, server);
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var view = new TicketView(environment) { Dock = DockStyle.Fill, ServerDetails = server,
                        TicketDefinition = server.TicketQueries[0] })
                    {
                        form.Controls.Add(view);
                        RunWithMessageLoop(form, () =>
                        {
                            var grid = Field<DataGridView>(view, "dataGridView1");
                            var refresh = Field<ToolStripButton>(view, "btnRefresh");
                            var queries = Field<ToolStripComboBox>(view, "cmbTicketQuery");
                            view.RunQuery();
                            WaitForTickets(refresh);
                            Assert.AreEqual(1, operations.FieldRequests);
                            Assert.AreEqual(1, grid.Rows.Count);
                            Assert.IsFalse(grid.Columns.Contains("custom:reference"));

                            operations.FieldsUnavailable = false;
                            queries.SelectedIndex = 1;
                            WaitForTickets(refresh);
                            Assert.AreEqual(2, operations.FieldRequests);
                            Assert.AreEqual("status=closed", operations.LastFilter);
                            Assert.IsTrue(grid.Columns.Contains("custom:reference"));

                            queries.SelectedIndex = 0;
                            WaitForTickets(refresh);
                            Assert.AreEqual(2, operations.FieldRequests);
                            Assert.AreEqual("status=new", operations.LastFilter);

                            operations.FieldLabel = "New reference label";
                            refresh.PerformClick();
                            WaitForTickets(refresh);
                            Assert.AreEqual(3, operations.FieldRequests);
                            Assert.AreEqual("New reference label", grid.Columns["custom:reference"].HeaderText);
                        });
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void ServerTreeRefreshUsesSelectedSection()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    var credentials = TracEnvironment.Default.Credentials;
                    var config = new XmlTracConfigurationStore(Path.Combine(directory, "servers.xml"), credentials, null);
                    var operations = new RecordingTracOperations();
                    var environment = new TracEnvironment(operations, config, credentials, directory, false);
                    var server = new ServerDetails("https://example.invalid/");
                    server.TicketQueries.Add(new TicketQueryDefinition("One", "status=new"));
                    config.SaveServer(null, server);
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
                    using (var explorer = new TracExplorerControl(environment) { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(explorer);
                        RunWithMessageLoop(form, () =>
                        {
                            var tree = Field<TreeView>(explorer, "treeTrac");
                            var toolbar = Field<ToolStripButton>(explorer, "btnRefreshTree");
                            var root = tree.Nodes[0];
                            var node = root.Nodes[0];
                            var wiki = node.Nodes[0];
                            var tickets = node.Nodes[1];
                            var attributes = node.Nodes[2];
                            node.Expand();
                            WaitUntil(() => attributes.Nodes.Count == 10 && wiki.Nodes.Count == 1);

                            Assert.AreEqual("Reference (2)", attributes.Nodes[8].Text);
                            Assert.AreEqual(2, attributes.Nodes[8].ImageIndex);
                            Assert.AreEqual("Alpha", attributes.Nodes[8].Nodes[0].Text);
                            Assert.AreEqual("Beta", attributes.Nodes[8].Nodes[1].Text);
                            Assert.AreEqual("Disposition (1)", attributes.Nodes[9].Text);
                            Assert.AreEqual("Keep", attributes.Nodes[9].Nodes[0].Text);
                            Assert.IsFalse(attributes.Nodes.ContainsKey("commentary"));
                            foreach (var menu in new[] { "ctmServers", "ctmServer", "ctmWikiPages", "ctmTickets", "ctmAttributes" })
                                Assert.AreSame(toolbar.Image, Field<ContextMenuStrip>(explorer, menu).Items[0].Image);

                            tree.SelectedNode = wiki.Nodes[0];
                            toolbar.PerformClick();
                            WaitUntil(() => wiki.Nodes.Count == 1 && wiki.Nodes[0].Text == "Wiki2");
                            Assert.AreEqual(1, operations.FieldRequests);

                            tree.SelectedNode = attributes.Nodes[8];
                            operations.FieldLabel = "Updated reference";
                            toolbar.PerformClick();
                            WaitUntil(() => attributes.Nodes.Count == 10 && attributes.Nodes[8].Text == "Updated reference (2)",
                                () => attributes.Text + " / " + attributes.Nodes.Count + " / " + operations.FieldRequests);
                            Assert.AreEqual(2, operations.WikiRequests);
                            Assert.AreEqual(2, operations.FieldRequests);

                            tree.SelectedNode = tickets.Nodes[0];
                            config.DeleteServer(server.Server);
                            toolbar.PerformClick();
                            Assert.AreEqual(0, tickets.Nodes.Count);
                            Assert.AreEqual(2, operations.FieldRequests);
                            Assert.AreEqual(2, operations.WikiRequests);

                            config.SaveServer(null, server);
                            tree.SelectedNode = root;
                            Field<ContextMenuStrip>(explorer, "ctmServers").Items[0].PerformClick();
                            Assert.AreNotSame(node, root.Nodes[0]);
                            Assert.AreEqual(2, operations.FieldRequests);

                            tree.SelectedNode = root.Nodes[0];
                            Field<ContextMenuStrip>(explorer, "ctmServer").Items[0].PerformClick();
                            WaitUntil(() => root.Nodes[0].Nodes[2].Nodes.Count == 10 && root.Nodes[0].Nodes[0].Nodes.Count == 1);
                            Assert.AreEqual(3, operations.WikiRequests);
                            Assert.AreEqual(3, operations.FieldRequests);
                            Assert.AreEqual(1, Field<ContextMenuStrip>(explorer, "ctmWikiPages").Items.Count);
                            Assert.AreEqual(1, Field<ContextMenuStrip>(explorer, "ctmAttributes").Items.Count);
                        });
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            if (failure != null) Assert.Fail(failure.ToString());
        }

        private static void RunWithMessageLoop(Form form, Action action)
        {
            Exception failure = null;
            form.Shown += delegate
            {
                form.BeginInvoke(new Action(delegate
                {
                    try { action(); }
                    catch (Exception ex) { failure = ex; }
                    finally { form.Close(); }
                }));
            };
            Application.Run(form);
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static void WaitForTickets(ToolStripButton refresh)
        {
            WaitUntil(() => refresh.Enabled);
        }

        private static void WaitUntil(Func<bool> finished, Func<string> describe = null)
        {
            var elapsed = Stopwatch.StartNew();
            while (!finished() && elapsed.Elapsed < TimeSpan.FromSeconds(5))
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
            Assert.IsTrue(finished(), "Background loading did not complete. " + describe?.Invoke());
        }

        private sealed class RecordingTracOperations : ITracOperations
        {
            internal bool FieldsUnavailable;
            internal int FieldRequests;
            internal int WikiRequests;
            internal string LastFilter;
            internal string FieldLabel = "Reference";

            public void CheckConnection(ServerDetails server) { }
            public string[] GetWikiPages(ServerDetails server) => new[] { "Wiki" + ++WikiRequests };

            public IReadOnlyDictionary<string, string[]> GetTicketAttributes(ServerDetails server)
            {
                var result = new Dictionary<string, string[]>();
                foreach (string field in new[] { "component", "milestone", "severity", "type", "priority", "status", "resolution", "version" })
                    result.Add(field, Array.Empty<string>());
                return result;
            }

            public IReadOnlyList<TicketField> GetCustomTicketFields(ServerDetails server)
            {
                FieldRequests++;
                if (FieldsUnavailable) throw new InvalidOperationException("Field metadata unavailable.");
                return new[]
                {
                    new TicketField("reference", FieldLabel, "select", 1, new[] { "Beta", "Alpha" }),
                    new TicketField("disposition", "Disposition", "radio", 2, new[] { "Keep" }),
                    new TicketField("commentary", "Commentary", "textarea", 3)
                };
            }

            public SortableBindingList<Ticket> QueryTickets(ServerDetails server, TicketQueryDefinition definition, Action<int> reportProgress)
            {
                LastFilter = definition.Filter;
                return new SortableBindingList<Ticket> { new Ticket { Id = 10 } };
            }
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
        public void TicketMessageFormatterMatchesProviderFormat()
        {
            var tickets = new System.Collections.Generic.List<Ticket>
            {
                new Ticket { Id = 123, Selection = "fixes", Summary = "Example" },
                new Ticket { Id = 456, Selection = "refs", Summary = "Another" }
            };
            Assert.AreEqual("fixes #123: Example\nrefs #456: Another\n",
                TicketMessageFormatter.Format("", "{0} #{1}: {2}\\n", tickets));
            Assert.AreEqual("Existing" + Environment.NewLine + "fixes #123: Example\nrefs #456: Another\n",
                TicketMessageFormatter.Format("Existing", "{0} #{1}: {2}\\n", tickets));
            Assert.AreEqual("Existing\nfixes #123: Example\nrefs #456: Another\n",
                TicketMessageFormatter.Format("Existing\n", "{0} #{1}: {2}\\n", tickets));
        }

        [TestMethod]
        public void DesktopSelectionSettingsRoundTripWithoutDefaultDuplicates()
        {
            var original = TracExplorer.Desktop.DesktopSettings.CreateDefault();
            original.Items.RemoveAt(0);
            original.Format = "{1}: {0}\\n";
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(TracExplorer.Desktop.DesktopSettings));
            using (var stream = new MemoryStream())
            {
                serializer.Serialize(stream, original);
                stream.Position = 0;
                var restored = (TracExplorer.Desktop.DesktopSettings)serializer.Deserialize(stream);
                Assert.AreEqual(original.Format, restored.Format);
                CollectionAssert.AreEqual(original.Items, restored.Items);
            }
        }

        [TestMethod]
        public void DesktopSelectionSettingsDialogSavesOptions()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    var type = typeof(TracExplorer.Desktop.DesktopSettings).Assembly.GetType("TracExplorer.Desktop.SelectionSettingsForm", true);
                    using (var dialog = (Form)Activator.CreateInstance(type, new object[] { TracExplorer.Desktop.DesktopSettings.CreateDefault() }))
                    {
                        var items = (TextBox)type.GetField("items", PrivateInstance).GetValue(dialog);
                        var format = (TextBox)type.GetField("format", PrivateInstance).GetValue(dialog);
                        items.Text = "  \r\n";
                        format.Text = "  ";
                        type.GetMethod("SaveSettings", PrivateInstance).Invoke(dialog, new object[] { dialog, EventArgs.Empty });
                        Assert.AreNotEqual("", FieldValidation.GetError(items));
                        Assert.AreNotEqual("", FieldValidation.GetError(format));
                        Assert.AreNotEqual(DialogResult.OK, dialog.DialogResult);

                        items.Text = "fixes\r\nrefs";
                        format.Text = "{0} #{1}\\n";
                        type.GetMethod("SaveSettings", PrivateInstance).Invoke(dialog, new object[] { dialog, EventArgs.Empty });
                        Assert.AreEqual("", FieldValidation.GetError(items));
                        Assert.AreEqual("", FieldValidation.GetError(format));
                        var saved = (TracExplorer.Desktop.DesktopSettings)type.GetProperty("Settings").GetValue(dialog, null);
                        Assert.AreEqual(DialogResult.OK, dialog.DialogResult);
                        CollectionAssert.AreEqual(new[] { "fixes", "refs" }, saved.Items);
                        Assert.AreEqual("{0} #{1}\\n", saved.Format);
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
        public void DesktopExplorerOpensSelectionSettingsFromToolbar()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            pathField.SetValue(null, Path.Combine(directory, "servers.xml"));
            Exception failure = null;
            try
            {
                CommonRoot.SaveServer(null, new ServerDetails("https://example.invalid/"));
                var thread = new Thread(delegate()
                {
                    try
                    {
                        var type = typeof(TracExplorer.Desktop.DesktopSettings).Assembly.GetType("TracExplorer.Desktop.ExplorerForm", true);
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null,
                            new object[] { Path.Combine(directory, "desktop.xml") }, null))
                        {
                            form.Opacity = 0;
                            form.ShowInTaskbar = false;
                            form.Show();
                            Application.DoEvents();
                            Assert.AreEqual("Trac Explorer", form.Text);
                            Assert.IsNull(form.MainMenuStrip);
                            TracExplorerControl explorer = null;
                            foreach (Control control in form.Controls)
                                if (control is TracExplorerControl) explorer = (TracExplorerControl)control;
                            Assert.IsNotNull(explorer);
                            var toolbar = Field<ToolStrip>(explorer, "toolStrip1");
                            Assert.AreEqual(6, toolbar.Items.Count);
                            Assert.AreEqual("btnRefreshTree", toolbar.Items[0].Name);
                            Assert.IsInstanceOfType(toolbar.Items[1], typeof(ToolStripSeparator));
                            Assert.AreEqual("btnNewTracServer", toolbar.Items[2].Name);
                            Assert.AreEqual("btnAddTicketQuery", toolbar.Items[3].Name);
                            var tree = Field<TreeView>(explorer, "treeTrac");
                            tree.SelectedNode = tree.Nodes[0];
                            Assert.IsFalse(toolbar.Items[3].Enabled);
                            tree.SelectedNode = tree.Nodes[0].Nodes[0];
                            Assert.IsTrue(toolbar.Items[3].Enabled);
                            Assert.IsInstanceOfType(toolbar.Items[4], typeof(ToolStripSeparator));
                            var button = (ToolStripButton)toolbar.Items[5];
                            Assert.AreEqual(new System.Resources.ResourceManager("TracExplorer.Desktop.Resources", type.Assembly).GetString("ToolTip_SelectionSettings"), button.ToolTipText);
                            Assert.IsNotNull(button.Image);
                            bool opened = false;
                            using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
                            {
                                timer.Tick += delegate
                                {
                                    foreach (Form dialog in Application.OpenForms)
                                        if (dialog.GetType().Name == "SelectionSettingsForm")
                                        {
                                            opened = true;
                                            timer.Stop();
                                            dialog.DialogResult = DialogResult.Cancel;
                                            break;
                                        }
                                };
                                timer.Start();
                                button.PerformClick();
                                timer.Stop();
                            }
                            Assert.IsTrue(opened, "The settings button should open the selection settings dialog.");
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
            finally
            {
                pathField.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void DesktopCopyIncludesSearchHiddenTicketsFromCurrentResult()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var settingsPath = typeof(UiSettingsPaths).GetField("settingsDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic);
            settingsPath.SetValue(null, directory);
            try
            {
                Exception failure = null;
                var thread = new Thread(delegate()
                {
                    try
                    {
                        var type = typeof(TracExplorer.Desktop.DesktopSettings).Assembly.GetType("TracExplorer.Desktop.TicketForm", true);
                        var server = new ServerDetails("https://example.invalid/");
                        var query = new TicketQueryDefinition("query", "status=new");
                        server.TicketQueries.Add(query);
                        using (var form = (Form)Activator.CreateInstance(type, new object[] { null, server, query, TracExplorer.Desktop.DesktopSettings.CreateDefault() }))
                        {
                            var view = (TicketView)type.GetField("view", PrivateInstance).GetValue(form);
                            var result = new SortableBindingList<Ticket>();
                            result.Add(new Ticket { Id = 1, Summary = "visible", Selection = "fixes" });
                            result.Add(new Ticket { Id = 2, Summary = "hidden", Selection = "refs" });
                            view.GetType().GetField("allTickets", PrivateInstance).SetValue(view, result);
                            Field<ToolStripTextBox>(view, "searchTextBox").Text = "visible";
                            var args = new object[] { 0 };
                            string text = (string)type.GetMethod("BuildCopyText", PrivateInstance).Invoke(form, args);
                            Assert.AreEqual(2, (int)args[0]);
                            Assert.AreEqual("fixes #1: visible\nrefs #2: hidden\n", text);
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
                settingsPath.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void ToolbarFitsWithoutOverflowAtNormalWidths()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 1000 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        form.Show();
                        var server = Field<ToolStripTextBox>(view, "cmbServer");
                        server.Text = "http://system.fclabs.net/test/trac/";
                        var strip = Field<ToolStrip>(view, "toolStrip1");
                        foreach (int width in new[] { 1000, 700, 1400, 800, 1000 })
                        {
                            form.Width = width;
                            view.GetType().GetMethod("UpdateServerWidth", PrivateInstance).Invoke(view, null);
                            Application.DoEvents();
                            string details = "";
                            foreach (ToolStripItem item in strip.Items)
                                details += string.Format(" [{0} {1} width={2} margin={3} bounds={4}]", item.Name, item.Placement, item.Width, item.Margin, item.Bounds);
                            Assert.IsFalse(strip.OverflowButton.Visible, "Overflow at width " + width + ", strip " + strip.ClientSize.Width + details);
                            foreach (ToolStripItem item in strip.Items)
                                Assert.AreEqual(ToolStripItemPlacement.Main, item.Placement, item.Name + " at width " + width);
                        }
                        using (var largerFont = new System.Drawing.Font(strip.Font.FontFamily, strip.Font.Size * 1.5f))
                        {
                            strip.Font = largerFont;
                            form.Width = 1200;
                            view.GetType().GetMethod("UpdateServerWidth", PrivateInstance).Invoke(view, null);
                            Application.DoEvents();
                            Assert.IsFalse(strip.OverflowButton.Visible, "Larger text must fit when the window has enough room.");
                            foreach (ToolStripItem item in strip.Items)
                                Assert.AreEqual(ToolStripItemPlacement.Main, item.Placement, item.Name + " with larger text");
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
        public void DesktopMainWindowRestoresPlacementAndHandlesMissingMonitor()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            pathField.SetValue(null, Path.Combine(directory, "servers.xml"));
            Exception failure = null;
            try
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        var type = typeof(TracExplorer.Desktop.DesktopSettings).Assembly.GetType("TracExplorer.Desktop.ExplorerForm", true);
                        string settings = Path.Combine(directory, "desktop.xml");
                        string placement = Path.Combine(directory, "TracExplorer.ServerList.window.config");
                        var area = Screen.PrimaryScreen.WorkingArea;
                        var expected = new System.Drawing.Rectangle(area.Left + 30, area.Top + 30, 500, 500);
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null, new object[] { settings }, null))
                        {
                            form.Opacity = 0;
                            form.ShowInTaskbar = false;
                            form.Show();
                            form.Bounds = expected;
                            Application.DoEvents();
                            form.Close();
                        }
                        Assert.IsTrue(File.Exists(placement));
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null, new object[] { settings }, null))
                        {
                            form.Opacity = 0;
                            form.ShowInTaskbar = false;
                            form.Show();
                            Application.DoEvents();
                            Assert.AreEqual(expected, form.Bounds);
                            form.WindowState = FormWindowState.Maximized;
                            Application.DoEvents();
                            form.Close();
                        }
                        var serializer = new System.Xml.Serialization.XmlSerializer(typeof(TracExplorer.Common.WindowPlacementData));
                        TracExplorer.Common.WindowPlacementData saved;
                        using (var stream = File.OpenRead(placement))
                            saved = (TracExplorer.Common.WindowPlacementData)serializer.Deserialize(stream);
                        Assert.IsTrue(saved.Maximized);
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null, new object[] { settings }, null))
                        {
                            form.Opacity = 0;
                            form.ShowInTaskbar = false;
                            form.Show();
                            Application.DoEvents();
                            Assert.AreEqual(FormWindowState.Maximized, form.WindowState);
                            form.Close();
                        }
                        saved = new TracExplorer.Common.WindowPlacementData { X = 100000, Y = 100000, Width = 500, Height = 500 };
                        using (var stream = File.Create(placement)) serializer.Serialize(stream, saved);
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null, new object[] { settings }, null))
                        {
                            form.Opacity = 0;
                            form.ShowInTaskbar = false;
                            form.Show();
                            Application.DoEvents();
                            Assert.IsTrue(area.IntersectsWith(form.Bounds), "An off-screen window must be returned to a visible screen.");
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
            finally
            {
                pathField.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void TicketListPlacementIsSharedWithTortoise()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "ticket-window.xml");
            var legacyType = typeof(TracExplorer.TSVNTrac.TracProvider).Assembly.GetType("TracExplorer.TSVNTrac.TicketSelectorPlacement", true);
            var pathField = legacyType.GetField("SettingsPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            pathField.SetValue(null, path);
            Exception failure = null;
            try
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        var area = Screen.PrimaryScreen.WorkingArea;
                        var first = new System.Drawing.Rectangle(area.Left + 40, area.Top + 40, 650, 500);
                        using (var form = new Form { Opacity = 0, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Bounds = first })
                        {
                            form.Show();
                            Application.DoEvents();
                            legacyType.GetMethod("Save", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { form });
                            form.Close();
                        }
                        using (var form = new Form { Opacity = 0, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen })
                        {
                            form.Show();
                            TicketListPlacement.Restore(form, path);
                            Application.DoEvents();
                            Assert.AreEqual(first, form.Bounds, "Desktop should read the TortoiseSVN placement.");
                            form.Bounds = new System.Drawing.Rectangle(area.Left + 60, area.Top + 60, 700, 550);
                            TicketListPlacement.Save(form, path);
                            form.Close();
                        }
                        using (var form = new Form { Opacity = 0, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterScreen })
                        {
                            form.Show();
                            legacyType.GetMethod("Restore", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { form });
                            Application.DoEvents();
                            Assert.AreEqual(new System.Drawing.Rectangle(area.Left + 60, area.Top + 60, 700, 550), form.Bounds,
                                "TortoiseSVN should read the desktop placement.");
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
            finally
            {
                pathField.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void WindowPlacementKeepsSavedPixelsAndDpiUntilResized()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            Exception failure = null;
            try
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        VerifyPlacementDpi(Path.Combine(directory, "servers.xml"), WindowPlacement.Restore, WindowPlacement.Save, false);
                        VerifyPlacementDpi(Path.Combine(directory, "tickets.xml"), TicketListPlacement.Restore, TicketListPlacement.Save, true);
                    }
                    catch (Exception ex) { failure = ex; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (failure != null) Assert.Fail(failure.ToString());
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void VerifyPlacementDpi(string path, Action<Form, string> restore, Action<Form, string> save, bool ticketList)
        {
            var area = Screen.PrimaryScreen.WorkingArea;
            var original = new System.Drawing.Size(601, 501);
            using (var form = new Form { Opacity = 0, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual,
                Bounds = new System.Drawing.Rectangle(area.Left + 40, area.Top + 40, original.Width, original.Height) })
            {
                form.Show();
                save(form, path);
            }

            var xml = new System.Xml.XmlDocument();
            xml.Load(path);
            var dpiElement = xml.DocumentElement["Dpi"];
            int dpi = Int32.Parse(dpiElement.InnerText, System.Globalization.CultureInfo.InvariantCulture);
            Assert.IsTrue(dpi > 0);
            xml.DocumentElement.RemoveChild(dpiElement);
            xml.Save(path);
            string legacy = File.ReadAllText(path);
            using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
            {
                form.Show();
                restore(form, path);
                Assert.AreEqual(original, form.Size, "A legacy screen size must be restored verbatim.");
                save(form, path);
            }
            Assert.AreEqual(legacy, File.ReadAllText(path), "Opening a legacy setting must not migrate it.");

            dpiElement.InnerText = (dpi * 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
            xml.DocumentElement.AppendChild(dpiElement);
            xml.Save(path);
            string differentDpi = File.ReadAllText(path);
            using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
            {
                form.Show();
                restore(form, path);
                Assert.AreEqual(new System.Drawing.Size(301, 251), form.Size);
                save(form, path);
                Assert.AreEqual(differentDpi, File.ReadAllText(path), "Restoring a rounded size must not overwrite the reference size.");

                form.Left += 20;
                save(form, path);
                AssertSavedSize(path, ticketList, original, dpi * 2);

                form.Size = new System.Drawing.Size(503, 403);
                save(form, path);
                AssertSavedSize(path, ticketList, form.Size, dpi);
            }
            using (var form = new Form { Opacity = 0, ShowInTaskbar = false })
            {
                form.Show();
                restore(form, path);
                Assert.AreEqual(new System.Drawing.Size(503, 403), form.Size, "The same DPI must restore the exact resized dimensions.");
            }
        }

        private static void AssertSavedSize(string path, bool ticketList, System.Drawing.Size expected, int dpi)
        {
            var xml = new System.Xml.XmlDocument();
            xml.Load(path);
            var root = xml.DocumentElement;
            Func<string, int> value = key => Int32.Parse(root[key].InnerText, System.Globalization.CultureInfo.InvariantCulture);
            var size = ticketList
                ? new System.Drawing.Size(value("Right") - value("Left"), value("Bottom") - value("Top"))
                : new System.Drawing.Size(value("Width"), value("Height"));
            Assert.AreEqual(expected, size);
            Assert.AreEqual(dpi, value("Dpi"));
        }

        [TestMethod]
        public void SharedUiSettingsUseCommonFileNames()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var field = typeof(UiSettingsPaths).GetField("settingsDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic);
            field.SetValue(null, directory);
            try
            {
                Assert.AreEqual(Path.Combine(directory, "TracExplorer.ServerList.window.config"), UiSettingsPaths.ServerListWindowPath);
                Assert.AreEqual(Path.Combine(directory, "TracExplorer.TicketList.window.config"), UiSettingsPaths.TicketListWindowPath);
                Assert.AreEqual(Path.Combine(directory, "TracExplorer.TicketList.columns.config"), UiSettingsPaths.TicketListColumnsPath);
                Assert.AreEqual(0, Directory.GetFiles(directory).Length);
            }
            finally { field.SetValue(null, null); Directory.Delete(directory, true); }
        }

        [TestMethod]
        public void TortoiseProviderValidatesRequiredFieldsWhenAdvancing()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var paths = typeof(UiSettingsPaths).GetField("settingsDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic);
            var servers = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            paths.SetValue(null, directory);
            servers.SetValue(null, Path.Combine(directory, "servers.xml"));
            Exception failure = null;
            try
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        using (var form = new TracExplorer.TSVNTrac.AddNewProviderForm(null))
                        {
                            var wizard = Field<Gui.Wizard.Wizard>(form, "wizard1");
                            var next = wizard.Controls.Find("btnNext", true);
                            var explorer = Field<TracExplorerControl>(form, "tracExplorerControl");
                            var tree = Field<TreeView>(explorer, "treeTrac");
                            var items = Field<CheckedListBox>(form, "lstSelectionStatus");
                            var format = Field<TextBox>(form, "textFormat");
                            form.ShowInTaskbar = false;
                            form.Shown += delegate
                            {
                                form.BeginInvoke(new Action(delegate
                                {
                                    try
                                    {
                                        var button = (Button)next[0];
                                        Assert.IsFalse(button.Enabled);
                                        Assert.AreEqual("", FieldValidation.GetError(explorer));

                                        var query = new TicketQueryDefinition("Open", "status=new");
                                        var nodeType = typeof(TracExplorerControl).GetNestedType("TicketNode", BindingFlags.NonPublic);
                                        var node = (TreeNode)Activator.CreateInstance(nodeType, new object[] { new ServerDetails("https://example.invalid/"), query });
                                        tree.Nodes.Add(node);
                                        tree.SelectedNode = node;
                                        button.PerformClick();
                                        Assert.IsTrue(items.Visible);
                                        Assert.AreEqual(DialogLayout.Scale(format.Parent, 16), format.Parent.ClientSize.Height - format.Bottom);
                                        Assert.IsFalse(button.Enabled);
                                        Assert.AreEqual("", FieldValidation.GetError(items));
                                        items.SetItemChecked(0, true);
                                        Assert.IsTrue(button.Enabled);
                                        items.SetItemChecked(0, false);
                                        Assert.IsFalse(button.Enabled);
                                        items.SetItemChecked(0, true);
                                        format.Text = "  ";
                                        button.PerformClick();
                                        Assert.AreEqual(DialogResult.None, form.DialogResult);
                                        Assert.AreEqual("", FieldValidation.GetError(items));
                                        Assert.AreNotEqual("", FieldValidation.GetError(format));

                                        format.Text = "{3}";
                                        button.PerformClick();
                                        Assert.AreEqual(DialogResult.None, form.DialogResult);
                                        Assert.AreNotEqual("", FieldValidation.GetError(format));

                                        format.Text = "{0} #{1}\\n";
                                        button.PerformClick();
                                        Assert.AreEqual(DialogResult.OK, form.DialogResult);
                                    }
                                    catch (Exception ex)
                                    {
                                        failure = ex;
                                        form.Close();
                                    }
                                }));
                            };
                            var result = form.ShowDialog();
                            if (failure != null) return;
                            Assert.AreEqual(DialogResult.OK, result);
                            Assert.AreEqual("{0} #{1}\\n", form.Selection.Format);
                            CollectionAssert.AreEqual(new[] { "closed" }, form.Selection.Items);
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
                paths.SetValue(null, null);
                servers.SetValue(null, null);
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void ServerListPlacementIsSharedBetweenDesktopAndTortoise()
        {
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(directory);
            var paths = typeof(UiSettingsPaths).GetField("settingsDirectoryOverride", BindingFlags.Static | BindingFlags.NonPublic);
            var servers = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            paths.SetValue(null, directory);
            servers.SetValue(null, Path.Combine(directory, "servers.xml"));
            Exception failure = null;
            try
            {
                var thread = new Thread(delegate()
                {
                    try
                    {
                        var type = typeof(TracExplorer.Desktop.DesktopSettings).Assembly.GetType("TracExplorer.Desktop.ExplorerForm", true);
                        string selectionFile = Path.Combine(directory, "selection.xml");
                        string placementFile = UiSettingsPaths.ServerListWindowPath;
                        var area = Screen.PrimaryScreen.WorkingArea;
                        var expected = new System.Drawing.Rectangle(area.Left + 50, area.Top + 50, 650, 500);
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null,
                            new object[] { selectionFile, placementFile }, null))
                        {
                            form.Opacity = 0; form.ShowInTaskbar = false; form.Show();
                            form.Bounds = expected; Application.DoEvents(); form.Close();
                        }
                        var next = new System.Drawing.Rectangle(area.Left + 75, area.Top + 75, 700, 520);
                        using (var form = new TracExplorer.TSVNTrac.AddNewProviderForm(null))
                        {
                            form.Opacity = 0; form.ShowInTaskbar = false; form.Show(); Application.DoEvents();
                            Assert.AreEqual(expected, form.Bounds);
                            form.Bounds = next; Application.DoEvents(); form.Close();
                        }
                        using (var form = (Form)Activator.CreateInstance(type, PrivateInstance, null,
                            new object[] { selectionFile, placementFile }, null))
                        {
                            form.Opacity = 0; form.ShowInTaskbar = false; form.Show(); Application.DoEvents();
                            Assert.AreEqual(next, form.Bounds);
                            form.Close();
                        }
                    }
                    catch (Exception ex) { failure = ex; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start(); thread.Join();
                if (failure != null) Assert.Fail(failure.ToString());
            }
            finally
            {
                paths.SetValue(null, null);
                servers.SetValue(null, null);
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
                        var statusBand = count.Parent;
                        int lineHeight = count.PreferredHeight;
                        Assert.AreEqual(lineHeight, statusBand.Height);
                        message.Text = new string('X', 300);
                        form.Width = 460;
                        Application.DoEvents();
                        Assert.AreEqual(lineHeight, statusBand.Height);
                        message.Text = "";
                        form.Width = 900;
                        Application.DoEvents();
                        int ticketRight = count.PointToScreen(System.Drawing.Point.Empty).X + count.Width;
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_SelectedCount"), 1, string.Format(CommonResources.GetString("Status_TicketCount"), 1, 15)), count.Text);
                        Field<ToolStripButton>(view, "clearSearchButton").PerformClick();
                        Application.DoEvents();
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_SelectedCount"), 1, string.Format(CommonResources.GetString("Status_TicketCount"), 15, 15)), count.Text);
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
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_SelectedCount"), 1, string.Format(CommonResources.GetString("Status_TicketCount"), 2, 2)), Field<Label>(view, "countLabel").Text);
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
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_TicketCount"), 2, 2), countLabel.Text);
                        Assert.AreEqual(right, countLabel.PointToScreen(System.Drawing.Point.Empty).X + countLabel.Width);
                        grid.Rows[1].Cells["colSelection"].Value = "fixes";
                        Application.DoEvents();
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_SelectedCount"), 1, string.Format(CommonResources.GetString("Status_TicketCount"), 2, 2)), countLabel.Text);
                        Assert.AreEqual(right, countLabel.PointToScreen(System.Drawing.Point.Empty).X + countLabel.Width);
                        search.Text = "#20";
                        Assert.AreEqual(1, grid.Rows.Count);
                        Assert.AreEqual(20, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual(1, view.SelectedTickets().Count);
                        Assert.AreSame(first, view.SelectedTickets()[0]);
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_SelectedCount"), 1, string.Format(CommonResources.GetString("Status_TicketCount"), 1, 2)), countLabel.Text);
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
                        CompleteQuery(view, Array.Empty<TicketField>(), reloaded);
                        Assert.AreEqual("needle", search.Text);
                        Assert.AreEqual(2, grid.Rows.Count);
                        Assert.AreEqual(40, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        Assert.AreEqual(string.Format(CommonResources.GetString("Status_TicketCount"), 2, 2), countLabel.Text);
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
        public void ScrolledColumnDragPaintsGuidesAndAppliesChangesOnRelease()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 720, Height = 500 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        RunWithMessageLoop(form, () =>
                        {
                            var grid = Field<DataGridView>(view, "dataGridView1");
                            Bind(view, new SortableBindingList<Ticket>
                            {
                                new Ticket { Id = 2, Summary = "second" },
                                new Ticket { Id = 1, Summary = "first" }
                            });
                            Assert.IsTrue(IsDoubleBuffered(grid));

                            var id = grid.Columns["colId"];
                            var source = grid.Columns["colTicketType"];
                            var target = grid.Columns["colSummary"];
                            source.Width = 160;
                            target.Width = 220;
                            int idLeft = grid.GetCellDisplayRectangle(id.Index, -1, true).Left;
                            grid.HorizontalScrollingOffset = 53;
                            Assert.IsTrue(grid.FirstDisplayedScrollingColumnHiddenWidth > 0);
                            Assert.AreEqual(idLeft, grid.GetCellDisplayRectangle(id.Index, -1, true).Left);
                            Assert.IsTrue(id.Frozen);
                            Assert.IsFalse(source.Frozen);

                            var header = grid.GetCellDisplayRectangle(source.Index, -1, true);
                            int y = header.Top + header.Height / 2;
                            int divider = header.Right - 1;
                            int width = source.Width;
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(divider, y));
                            SendMessage(grid.Handle, 0x0200, new IntPtr(1), Coordinates(divider + 30, y));
                            var line = Field<System.Drawing.Rectangle>(grid, "insertionGuide");
                            Assert.IsTrue(line.Height > grid.ColumnHeadersHeight);
                            AssertGuidePaints(grid, line.X, line.Y + line.Height / 2);
                            Assert.AreEqual(width, source.Width);
                            SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(divider + 30, y));
                            Assert.AreEqual(width + 30, source.Width);
                            Assert.IsTrue(Field<System.Drawing.Rectangle>(grid, "insertionGuide").IsEmpty);

                            grid.HorizontalScrollingOffset = 53;
                            header = grid.GetCellDisplayRectangle(source.Index, -1, true);
                            var destination = grid.GetCellDisplayRectangle(target.Index, -1, true);
                            int from = header.Left + header.Width / 2;
                            int to = destination.Right - 12;
                            int oldIndex = source.DisplayIndex;
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(from, y));
                            SendMessage(grid.Handle, 0x0200, new IntPtr(1), Coordinates(to, y));
                            var outline = Field<System.Drawing.Rectangle>(grid, "moveGuide");
                            line = Field<System.Drawing.Rectangle>(grid, "insertionGuide");
                            Assert.IsTrue(outline.Left >= header.Left);
                            Assert.IsTrue(outline.Width > 0 && line.Height > 0);
                            AssertGuidePaints(grid, outline.Left + outline.Width / 2, outline.Top);
                            AssertGuidePaints(grid, line.X, line.Y + line.Height / 2);
                            Assert.AreEqual(oldIndex, source.DisplayIndex);
                            SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(to, y));
                            Assert.AreEqual(target.DisplayIndex + 1, source.DisplayIndex);
                            Assert.IsTrue(Field<System.Drawing.Rectangle>(grid, "moveGuide").IsEmpty);
                            Assert.IsTrue(Field<System.Drawing.Rectangle>(grid, "insertionGuide").IsEmpty);
                        });
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        private static void AssertGuidePaints(DataGridView grid, int x, int y)
        {
            using (var bitmap = new System.Drawing.Bitmap(grid.Width, grid.Height))
            {
                grid.DrawToBitmap(bitmap, grid.ClientRectangle);
                Assert.AreEqual(System.Drawing.SystemColors.HotTrack.ToArgb(), bitmap.GetPixel(x, y).ToArgb(),
                    "The guide must be visible in the buffered paint output.");
            }
        }

        [TestMethod]
        public void CancelledHeaderDragPreservesWidthAndHeaderClicksStillSort()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new Form { Opacity = 0, ShowInTaskbar = false, Width = 720 })
                    using (var view = new TicketView { Dock = DockStyle.Fill })
                    {
                        form.Controls.Add(view);
                        RunWithMessageLoop(form, () =>
                        {
                            var grid = Field<DataGridView>(view, "dataGridView1");
                            Bind(view, new SortableBindingList<Ticket>
                            {
                                new Ticket { Id = 2, Summary = "second" },
                                new Ticket { Id = 1, Summary = "first" }
                            });
                            var id = grid.Columns["colId"];
                            var header = grid.GetCellDisplayRectangle(id.Index, -1, true);
                            int y = header.Top + header.Height / 2;
                            int width = id.Width;
                            int divider = header.Right - 1;
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(divider, y));
                            SendMessage(grid.Handle, 0x0200, new IntPtr(1), Coordinates(divider + 25, y));
                            Assert.IsFalse(Field<System.Drawing.Rectangle>(grid, "insertionGuide").IsEmpty);
                            grid.Capture = false;
                            Assert.AreEqual(width, id.Width);
                            Assert.IsTrue(Field<System.Drawing.Rectangle>(grid, "insertionGuide").IsEmpty);

                            int center = header.Left + header.Width / 2;
                            int index = id.DisplayIndex;
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(center, y));
                            SendMessage(grid.Handle, 0x0200, new IntPtr(1), Coordinates(center + 60, y));
                            SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(center + 60, y));
                            Assert.AreEqual(index, id.DisplayIndex);
                            Assert.IsTrue(grid.AllowUserToOrderColumns);

                            var summary = grid.Columns["colSummary"];
                            var summaryHeader = grid.GetCellDisplayRectangle(summary.Index, -1, true);
                            int summaryCenter = summaryHeader.Left + summaryHeader.Width / 2;
                            Assert.AreEqual(summary.Index, grid.HitTest(summaryCenter, y).ColumnIndex);
                            SendMessage(grid.Handle, 0x0201, new IntPtr(1), Coordinates(summaryCenter, y));
                            SendMessage(grid.Handle, 0x0202, IntPtr.Zero, Coordinates(summaryCenter, y));
                            Assert.AreSame(summary, grid.SortedColumn);
                            Assert.AreEqual(1, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        });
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
                    int savedDpi = 0;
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
                        MenuItem(view, CommonResources.GetString("TicketField_Keywords")).PerformClick();
                        Application.DoEvents();
                        savedDpi = grid.DeviceDpi;
                        grid.Columns["colIcon"].Width = 42;
                        MenuItem(view, CommonResources.GetString("TicketField_Status")).PerformClick();
                        Assert.IsFalse(grid.Columns["colStatus"].Visible);
                        grid.Columns["colSummary"].Width = 301;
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
                        Assert.AreEqual(301, grid.Columns["colSummary"].Width);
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
                    Assert.AreEqual(301, moved.Width);
                    Assert.AreEqual(savedDpi, moved.Dpi);
                    Assert.IsTrue(oldSettings.Columns.Find(c => c.Name == "colKeywords").Width > 0);

                    var icon = oldSettings.Columns.Find(c => c.Name == "colIcon");
                    icon.Width = 84;
                    icon.Dpi = savedDpi * 2;
                    var id = oldSettings.Columns.Find(c => c.Name == "colId");
                    id.Width = 123;
                    id.Dpi = 0;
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
                        Assert.AreEqual(301, grid.Columns["colSummary"].Width);
                        Assert.AreEqual(42, grid.Columns["colIcon"].Width);
                        Assert.AreEqual((int)Math.Round(123.0 * savedDpi / 96), grid.Columns["colId"].Width);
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
                        Assert.AreEqual(301, grid.Columns["colSummary"].Width);
                        Assert.AreEqual(42, grid.Columns["colIcon"].Width);
                        Assert.AreEqual((int)Math.Round(123.0 * savedDpi / 96), grid.Columns["colId"].Width);
                        Assert.AreEqual(6, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        grid.Columns["colCreated"].Visible = false;
                        Bind(view, reloaded);
                        Assert.AreEqual(6, ((Ticket)grid.Rows[0].DataBoundItem).Id);
                        view.SaveColumnSettings();
                        using (var file = File.OpenRead(path)) oldSettings = (TicketColumnSettings)serializer.Deserialize(file);
                        icon = oldSettings.Columns.Find(c => c.Name == "colIcon");
                        Assert.AreEqual(84, icon.Width, "A non-width change must preserve the original pixel width.");
                        Assert.AreEqual(savedDpi * 2, icon.Dpi);
                        id = oldSettings.Columns.Find(c => c.Name == "colId");
                        Assert.AreEqual(123, id.Width, "A non-width change must preserve the legacy width.");
                        Assert.AreEqual(0, id.Dpi);
                        MenuItem(view, CommonResources.GetString("Menu_ResetColumns")).PerformClick();
                        Application.DoEvents();
                        Assert.IsTrue(grid.Columns["colStatus"].Visible);
                        Assert.IsFalse(grid.Columns["colKeywords"].Visible);
                        Assert.AreNotEqual(301, grid.Columns["colSummary"].Width);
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
