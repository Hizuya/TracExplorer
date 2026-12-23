using System;
using System.Collections.Generic;
using System.Text;

namespace TracExplorer.Common
{
    public class Selection
    {
        private string _delimiter;

        public string Delimiter
        {
            get { return _delimiter; }
            set { _delimiter = value; }
        }

        private string _format;

        public string Format
        {
            get { return _format; }
            set { _format = value; }
        }

        private SortableBindingList<string> _items = new SortableBindingList<string>();

        public SortableBindingList<string> Items
        {
            get { return _items; }
            set { _items = value; }
        }

    }
    public static class TicketMessageFormatter
    {
        public static string Format(string originalMessage, string format, IEnumerable<Ticket> tickets)
        {
            var result = new StringBuilder(originalMessage ?? "");
            if (result.Length != 0 && !result.ToString().EndsWith("\n")) result.AppendLine();
            string normalized = (format ?? "").Replace("\\n", "\n");
            foreach (Ticket ticket in tickets)
                result.AppendFormat(normalized, ticket.Selection, ticket.Id, ticket.Summary);
            return result.ToString();
        }
    }
}
