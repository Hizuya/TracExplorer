# Trac Explorer

> This repository is an unofficial, independently maintained fork of the original [Trac Explorer project](https://github.com/TracExplorer/TracExplorer).

Trac Explorer connects to [Trac](https://trac.edgewall.org/) through the
[XML-RPC plugin](https://trac-hacks.org/wiki/XmlRpcPlugin). It supports
configuring multiple Trac servers, working with tickets, and editing wiki pages.

- **Trac Explorer desktop** configures servers and browses tickets without a host application.
- **VSTrac** adds the Trac Explorer tool window to Visual Studio.
- **TSVNTrac** adds a Trac issue tracker provider to [TortoiseSVN](https://tortoisesvn.net/).

## Installation

Install `TracExplorer-<version>.msi`. In **Custom** setup, choose the
desktop application, the TortoiseSVN integration, the Visual Studio integration, or a combination.
The common libraries are installed with the selected integrations.

Setup runs for the current Windows user and installs under
`%LOCALAPPDATA%\Programs\TracExplorer`. Uninstall the original TracExplorer
before running setup. Per-user fork installations can be upgraded, including
another build of the same version. An older machine-wide fork installation
must be removed first because Windows Installer cannot change installation
context during an upgrade. Close Visual Studio before installing or removing VSTrac.

- **VSTrac** supports Visual Studio 2022 (17.14) and Visual Studio 2026 on x64.
  The standalone `TracExplorer.VSTrac.vsix` is also available.
- **TSVNTrac** requires .NET Framework 4.8 or later.
  Provider startup was verified with TortoiseSVN 1.15.0 (x64).

## Usage

- **Desktop** — Start **Trac Explorer** from the Start menu, configure a server,
  and open a ticket query. Set the selection choices and copy format under
  the **Selection settings** toolbar button; they apply to newly opened ticket lists.
  Choose a Selection for tickets and use **Copy** to copy the formatted result.
  Search-hidden tickets are included when they belong to the current query result.

- **VSTrac** — Open **View > Other Windows > Trac Explorer** and configure
  your Trac server in the tool window.
- **TSVNTrac** — In TortoiseSVN, open **Settings > Issue Tracker Integration**
  and associate the Trac provider with your working copy.

## BUILDING PROCEDURE (REQUIREMENTS)

- Build `src/TracExplorer2026.sln`.
- Uses Windows PowerShell to generate version information.
- Uses [Kveer.XmlRPC 1.3.1](https://github.com/LordVeovis/xmlrpc), included in `ext/kveer.xmlrpc/`.
- Release builds download [WiX Toolset 3.14.1](https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm) to `obj/` when needed.

The solution builds the VSTrac VSIX. A Release build also writes the
versioned MSI to `dist/` with the desktop application and both integrations.

## Release procedure

Update the release version in `build/Version.props`. Build the VSIX and the
versioned MSI from the release tag.

## Debugging

- **VSTrac** — Set VSTrac as the startup project and start debugging to launch
  the Visual Studio experimental instance.
- **TSVNTrac** — Use a TortoiseSVN test working copy with the provider configured.
  Attach the debugger to `TortoiseProc.exe` and open the issue tracker from the
  commit dialog.

## Licence and credits

Copyright (C) 2007–2008 Mladen Mihajlovic, Jan Linnenkohl.

Trac Explorer is distributed under the GNU General Public License, version 3.
See [LICENCE.TXT](src/LICENCE.TXT). Kveer.XmlRPC is distributed under the
[MIT Licence](ext/kveer.xmlrpc/LICENSE).

- XML-RPC.NET source attribution — Copyright (c) 2006 Charles Cook
- Wizard Control — Copyright (c) 2004 Al Gardner
- SortableBindingList — Copyright (c) 2007 Tim Van Wassenhove

## Project and issue reporting

See the [upstream Trac Explorer project](https://github.com/TracExplorer/TracExplorer).
When reporting an issue, include the component, the host version, and steps to
reproduce it.
