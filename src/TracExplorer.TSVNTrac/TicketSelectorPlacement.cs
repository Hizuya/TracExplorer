using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace TracExplorer.TSVNTrac
{
    [XmlRoot("TicketSelectorPlacement")]
    public sealed class TicketSelectorPlacementData
    {
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
        public int ScreenLeft { get; set; }
        public int ScreenTop { get; set; }
        public int ScreenRight { get; set; }
        public int ScreenBottom { get; set; }
    }

    internal static class TicketSelectorPlacement
    {
        // The preview uses a separate file so it cannot overwrite real settings.
        internal static string SettingsPathOverride = null;

        private static string SettingsPath
        {
            get
            {
                return SettingsPathOverride ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TracExplorer", "TracExplorer.TSVNTrac.window.config");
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

        internal static void Restore(Form form)
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return;
                TicketSelectorPlacementData saved;
                using (var file = new FileStream(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    saved = (TicketSelectorPlacementData)new XmlSerializer(typeof(TicketSelectorPlacementData)).Deserialize(file);
                if (saved == null || !ValidSize(saved.Left, saved.Top, saved.Right, saved.Bottom) ||
                    !ValidSize(saved.ScreenLeft, saved.ScreenTop, saved.ScreenRight, saved.ScreenBottom))
                    return;

                var screenBounds = new Rect { Left = saved.ScreenLeft, Top = saved.ScreenTop,
                    Right = saved.ScreenRight, Bottom = saved.ScreenBottom };
                if (MonitorFromRect(ref screenBounds, 0) == IntPtr.Zero)
                {
                    // Keep the previous size where possible, and let Windows Forms center the window.
                    Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
                    form.Size = new Size(Math.Max(form.MinimumSize.Width, Math.Min(saved.Right - saved.Left, workArea.Width)),
                        Math.Max(form.MinimumSize.Height, Math.Min(saved.Bottom - saved.Top, workArea.Height)));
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
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException || ex is System.Configuration.ConfigurationErrorsException))
                    throw;
            }
        }

        internal static void Save(Form form)
        {
            if (form.WindowState == FormWindowState.Minimized)
                return;
            var placement = new WindowPlacement();
            placement.Length = Marshal.SizeOf(typeof(WindowPlacement));
            Rect screenBounds;
            if (!GetWindowPlacement(form.Handle, ref placement) || !GetWindowRect(form.Handle, out screenBounds))
                return;
            var saved = new TicketSelectorPlacementData {
                Left = placement.NormalPosition.Left, Top = placement.NormalPosition.Top,
                Right = placement.NormalPosition.Right, Bottom = placement.NormalPosition.Bottom,
                ScreenLeft = screenBounds.Left, ScreenTop = screenBounds.Top,
                ScreenRight = screenBounds.Right, ScreenBottom = screenBounds.Bottom };
            string temporary = null;
            try
            {
                string path = SettingsPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    new XmlSerializer(typeof(TicketSelectorPlacementData)).Serialize(file, saved);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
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
    }
}
