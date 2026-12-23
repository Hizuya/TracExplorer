using System;
using System.IO;

namespace TracExplorer.Common
{
    public static class UiSettingsPaths
    {
        private static string settingsDirectoryOverride = null;

        private static string DirectoryPath
        {
            get { return settingsDirectoryOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TracExplorer"); }
        }

        public static string ServerListWindowPath
        {
            get { return Path.Combine(DirectoryPath, "TracExplorer.ServerList.window.config"); }
        }

        public static string TicketListWindowPath
        {
            get { return Path.Combine(DirectoryPath, "TracExplorer.TicketList.window.config"); }
        }

        public static string TicketListColumnsPath
        {
            get { return Path.Combine(DirectoryPath, "TracExplorer.TicketList.columns.config"); }
        }
    }
}
