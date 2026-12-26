using System.Windows.Forms;
using TracExplorer.Common;

namespace TracExplorer.TSVNTrac
{
    internal static class TicketSelectionWorkflow
    {
        internal static string Run(TracEnvironment environment, ServerDetails server,
            TicketQueryDefinition query, Selection selection, string originalMessage, bool showInTaskbar = false)
        {
            using (var form = new TicketSelector(environment, server, query, selection) { ShowInTaskbar = showInTaskbar })
            {
                if (form.ShowDialog() != DialogResult.OK)
                    return originalMessage;

                return TicketMessageFormatter.Format(originalMessage, selection.Format, form.TicketsFixed);
            }
        }
    }
}
