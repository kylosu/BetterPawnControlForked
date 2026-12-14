using Verse;

namespace BetterPawnControlForked
{
    [StaticConstructorOnStartup]
    internal static class LastMapManager
    {
        static internal int lastMapId { get => DataStorage.State.lastMapId; set => DataStorage.State.lastMapId = value; }

        static internal int gravshipLaunchMapId { get => DataStorage.State.gravshipLaunchMapId; set => DataStorage.State.gravshipLaunchMapId = value; }

        internal static void ForceInit()
        {
            lastMapId = -1;
            gravshipLaunchMapId = -1;
        }

        //internal static void SetLastMapId(int id)
        //{
        //    lastMapId = id;
        //}
    }
}


