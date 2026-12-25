#region GPL Licence
/**********************************************************************
 TracExplorer - Trac Integration for Visual Studio and TortoiseSvn
 Copyright (C) 2008 Jan Linnenkohl
 http://tracexplorer.devjavu.com/
 
 This program is free software: you can redistribute it and/or modify
 it under the terms of the GNU General Public License as published by
 the Free Software Foundation, either version 3 of the License, or
 (at your option) any later version.
 
 This program is distributed in the hope that it will be useful,
 but WITHOUT ANY WARRANTY; without even the implied warranty of
 MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 GNU General Public License for more details.
 
 You should have received a copy of the GNU General Public License
 along with this program.  If not, see <http://www.gnu.org/licenses/>.
**********************************************************************/
#endregion

using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Xml.Serialization;

namespace TracExplorer.Common
{
    [XmlRoot("root")]
    public class CommonRoot
    {

        private List<ServerDetails> servers = new List<ServerDetails>();

        public List<ServerDetails> Servers
        {
            get { return servers; }
            set { servers = value; }
        }

        static public CommonRoot Instance
        {
            get { return ReadLatest(); }
        }

        private static string configPathOverride = null;

        private static string ConfigPath
        {
            get { return configPathOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TracExplorer", "TracExplorer.Common.user.config"); }
        }

        internal static readonly XmlTracConfigurationStore DefaultStore =
            new XmlTracConfigurationStore(() => ConfigPath, WindowsCredentialStore.Instance, null);

        public static CommonRoot ReadLatest() { return DefaultStore.ReadLatest(); }

        public static CommonRoot SaveServer(string oldName, ServerDetails server)
        {
            return DefaultStore.SaveServer(oldName, server);
        }

        internal static bool SaveAuthenticated(AuthenticationAttempt attempt) { return DefaultStore.SaveAuthenticated(attempt); }

        public static CommonRoot DeleteServer(string serverName) { return DefaultStore.DeleteServer(serverName); }

        public static CommonRoot ChangeQuery(string serverName, string oldName, TicketQueryDefinition query, out bool serverFound)
        {
            return DefaultStore.ChangeQuery(serverName, oldName, query, out serverFound);
        }
    }

    public sealed class XmlTracConfigurationStore : ITracConfigurationStore
    {
        private readonly Func<string> configPath;
        private readonly ICredentialStore credentials;
        private readonly Func<CommonRoot> initialConfiguration;

        public XmlTracConfigurationStore(string path, ICredentialStore credentials, Func<CommonRoot> initialConfiguration)
            : this(() => path, credentials, initialConfiguration)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException(nameof(path));
        }

        internal XmlTracConfigurationStore(Func<string> configPath, ICredentialStore credentials, Func<CommonRoot> initialConfiguration)
        {
            this.configPath = configPath;
            this.credentials = credentials ?? throw new ArgumentNullException(nameof(credentials));
            this.initialConfiguration = initialConfiguration;
        }

        private FileStream OpenExclusive()
        {
            string path = configPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            for (int attempt = 0; ; attempt++)
            {
                try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException)
                {
                    if (attempt >= 50) throw;
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        private CommonRoot ReadLocked(FileStream stream)
        {
            CommonRoot root;
            if (stream.Length == 0)
            {
                root = initialConfiguration == null ? new CommonRoot() : initialConfiguration();
                if (initialConfiguration != null) WriteLocked(stream, root);
            }
            else
            {
                stream.Position = 0;
                root = (CommonRoot)new XmlSerializer(typeof(CommonRoot)).Deserialize(stream);
            }
            foreach (ServerDetails server in root.Servers) server.Credentials = credentials;
            return root;
        }

        public CommonRoot ReadLatest()
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                bool changed = false;
                foreach (ServerDetails server in root.Servers)
                {
                    if (server.RequiredAuthentication != AuthenticationTypes.BasicAuthentication || server.EncryptPassword == null)
                        continue;
                    try
                    {
                        Uri uri;
                        if (!Uri.TryCreate(server.Server, UriKind.Absolute, out uri) ||
                            !String.IsNullOrEmpty(uri.UserInfo) || !String.IsNullOrEmpty(uri.Query) ||
                            !String.IsNullOrEmpty(uri.Fragment))
                            throw new InvalidOperationException(TracExplorer.Common.CommonResources.GetString("InvalidOperationException_InvalidServerUrl"));
                        if (root.Servers.Exists(x => !Object.ReferenceEquals(x, server) &&
                            String.Equals(x.Server, server.Server, StringComparison.OrdinalIgnoreCase)))
                            throw new InvalidOperationException(TracExplorer.Common.CommonResources.GetString("InvalidOperationException_ConflictingServerUrls"));
                        credentials.Write(server.Server, server.Username, server.Password);
                        server.EncryptPassword = null;
                        changed = true;
                    }
                    catch (Exception ex)
                    {
                        // Keep the legacy value for a later retry and for existing connections.
                        System.Diagnostics.Trace.TraceWarning("Credential migration failed: " + ex.Message);
                    }
                }
                if (changed) WriteLocked(stream, root);
                return root;
            }
        }

        private static void WriteLocked(FileStream stream, CommonRoot root)
        {
            using (var buffer = new MemoryStream())
            {
                new XmlSerializer(typeof(CommonRoot)).Serialize(buffer, root);
                // Keep an in-memory copy so a failed write can be rolled back.
                byte[] original = new byte[checked((int)stream.Length)];
                stream.Position = 0;
                int read = 0;
                while (read < original.Length)
                {
                    int count = stream.Read(original, read, original.Length - read);
                    if (count == 0) throw new EndOfStreamException();
                    read += count;
                }
                try
                {
                    stream.Position = 0;
                    buffer.Position = 0;
                    buffer.CopyTo(stream);
                    stream.SetLength(stream.Position);
                    stream.Flush(true);
                }
                catch
                {
                    stream.Position = 0;
                    stream.Write(original, 0, original.Length);
                    stream.SetLength(original.Length);
                    stream.Flush(true);
                    throw;
                }
            }
        }

