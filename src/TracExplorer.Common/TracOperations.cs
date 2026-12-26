using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CookComputing.XmlRpc;

namespace TracExplorer.Common
{
    public interface ITracOperations
    {
        void CheckConnection(ServerDetails server);
        SortableBindingList<Ticket> QueryTickets(ServerDetails server, TicketQueryDefinition definition, Action<int> reportProgress);
        string[] GetWikiPages(ServerDetails server);
        IReadOnlyList<TicketField> GetCustomTicketFields(ServerDetails server);
        IReadOnlyDictionary<string, string[]> GetTicketAttributes(ServerDetails server);
    }

    internal sealed class XmlRpcTracOperations : ITracOperations
    {
        public void CheckConnection(ServerDetails server)
        {
            TracCommon.GetTrac(server).getAPIVersion();
        }

        public string[] GetWikiPages(ServerDetails server)
        {
            return TracCommon.GetTrac(server).getAllPages();
        }

        public IReadOnlyDictionary<string, string[]> GetTicketAttributes(ServerDetails server)
        {
            var fields = new[] { "component", "milestone", "severity", "type", "priority", "status", "resolution", "version" };
            var calls = new List<MulticallItem>();
            foreach (string field in fields)
                calls.Add(new MulticallItem("ticket." + field + ".getAll", new string[0]));

            object[] response = TracCommon.GetTrac(server).multicall(calls.ToArray());
            var attributes = new Dictionary<string, string[]>();
            for (int index = 0; index < fields.Length; index++)
            {
                var result = (object[])response[index];
                attributes.Add(fields[index], result.Length == 0 ? new string[0] : (string[])result[0]);
            }
            return attributes;
        }

        public IReadOnlyList<TicketField> GetCustomTicketFields(ServerDetails server)
        {
            return TracCommon.GetTrac(server).getTicketFields()
                .Where(field => field["custom"] is bool custom && custom &&
                    field["name"] is string name && !string.IsNullOrWhiteSpace(name))
                .Select(field => new TicketField((string)field["name"], field["label"] as string,
                    field["type"] as string, ReadOrder(field["order"]), ReadOptions(field["options"])))
                .OrderBy(field => !field.Order.HasValue)
                .ThenBy(field => field.Order)
                .ThenBy(field => field.Label, StringComparer.CurrentCulture)
                .ThenBy(field => field.Name, StringComparer.Ordinal)
                .ToArray();
        }

        private static string[] ReadOptions(object value)
        {
            return value is object[] options ? options.OfType<string>().ToArray() : Array.Empty<string>();
        }

        private static int? ReadOrder(object value)
        {
            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int order) ? (int?)order : null;
        }

        public SortableBindingList<Ticket> QueryTickets(ServerDetails server, TicketQueryDefinition definition, Action<int> reportProgress)
        {
            ITrac trac = TracCommon.GetTrac(server);

            // Trac's max=0 disables pagination. Some versions return the same
            // first page for every page number when the result fits on one page.
            string filter = definition.Filter ?? "";
            string query = string.IsNullOrEmpty(filter) ? "max=0" : filter + "&max=0";
            reportProgress(0);
            int[] tickets = trac.queryTickets(query);

            List<MulticallItem> ticketItems = new List<MulticallItem>();

            foreach (int id in tickets)
                ticketItems.Add(new MulticallItem("ticket.get", new string[] { id.ToString() }));

            reportProgress(1);
            object[] results = ticketItems.Count == 0 ? new object[0] : trac.multicall(ticketItems.ToArray());

            // convert
            SortableBindingList<Ticket> ticketArr = new SortableBindingList<Ticket>();

            foreach (object[] result in results)
            {
                object[] items = result[0] as object[];
                XmlRpcStruct attributes = items[3] as XmlRpcStruct;

                Ticket t = new Ticket { Attributes = attributes };

                t.Id = int.Parse(items[0].ToString());
                t.Created = ParseDate(items[1]);
                t.LastModified = ParseDate(items[2]);

                t.Status = (string)attributes["status"];
                t.Description = (string)attributes["description"];
                t.Reporter = (string)attributes["reporter"];
                t.CC = (string)attributes["cc"];
                t.Resolution = (string)attributes["resolution"];
                t.Component = (string)attributes["component"];
                t.Summary = (string)attributes["summary"];
                t.Priority = (string)attributes["priority"];
                t.Keywords = (string)attributes["keywords"];
                t.Version = (string)attributes["version"];
                t.Milestone = (string)attributes["milestone"];
                t.Owner = (string)attributes["owner"];
                t.TicketType = (string)attributes["type"];
                t.Severity = (string)attributes["severity"];

                ticketArr.Add(t);
            }

            return ticketArr;
        }

        /// <summary>
        /// Parse the date in value which could be a unix timestamp or already
        /// a DateTime value depending on the version of XmlRpcPlugin the trac
        /// site is using.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        private static DateTime ParseDate(object value)
        {
            if (value is DateTime)
                return (DateTime)value;
            else
                return new DateTime(1970, 1, 1, 0, 0, 0, 0).AddSeconds((int)value); // convert from unit timestamp
        }
    }
}
