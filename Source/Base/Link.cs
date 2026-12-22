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

        /// <summary>The saved allowed area, for links that hold one.</summary>
        internal virtual Area SavedArea => null;

        /// <summary>
        /// A gravship landing builds new area objects on the landing map, matched by label
        /// (GravshipPlacementUtility.CopyAreasIntoMap). Saved presets must follow them, or applying
        /// a preset later restores the old map's area, which is lost on save. Null when the area
        /// did not come along, as vanilla also leaves those pawns unrestricted; the link then keeps
        /// the area's name and finds it again on a map that has it, such as the colony the ship
        /// flies back to.
        /// </summary>
        protected Area AreaOnMap(Area area, Map map)
        {
            if (area == null)
            {
                if (lostAreaLabel == null)
                {
                    return null;
                }
                Area named = map.areaManager.GetLabeled(lostAreaLabel);
                if (!(named is Area_Allowed) && !(named is Area_Home))
                {
                    return null;
                }
                lostAreaLabel = null;
                areaFoundByName = true;
                return named;
            }
            lostAreaLabel = null;
            if (area.Map == map)
            {
                return area;
            }
            if (area is Area_Home)
            {
                return map.areaManager.Home;
            }
            Area found = map.areaManager.GetLabeled(area.Label) as Area_Allowed;
            if (found == null)
            {
                lostAreaLabel = area.Label;
            }
            return found;
        }

        // The name of an area this link held that the pawn's current map lacks (left behind by a
        // gravship, or on a map that was gone when the game was saved), or null.
        internal string lostAreaLabel;

        // Set when a landing found a lost area again by its name; see TakeAreaFoundByName.
        private bool areaFoundByName;

        /// <summary>True once after a landing found this link's lost area again by name.</summary>
        internal bool TakeAreaFoundByName()
        {
            bool found = areaFoundByName;
            areaFoundByName = false;
            return found;
        }

        /// <summary>
        /// The area as compared with the default preset's. A lost area compares as its name, so two
        /// presets whose different areas were both left behind don't start following the default.
        /// </summary>
        protected object AreaValue(Area area) => area ?? (lostAreaLabel == null ? null : (object)("lost:" + lostAreaLabel));

        /// <summary>A live area was saved into the link; a real area replaces any lost one.</summary>
        internal void AreaSaved(Area area)
        {
            if (area != null)
            {
                lostAreaLabel = null;
            }
        }

        /// <summary>
        /// Saves an area reference. A gravship saved in flight leaves its abandoned launch map's areas
        /// unresolvable, and every preset loaded unrestricted. Such an area is saved by label instead,
        /// and the landing map's area of that name takes its place (<see cref="AreaOnMap"/>).
        /// </summary>
        protected void ExposeArea(ref Area area)
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                bool mapGone = area != null && !Find.Maps.Contains(area.Map);
                Area saved = mapGone ? null : area;
                string label = mapGone ? area.Label : area == null ? lostAreaLabel : null;
                Scribe_References.Look(ref saved, "area");
                Scribe_Values.Look(ref label, "areaOnLostMap");
                return;
            }
            Scribe_References.Look(ref area, "area");
            Scribe_Values.Look(ref lostAreaLabel, "areaOnLostMap");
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
