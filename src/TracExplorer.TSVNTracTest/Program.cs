using System;
using System.Windows.Forms;
using TracExplorer.Common;
using TracExplorer.TestSupport;
using TracExplorer.TSVNTrac;

namespace TracExplorer.TSVNTracTest
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var environment = SampleEnvironment.Create("TSVNTracTest");
            ServerDetails server = environment.Configuration.ReadLatest().Servers.Find(
                candidate => candidate.TicketQueries.Count > 0);
            if (server == null)
            {
                MessageBox.Show("No sample server with a ticket query was found.", "TSVNTracTest");
                return;
            }

            var selection = new Selection { Format = "{0} #{1}: {2}\\n" };
            selection.Items.Add("");
            selection.Items.Add("fixed");
            selection.Items.Add("related");

            const string originalMessage = "Sample commit message.";
            string message = TicketSelectionWorkflow.Run(environment, server, server.TicketQueries[0], selection, originalMessage, showInTaskbar: true);
            MessageBox.Show(message, "TSVNTracTest - Commit message");
        }
    }
}
