using System.Collections.Generic;
using RimWorld;
using Verse;

namespace BetterPawnControlForked
{
    public class Link
    {
        internal int zone = 0;
        internal int mapId = 0;

        /// <summary>
        /// False for links saved before default-preset inheritance existed: every setting stays an
        /// override until the player resets the preset to follow the default.
        /// </summary>
        internal bool tracksDefault = false;

        /// <summary>Setting keys that follow the default preset (only used in non-default presets).</summary>
        internal List<string> inheritedFromDefault;

        public Link() { }

        public Link(
            int zone, int mapId)
        {
            this.zone = zone;
            this.mapId = mapId;
        }

        internal virtual Pawn LinkedPawn => null;

        /// <summary>The pawn this link holds settings for, in every tab; used to move a pawn's presets with a gravship.</summary>
        internal virtual Pawn PresetPawn => LinkedPawn;

        /// <summary>Points a saved allowed area at the matching area on another map; no-op for links without one.</summary>
        internal virtual void RemapAreaTo(Map map) { }

        /// <summary>
        /// A gravship landing builds new area objects on the landing map, matched by label
        /// (GravshipPlacementUtility.CopyAreasIntoMap). Saved presets must follow them, or applying
        /// a preset later restores the old map's area, which is lost on save. Null when the area
        /// did not come along, as vanilla also leaves those pawns unrestricted.
        /// </summary>
        protected static Area AreaOnMap(Area area, Map map)
        {
            if (area == null || area.Map == map)
            {
                return area;
            }
            if (area is Area_Home)
            {
                return map.areaManager.Home;
            }
            return map.areaManager.GetLabeled(area.Label) as Area_Allowed;
        }

        /// <summary>Comparable values of the settings that can follow the default preset, or null if unsupported.</summary>
        internal virtual Dictionary<string, object> InheritableValues() => null;

        /// <summary>Copies one setting, named by an <see cref="InheritableValues"/> key, from the default preset's link.</summary>
        internal virtual void CopyInheritableValue(Link source, string key) { }

        protected void CopyInheritanceFrom(Link source)
        {
            tracksDefault = source.tracksDefault;
            inheritedFromDefault = source.inheritedFromDefault != null ? new List<string>(source.inheritedFromDefault) : null;
        }

        protected void ExposeInheritance()
        {
            Scribe_Values.Look(ref tracksDefault, "tracksDefault", false);
            Scribe_Collections.Look(ref inheritedFromDefault, "inheritedFromDefault", LookMode.Value);
        }

        public override string ToString()
        {
            return
                "Policy:" + zone +
                "  MapID: " + mapId;
        }
    }
}
