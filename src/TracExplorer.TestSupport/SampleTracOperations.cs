using System;
using System.Collections.Generic;
using System.Linq;
using System.Resources;
using TracExplorer.Common;

namespace TracExplorer.TestSupport
{
    internal sealed class SampleTracOperations : ITracOperations
    {
        private static readonly ResourceManager Resources =
            new ResourceManager("TracExplorer.TestSupport.Resources", typeof(SampleTracOperations).Assembly);

        private static readonly Dictionary<string, Func<Ticket, string>> Fields =
            new Dictionary<string, Func<Ticket, string>>(StringComparer.OrdinalIgnoreCase)
            {
                { "component", ticket => ticket.Component },
                { "milestone", ticket => ticket.Milestone },
                { "severity", ticket => ticket.Severity },
                { "type", ticket => ticket.TicketType },
                { "priority", ticket => ticket.Priority },
                { "status", ticket => ticket.Status },
                { "resolution", ticket => ticket.Resolution },
                { "version", ticket => ticket.Version },
                { "owner", ticket => ticket.Owner },
                { "reporter", ticket => ticket.Reporter }
            };

        public void CheckConnection(ServerDetails server) { }

        internal void CheckNewServerConnection(ServerDetails server)
        {
            if (server.RequiredAuthentication == AuthenticationTypes.IntegratedAuthentication)
                throw new InvalidOperationException(Resources.GetString("InvalidOperationException_IntegratedAuthenticationFailed"));

            CheckConnection(server);
        }

        public SortableBindingList<Ticket> QueryTickets(ServerDetails server, TicketQueryDefinition definition, Action<int> reportProgress)
        {
            reportProgress(0);
            var conditions = new List<Func<Ticket, bool>>();
            foreach (string condition in (definition.Filter ?? "").Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
                conditions.Add(ParseCondition(condition));
            reportProgress(1);
            var result = new SortableBindingList<Ticket>();
            foreach (Ticket ticket in SampleCatalog.CreateTickets().Where(ticket => conditions.All(match => match(ticket))))
            {
                ticket.Attributes = new System.Collections.Hashtable
                {
                    ["reviewed"] = ticket.Id % 2 == 0,
                    ["reviewdate"] = ticket.LastModified,
                    ["reference"] = "REF-" + ticket.Id,
                    ["reviewstage"] = ticket.Id % 2 == 0 ? "Ready" : "Pending"
                };
                result.Add(ticket);
            }
            return result;
        }

        private static Func<Ticket, bool> ParseCondition(string condition)
        {
            int equals = condition.IndexOf('=');
            bool negate = equals > 0 && condition[equals - 1] == '!';
            string key = equals < 0 ? condition : condition.Substring(0, negate ? equals - 1 : equals);
            Func<Ticket, string> field;
            if (equals < 1 || !Fields.TryGetValue(key, out field))
                throw new NotSupportedException("Unsupported sample query condition: " + condition);

            string value = Uri.UnescapeDataString(condition.Substring(equals + 1).Replace('+', ' '));
            return ticket => string.Equals(field(ticket), value, StringComparison.OrdinalIgnoreCase) != negate;
        }

        public string[] GetWikiPages(ServerDetails server)
        {
            return new[] { "WikiStart", "SampleReleaseNotes" };
        }

        public IReadOnlyList<TicketField> GetCustomTicketFields(ServerDetails server)
        {
            return new[]
            {
                new TicketField("reference", "Reference", "text", 1),
                new TicketField("reviewed", "Reviewed", "checkbox", 2),
                new TicketField("reviewdate", "Review date", "time", 3),
                new TicketField("reviewstage", "Review stage", "select", 4, new[] { "Pending", "Ready" })
            };
        }

        public IReadOnlyDictionary<string, string[]> GetTicketAttributes(ServerDetails server)
        {
            var tickets = SampleCatalog.CreateTickets().ToList();
            return Fields.ToDictionary(pair => pair.Key, pair => tickets.Select(pair.Value)
                .Where(value => !string.IsNullOrEmpty(value)).Distinct().ToArray());
        }
    }
}
