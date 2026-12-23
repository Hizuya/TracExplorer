using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TracExplorer.Common;

namespace TracExplorer.CommonTest
{
    [TestClass]
    public class LucideIconTests
    {
        [TestMethod]
        public void AllIconsAreAvailableAtEverySupportedDpi()
        {
            string[] names = { "server-plus", "trash-2", "refresh-cw", "pencil", "list", "list-filter", "settings-2", "x" };
            int[] dpis = { 96, 120, 144, 192, 240, 288, 384 };
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64 };
            foreach (string name in names)
                for (int i = 0; i < dpis.Length; i++)
                {
                    Bitmap image = LucideIcons.Get(name, dpis[i]);
                    Assert.AreEqual(sizes[i], image.Width, name);
                    Assert.AreEqual(sizes[i], image.Height, name);
                    bool visible = false;
                    for (int y = 0; y < image.Height; y++)
                        for (int x = 0; x < image.Width; x++)
                        {
                            Color pixel = image.GetPixel(x, y);
                            if (pixel.A != 0)
                            {
                                visible = true;
                                Assert.AreEqual(SystemColors.ControlText.R, pixel.R, name);
                                Assert.AreEqual(SystemColors.ControlText.G, pixel.G, name);
                                Assert.AreEqual(SystemColors.ControlText.B, pixel.B, name);
                            }
                        }
                    Assert.IsTrue(visible, name);
                }
        }
    }
}
