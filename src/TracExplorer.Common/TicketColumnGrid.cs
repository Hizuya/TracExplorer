using System;
using System.Drawing;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    internal sealed class TicketColumnGrid : DataGridView
    {
        private const int CancelMode = 0x001F;
        private const int SetCursorMessage = 0x0020;
        private const int MouseMoveMessage = 0x0200;
        private const int LeftButtonDown = 0x0201;
        private const int LeftButtonUp = 0x0202;
        private const int MaximumColumnWidth = 65536;

        private DataGridViewColumn draggedColumn;
        private DataGridViewColumn dropColumn;
        private int pointerDownX;
        private int originalWidth;
        private bool changingWidth;
        private bool dragging;
        private bool insertBefore;
        private bool restoreColumnOrdering;
        private Rectangle moveGuide;
        private Rectangle insertionGuide;

        public TicketColumnGrid()
        {
            DoubleBuffered = true;
        }

        protected override void WndProc(ref Message message)
        {
            switch (message.Msg)
            {
                case LeftButtonDown:
                    if (TryStartDrag(GetPoint(message.LParam))) return;
                    break;
                case MouseMoveMessage:
                    if (draggedColumn != null)
                    {
                        MoveDrag(GetPoint(message.LParam));
                        return;
                    }
                    break;
                case LeftButtonUp:
                    if (draggedColumn != null)
                    {
                        FinishDrag(ref message);
                        return;
                    }
                    break;
                case CancelMode:
                    CancelDrag();
                    break;
                case SetCursorMessage:
                    if (SetDividerCursor(ref message)) return;
                    break;
            }
            base.WndProc(ref message);
        }

        private bool TryStartDrag(Point point)
        {
            var hit = HitTest(point.X, point.Y);
            if (hit.Type != DataGridViewHitTestType.ColumnHeader || hit.ColumnIndex < 0) return false;

            var divider = FindDivider(point.X);
            var column = Columns[hit.ColumnIndex];
            if (divider == null && (!AllowUserToOrderColumns || column.Frozen)) return false;

            Focus();
            draggedColumn = divider ?? column;
            changingWidth = divider != null;
            pointerDownX = point.X;
            originalWidth = draggedColumn.Width;
            Capture = true;
            return true;
        }

        private DataGridViewColumn FindDivider(int x)
        {
            if (!AllowUserToResizeColumns) return null;

            DataGridViewColumn divider = null;
            int closest = Math.Max(4, DeviceDpi / 24) + 1;
            foreach (DataGridViewColumn column in Columns)
            {
                if (!column.Displayed || column.Resizable == DataGridViewTriState.False) continue;
                Rectangle visible = GetCellDisplayRectangle(column.Index, -1, true);
                int right = GetCellDisplayRectangle(column.Index, -1, false).Right;
                int distance = Math.Abs(right - x);
                if (visible.Width == 0 || visible.Right != right || distance >= closest) continue;

                closest = distance;
                divider = column;
            }
            return divider;
        }

        private bool SetDividerCursor(ref Message message)
        {
            const int ClientHit = 1;
            if ((message.LParam.ToInt64() & 0xFFFF) != ClientHit) return false;
            Point point = PointToClient(MousePosition);
            if (!(changingWidth && dragging) &&
                (HitTest(point.X, point.Y).Type != DataGridViewHitTestType.ColumnHeader || FindDivider(point.X) == null))
                return false;

            Cursor.Current = Cursors.SizeWE;
            message.Result = new IntPtr(1);
            return true;
        }

        private void MoveDrag(Point point)
        {
            if (draggedColumn.DataGridView != this || !draggedColumn.Visible)
            {
                CancelDrag();
                return;
            }
            if (!dragging)
            {
                if (Math.Abs(point.X - pointerDownX) < SystemInformation.DragSize.Width / 2) return;
                if (!EndEdit())
                {
                    CancelDrag();
                    return;
                }
                if (draggedColumn == null) return;
                dragging = true;
            }

            Rectangle source = GetCellDisplayRectangle(draggedColumn.Index, -1, false);
            int right = ClientSize.Width - (VerticalScrollBar.Visible ? VerticalScrollBar.Width : 0);
            if (changingWidth)
            {
                int left = GetCellDisplayRectangle(draggedColumn.Index, -1, true).Left;
                int x = Math.Max(left, Math.Min(right - 1, source.Left + ProposedWidth(point.X)));
                int bottom = ClientSize.Height - (HorizontalScrollBar.Visible ? HorizontalScrollBar.Height : 0);
                UpdateGuides(Rectangle.Empty, new Rectangle(x, source.Top, 1, bottom - source.Top));
                Cursor.Current = Cursors.SizeWE;
                return;
            }

            UpdateMoveGuides(point, source, right);
        }

        private void UpdateMoveGuides(Point point, Rectangle source, int right)
        {
            dropColumn = null;
            int first = FirstDisplayedScrollingColumnIndex;
            if (first < 0)
            {
                UpdateGuides(Rectangle.Empty, Rectangle.Empty);
                return;
            }
            int left = GetCellDisplayRectangle(first, -1, true).Left;
            int width = Math.Min(source.Width, right - left - 2);
            Rectangle outline = width > 0 && source.Height > 3
                ? new Rectangle(Math.Min(Math.Max(left + 1, source.Left + point.X - pointerDownX), right - width - 1),
                    source.Top + 1, width, source.Height - 3)
                : Rectangle.Empty;

            var hit = HitTest(point.X, point.Y);
            Rectangle insertion = Rectangle.Empty;
            if (hit.Type == DataGridViewHitTestType.ColumnHeader && hit.ColumnIndex >= 0 &&
                !Columns[hit.ColumnIndex].Frozen && Columns[hit.ColumnIndex] != draggedColumn)
            {
                dropColumn = Columns[hit.ColumnIndex];
                Rectangle bounds = GetCellDisplayRectangle(hit.ColumnIndex, -1, false);
                Rectangle visible = GetCellDisplayRectangle(hit.ColumnIndex, -1, true);
                insertBefore = point.X < bounds.Left + bounds.Width / 2;
                insertion = new Rectangle(insertBefore ? visible.Left : visible.Right - 1,
                    visible.Top, 1, visible.Height - 1);
            }
            UpdateGuides(outline, insertion);
        }

        private int ProposedWidth(int x)
        {
            return Math.Max(draggedColumn.MinimumWidth, Math.Min(MaximumColumnWidth, originalWidth + x - pointerDownX));
        }

        private void FinishDrag(ref Message message)
        {
            Point point = GetPoint(message.LParam);
            if (!dragging)
            {
                var hit = HitTest(point.X, point.Y);
                bool click = !changingWidth && hit.Type == DataGridViewHitTestType.ColumnHeader &&
                    hit.ColumnIndex >= 0 && Columns[hit.ColumnIndex] == draggedColumn;
                CancelDrag();
                if (click)
                {
                    // Use the standard grid click handler to retain automatic header sorting.
                    Rectangle bounds = GetCellDisplayRectangle(hit.ColumnIndex, -1, false);
                    var mouse = new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0);
                    OnColumnHeaderMouseClick(new DataGridViewCellMouseEventArgs(hit.ColumnIndex, -1,
                        point.X - bounds.Left, point.Y - bounds.Top, mouse));
                }
                return;
            }
            MoveDrag(point);
            var column = draggedColumn;
            int? width = changingWidth && column != null ? ProposedWidth(point.X) : (int?)null;
            int? position = null;
            if (column != null && dropColumn != null)
            {
                int index = dropColumn.DisplayIndex + (insertBefore ? 0 : 1);
                position = column.DisplayIndex < index ? index - 1 : index;
            }

            CancelDrag();
            if (column?.DataGridView != this) return;
            if (width.HasValue) column.Width = width.Value;
            if (position.HasValue) column.DisplayIndex = position.Value;
        }

        private void CancelDrag()
        {
            if (draggedColumn == null) return;
            draggedColumn = null;
            dropColumn = null;
            dragging = false;
            if (changingWidth) Cursor.Current = Cursor;
            changingWidth = false;
            UpdateGuides(Rectangle.Empty, Rectangle.Empty);
            if (Capture) Capture = false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != Keys.Escape || draggedColumn == null) return base.ProcessCmdKey(ref msg, keyData);
            CancelDrag();
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var hit = HitTest(e.X, e.Y);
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
            if (Capture) return;
            CancelDrag();
            RestoreColumnOrdering();
        }

        private void RestoreColumnOrdering()
        {
            if (!restoreColumnOrdering) return;
            restoreColumnOrdering = false;
            AllowUserToOrderColumns = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (moveGuide.IsEmpty && insertionGuide.IsEmpty) return;
            using (var pen = new Pen(SystemColors.HotTrack, GuideThickness))
            {
                if (!moveGuide.IsEmpty) e.Graphics.DrawRectangle(pen, moveGuide);
                if (!insertionGuide.IsEmpty)
                    e.Graphics.DrawLine(pen, insertionGuide.X, insertionGuide.Y,
                        insertionGuide.X, insertionGuide.Bottom - 1);
            }
        }

        private int GuideThickness => Math.Max(2, (2 * DeviceDpi + 48) / 96);

        private void UpdateGuides(Rectangle outline, Rectangle line)
        {
            UpdateGuide(ref moveGuide, outline);
            UpdateGuide(ref insertionGuide, line);
        }

        private void UpdateGuide(ref Rectangle current, Rectangle next)
        {
            if (current == next) return;
            if (!current.IsEmpty) Invalidate(Rectangle.Inflate(current, GuideThickness, GuideThickness));
            current = next;
            if (!current.IsEmpty) Invalidate(Rectangle.Inflate(current, GuideThickness, GuideThickness));
        }

        private static Point GetPoint(IntPtr coordinates)
        {
            long packed = coordinates.ToInt64();
            return new Point((short)(packed & 0xFFFF), (short)(packed >> 16));
        }
    }
}
