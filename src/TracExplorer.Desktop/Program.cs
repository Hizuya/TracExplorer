using System;
using System.Windows.Forms;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("TracExplorer.DesktopTest")]

namespace TracExplorer.Desktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ExplorerForm());
        }
    }
}
