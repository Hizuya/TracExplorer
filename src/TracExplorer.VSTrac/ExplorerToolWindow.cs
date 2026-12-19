using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Microsoft.VisualStudio.Shell;
using TracExplorer.Common;

namespace TracExplorer.VSTrac
{
    [Guid("F53B129F-7EAA-4C24-8B33-48C9D8B40E15")]
    public sealed class ExplorerToolWindow : ToolWindowPane, ITracConnect
    {
        private readonly WindowsFormsHost host;

        public ExplorerToolWindow()
        {
            Caption = "Trac Explorer";
            host = new WindowsFormsHost
            {
                Child = new TracExplorerControl { TracConnect = this }
            };
            Content = host;
        }

        void ITracConnect.OpenBrowser(string url)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            VsShellUtilities.OpenSystemBrowser(url);
        }

        void ITracConnect.CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, string guid)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            MessageBox.Show(host.Child, "Ticket query windows are not yet available in this extension.",
                Caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                host?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
