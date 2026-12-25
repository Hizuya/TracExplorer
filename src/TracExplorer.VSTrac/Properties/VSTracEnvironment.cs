using TracExplorer.Common;

namespace TracExplorer.VSTrac
{
    internal static class VSTracEnvironment
    {
        internal static TracEnvironment Current { get; } = TracEnvironment.Default;
    }
}
