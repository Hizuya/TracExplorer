using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace TracExplorer.Common
{
    [XmlRoot("TicketColumns")]
    public sealed class TicketColumnSettings
    {
        public List<TicketColumnSetting> Columns { get; set; }
        public string SortColumn { get; set; }
        public bool SortDescending { get; set; }

        public TicketColumnSettings() { Columns = new List<TicketColumnSetting>(); }
    }

    public sealed class TicketColumnSetting
    {
        public string Name { get; set; }
        public bool Visible { get; set; }
        public int Width { get; set; }
        [DefaultValue(0)]
        public int Dpi { get; set; }
    }

    public partial class TicketView
    {
        private string columnSettingsPath;
        private string sortColumnName;
        private ListSortDirection sortDirection;
        private TicketColumnSettings defaultColumns;
        private bool updatingColumns;
        private bool rebindingTickets;
        private bool columnsDirty;
        private bool widthSizingScheduled;
        private readonly Dictionary<string, TicketColumnSetting> columnWidths = new Dictionary<string, TicketColumnSetting>(StringComparer.Ordinal);
        private int columnDpi;
        private Timer columnSaveTimer;
        private ContextMenuStrip columnMenu;

        private void InitializeColumnCustomization()
        {
            dataGridView1.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            colSelection.Frozen = true;
            colIcon.Frozen = true;
            colId.Frozen = true;
            foreach (DataGridViewColumn column in dataGridView1.Columns)
                column.HeaderCell.ToolTipText = column.HeaderText;
            columnMenu = new ContextMenuStrip();
            columnMenu.Opening += ColumnMenu_Opening;
            dataGridView1.ColumnHeaderMouseClick += Grid_ColumnHeaderMouseClick;
            dataGridView1.ColumnDisplayIndexChanged += Column_Changed;
            dataGridView1.ColumnWidthChanged += Column_WidthChanged;
            dataGridView1.HandleCreated += ColumnDpiChanged;
            dataGridView1.DpiChangedAfterParent += ColumnDpiChanged;
            dataGridView1.VisibleChanged += delegate { ScheduleDefaultWidths(); };
            dataGridView1.ColumnStateChanged += Column_StateChanged;
            dataGridView1.Sorted += Grid_Sorted;
            columnSaveTimer = new Timer();
            columnSaveTimer.Interval = 500;
            columnSaveTimer.Tick += delegate { SaveColumnSettings(); };
        }

        public void ConfigureColumnSettings(string path)
        {
            if (columnSettingsPath != null)
                throw new InvalidOperationException(TracExplorer.Common.CommonResources.GetString("InvalidOperationException_ColumnSettingsAlreadyConfigured"));
            columnSettingsPath = path;
            columnDpi = dataGridView1.DeviceDpi;
            defaultColumns = CaptureColumns();
            TicketColumnSettings settings = ReadColumnSettings(path);
            if (settings != null)
                ApplyColumnSettings(settings);
        }

        private TicketColumnSettings CaptureColumns()
        {
            var settings = new TicketColumnSettings();
            var ordered = new List<DataGridViewColumn>();
            foreach (DataGridViewColumn column in dataGridView1.Columns)
                ordered.Add(column);
            ordered.Sort(delegate(DataGridViewColumn a, DataGridViewColumn b) { return a.DisplayIndex.CompareTo(b.DisplayIndex); });
            foreach (DataGridViewColumn column in ordered)
            {
                columnWidths.TryGetValue(column.Name, out TicketColumnSetting saved);
                settings.Columns.Add(new TicketColumnSetting { Name = column.Name, Visible = column.Visible,
                    Width = saved?.Width ?? 0, Dpi = saved?.Dpi ?? 0 });
            }
            settings.SortColumn = sortColumnName;
            settings.SortDescending = sortDirection == ListSortDirection.Descending;
            return settings;
        }

        private void ApplyColumnSettings(TicketColumnSettings settings)
        {
            if (settings.Columns == null)
                return;
            updatingColumns = true;
            try
            {
                var ordered = new List<DataGridViewColumn>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (TicketColumnSetting saved in settings.Columns)
                {
                    if (saved == null || string.IsNullOrEmpty(saved.Name) || !seen.Add(saved.Name) ||
                        !dataGridView1.Columns.Contains(saved.Name))
                        continue;
                    DataGridViewColumn column = dataGridView1.Columns[saved.Name];
                    if (!column.Frozen) ordered.Add(column);
                    if (saved.Width >= 4 && saved.Width <= (saved.Dpi > 0 ? 65536 : 4096))
                    {
                        columnWidths[column.Name] = saved;
                        ApplyColumnWidth(column, saved);
                    }
                    if (column != colSelection)
                        column.Visible = saved.Visible;
                }
                var remaining = new List<DataGridViewColumn>();
                foreach (DataGridViewColumn column in dataGridView1.Columns)
                    if (!column.Frozen && !seen.Contains(column.Name)) remaining.Add(column);
                remaining.Sort(delegate(DataGridViewColumn a, DataGridViewColumn b) { return a.DisplayIndex.CompareTo(b.DisplayIndex); });
                ordered.AddRange(remaining);
                int frozenCount = dataGridView1.Columns.Count - ordered.Count;
                for (int i = ordered.Count - 1; i >= 0; i--)
                    ordered[i].DisplayIndex = frozenCount;
                if (VisibleDataColumnCount() == 0)
                    colId.Visible = true;
                if (!string.IsNullOrEmpty(settings.SortColumn) && dataGridView1.Columns.Contains(settings.SortColumn) &&
                    dataGridView1.Columns[settings.SortColumn].SortMode != DataGridViewColumnSortMode.NotSortable)
                {
                    sortColumnName = settings.SortColumn;
                    sortDirection = settings.SortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
                }
                else
                    sortColumnName = null;
            }
            finally { updatingColumns = false; }
            ApplyCurrentSort();
            ScheduleDefaultWidths();
        }

        private int VisibleDataColumnCount()
        {
            int count = 0;
            foreach (DataGridViewColumn column in dataGridView1.Columns)
                if (column.Visible && column != colSelection && column != colIcon) count++;
            return count;
        }

        private void Grid_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.ColumnIndex >= 0)
                columnMenu.Show(Cursor.Position);
        }

        private void ColumnMenu_Opening(object sender, CancelEventArgs e)
        {
            columnMenu.Items.Clear();
            var ordered = new List<DataGridViewColumn>();
            foreach (DataGridViewColumn column in dataGridView1.Columns)
                if (column != colSelection) ordered.Add(column);
            ordered.Sort(delegate(DataGridViewColumn a, DataGridViewColumn b) { return a.DisplayIndex.CompareTo(b.DisplayIndex); });
            foreach (DataGridViewColumn column in ordered)
            {
                DataGridViewColumn selected = column;
                var item = new ToolStripMenuItem(column == colIcon ? TracExplorer.Common.CommonResources.GetString("Menu_Icon") : column.HeaderText);
                item.Checked = column.Visible;
                item.Enabled = column == colIcon || !column.Visible || VisibleDataColumnCount() > 1;
                item.Click += delegate { selected.Visible = !selected.Visible; };
                columnMenu.Items.Add(item);
            }
            columnMenu.Items.Add(new ToolStripSeparator());
            var reset = new ToolStripMenuItem(TracExplorer.Common.CommonResources.GetString("Menu_ResetColumns"));
            reset.Click += delegate {
                columnWidths.Clear();
                defaultColumns.SortColumn = sortColumnName;
                defaultColumns.SortDescending = sortDirection == ListSortDirection.Descending;
                ApplyColumnSettings(defaultColumns);
                MarkColumnsDirty();
            };
            reset.Enabled = defaultColumns != null;
            columnMenu.Items.Add(reset);
        }

        private void Column_Changed(object sender, DataGridViewColumnEventArgs e) { MarkColumnsDirty(); }
        private void Column_WidthChanged(object sender, DataGridViewColumnEventArgs e)
        {
            if (updatingColumns || columnSettingsPath == null || dataGridView1.DeviceDpi != columnDpi) return;
            RememberColumnWidth(e.Column);
            MarkColumnsDirty();
        }
        private void RememberColumnWidth(DataGridViewColumn column)
        {
            columnWidths[column.Name] = new TicketColumnSetting { Width = column.Width, Dpi = columnDpi };
        }

        private void ApplyColumnWidth(DataGridViewColumn column, TicketColumnSetting saved)
        {
            int dpi = saved.Dpi > 0 ? saved.Dpi : 96;
            int width = (int)Math.Min(65536, Math.Round((double)saved.Width * columnDpi / dpi));
            column.Width = Math.Max(column.MinimumWidth, width);
        }

        private void ColumnDpiChanged(object sender, EventArgs e)
        {
            if (columnSettingsPath == null || dataGridView1.DeviceDpi == columnDpi) return;

            columnDpi = dataGridView1.DeviceDpi;
            bool wasUpdating = updatingColumns;
            updatingColumns = true;
            try
            {
                foreach (DataGridViewColumn column in dataGridView1.Columns)
                    if (columnWidths.TryGetValue(column.Name, out TicketColumnSetting saved))
                        ApplyColumnWidth(column, saved);
            }
            finally { updatingColumns = wasUpdating; }
        }

        private void Column_StateChanged(object sender, DataGridViewColumnStateChangedEventArgs e)
        {
            if ((e.StateChanged & DataGridViewElementStates.Visible) != 0)
            {
                if (e.Column != colSelection) MarkColumnsDirty();
                if (e.Column.Visible) ScheduleDefaultWidths();
            }
        }
        private void Grid_Sorted(object sender, EventArgs e)
        {
            if (updatingColumns || rebindingTickets || dataGridView1.SortedColumn == null)
                return;
            sortColumnName = dataGridView1.SortedColumn.Name;
            sortDirection = dataGridView1.SortOrder == SortOrder.Descending ? ListSortDirection.Descending : ListSortDirection.Ascending;
            MarkColumnsDirty();
        }
        private void MarkColumnsDirty()
        {
            if (updatingColumns || columnSettingsPath == null)
                return;
            columnsDirty = true;
            columnSaveTimer.Stop();
            columnSaveTimer.Start();
        }

        private void BindTickets(SortableBindingList<Ticket> tickets)
        {
            rebindingTickets = true;
            try { dataGridView1.DataSource = tickets; }
            finally { rebindingTickets = false; }
            ApplyCurrentSort();
            ScheduleDefaultWidths();
        }

        private void ScheduleDefaultWidths()
        {
            if (widthSizingScheduled || updatingColumns || columnSettingsPath == null ||
                !dataGridView1.IsHandleCreated || !dataGridView1.Visible || dataGridView1.DataSource == null)
                return;
            widthSizingScheduled = true;
            dataGridView1.BeginInvoke((MethodInvoker)delegate
            {
                widthSizingScheduled = false;
                if (dataGridView1.IsDisposed || !dataGridView1.Visible || dataGridView1.DataSource == null)
                    return;
                updatingColumns = true;
                try
                {
                    int maxWidth = (int)Math.Round(400.0 * dataGridView1.DeviceDpi / 96.0);
                    foreach (DataGridViewColumn column in dataGridView1.Columns)
                    {
                        if (!column.Visible || columnWidths.ContainsKey(column.Name))
                            continue;
                        dataGridView1.AutoResizeColumn(column.Index, DataGridViewAutoSizeColumnMode.DisplayedCells);
                        column.Width = Math.Max(column.MinimumWidth, Math.Min(column.Width, maxWidth));
                        RememberColumnWidth(column);
                    }
                }
                finally { updatingColumns = false; }
            });
        }

        private void ApplyCurrentSort()
        {
            if (string.IsNullOrEmpty(sortColumnName) || dataGridView1.DataSource == null ||
                !dataGridView1.Columns.Contains(sortColumnName))
                return;
            DataGridViewColumn column = dataGridView1.Columns[sortColumnName];
            rebindingTickets = true;
            try { dataGridView1.Sort(column, sortDirection); }
            finally { rebindingTickets = false; }
        }

        private static TicketColumnSettings ReadColumnSettings(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return (TicketColumnSettings)new XmlSerializer(typeof(TicketColumnSettings)).Deserialize(file);
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException || ex is System.Configuration.ConfigurationErrorsException)) throw;
                return null;
            }
        }

        public void SaveColumnSettings()
        {
            if (columnSaveTimer != null) columnSaveTimer.Stop();
            if (!columnsDirty || columnSettingsPath == null)
                return;
            string temporary = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(columnSettingsPath));
                temporary = columnSettingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    new XmlSerializer(typeof(TicketColumnSettings)).Serialize(file, CaptureColumns());
                if (File.Exists(columnSettingsPath)) File.Replace(temporary, columnSettingsPath, null);
                else File.Move(temporary, columnSettingsPath);
                columnsDirty = false;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException || ex is System.Configuration.ConfigurationErrorsException)) throw;
            }
            finally
            {
                try { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private void DisposeColumnCustomization()
        {
            SaveColumnSettings();
            if (countToolTip != null) countToolTip.Dispose();
            if (columnSaveTimer != null) columnSaveTimer.Dispose();
            if (columnMenu != null) columnMenu.Dispose();
        }
    }
}
