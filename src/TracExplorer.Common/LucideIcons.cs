using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace TracExplorer.Common
{
    // PNGs are generated from the Lucide SVGs in ext/lucide/icons.
    public static class LucideIcons
    {
        private static readonly int[] sizes = { 16, 20, 24, 32, 40, 48, 64 };
        private static readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();

        public static int DisplaySize(int dpi)
        {
            return Math.Max(1, (int)Math.Round(16.0 * dpi / 96.0));
        }

        public static Bitmap Get(string name, int dpi)
        {
            int desired = DisplaySize(dpi);
            int size = sizes[sizes.Length - 1];
            foreach (int candidate in sizes)
                if (candidate >= desired) { size = candidate; break; }
            Color color = SystemColors.ControlText;
            string key = name + ":" + size + ":" + color.ToArgb();
            lock (images)
            {
                Bitmap image;
                if (images.TryGetValue(key, out image)) return image;
                string resourceName = "TracExplorer.Common.Lucide." + size + "." + name + ".png";
                using (Stream stream = typeof(LucideIcons).Assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream == null) throw new InvalidOperationException(string.Format(CommonResources.GetString("InvalidOperationException_MissingIcon"), resourceName));
                    using (var source = new Bitmap(stream))
                    {
                        image = new Bitmap(source.Width, source.Height);
                        for (int y = 0; y < source.Height; y++)
                            for (int x = 0; x < source.Width; x++)
                            {
                                Color pixel = source.GetPixel(x, y);
                                image.SetPixel(x, y, Color.FromArgb(pixel.A, color.R, color.G, color.B));
                            }
                    }
                }
                images.Add(key, image);
                return image;
            }
        }
    }
}
