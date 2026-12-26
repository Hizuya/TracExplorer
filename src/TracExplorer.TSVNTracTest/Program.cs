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
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            const string selectTickets = "--select-tickets";
            const string providerOptions = "--provider-options";
            string mode = args.Length == 0 ? selectTickets : args[0];
            if (args.Length > 1 || (mode != selectTickets && mode != providerOptions))
            {
                MessageBox.Show("Usage: TracExplorer.TSVNTracTest.exe [--select-tickets | --provider-options]",
                    "TSVNTracTest", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }

            var environment = SampleEnvironment.Create("TSVNTracTest");
            if (mode == providerOptions)
            {
                var browser = new BrowserConnect(url => MessageBox.Show(url, "TSVNTracTest"));
                using (var form = new AddNewProviderForm(browser, environment))
                    form.ShowDialog();
                return 0;
            }

            return SelectTickets(environment);
        }

        private static int SelectTickets(TracEnvironment environment)
        {
            ServerDetails server = environment.Configuration.ReadLatest().Servers.Find(
                candidate => candidate.TicketQueries.Count > 0);
            if (server == null)
            {
                MessageBox.Show("No sample server with a ticket query was found.", "TSVNTracTest");
                return 1;
            }

            var selection = new Selection { Format = "{0} #{1}: {2}\\n" };
            selection.Items.Add("");
            selection.Items.Add("fixed");
            selection.Items.Add("related");

            const string originalMessage = "Sample commit message.";
            string message = TicketSelectionWorkflow.Run(environment, server, server.TicketQueries[0], selection, originalMessage, showInTaskbar: true);
            MessageBox.Show(message, "TSVNTracTest - Commit message");
            return 0;
        }
    }
}
