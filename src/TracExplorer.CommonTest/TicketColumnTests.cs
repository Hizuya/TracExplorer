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
