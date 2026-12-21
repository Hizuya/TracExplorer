using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace TracExplorer.VSTrac
{
    [XmlRoot("root")]
    public sealed class LegacyWindowSettings
    {
        public bool OpenTracExplorerOnStartup { get; set; }

        [XmlArrayItem("TicketWindowDefinition")]
        public List<LegacyTicketWindow> TicketWindowList { get; set; }

        internal static string SettingsPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TracExplorer", "TracExplorer.VSTrac.user.config");
            }
        }

        internal static string MarkerPath(string userDataPath)
        {
            return Path.Combine(userDataPath, "TracExplorer.VSTrac.legacy-migrated");
        }

        internal static LegacyWindowSettings LoadIfNeeded(string userDataPath)
        {
            if (File.Exists(MarkerPath(userDataPath)) || !File.Exists(SettingsPath))
                return null;
            using (var input = File.OpenRead(SettingsPath))
                return (LegacyWindowSettings)new XmlSerializer(typeof(LegacyWindowSettings)).Deserialize(input);
        }

        internal static void MarkMigrated(string userDataPath)
        {
            Directory.CreateDirectory(userDataPath);
            File.WriteAllText(MarkerPath(userDataPath), "The saved window state has been imported into the VSIX.");
        }
    }

    public sealed class LegacyTicketWindow
    {
        public string Guid { get; set; }
        public string ServerName { get; set; }
        public string TicketQueryName { get; set; }
    }
}