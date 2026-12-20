Trac Explorer
=============

This repository is an unofficial, independently maintained fork of the original Trac Explorer project (https://github.com/TracExplorer/TracExplorer).

Trac Explorer connects to Trac (https://trac.edgewall.org/) through the
XML-RPC plugin (https://trac-hacks.org/wiki/XmlRpcPlugin). It supports
configuring multiple Trac servers, working with tickets, and editing wiki pages.

 * VSTrac adds the Trac Explorer tool window to Visual Studio.
 * TSVNTrac adds a Trac issue tracker provider to TortoiseSVN
   (https://tortoisesvn.net/).

Installation
============

 * VSTrac: Install TracExplorer.VSTrac.vsix for Visual Studio 2026 (x64).
 * TSVNTrac: Install TracExplorer.msi for your Windows architecture.
   The MSI requires .NET Framework 4.8 or later. Provider startup was verified with TortoiseSVN 1.15.0 (x64).

Usage
=====

 * VSTrac: Open View > Other Windows > Trac Explorer and configure your
   Trac server in the tool window.
 * TSVNTrac: In TortoiseSVN, open Settings > Issue Tracker Integration
   and associate the Trac provider with your working copy.

BUILDING PROCEDURE (REQUIREMENTS)
=================================

 * Build src/TracExplorer2026.sln.
 * Uses Windows PowerShell to generate version information.
 * Uses Kveer.XmlRPC 1.3.1 (https://github.com/LordVeovis/xmlrpc), included in ext/kveer.xmlrpc/.
 * Uses WiX Toolset 3.14.1 (https://github.com/wixtoolset/wix3/releases/tag/wix3141rtm) to build the MSI. The wix314-binaries.zip distribution is sufficient.

The solution builds the VSTrac VSIX. Build src/Installer/Installer.wixproj
separately for an x86 or x64 TSVNTrac MSI.

Release procedure
=================

Review the build revision in build/generate_version.ps1, the MSI version
template in src/Installer/VersionNumberInclude.wxi.in, and the VSTrac version
in src/TracExplorer.VSTrac/source.extension.vsixmanifest. Build the VSIX and
the x86 and x64 MSI packages from the release tag.

Debugging
=========

 * VSTrac: Set VSTrac as the startup project and start debugging to launch
   the Visual Studio experimental instance.
 * TSVNTrac: Use a TortoiseSVN test working copy with the provider configured.
   Attach the debugger to TortoiseProc.exe and open the issue tracker from
   the commit dialog.

Licence and credits
===================

Copyright (C) 2007-2008 Mladen Mihajlovic, Jan Linnenkohl.

Trac Explorer is distributed under the GNU General Public License, version 3.
See LICENCE.TXT. Kveer.XmlRPC is distributed under the MIT Licence.
See ext/kveer.xmlrpc/LICENSE in the source repository.

 * XML-RPC.NET source attribution: Copyright (c) 2006 Charles Cook
 * Wizard Control: Copyright (c) 2004 Al Gardner
 * SortableBindingList: Copyright (c) 2007 Tim Van Wassenhove

Project and issue reporting
===========================

Upstream project: https://github.com/TracExplorer/TracExplorer
When reporting an issue, include the component, the host version, and steps to
reproduce it.
