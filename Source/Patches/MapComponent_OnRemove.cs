using HarmonyLib;
using Verse;

namespace BetterPawnControlForked.Patches
{
    [HarmonyPatch(typeof(MapComponentUtility), nameof(MapComponentUtility.MapRemoved))]
    static class MapComponent_OnRemove
    {
        static void Postfix(Map map)
        {
            LastMapManager.lastMapId = map.uniqueID;

            // A gravship's launch map can be removed before the ship lands, and a launch map that was
            // not a home (a site the ship landed on) would lose its presets here. They move at landing.
            if (map.uniqueID == LastMapManager.gravshipLaunchMapId)
            {
                return;
            }

            AssignManager.CleanRemovedMaps(map);
            ScheduleManager.CleanRemovedMaps(map);
            WorkManager.CleanRemovedMaps(map);
            AnimalManager.CleanRemovedMaps(map);
            MechManager.CleanRemovedMaps(map);
            WeaponsManager.CleanRemovedMaps(map);
            RobotManager.CleanRemovedMaps(map);
        }
    }
}


