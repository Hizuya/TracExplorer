using System.Resources;

namespace TracExplorer.Common
{
    public static class CommonResources
    {
        private static readonly ResourceManager Resources = new ResourceManager("TracExplorer.Common.Properties.Resources", typeof(CommonResources).Assembly);

        public static string GetString(string key)
        {
            return Resources.GetString(key);
        }
    }
}
