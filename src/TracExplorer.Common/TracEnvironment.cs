using System;
using System.IO;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    public sealed class TracEnvironment
    {
        public static TracEnvironment Default { get; } = new TracEnvironment(
            new XmlRpcTracOperations(), CommonRoot.DefaultStore, WindowsCredentialStore.Instance, null, true);

        private readonly Action<ServerDetails> checkNewServerConnection;

        public ITracOperations Operations { get; }
        public ITracConfigurationStore Configuration { get; }
        public ICredentialStore Credentials { get; }
        public string SettingsDirectory { get; }
        public bool UsesServerAuthentication { get; }
        public bool UsesClientCertificateStore { get; }

        public TracEnvironment(ITracOperations operations, ITracConfigurationStore configuration,
            ICredentialStore credentials, string settingsDirectory, bool usesServerAuthentication)
            : this(operations, configuration, credentials, settingsDirectory, usesServerAuthentication, usesServerAuthentication) { }

        public TracEnvironment(ITracOperations operations, ITracConfigurationStore configuration,
            ICredentialStore credentials, string settingsDirectory, bool usesServerAuthentication, bool usesClientCertificateStore,
            Action<ServerDetails> checkNewServerConnection = null)
        {
            Operations = operations ?? throw new ArgumentNullException(nameof(operations));
            Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            Credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
            SettingsDirectory = settingsDirectory;
            UsesServerAuthentication = usesServerAuthentication;
            UsesClientCertificateStore = usesClientCertificateStore;
            this.checkNewServerConnection = checkNewServerConnection ?? Operations.CheckConnection;
        }

        public string SettingsPath(string defaultPath)
        {
            return SettingsDirectory == null ? defaultPath : Path.Combine(SettingsDirectory, Path.GetFileName(defaultPath));
        }

        internal void CheckConnection(ServerDetails server, bool addingServer)
        {
            if (addingServer)
                checkNewServerConnection(server);
            else
                Operations.CheckConnection(server);
        }

        internal bool PrepareRequest(IWin32Window owner, ServerDetails server, out AuthenticationAttempt attempt)
        {
            attempt = new AuthenticationAttempt(server, UsesServerAuthentication);
            return !UsesServerAuthentication || attempt.Prepare(owner);
        }
    }
}
