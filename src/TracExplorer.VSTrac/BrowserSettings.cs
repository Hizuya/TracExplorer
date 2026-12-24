#pragma warning disable VSEXTPREVIEW_SETTINGS
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Settings;

namespace TracExplorer.VSTrac
{
    [VisualStudioContribution]
    internal sealed class TracExtension : Extension
    {
        public override ExtensionConfiguration ExtensionConfiguration => new ExtensionConfiguration
        {
            RequiresInProcessHosting = true,
        };
    }

    internal static class BrowserSettings
    {
        [VisualStudioContribution]
        internal static SettingCategory Category { get; } = new SettingCategory("tracExplorer", "%TracExplorer.Category%");

        [VisualStudioContribution]
        internal static Setting.Enum Browser { get; } = new Setting.Enum(
            "browser", "%TracExplorer.Browser%", Category,
            new[] { new EnumSettingEntry("internal", "%TracExplorer.Internal%"), new EnumSettingEntry("external", "%TracExplorer.External%") },
            defaultValue: "internal")
        {
            Description = "%TracExplorer.Browser.Description%",
        };
    }
}