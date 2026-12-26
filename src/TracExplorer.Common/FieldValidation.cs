using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    public static class FieldValidation
    {
        private static readonly ConditionalWeakTable<Control, CornerIcon> icons =
            new ConditionalWeakTable<Control, CornerIcon>();

        public static void SetError(ErrorProvider errors, Control field, string message)
        {
            field.AccessibleDescription = message;
            if (!(field is TextBoxBase))
            {
                errors.SetError(field, message);
                return;
            }

            CornerIcon icon;
            if (message.Length != 0)
                icons.GetValue(field, control => new CornerIcon(control, errors.Icon)).Show(message);
            else if (icons.TryGetValue(field, out icon))
                icon.Show("");
        }

        public static string GetError(Control field)
        {
            return field.AccessibleDescription ?? "";
        }

        private sealed class CornerIcon
        {
            private readonly Control field;
            private readonly PictureBox image;
            private readonly ToolTip tooltip = new ToolTip();
            private string message = "";

            internal CornerIcon(Control field, Icon icon)
            {
                this.field = field;
                image = new PictureBox
                {
                    Image = icon.ToBitmap(), SizeMode = PictureBoxSizeMode.StretchImage,
                    BackColor = Color.Transparent, TabStop = false, Visible = false
                };
                field.Parent.Controls.Add(image);
                field.LocationChanged += Update;
                field.SizeChanged += Update;
                field.DpiChangedAfterParent += Update;
                field.VisibleChanged += Update;
                field.Disposed += delegate
                {
                    tooltip.Dispose();
                    image.Image.Dispose();
                    image.Dispose();
                };
            }

            internal void Show(string error)
            {
                message = error;
                tooltip.SetToolTip(image, error);
                Update(this, System.EventArgs.Empty);
            }

            private void Update(object sender, System.EventArgs e)
            {
                if (image.IsDisposed) return;
                int size = DialogLayout.Scale(field, 16);
                if (image.Width != size || image.Region == null)
                {
                    // Keep transparent pixels from covering the text box or intercepting clicks.
                    using (var bitmap = new Bitmap(image.Image, size, size))
                    using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        for (int y = 0; y < size; y++)
                        {
                            int start = -1;
                            for (int x = 0; x <= size; x++)
                            {
                                if (x < size && bitmap.GetPixel(x, y).A != 0)
                                {
                                    if (start < 0) start = x;
                                }
                                else if (start >= 0)
                                {
                                    path.AddRectangle(new Rectangle(start, y, x - start, 1));
                                    start = -1;
                                }
                            }
                        }
                        image.Region = new Region(path);
                    }
                }
                image.SetBounds(field.Right - size / 2, field.Top - size / 2, size, size);
                image.Visible = field.Visible && message.Length != 0;
                if (image.Visible) image.BringToFront();
            }
        }
    }
}
