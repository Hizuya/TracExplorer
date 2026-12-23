using System;
using WixToolset.Dtf.WindowsInstaller;

namespace TracExplorer.Installer
{
    public static class LegacyInstallationDetection
    {
        [CustomAction]
        public static ActionResult FindLegacyInstallation(Session session)
        {
            var minimumVersion = new Version(session["TracExplorerFirstUserProfileVersion"]);
            string legacyUpgradeCode = new Guid(session["TracExplorerLegacyUpgradeCode"]).ToString("B").ToUpperInvariant();
            session["TracExplorerLegacyInstallation"] = string.Empty;
            session["TracExplorerMachineForkInstalled"] = string.Empty;

            foreach (ProductInstallation related in ProductInstallation.GetRelatedProducts(legacyUpgradeCode))
            {
                foreach (ProductInstallation installation in ProductInstallation.GetProducts(
                    related.ProductCode, null, UserContexts.All))
                {
                    if (!installation.IsInstalled || installation.ProductCode == session["ProductCode"])
                        continue;

                    Version version = installation.ProductVersion;
                    if (version == null)
                        continue;

                    var productVersion = new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
                    if (productVersion < minimumVersion)
                    {
                        session["TracExplorerLegacyInstallation"] = "1";
                        session.Log("Detected legacy TracExplorer {0} in installation context {1}.",
                            productVersion, installation.Context);
                        return ActionResult.Success;
                    }

                    if (installation.Context == UserContexts.Machine)
                    {
                        // Windows Installer cannot perform a major upgrade across installation contexts.
                        session["TracExplorerMachineForkInstalled"] = "1";
                        session.Log("Detected machine-wide TracExplorer fork {0}; per-user setup cannot upgrade it.", productVersion);
                    }
                }
            }

            return ActionResult.Success;
        }
    }
}
