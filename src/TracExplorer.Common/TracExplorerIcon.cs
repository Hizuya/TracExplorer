using System.Drawing;
using System.IO;

namespace TracExplorer.Common
{
    public static class TracExplorerIcon
    {
        private static readonly Icon icon = Load();

        public static Icon Value { get { return icon; } }

        private static Icon Load()
        {
            using (Stream stream = typeof(TracExplorerIcon).Assembly.GetManifestResourceStream("TracExplorer.Common.trac.ico"))
                return new Icon(stream);
        }
    }
}
