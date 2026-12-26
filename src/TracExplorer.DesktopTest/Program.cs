using System;
using System.Windows.Forms;
using TracExplorer.Desktop;
using TracExplorer.TestSupport;

namespace TracExplorer.DesktopTest
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ExplorerForm(SampleEnvironment.Create("DesktopTest", useClientCertificateStore: true)));
        }
    }
}
