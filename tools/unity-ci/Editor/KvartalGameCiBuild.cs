using Kvartal.BenchTools;

namespace Kvartal.Ci
{
    public static class GameCiBuild
    {
        public static void BuildWin64()
        {
            ProjectBootstrap.Apply("urp", false);
            CiBuild.BuildWin64();
        }
    }
}
