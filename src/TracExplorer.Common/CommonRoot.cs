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

        private static FileStream OpenExclusive()
        {
            string path = ConfigPath;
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

        private static CommonRoot ReadLocked(FileStream stream)
        {
            if (stream.Length == 0) return new CommonRoot();
            stream.Position = 0;
            return (CommonRoot)new XmlSerializer(typeof(CommonRoot)).Deserialize(stream);
        }

        public static CommonRoot ReadLatest()
        {
            using (FileStream stream = OpenExclusive()) return ReadLocked(stream);
        }

        private static void WriteLocked(FileStream stream, CommonRoot root)
        {
            using (var buffer = new MemoryStream())
            {
                new XmlSerializer(typeof(CommonRoot)).Serialize(buffer, root);
                stream.Position = 0;
                buffer.Position = 0;
                buffer.CopyTo(stream);
                stream.SetLength(stream.Position);
                stream.Flush(true);
            }
        }

        public static CommonRoot SaveServer(string oldName, ServerDetails server)
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                ServerDetails existing = root.Servers.Find(x => x.Server == oldName);
                if (existing == null) existing = root.Servers.Find(x => x.Server == server.Server);
                if (existing != null) server.TicketQueries = existing.TicketQueries;
                root.Servers.RemoveAll(x => x.Server == oldName || x.Server == server.Server);
                root.Servers.Add(server);
                WriteLocked(stream, root);
                return root;
            }
        }

        public static CommonRoot DeleteServer(string serverName)
        {
            using (FileStream stream = OpenExclusive())
            {
                CommonRoot root = ReadLocked(stream);
                root.Servers.RemoveAll(x => x.Server == serverName);
                WriteLocked(stream, root);
                return root;
            }
        }

        public static CommonRoot ChangeQuery(string serverName, string oldName, TicketQueryDefinition query, out bool serverFound)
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
