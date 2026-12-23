# TracExplorer project instructions

## Personal instructions

- If `AGENTS.user.md` exists at the repository root, read and apply it while working. This file is personal and must not be committed.

## Project

- `TicketView` and the server list are shared by the desktop application, TortoiseSVN, and Visual Studio. Check the impact on each host when changing shared UI.
- The desktop application and TortoiseSVN share server-list and ticket-list window settings and ticket-list column settings. Visual Studio manages its own window layout and stores column settings separately.
- Ticket-list search operates on the retrieved results and retains the search text across refreshes and query changes. Preserve ticket selections by ID, but return only tickets present in the current query results to the host, including tickets hidden by search.
- When saving settings, lock and read the latest file, apply changes to the targeted server or query, and save it. Preserve the latest changes to other parts; the last save wins for the same target.

## Build and verification

- Build `src/TracExplorer2026.sln` on Windows. A Release build produces an MSI in `dist/`.
- Run tests relevant to the change and report what was verified separately from what remains unverified. `XmlRpcTests` depend on an external Trac server.
- `bin/` and `obj/` contain build outputs and must not be committed.
