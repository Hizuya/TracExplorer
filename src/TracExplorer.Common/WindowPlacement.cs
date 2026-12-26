using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;

namespace TracExplorer.Common
{
    public sealed class WindowPlacementData
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }
        [DefaultValue(0)]
        public int Dpi { get; set; }
    }

    public static class WindowPlacement
    {
        public static void Restore(Form form, string path)
        {
            try
            {
                WindowPlacementData saved = Read(path);
                if (saved == null || saved.Width <= 0 || saved.Height <= 0 || saved.Width > 32768 || saved.Height > 32768)
                    return;
                var bounds = new Rectangle(saved.X, saved.Y, saved.Width, saved.Height);
                var title = new Rectangle(bounds.X, bounds.Y, bounds.Width, Math.Min(bounds.Height, 32));
                bool visible = false;
                foreach (Screen screen in Screen.AllScreens)
                {
                    Rectangle part = Rectangle.Intersect(title, screen.WorkingArea);
                    if (part.Width >= 48 && part.Height >= 20) { visible = true; break; }
                }
                if (!visible)
                {
                    Rectangle area = Screen.PrimaryScreen.WorkingArea;
                    int width = Math.Min(saved.Width, area.Width);
                    int height = Math.Min(saved.Height, area.Height);
                    bounds = new Rectangle(area.Left + (area.Width - width) / 2,
                        area.Top + (area.Height - height) / 2, width, height);
                }
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = bounds;
                ResizeForDpi(form, saved, visible);
                if (saved.Maximized) form.WindowState = FormWindowState.Maximized;
                WindowPlacementSession.Track(form, () => NormalBounds(form));
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException)) throw;
            }
        }

        public static void Save(Form form, string path)
        {
            if (form.WindowState == FormWindowState.Minimized) return;
            Rectangle bounds = NormalBounds(form);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            bool maximized = form.WindowState == FormWindowState.Maximized;
            WindowPlacementSession session = WindowPlacementSession.For(form);
            bool resized = session == null || session.SizeChanged(bounds.Size);
            if (!resized && !session.PositionChanged(bounds.Location, maximized)) return;
            string temporary = null;
            try
            {
                using (WindowPlacementSession.LockWrites())
                {
                    var data = resized ? new WindowPlacementData
                    {
                        Width = bounds.Width, Height = bounds.Height, Dpi = WindowPlacementSession.GetDpi(form)
                    } : Read(path);
                    if (data == null) return;
                    data.X = bounds.X;
                    data.Y = bounds.Y;
                    data.Maximized = maximized;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        new XmlSerializer(typeof(WindowPlacementData)).Serialize(stream, data);
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                    session?.Update(form, bounds);
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException ||
                    ex is System.Security.SecurityException)) throw;
            }
            finally
            {
                try { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static Rectangle NormalBounds(Form form)
        {
            return form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
        }

        private static WindowPlacementData Read(string path)
        {
            if (!File.Exists(path)) return null;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return (WindowPlacementData)new XmlSerializer(typeof(WindowPlacementData)).Deserialize(stream);
        }

        private static void ResizeForDpi(Form form, WindowPlacementData saved, bool originalPositionVisible)
        {
            int dpi = WindowPlacementSession.GetDpi(form);
            if (saved.Dpi <= 0 || saved.Dpi == dpi) return;

            Rectangle area = Screen.FromControl(form).WorkingArea;
            Size size = WindowPlacementSession.ScaleSize(new Size(saved.Width, saved.Height), saved.Dpi, dpi);
            size = WindowPlacementSession.FitSize(size, area.Size, form.MinimumSize);
            Point location = originalPositionVisible
                ? WindowPlacementSession.FitLocation(form.Location, size, area)
                : new Point(area.Left + (area.Width - size.Width) / 2, area.Top + (area.Height - size.Height) / 2);
            form.Bounds = new Rectangle(location, size);
        }
    }

    internal sealed class WindowPlacementSession
    {
        private static readonly ConditionalWeakTable<Form, WindowPlacementSession> sessions =
            new ConditionalWeakTable<Form, WindowPlacementSession>();

        private Point restoredLocation;
        private bool restoredMaximized;
        private Size unchangedSize;

        internal void Update(Form form, Rectangle bounds)
        {
            restoredLocation = bounds.Location;
            restoredMaximized = form.WindowState == FormWindowState.Maximized;
            unchangedSize = bounds.Size;
        }

        internal static void Track(Form form, Func<Rectangle> getNormalBounds)
        {
            Rectangle bounds = getNormalBounds();
            if (bounds.IsEmpty) return;
            WindowPlacementSession session = For(form);
            if (session != null)
            {
                session.Update(form, bounds);
                return;
            }
            session = new WindowPlacementSession();
            session.Update(form, bounds);
            sessions.Add(form, session);
            form.DpiChanged += delegate
            {
                if (session.SizeChanged(getNormalBounds().Size)) return;
                // Measure the bounds after WinForms has finished applying the DPI change.
                form.BeginInvoke((MethodInvoker)delegate
                {
                    if (!form.IsDisposed)
                        session.unchangedSize = getNormalBounds().Size;
                });
            };
        }

        internal static WindowPlacementSession For(Form form)
        {
            sessions.TryGetValue(form, out WindowPlacementSession session);
            return session;
        }

        internal bool SizeChanged(Size size) { return size != unchangedSize; }

        internal bool PositionChanged(Point location, bool maximized)
        {
            return location != restoredLocation || maximized != restoredMaximized;
        }

        [DllImport("user32.dll")]
        private static extern int GetDpiForWindow(IntPtr window);

        internal static int GetDpi(Form form)
        {
            if (form.IsHandleCreated)
            {
                try
                {
                    int dpi = GetDpiForWindow(form.Handle);
                    if (dpi > 0) return dpi;
                }
                catch (EntryPointNotFoundException) { }
            }
            return form.DeviceDpi;
        }

        internal static Size ScaleSize(Size size, int sourceDpi, int targetDpi)
        {
            if (sourceDpi <= 0 || sourceDpi == targetDpi) return size;
            return new Size(ScaleLength(size.Width, sourceDpi, targetDpi),
                ScaleLength(size.Height, sourceDpi, targetDpi));
        }

        private static int ScaleLength(int size, int sourceDpi, int targetDpi)
        {
            return (int)Math.Max(1, Math.Min(32768, ((long)size * targetDpi + sourceDpi / 2) / sourceDpi));
        }

        internal static Size FitSize(Size size, Size available, Size minimum)
        {
            return new Size(Math.Max(minimum.Width, Math.Min(size.Width, available.Width)),
                Math.Max(minimum.Height, Math.Min(size.Height, available.Height)));
        }

        internal static Point FitLocation(Point location, Size size, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(location.X, area.Right - size.Width)),
                Math.Max(area.Top, Math.Min(location.Y, area.Bottom - size.Height)));
        }

        // Desktop and TortoiseSVN can update the shared settings at the same time.
        internal static IDisposable LockWrites() { return new WriteLock(); }

        private sealed class WriteLock : IDisposable
        {
            private readonly Mutex mutex = new Mutex(false, @"Local\TracExplorer.WindowPlacement");

            internal WriteLock()
            {
                try { mutex.WaitOne(); }
                catch (AbandonedMutexException) { }
                catch { mutex.Dispose(); throw; }
            }

            public void Dispose()
            {
                mutex.ReleaseMutex();
                mutex.Dispose();
            }
        }
    }
}
