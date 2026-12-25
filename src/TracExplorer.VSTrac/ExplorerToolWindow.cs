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
            BitmapImageMoniker = new Microsoft.VisualStudio.Imaging.Interop.ImageMoniker { Guid = new Guid("46B4F9BC-5C3C-4897-985A-EE6D04BB4C40"), Id = 1 };
            var environment = VSTracEnvironment.Current;
            Caption = environment.UsesServerAuthentication ? "Trac Explorer" : "Trac Explorer - Sample Data";
            var control = new TracExplorerControl(environment) { TracConnect = this };
            control.ResetFont();
            host = new WindowsFormsHost { Child = control };
            host.SetResourceReference(WindowsFormsHost.FontFamilyProperty, "VsFont.EnvironmentFontFamily");
            host.SetResourceReference(WindowsFormsHost.FontSizeProperty, "VsFont.EnvironmentFontSize");
            Content = host;
        }

        void ITracConnect.OpenBrowser(string url)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            VSTracPackage.Instance.OpenBrowser(url);
        }

        void ITracConnect.CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, string guid)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            VSTracPackage.Instance.CreateTicketWindow(server, query, this);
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
