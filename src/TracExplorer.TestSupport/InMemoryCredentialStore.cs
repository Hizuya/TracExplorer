using System;
using System.Collections.Generic;
using TracExplorer.Common;

namespace TracExplorer.TestSupport
{
    internal sealed class InMemoryCredentialStore : ICredentialStore
    {
        private readonly Dictionary<string, (string Username, string Password)> values =
            new Dictionary<string, (string Username, string Password)>(StringComparer.OrdinalIgnoreCase);

        public bool TryRead(string server, out string username, out string password)
        {
            lock (values)
            {
                bool found = values.TryGetValue(server, out var value);
                username = value.Username;
                password = value.Password;
                return found;
            }
        }

        public void Write(string server, string username, string password)
        {
            lock (values) values[server] = (username, password);
        }

        public void Delete(string server)
        {
            lock (values) values.Remove(server);
        }
    }
}
