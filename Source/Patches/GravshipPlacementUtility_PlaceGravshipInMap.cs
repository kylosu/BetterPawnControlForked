using HarmonyLib;
using RimWorld;
using Verse;

namespace BetterPawnControlForked.Patches
{
    /// <summary>
    /// Vanilla recreates the gravship's allowed areas as new objects on the landing map, so presets
    /// saved on the launch map must be pointed at them once the ship is placed.
    /// </summary>
    [HarmonyPatch(typeof(GravshipPlacementUtility), nameof(GravshipPlacementUtility.PlaceGravshipInMap))]
    static class GravshipPlacementUtility_PlaceGravshipInMap
    {
        static void Postfix(Map map)
        {
            AssignManager.ProcessGravshipLanding(map);
            ScheduleManager.ProcessGravshipLanding(map);
            WorkManager.ProcessGravshipLanding(map);
            AnimalManager.ProcessGravshipLanding(map);
            MechManager.ProcessGravshipLanding(map);
            WeaponsManager.ProcessGravshipLanding(map);
            RobotManager.ProcessGravshipLanding(map);
            LastMapManager.gravshipLaunchMapId = -1;
        }
    }

    /// <summary>
    /// Records the map a gravship takes off from, so its presets can follow the ship even when
    /// another colony has BPC state.
    /// </summary>
    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.GenerateGravship))]
    static class GravshipUtility_GenerateGravship
    {
        static void Prefix(Building_GravEngine engine)
        {
            LastMapManager.gravshipLaunchMapId = engine?.Map?.uniqueID ?? -1;
        }
    }
}
