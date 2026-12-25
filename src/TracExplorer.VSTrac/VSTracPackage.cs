#pragma warning disable VSEXTPREVIEW_SETTINGS
using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Utilities.UnifiedSettings;
using TracExplorer.Common;

namespace TracExplorer.VSTrac
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true, RegisterUsing = RegistrationMethod.CodeBase)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideAutoLoad("e80ef1cb-6d64-4609-8faa-feacfd3bc89f", PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideToolWindow(typeof(ExplorerToolWindow))]
    [ProvideToolWindow(typeof(TicketToolWindow), MultiInstances = true)]
    [Guid("DF2F01E5-5DF4-4AF0-8C2A-C5DFBFE9B0B9")]
    public sealed class VSTracPackage : AsyncPackage
    {
        internal static VSTracPackage Instance { get; private set; }


        private static readonly CommandID ShowExplorerCommand =
            new CommandID(new Guid("2E2280B8-E27E-48E7-A2C1-A8B62BACE5F4"), 0x0100);

        protected override async Task InitializeAsync(
            CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            Instance = this;
            var commandService = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            if (commandService == null)
            {
                throw new InvalidOperationException(Resources.InvalidOperationException_VisualStudioCommandUnavailable);
            }

            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            commandService.AddCommand(new MenuCommand(ShowExplorer, ShowExplorerCommand));
            commandService.AddCommand(new MenuCommand(ShowExplorer, new CommandID(ShowExplorerCommand.Guid, 0x0101)));
            if (VSTracEnvironment.Current.UsesServerAuthentication)
                await RestoreLegacyWindowsAsync(cancellationToken);
        }

        private async Task RestoreLegacyWindowsAsync(CancellationToken cancellationToken)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            try
            {
                var legacy = LegacyWindowSettings.LoadIfNeeded(UserDataPath);
                if (legacy == null)
                    return;

                if (legacy.OpenTracExplorerOnStartup)
                {
                    var explorer = await ShowToolWindowAsync(typeof(ExplorerToolWindow), 0, true, cancellationToken);
                    if (explorer == null)
                        throw new InvalidOperationException(Resources.InvalidOperationException_SavedWindowRestoreFailed);
                }

                int index = 0;
                if (legacy.TicketWindowList != null)
                {
                    foreach (var saved in legacy.TicketWindowList)
                    {
                        index++;
                        if (saved == null)
                            continue;
                        var server = VSTracEnvironment.Current.Configuration.ReadLatest().Servers.Find(x => x.Server == saved.ServerName);
                        var query = server?.TicketQueries.Find(x => x.Name == saved.TicketQueryName);
                        if (server == null || query == null)
                        {
                            ActivityLog.LogWarning(nameof(VSTracPackage), "A saved legacy ticket query could not be found and was skipped.");
                            continue;
                        }
                        string key = string.IsNullOrEmpty(saved.Guid) ? "legacy-window-" + index : saved.Guid;
                        int id = TicketWindowState.GetOrCreateLegacy(key, server.Server, query.Name);
                        var window = await ShowToolWindowAsync(typeof(TicketToolWindow), id, true, cancellationToken);
                        if (window == null)
                            throw new InvalidOperationException(Resources.InvalidOperationException_LegacyWindowRestoreFailed);
                    }
                }
                LegacyWindowSettings.MarkMigrated(UserDataPath);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ActivityLog.LogError(nameof(VSTracPackage), "Unable to import legacy window settings: " + ex);
            }
        }
        [Guid("e3684f31-344e-42ea-9047-b620fdc7ac25")]
        private sealed class SVsUnifiedSettingsManager { }
        internal void OpenBrowser(string url)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!VSTracEnvironment.Current.UsesServerAuthentication)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://example.com/")
                {
                    UseShellExecute = true,
                });
                return;
            }

            var choice = JoinableTaskFactory.Run(async delegate
            {
                var settings = await GetServiceAsync(typeof(SVsUnifiedSettingsManager)) as ISettingsManager;
                if (settings != null)
                    return settings.GetReader().GetValueOrThrow<string>("tracExplorer.browser");
                var extensibility = await GetServiceAsync<VisualStudioExtensibility, VisualStudioExtensibility>(false, DisposalToken);
                if (extensibility == null)
                    throw new InvalidOperationException(Resources.InvalidOperationException_VisualStudioSettingsUnavailable);
                var result = await extensibility.Settings().ReadEffectiveValueAsync(BrowserSettings.Browser, DisposalToken);
                if (!result.Succeeded)
                    throw new InvalidOperationException(Resources.InvalidOperationException_BrowserSettingReadFailed, result.Error);
                return result.Value;
            });
            ThreadHelper.ThrowIfNotOnUIThread();
            if (choice == "external")
            {
                System.Diagnostics.Process.Start(url);
                return;
            }
            var browser = GetService(typeof(SVsWebBrowsingService)) as IVsWebBrowsingService;
            if (browser == null)
                throw new InvalidOperationException(Resources.InvalidOperationException_VisualStudioBrowserUnavailable);
            IVsWindowFrame frame;
            ErrorHandler.ThrowOnFailure(browser.Navigate(url, 0, out frame));
            if (frame != null)
                ErrorHandler.ThrowOnFailure(frame.Show());
        }
        internal void CreateTicketWindow(ServerDetails server, TicketQueryDefinition query, ITracConnect connection)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            JoinableTaskFactory.Run(async delegate
            {
                int id = TicketWindowState.Create(server.Server, query.Name);
                try
                {
                    var window = await ShowToolWindowAsync(typeof(TicketToolWindow), id, true, DisposalToken) as TicketToolWindow;
                    await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                    if (window == null)
                        throw new InvalidOperationException(Resources.InvalidOperationException_TicketWindowShowFailed);
                }
                catch
                {
                    try
                    {
                        TicketWindowState.DiscardFailedCreation(id);
                    }
                    catch (Exception cleanupError)
                    {
                        ActivityLog.LogError(nameof(VSTracPackage), "Unable to remove failed window state: " + cleanupError);
                    }
                    throw;
                }
            });
        }
        public override IVsAsyncToolWindowFactory GetAsyncToolWindowFactory(Guid toolWindowType)
        {
            return toolWindowType == typeof(TicketToolWindow).GUID
                ? this : null;
        }

        protected override Task<object> InitializeToolWindowAsync(Type toolWindowType, int id, CancellationToken cancellationToken)
        {
            if (toolWindowType == typeof(TicketToolWindow))
                return Task.FromResult<object>(TicketWindowState.Get(id));
            return base.InitializeToolWindowAsync(toolWindowType, id, cancellationToken);
        }

        protected override string GetToolWindowTitle(Type toolWindowType, int id)
        {
            return toolWindowType == typeof(TicketToolWindow)
                ? Resources.Title_Tickets : base.GetToolWindowTitle(toolWindowType, id);
        }
        private void ShowExplorer(object sender, EventArgs e)
        {
            JoinableTaskFactory.Run(async delegate
            {
                var window = await ShowToolWindowAsync(typeof(ExplorerToolWindow), 0, true, DisposalToken);
                await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                if (!(window?.Frame is IVsWindowFrame frame) || frame.IsVisible() != VSConstants.S_OK)
                {
                    throw new InvalidOperationException(Resources.InvalidOperationException_ExplorerWindowShowFailed);
                }

                ActivityLog.LogInformation(nameof(VSTracPackage), "Trac Explorer tool window is visible.");
            });
        }
    }
}
