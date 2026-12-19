using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace TracExplorer.VSTrac
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideToolWindow(typeof(ExplorerToolWindow))]
    [Guid("DF2F01E5-5DF4-4AF0-8C2A-C5DFBFE9B0B9")]
    public sealed class VSTracPackage : AsyncPackage
    {
        private static readonly CommandID ShowExplorerCommand =
            new CommandID(new Guid("2E2280B8-E27E-48E7-A2C1-A8B62BACE5F4"), 0x0100);

        protected override async Task InitializeAsync(
            CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            var commandService = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            if (commandService == null)
            {
                throw new InvalidOperationException("The Visual Studio menu command service is unavailable.");
            }

            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            commandService.AddCommand(new MenuCommand(ShowExplorer, ShowExplorerCommand));
        }

        private void ShowExplorer(object sender, EventArgs e)
        {
            JoinableTaskFactory.Run(async delegate
            {
                var window = await ShowToolWindowAsync(typeof(ExplorerToolWindow), 0, true, DisposalToken);
                await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                if (!(window?.Frame is IVsWindowFrame frame) || frame.IsVisible() != VSConstants.S_OK)
                {
                    throw new InvalidOperationException("The Trac Explorer tool window could not be shown.");
                }

                ActivityLog.LogInformation(nameof(VSTracPackage), "Trac Explorer tool window is visible.");
            });
        }
    }
}
