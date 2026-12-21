using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using WixToolset.Dtf.WindowsInstaller;

namespace TracExplorer.Installer
{
    public static class VisualStudioDetection
    {
        [CustomAction]
        public static ActionResult RequireVisualStudioClosed(Session session)
        {
            const string closeMessage = "Visual Studio is running. Save your work and close all Visual Studio windows before setup can install or remove VSTrac.";
            bool canPrompt = int.TryParse(session["UILevel"], out int uiLevel) && uiLevel >= 4;

            while (IsVisualStudioRunning())
            {
                session.Log(closeMessage);
                if (!canPrompt)
                    return ActionResult.Failure;

                using (var message = new Record(0))
                {
                    message.FormatString = closeMessage + " Then select Retry to continue setup.";
                    try
                    {
                        if (session.Message(InstallMessage.User | (InstallMessage)MessageButtons.RetryCancel
                                            | (InstallMessage)MessageIcon.Warning, message) != MessageResult.Retry)
                            return ActionResult.UserExit;
                    }
                    catch (InstallCanceledException)
                    {
                        return ActionResult.UserExit;
                    }
                }
            }

            return ActionResult.Success;
        }

        [CustomAction]
        public static ActionResult RemoveVSTracVsix(Session session)
        {
            const int extensionNotInstalled = 1002;
            int exitCode = RunVsixInstaller(session, "/q /u:\"TracExplorer.VSTrac\"");
            return exitCode == 0 || exitCode == extensionNotInstalled ? ActionResult.Success : ActionResult.Failure;
        }

        [CustomAction]
        public static ActionResult RestoreVSTracVsix(Session session)
        {
            string package = session.CustomActionData["Package"];
            int exitCode = RunVsixInstaller(session, "/q \"" + package + "\"");
            return exitCode == 0 ? ActionResult.Success : ActionResult.Failure;
        }

        private static int RunVsixInstaller(Session session, string arguments)
        {
            var startInfo = new ProcessStartInfo(session.CustomActionData["Installer"], arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (Process installer = Process.Start(startInfo))
            {
                installer.WaitForExit();
                session.Log("VSIX Installer returned exit code {0}.", installer.ExitCode);
                return installer.ExitCode;
            }
        }

        private static bool IsVisualStudioRunning()
        {
            Process[] instances = Process.GetProcessesByName("devenv");
            foreach (Process instance in instances)
                instance.Dispose();

            return instances.Length != 0;
        }

        [CustomAction]
        public static ActionResult FindVisualStudio(Session session)
        {
            session["TracExplorerVsixInstaller"] = string.Empty;
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string vswhere = Path.Combine(programFiles, @"Microsoft Visual Studio\Installer\vswhere.exe");
            if (!File.Exists(vswhere))
                return ActionResult.Success;

            var startInfo = new ProcessStartInfo(vswhere)
            {
                Arguments = "-latest -products Microsoft.VisualStudio.Product.Community Microsoft.VisualStudio.Product.Professional Microsoft.VisualStudio.Product.Enterprise -version \"[17.14,19.0)\" -requires Microsoft.VisualStudio.Component.CoreEditor -property installationPath -utf8",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };

            try
            {
                using (Process search = Process.Start(startInfo))
                {
                    if (!search.WaitForExit(10000))
                    {
                        search.Kill();
                        session.Log("Timed out while locating Visual Studio.");
                        return ActionResult.Success;
                    }

                    string installationPath = search.StandardOutput.ReadToEnd().Trim();
                    if (search.ExitCode == 0 && Path.IsPathRooted(installationPath))
                    {
                        string installer = Path.Combine(installationPath, @"Common7\IDE\VSIXInstaller.exe");
                        if (File.Exists(installer))
                        {
                            session["TracExplorerVsixInstaller"] = installer;
                            session.Log("Found the VSIX Installer at {0}.", installer);
                        }
                    }
                }
            }
            catch (Win32Exception error)
            {
                session.Log("Could not run vswhere: {0}", error.Message);
            }
            catch (IOException error)
            {
                session.Log("Could not read the vswhere result: {0}", error.Message);
            }

            return ActionResult.Success;
        }
    }
}
