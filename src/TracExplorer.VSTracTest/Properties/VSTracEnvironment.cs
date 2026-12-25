using TracExplorer.TestSupport;
using TracExplorer.Common;

namespace TracExplorer.VSTrac
{
    internal static class VSTracEnvironment
    {
        internal static TracEnvironment Current { get; } = SampleEnvironment.Create("VSTracTest");
    }
}
