using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    public sealed class TracEnvironment
    {
        public static TracEnvironment Default { get; } = new TracEnvironment(
            new XmlRpcTracOperations(), CommonRoot.DefaultStore, WindowsCredentialStore.Instance, null, true);

        private readonly Action<ServerDetails> checkNewServerConnection;
        private readonly object fieldCacheLock = new object();
        private readonly Dictionary<string, FieldCacheEntry> fieldCache =
            new Dictionary<string, FieldCacheEntry>(StringComparer.Ordinal);

        private sealed class FieldCacheEntry
        {
            internal IReadOnlyList<TicketField> Fields;
        }

        internal IReadOnlyList<TicketField> LoadCustomFields(ServerDetails server, bool refresh)
        {
            FieldCacheEntry entry;
            lock (fieldCacheLock)
            {
                if (!refresh && fieldCache.TryGetValue(server.Server, out entry) && entry.Fields != null)
                    return entry.Fields;
                entry = new FieldCacheEntry();
                fieldCache[server.Server] = entry;
            }

            var fields = Operations.GetCustomTicketFields(server);
            lock (fieldCacheLock)
                entry.Fields = fields;
            return fields;
        }

        internal void ClearCustomFields()
        {
            lock (fieldCacheLock) fieldCache.Clear();
        }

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
