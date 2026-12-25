using System;
using System.Collections.Generic;
using TracExplorer.Common;

namespace TracExplorer.TestSupport
{
    internal static class SampleCatalog
    {
        internal static CommonRoot CreateConfiguration()
        {
            var root = new CommonRoot();
            var server = new ServerDetails("https://trac.example.test/projects/example/");
            server.TicketQueries.Add(new TicketQueryDefinition("All tickets", "status!=non_existant_status"));
            server.TicketQueries.Add(new TicketQueryDefinition("My tickets", "owner=sample"));
            server.TicketQueries.Add(new TicketQueryDefinition("Active tickets", "status!=closed"));
            root.Servers.Add(server);
            return root;
        }

        internal static IEnumerable<Ticket> CreateTickets()
        {
            int[] ids = { 123, 4, 1001, 25, 8, 4567, 92, 300, 7, 1024, 51, 999, 2, 75, 12000 };
            string[] descriptions =
            {
                "1行目（CRLF）\r\n2行目（LF）\n3行目（CR）\r4行目：末尾",
                "開始（CR）\r次の行（CRLF）\r\n空行（LF）\n\n最後の行",
                "連続改行（CR・CRLF・LF）\r\r\n\n改行後の行（CRLF）\r\n末尾"
            };

            for (int index = 0; index < ids.Length; index++)
            {
                var created = new DateTime(2026, 1, 15, 8, 0, 0).AddHours(-11 * index);
                bool closed = index % 5 == 4;
                yield return new Ticket
                {
                    Id = ids[index],
                    Summary = index == 0 ? "Sample ticket: check the list display" :
                        "サンプルチケット " + (index + 1) + "：並び替えの確認",
                    Description = descriptions[index % descriptions.Length],
                    Status = closed ? "closed" : index % 2 == 0 ? "new" : "assigned",
                    TicketType = index % 3 == 0 ? "task" : index % 3 == 1 ? "defect" : "enhancement",
                    Priority = index % 2 == 0 ? "major" : "minor",
                    Owner = index % 2 == 0 ? "sample" : "other",
                    Reporter = "sample",
                    Resolution = closed ? "fixed" : "",
                    Component = index % 2 == 0 ? "UI" : "Core",
                    Milestone = "Next",
                    Severity = "normal",
                    Version = "1.0",
                    Keywords = "",
                    CC = "",
                    Created = created,
                    LastModified = created.AddHours(2 + index * 3)
                };
            }
        }
    }
}
