using System.Windows.Forms;

namespace TracExplorer.TSVNTrac
{
    // Keep this adapter for the existing preview and its isolated settings path.
    internal static class TicketSelectorPlacement
    {
        internal static string SettingsPathOverride = null;

        internal static void Restore(Form form)
        {
            TracExplorer.Common.TicketListPlacement.Restore(form, SettingsPathOverride);
        }

        internal static void Save(Form form)
        {
            TracExplorer.Common.TicketListPlacement.Save(form, SettingsPathOverride);
        }
    }
}
