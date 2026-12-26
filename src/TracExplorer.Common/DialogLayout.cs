using System;
using System.Drawing;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    public static class DialogLayout
    {
        public static int Scale(Control control, int pixels)
        {
            return (pixels * control.DeviceDpi + 48) / 96;
        }

        public static Size ButtonSize(Control control)
        {
            return new Size(Scale(control, 91), Scale(control, 24));
        }

        public static Label CreateNote(string text)
        {
            return new Label { Text = text, ForeColor = SystemColors.GrayText, UseMnemonic = false };
        }

        public static int PlaceNote(Label label, Label note, int right)
        {
            if (note.Font.Size >= label.Font.Size)
            {
                var font = new Font(label.Font.FontFamily, label.Font.Size * 0.9f);
                note.Font = font;
                note.Disposed += delegate { font.Dispose(); };
            }
            int gap = Scale(label, 8);
            Size preferred = note.GetPreferredSize(Size.Empty);
            if (label.Right + gap + preferred.Width <= right)
                note.SetBounds(right - preferred.Width, label.Top + (label.Height - preferred.Height) / 2,
                    preferred.Width, preferred.Height);
            else
            {
                int width = Math.Max(1, right - label.Left);
                int height = note.GetPreferredSize(new Size(width, 0)).Height;
                note.SetBounds(label.Left, label.Bottom, width, height);
            }
            return Math.Max(label.Bottom, note.Bottom);
        }

        public static string FormatError(string format, string requiredMessage)
        {
            if (String.IsNullOrWhiteSpace(format)) return requiredMessage;
            try
            {
                String.Format(format.Replace("\\n", "\n"), "fixes", 123, "Summary");
                return "";
            }
            catch (FormatException ex)
            {
                return ex.Message;
            }
        }
    }
}
