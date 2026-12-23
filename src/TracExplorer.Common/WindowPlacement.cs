using System;
using System.Drawing;
using System.IO;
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
    }

    public static class WindowPlacement
    {
        public static void Restore(Form form, string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                WindowPlacementData saved;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    saved = (WindowPlacementData)new XmlSerializer(typeof(WindowPlacementData)).Deserialize(stream);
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
                if (saved.Maximized) form.WindowState = FormWindowState.Maximized;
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
            Rectangle bounds = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            var data = new WindowPlacementData { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
                Maximized = form.WindowState == FormWindowState.Maximized };
            string temporary = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    new XmlSerializer(typeof(WindowPlacementData)).Serialize(stream, data);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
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
    }
}
