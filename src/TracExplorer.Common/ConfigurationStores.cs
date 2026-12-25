namespace TracExplorer.Common
{
    public interface ITracConfigurationStore
    {
        CommonRoot ReadLatest();
        CommonRoot SaveServer(string oldName, ServerDetails server);
        CommonRoot DeleteServer(string serverName);
        CommonRoot ChangeQuery(string serverName, string oldName, TicketQueryDefinition query, out bool serverFound);
    }

    public interface ICredentialStore
    {
        bool TryRead(string server, out string username, out string password);
        void Write(string server, string username, string password);
        void Delete(string server);
    }

    internal sealed class WindowsCredentialStore : ICredentialStore
    {
        internal static readonly WindowsCredentialStore Instance = new WindowsCredentialStore();

        public bool TryRead(string server, out string username, out string password)
        {
            return CredentialStore.TryRead(server, out username, out password);
        }

        public void Write(string server, string username, string password)
        {
            CredentialStore.Write(server, username, password);
        }

        public void Delete(string server)
        {
            CredentialStore.Delete(server);
        }
    }
}
