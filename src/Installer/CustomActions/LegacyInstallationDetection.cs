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
            var currentVersion = new Version(session["ProductVersion"]);
            session["TracExplorerLegacyInstallation"] = string.Empty;
            session["DifferentTracExplorerBuildInstalled"] = string.Empty;

            foreach (ProductInstallation related in ProductInstallation.GetRelatedProducts(session["UpgradeCode"]))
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

                    if (productVersion == currentVersion)
                    {
                        session["DifferentTracExplorerBuildInstalled"] = "1";
                        session.Log("Detected a different build of TracExplorer {0} in installation context {1}.",
                            productVersion, installation.Context);
                    }
                }
            }

            return ActionResult.Success;
        }
    }
}