        public CommonRoot SaveServer(string oldName, ServerDetails server)
        {
            server.Credentials = credentials;
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                ServerDetails previous = root.Servers.Find(x => x.Server == oldName);
                ServerDetails destination = root.Servers.Find(x => x.Server == server.Server);
                ServerDetails existing = previous ?? destination;
                if (root.Servers.Exists(x => x.Server != oldName && x.Server != server.Server &&
                    String.Equals(x.Server, server.Server, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException(TracExplorer.Common.CommonResources.GetString("InvalidOperationException_CaseConflictingServerUrls"));
                if (existing != null) server.TicketQueries = existing.TicketQueries;

                bool basic = server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication;
                string priorUser = null, priorPassword = null;
                bool hadCredential = false;
                byte[] legacy = server.EncryptPassword;
                if (basic)
                {
                    string password = server.Password;
                    hadCredential = credentials.TryRead(server.Server, out priorUser, out priorPassword);
                    credentials.Write(server.Server, server.Username, password);
                }
                try
                {
                    server.EncryptPassword = null;
                    root.Servers.RemoveAll(x => x.Server == oldName || x.Server == server.Server);
                    root.Servers.Add(server);
                    WriteLocked(stream, root);
                }
                catch
                {
                    server.EncryptPassword = legacy;
                    if (basic)
                    {
                        if (hadCredential) credentials.Write(server.Server, priorUser, priorPassword);
                        else credentials.Delete(server.Server);
                    }
                    throw;
                }

                try
                {
                    if (!String.IsNullOrEmpty(oldName) &&
                        !String.Equals(oldName, server.Server, StringComparison.OrdinalIgnoreCase) &&
                        !root.Servers.Exists(x => String.Equals(x.Server, oldName, StringComparison.OrdinalIgnoreCase)))
                        credentials.Delete(oldName);
                    if (!basic) credentials.Delete(server.Server);
                }
                catch (Exception ex)
                {
                    throw new IOException(TracExplorer.Common.CommonResources.GetString("IOException_OldCredentialDeleteFailed") + ex.Message, ex);
                }
                return root;
            }
        }

        // Only the authentication fields are updated, and only if they still
        // describe the settings that were used to start this request.
        internal bool SaveAuthenticated(AuthenticationAttempt attempt)
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                ServerDetails latest = root.Servers.Find(x => x.Server == attempt.Original.Server);
                if (latest == null || latest.RequiredAuthentication != attempt.Original.RequiredAuthentication ||
                    latest.Username != attempt.Original.Username ||
                    latest.CertificateThumbprint != attempt.Original.CertificateThumbprint)
                    return false;

                if (latest.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
                {
                    byte[] originalBytes = attempt.Original.EncryptPassword;
                    byte[] latestBytes = latest.EncryptPassword;
                    if ((originalBytes == null) != (latestBytes == null)) return false;
                    if (originalBytes != null)
                    {
                        if (originalBytes.Length != latestBytes.Length) return false;
                        for (int i = 0; i < originalBytes.Length; i++)
                            if (originalBytes[i] != latestBytes[i]) return false;
                    }
                    string current = null;
                    bool hasCurrent = true;
                    try { current = latest.Password; }
                    catch (InvalidOperationException) { hasCurrent = false; }
                    catch (System.Security.Cryptography.CryptographicException) { hasCurrent = false; }
                    if (hasCurrent != attempt.HadPassword || current != attempt.OriginalPassword) return false;

                    string priorUser, priorPassword;
                    bool hadCredential = credentials.TryRead(latest.Server, out priorUser, out priorPassword);
                    credentials.Write(latest.Server, attempt.Server.Username, attempt.Server.Password);
                    try
                    {
                        latest.Username = attempt.Server.Username;
                        latest.EncryptPassword = null;
                        WriteLocked(stream, root);
                    }
                    catch
                    {
                        if (hadCredential) credentials.Write(latest.Server, priorUser, priorPassword);
                        else credentials.Delete(latest.Server);
                        throw;
                    }
                }
                else if (latest.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication)
                {
                    latest.CertificateThumbprint = attempt.Server.CertificateThumbprint;
                    WriteLocked(stream, root);
                }
                return true;
            }
        }

        public CommonRoot DeleteServer(string serverName)
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                root.Servers.RemoveAll(x => x.Server == serverName);
                WriteLocked(stream, root);
                try
                {
                    if (!root.Servers.Exists(x => String.Equals(x.Server, serverName, StringComparison.OrdinalIgnoreCase)))
                        credentials.Delete(serverName);
                }
                catch (Exception ex)
                {
                    throw new IOException(TracExplorer.Common.CommonResources.GetString("IOException_ServerCredentialDeleteFailed") + ex.Message, ex);
                }
                return root;
            }
        }

        public CommonRoot ChangeQuery(string serverName, string oldName, TicketQueryDefinition query, out bool serverFound)
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                ServerDetails server = root.Servers.Find(x => x.Server == serverName);
                serverFound = server != null;
                if (!serverFound) return root;
                server.TicketQueries.RemoveAll(x => x.Name == oldName || (query != null && x.Name == query.Name));
                if (query != null) server.TicketQueries.Add(query);
                WriteLocked(stream, root);
                return root;
            }
        }
    }
}
