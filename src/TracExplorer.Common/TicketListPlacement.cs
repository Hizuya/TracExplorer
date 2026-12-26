using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace TracExplorer.Common
{
    [XmlRoot("TicketListPlacement")]
    public sealed class TicketListPlacementData
    {
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
        public int ScreenLeft { get; set; }
        public int ScreenTop { get; set; }
        public int ScreenRight { get; set; }
        public int ScreenBottom { get; set; }
        [DefaultValue(0)]
        public int Dpi { get; set; }
    }

    public static class TicketListPlacement
    {
        private static string SettingsPath
        {
            get
            {
                return UiSettingsPaths.TicketListWindowPath;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowPlacement
        {
            public int Length;
            public int Flags;
            public int ShowCmd;
            public NativePoint MinPosition;
            public NativePoint MaxPosition;
            public Rect NormalPosition;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr window, ref WindowPlacement placement);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPlacement(IntPtr window, ref WindowPlacement placement);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Rect bounds);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromRect(ref Rect bounds, uint flags);

        private static bool ValidSize(int left, int top, int right, int bottom)
        {
            long width = (long)right - left;
            long height = (long)bottom - top;
            return width > 0 && height > 0 && width <= 32768 && height <= 32768;
        }

        public static void Restore(Form form, string path = null)
        {
            try
            {
                string settingsPath = path ?? SettingsPath;
                TicketListPlacementData saved = Read(settingsPath);
                if (saved == null || !ValidSize(saved.Left, saved.Top, saved.Right, saved.Bottom) ||
                    !ValidSize(saved.ScreenLeft, saved.ScreenTop, saved.ScreenRight, saved.ScreenBottom))
                    return;

                var screenBounds = new Rect { Left = saved.ScreenLeft, Top = saved.ScreenTop,
                    Right = saved.ScreenRight, Bottom = saved.ScreenBottom };
                if (MonitorFromRect(ref screenBounds, 0) == IntPtr.Zero)
                {
                    // Keep the previous size where possible, and let Windows Forms center the window.
                    Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
                    Size size = WindowPlacementSession.ScaleSize(SavedSize(saved), saved.Dpi, WindowPlacementSession.GetDpi(form));
                    form.Size = WindowPlacementSession.FitSize(size, workArea.Size, form.MinimumSize);
                    WindowPlacementSession.Track(form, () => NormalBounds(form));
                    return;
                }

                var placement = new WindowPlacement();
                placement.Length = Marshal.SizeOf(typeof(WindowPlacement));
                placement.ShowCmd = 1; // SW_SHOWNORMAL
                placement.NormalPosition = new Rect { Left = saved.Left, Top = saved.Top,
                    Right = saved.Right, Bottom = saved.Bottom };
                form.StartPosition = FormStartPosition.Manual;
                if (!SetWindowPlacement(form.Handle, ref placement))
                    form.StartPosition = FormStartPosition.CenterParent;
                else
                    ResizeForDpi(form, saved, placement);
                WindowPlacementSession.Track(form, () => NormalBounds(form));
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException || ex is System.Configuration.ConfigurationErrorsException))
                    throw;
            }
        }

        public static void Save(Form form, string path = null)
        {
            if (form.WindowState == FormWindowState.Minimized)
                return;
            var placement = new WindowPlacement();
            placement.Length = Marshal.SizeOf(typeof(WindowPlacement));
            Rect screenBounds;
            if (!GetWindowPlacement(form.Handle, ref placement) || !GetWindowRect(form.Handle, out screenBounds))
                return;
            Rectangle bounds = ToRectangle(placement.NormalPosition);
            if (!ValidSize(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom)) return;
            WindowPlacementSession session = WindowPlacementSession.For(form);
            bool resized = session == null || session.SizeChanged(bounds.Size);
            if (!resized && !session.PositionChanged(bounds.Location, form.WindowState == FormWindowState.Maximized)) return;
            var saved = new TicketListPlacementData {
                Left = placement.NormalPosition.Left, Top = placement.NormalPosition.Top,
                Right = placement.NormalPosition.Right, Bottom = placement.NormalPosition.Bottom,
                ScreenLeft = screenBounds.Left, ScreenTop = screenBounds.Top,
                ScreenRight = screenBounds.Right, ScreenBottom = screenBounds.Bottom, Dpi = WindowPlacementSession.GetDpi(form) };
            string temporary = null;
            try
            {
                path = path ?? SettingsPath;
                using (WindowPlacementSession.LockWrites())
                {
                    if (!resized)
                    {
                        TicketListPlacementData previous = Read(path);
                        if (previous == null || !ValidSize(previous.Left, previous.Top, previous.Right, previous.Bottom)) return;
                        saved.Right = saved.Left + (previous.Right - previous.Left);
                        saved.Bottom = saved.Top + (previous.Bottom - previous.Top);
                        saved.Dpi = previous.Dpi;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        new XmlSerializer(typeof(TicketListPlacementData)).Serialize(file, saved);
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                    session?.Update(form, bounds);
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException || ex is System.Configuration.ConfigurationErrorsException))
                    throw;
            }
            finally
            {
                try { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static TicketListPlacementData Read(string path)
        {
            if (!File.Exists(path)) return null;
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return (TicketListPlacementData)new XmlSerializer(typeof(TicketListPlacementData)).Deserialize(file);
        }

        private static Size SavedSize(TicketListPlacementData saved)
        {
            return new Size(saved.Right - saved.Left, saved.Bottom - saved.Top);
        }

        private static Rectangle ToRectangle(Rect bounds)
        {
            return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        }

        private static Rectangle NormalBounds(Form form)
        {
            var placement = new WindowPlacement { Length = Marshal.SizeOf(typeof(WindowPlacement)) };
            return GetWindowPlacement(form.Handle, ref placement) ? ToRectangle(placement.NormalPosition) : Rectangle.Empty;
        }

        private static void ResizeForDpi(Form form, TicketListPlacementData saved, WindowPlacement placement)
        {
            int dpi = WindowPlacementSession.GetDpi(form);
            if (saved.Dpi <= 0 || saved.Dpi == dpi) return;

            Rectangle area = Screen.FromControl(form).WorkingArea;
            Size size = WindowPlacementSession.ScaleSize(SavedSize(saved), saved.Dpi, dpi);
            size = WindowPlacementSession.FitSize(size, area.Size, form.MinimumSize);
            if (GetWindowRect(form.Handle, out Rect screenBounds))
            {
                Point location = WindowPlacementSession.FitLocation(new Point(screenBounds.Left, screenBounds.Top), size, area);
                // NormalPosition is in workspace coordinates, so apply only the screen-coordinate delta.
                placement.NormalPosition.Left += location.X - screenBounds.Left;
                placement.NormalPosition.Top += location.Y - screenBounds.Top;
            }
            placement.NormalPosition.Right = placement.NormalPosition.Left + size.Width;
            placement.NormalPosition.Bottom = placement.NormalPosition.Top + size.Height;
            SetWindowPlacement(form.Handle, ref placement);
        }
    }
}
