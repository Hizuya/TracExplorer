using System;
using System.Runtime.InteropServices;
using System.Windows.Forms.Integration;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using TracExplorer.Common;

namespace TracExplorer.VSTrac
{
    [Guid("F3E0EF2A-DFBE-4FD3-9224-188F21693D05")]
    [ComVisible(true)]
    public sealed class TicketToolWindow : ToolWindowPane, IVsWindowFrameNotify
    {
        private readonly WindowsFormsHost host;
        private readonly TicketView ticketView;
        private readonly TicketWindowState state;
        private IVsWindowFrame2 notificationFrame;
        private uint notificationCookie;

        public TicketToolWindow(TicketWindowState state)
        {
            this.state = state;
            BitmapImageMoniker = new Microsoft.VisualStudio.Imaging.Interop.ImageMoniker { Guid = new Guid("46B4F9BC-5C3C-4897-985A-EE6D04BB4C40"), Id = 1 };
            Caption = Resources.Title_Tickets;
            var environment = VSTracEnvironment.Current;
            ticketView = new TicketView(environment);
            ticketView.ResetFont();
            ticketView.ConfigureColumnSettings(environment.SettingsPath(System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TracExplorer", "TracExplorer.VSTrac.columns.config")));
            ticketView.TicketQueryUpdate += OnTicketQueryUpdate;
            host = new WindowsFormsHost { Child = ticketView };
            host.SetResourceReference(WindowsFormsHost.FontFamilyProperty, "VsFont.EnvironmentFontFamily");
            host.SetResourceReference(WindowsFormsHost.FontSizeProperty, "VsFont.EnvironmentFontSize");
            Content = host;
            var server = environment.Configuration.ReadLatest().Servers.Find(x => x.Server == state.Server);
            var query = server?.TicketQueries.Find(x => x.Name == state.Query);
            if (server != null && query != null)
            {
                Initialize(server, query, new TicketConnection());
            }
            else
            {
                Caption = Resources.Title_TicketQueryUnavailable;
                host.Child = new System.Windows.Forms.Label
                {
                    Dock = System.Windows.Forms.DockStyle.Fill,
                    TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                    Text = Resources.Message_QueryUnavailable
                };
                ticketView.Dispose();
            }
        }

        public override void OnToolWindowCreated()
        {
            base.OnToolWindowCreated();
            ThreadHelper.ThrowIfNotOnUIThread();
            notificationFrame = Frame as IVsWindowFrame2;
            if (notificationFrame == null)
                throw new InvalidOperationException(Resources.InvalidOperationException_WindowFrameNotificationsUnavailable);
            ErrorHandler.ThrowOnFailure(notificationFrame.Advise(this, out notificationCookie));
        }

        public int OnShow(int show)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (show == (int)__FRAMESHOW.FRAMESHOW_WinClosed && !VsShellUtilities.ShellIsShuttingDown)
            {
                try
                {
                    state.Release(true);
                }
                catch (Exception ex)
                {
                    ActivityLog.LogError(nameof(TicketToolWindow), "Unable to remove closed window state: " + ex);
                }
            }
            return VSConstants.S_OK;
        }

        public int OnMove() { return VSConstants.S_OK; }
        public int OnSize() { return VSConstants.S_OK; }
        public int OnDockableChange(int dockable) { return VSConstants.S_OK; }
        internal void Initialize(ServerDetails server, TicketQueryDefinition query, ITracConnect connection)
        {
            ticketView.TracConnect = connection;
            ticketView.ServerDetails = server;
            ticketView.TicketDefinition = query;
            Caption = query.Name;
            if (host.IsLoaded) ticketView.RunQuery();
            else
            {
                System.Windows.RoutedEventHandler onLoaded = null;
                onLoaded = delegate
                {
                    host.Loaded -= onLoaded;
                    if (!ticketView.IsDisposed) ticketView.RunQuery();
                };
                host.Loaded += onLoaded;
            }
        }

        private void OnTicketQueryUpdate(object sender, TicketQueryArgs e)
        {
            Caption = e.TicketQuery.Name;
            state.Update(e.ServerDetails.Server, e.TicketQuery.Name);
        }

        private sealed class TicketConnection : ITracConnect
        {
            public void OpenBrowser(string url)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                VSTracPackage.Instance.OpenBrowser(url);
            }

            public void CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, string guid)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                VSTracPackage.Instance.CreateTicketWindow(server, query, this);
            }
        }

        private void UnsubscribeNotifications()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (notificationFrame != null && notificationCookie != 0)
            {
                notificationFrame.Unadvise(notificationCookie);
                notificationCookie = 0;
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (ThreadHelper.CheckAccess())
                {
                    // CheckAccess guarantees that the following call is on the UI thread.
#pragma warning disable VSTHRD010
                    UnsubscribeNotifications();
#pragma warning restore VSTHRD010
                }
                try
                {
                    state.Release(false);
                }
                catch (Exception ex)
                {
                    ActivityLog.LogError(nameof(TicketToolWindow), "Unable to release window state: " + ex);
                }
                host.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}