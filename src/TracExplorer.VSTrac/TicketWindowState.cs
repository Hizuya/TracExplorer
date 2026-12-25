using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Serialization;

namespace TracExplorer.VSTrac
{
    [XmlRoot("ArrayOfTicketWindowState")]
    public sealed class TicketWindowStore
    {
        [XmlAttribute]
        public int LastId { get; set; }

        [XmlElement("TicketWindowState")]
        public List<TicketWindowState> Windows { get; set; } = new List<TicketWindowState>();
    }

    public sealed class TicketWindowState
    {
        public int Id { get; set; }
        public string Server { get; set; }
        public string Query { get; set; }
        public string LegacyGuid { get; set; }

        private FileStream lease;

        private static readonly string PathName = VSTracEnvironment.Current.SettingsPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TracExplorer", "TracExplorer.VSTrac.windows.config"));

        private static readonly string MutexName = VSTracEnvironment.Current.UsesServerAuthentication
            ? @"Local\TracExplorer.VSTrac.TicketWindowState"
            : @"Local\TracExplorer.VSTracTest.TicketWindowState";

        private static T WithLock<T>(Func<T> action)
        {
            using (var mutex = new Mutex(false, MutexName))
            {
                try { mutex.WaitOne(); }
                catch (AbandonedMutexException) { }
                try { return action(); }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static TicketWindowStore Read()
        {
            if (!File.Exists(PathName))
                return new TicketWindowStore();
            using (var reader = File.OpenRead(PathName))
            {
                var store = (TicketWindowStore)new XmlSerializer(typeof(TicketWindowStore)).Deserialize(reader);
                if (store.Windows == null)
                    store.Windows = new List<TicketWindowState>();
                if (store.Windows.Count > 0)
                    store.LastId = Math.Max(store.LastId, store.Windows.Max(x => x.Id));
                return store;
            }
        }

        private static void Write(TicketWindowStore store)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));
            string temporary = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    new XmlSerializer(typeof(TicketWindowStore)).Serialize(writer, store);
                    writer.Flush(true);
                }
                if (File.Exists(PathName))
                    File.Replace(temporary, PathName, null);
                else
                    File.Move(temporary, PathName);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        internal static int Create(string server, string query)
        {
            return WithLock(() =>
            {
                var store = Read();
                int id = checked(store.LastId + 1);
                store.LastId = id;
                store.Windows.Add(new TicketWindowState { Id = id, Server = server, Query = query });
                Write(store);
                return id;
            });
        }

        internal static int GetOrCreateLegacy(string legacyGuid, string server, string query)
        {
            return WithLock(() =>
            {
                var store = Read();
                var existing = store.Windows.Find(x => x.LegacyGuid == legacyGuid);
                if (existing != null)
                    return existing.Id;
                int id = checked(store.LastId + 1);
                store.LastId = id;
                store.Windows.Add(new TicketWindowState { Id = id, Server = server, Query = query, LegacyGuid = legacyGuid });
                Write(store);
                return id;
            });
        }

        private static string LeasePath(int id)
        {
            return Path.Combine(PathName + ".leases", id.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".lock");
        }

        internal static TicketWindowState Get(int id)
        {
            return WithLock(() =>
            {
                var state = Read().Windows.Find(x => x.Id == id);
                if (state == null)
                    return new TicketWindowState { Id = id };

                string path = LeasePath(id);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (!File.Exists(path))
                {
                    using (File.Create(path)) { }
                }
                state.lease = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                return state;
            });
        }

        private static bool RemoveIfUnused(int id)
        {
            string path = LeasePath(id);
            FileStream exclusive = null;
            if (File.Exists(path))
            {
                try
                {
                    exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException)
                {
                    // Another Visual Studio process still has this window open.
                    return false;
                }
            }

            using (exclusive)
            {
                var store = Read();
                if (store.Windows.RemoveAll(x => x.Id == id) > 0)
                    Write(store);
            }
            if (File.Exists(path))
                File.Delete(path);
            return true;
        }

        internal static void DiscardFailedCreation(int id)
        {
            WithLock(() => RemoveIfUnused(id));
        }

        internal void Release(bool removeIfUnused)
        {
            WithLock(() =>
            {
                if (lease == null)
                    return false;

                lease.Dispose();
                lease = null;
                return removeIfUnused && RemoveIfUnused(Id);
            });
        }
        internal void Update(string server, string query)
        {
            WithLock(() =>
            {
                var store = Read();
                var entry = store.Windows.Find(x => x.Id == Id);
                if (entry == null)
                {
                    entry = new TicketWindowState { Id = Id };
                    store.Windows.Add(entry);
                    store.LastId = Math.Max(store.LastId, Id);
                }
                entry.Server = server;
                entry.Query = query;
                Write(store);
                return true;
            });
        }
    }
}