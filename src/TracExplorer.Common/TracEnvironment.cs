using System;
using System.IO;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    public sealed class TracEnvironment
    {
        public static TracEnvironment Default { get; } = new TracEnvironment(
            new XmlRpcTracOperations(), CommonRoot.DefaultStore, WindowsCredentialStore.Instance, null, true);

        public ITracOperations Operations { get; }
        public ITracConfigurationStore Configuration { get; }
        public ICredentialStore Credentials { get; }
        public string SettingsDirectory { get; }
        public bool UsesServerAuthentication { get; }

        public TracEnvironment(ITracOperations operations, ITracConfigurationStore configuration,
            ICredentialStore credentials, string settingsDirectory, bool usesServerAuthentication)
        {
            Operations = operations ?? throw new ArgumentNullException(nameof(operations));
            Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            Credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
            SettingsDirectory = settingsDirectory;
            UsesServerAuthentication = usesServerAuthentication;
        }

        public string SettingsPath(string defaultPath)
        {
            return SettingsDirectory == null ? defaultPath : Path.Combine(SettingsDirectory, Path.GetFileName(defaultPath));
        }

        internal bool PrepareRequest(IWin32Window owner, ServerDetails server, out AuthenticationAttempt attempt)
        {
            attempt = new AuthenticationAttempt(server, UsesServerAuthentication);
            return !UsesServerAuthentication || attempt.Prepare(owner);
        }
    }
}
