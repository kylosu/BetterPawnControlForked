using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace BetterPawnControlForked.DevTests;

// Expected behaviour (CHANGELOG Unreleased, gravship allowed areas; Workshop report 2026-12-14):
// - After a gravship flight, each Schedule preset still gives a colonist the allowed area it held before the flight. The area
//   is the one the game rebuilt on the landing map (same name, landing map's area), not the launch map's.
// - A preset whose area had no cells on the ship gives the colonist no area restriction, as the game does for the live area.
// - The landing map keeps the preset that was active at launch.
// - All of this still holds after saving and reloading.
// - The same holds when another colony already has BPC state (before the fix for this, the landing map got no presets, because
//   BPC moved presets to a new map only when no other home had any).
// Setup: a 9x9 substructure with a grav engine and pilot console, no grav anchor, a colonist aboard. The flight is the game's own
// takeoff, arrival and landing calls without the cutscenes (see Fly).
public class GravshipBatch : Batch
{
    internal const string AreaA = "BPC ship A", AreaB = "BPC ship B", AreaGround = "BPC ground";
    private const string Battle = "BPC grav Battle", Ground = "BPC grav Ground";
    internal const int ShipSize = 9;

    internal static readonly FieldInfo ScheduleColonist = AccessTools.Field(typeof(ScheduleLink), "colonist");
    internal static readonly FieldInfo ScheduleArea = AccessTools.Field(typeof(ScheduleLink), "area");
    internal static readonly FieldInfo LinkMap = AccessTools.Field(typeof(Link), "mapId");
    private static readonly FieldInfo ControllerMarker = AccessTools.Field(typeof(WorldComponent_GravshipController), "landingMarker");

    private static readonly Needs Odyssey = Needs.Packages("ludeon.rimworld.odyssey");

    public override string Id => "bpc-gravship";
    public override int SegmentCount => 2;
    public override int MapSize => 100;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("grav.flight", Levels.Mechanical, "the ship takes off, abandons the launch map and lands with the colonist", Odyssey),
        new PlannedCase("grav.schedule-areas", Levels.Mechanical, "each Schedule preset holds the landing map's area of the same name; an area left behind is unrestricted", Odyssey),
        new PlannedCase("grav.after-reload", Levels.Mechanical, "after save and reload the presets still hold their areas", Odyssey),
        new PlannedCase("grav.second-colony", Levels.Mechanical, "with another colony holding BPC state, the presets still follow the ship and keep their areas", Odyssey),
    };

    private static BpcTab schedule;
    internal static BpcTab Schedule => schedule ??= new BpcTab("ScheduleManager", typeof(ScheduleLink));

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx) => index == 0 ? Flight(ctx) : Reloaded(ctx);

    private IEnumerable<Wait> Flight(BatchContext ctx)
    {
        if (!ctx.Applies("grav.flight"))
        {
            foreach (var id in new[] { "grav.schedule-areas", "grav.after-reload", "grav.second-colony" }) ctx.Applies(id);
            yield break;
        }
        Kit.RemoveStartingColonists(ctx);
        var launchMap = ctx.Map;
        var rect = Kit.Area(ctx, ShipSize + 8, ShipSize + 8);
        var ship = CellRect.CenteredOn(rect.CenterCell, ShipSize / 2);
        var ground = new CellRect(rect.minX, rect.minZ, rect.Width, 2);

        var engine = BuildShip(launchMap, ship);
        var colonist = Kit.Worker(ctx, ship.Min + new IntVec3(1, 0, 1), WorkTypeDefOf.Hauling);
        var pawns = new List<Pawn> { colonist };
        var areaA = MakeArea(launchMap, AreaA, ship);
        var areaB = MakeArea(launchMap, AreaB, ship);
        var areaGround = MakeArea(launchMap, AreaGround, ground);

        // Default preset: area A, all day "anything". Battle: area B, sleep until 8. Ground: an area off the ship.
        var preset0 = Schedule.Find(0);
        var battle = Schedule.Add(Battle);
        var groundPreset = Schedule.Add(Ground);
        Apply(colonist, areaA, false);
        Schedule.Select(pawns, battle);
        Apply(colonist, areaB, true);
        Schedule.Select(pawns, groundPreset);
        Apply(colonist, areaGround, false);
        Schedule.Select(pawns, battle);
        ctx.Setup($"9x9 substructure with a grav engine and {colonist.LabelShort} aboard; allowed areas '{AreaA}' and '{AreaB}' cover the ship, " +
            $"'{AreaGround}' is off it. Schedule presets: default = {AreaA}, '{Battle}' = {AreaB} (active at launch), '{Ground}' = {AreaGround}");

        int launchMapId = launchMap.uniqueID;
        var c = ctx.Begin("grav.flight").Subject(colonist);
        c.Step(engine.ValidSubstructure.Count == ShipSize * ShipSize, $"the engine supports the whole ship ({engine.ValidSubstructure.Count} of {ShipSize * ShipSize} cells)");
        c.Step(Live(colonist) == AreaB, $"before launch {colonist.LabelShort} is restricted to {AreaB} ({Live(colonist)})");

        var landingMap = Fly(engine, LandingTile(launchMap.Tile));
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        c.Step(!Find.Maps.Contains(launchMap), $"the launch map was abandoned (maps left: {Find.Maps.Count})");
        bool landed = landingMap != null && colonist.Spawned && colonist.Map == landingMap;
        c.Step(landed, $"the ship landed with {colonist.LabelShort} aboard (on map {colonist.MapHeld?.uniqueID.ToString() ?? "none"}, landing map {landingMap?.uniqueID.ToString() ?? "none"})");
        c.Step(Live(colonist) == AreaB && colonist.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == landingMap,
            $"the game moved {colonist.LabelShort}'s live area to the landing map's {AreaB} ({Describe(colonist.playerSettings.AreaRestrictionInPawnCurrentMap, landingMap)})");
        c.Conclude();
        if (!landed)
        {
            Kit.SkipRemaining(ctx, this, "the gravship did not land", CoverageReasons.SetupFailed);
            yield break;
        }

        // ---- The presets follow the landing map's areas.
        c = ctx.Begin("grav.schedule-areas").Subject(colonist);
        var links = LinksOf(colonist);
        c.Step(links.Count == 3 && links.All(l => (int)LinkMap.GetValue(l) == landingMap.uniqueID),
            $"{colonist.LabelShort}'s 3 Schedule links moved to the landing map ({string.Join(", ", links.Select(l => $"{BpcLink.Zone(l)}@{LinkMap.GetValue(l)}"))}; launch map was {launchMapId})");
        c.Step(BpcTab.Id(Schedule.Active) == BpcTab.Id(battle), $"'{Battle}' is still the active preset ({Schedule.Active.label})");
        c.Step(Saved(colonist, preset0, landingMap) == AreaA, $"the default preset holds the landing map's {AreaA} ({SavedText(colonist, preset0, landingMap)})");
        c.Step(Saved(colonist, battle, landingMap) == AreaB, $"'{Battle}' holds the landing map's {AreaB} ({SavedText(colonist, battle, landingMap)})");
        c.Step(Saved(colonist, groundPreset, landingMap) == "unrestricted", $"'{Ground}', whose area stayed behind, is unrestricted ({SavedText(colonist, groundPreset, landingMap)})");
        Schedule.Select(pawns, preset0);
        c.Step(Live(colonist) == AreaA && colonist.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == landingMap,
            $"selecting the default preset restricts {colonist.LabelShort} to the landing map's {AreaA} ({Describe(colonist.playerSettings.AreaRestrictionInPawnCurrentMap, landingMap)})");
        Schedule.Select(pawns, groundPreset);
        c.Step(Live(colonist) == "unrestricted", $"selecting '{Ground}' leaves {colonist.LabelShort} unrestricted ({Live(colonist)})");
        Schedule.Select(pawns, battle);
        c.Step(Live(colonist) == AreaB && colonist.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == landingMap,
            $"selecting '{Battle}' restricts {colonist.LabelShort} to the landing map's {AreaB} ({Describe(colonist.playerSettings.AreaRestrictionInPawnCurrentMap, landingMap)})");
        c.Conclude();

        ctx.Remember("colonist", colonist.ThingID);
        ctx.Remember("battle", BpcTab.Id(battle).ToString());
        ctx.Remember("ground", BpcTab.Id(groundPreset).ToString());
        yield return Wait.Reload();
    }

    private IEnumerable<Wait> Reloaded(BatchContext ctx)
    {
        // Segment 0 skips the remaining cases when the flight fails, but the runner still starts this segment.
        if (ctx.Recall("colonist") == null || !ctx.Applies("grav.after-reload"))
        {
            ctx.Applies("grav.second-colony");
            yield break;
        }
        var colonist = ctx.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.ThingID == ctx.Recall("colonist"));
        var preset0 = Schedule.Find(0);
        var battle = Schedule.Find(int.Parse(ctx.Recall("battle")));
        var groundPreset = Schedule.Find(int.Parse(ctx.Recall("ground")));
        var map = ctx.Map;
        var pawns = new List<Pawn> { colonist };

        var c = ctx.Begin("grav.after-reload").Subject(colonist);
        if (!c.Step(colonist != null && battle != null && groundPreset != null, "the colonist and both presets are back after the reload"))
        {
            c.Conclude();
            yield break;
        }
        c.Step(Saved(colonist, preset0, map) == AreaA, $"the default preset still holds {AreaA} ({SavedText(colonist, preset0, map)})");
        c.Step(Saved(colonist, battle, map) == AreaB, $"'{Battle}' still holds {AreaB} ({SavedText(colonist, battle, map)})");
        Schedule.Select(pawns, preset0);
        c.Step(Live(colonist) == AreaA, $"selecting the default preset restricts {colonist.LabelShort} to {AreaA} ({Live(colonist)})");
        Schedule.Select(pawns, battle);
        c.Step(Live(colonist) == AreaB, $"selecting '{Battle}' restricts {colonist.LabelShort} to {AreaB} ({Live(colonist)})");
        c.Conclude();

        // ---- A second colony with BPC state must not stop the presets following the ship. Settle another tile, give it BPC state
        // as opening a BPC tab there would, then fly the landed ship again.
        if (!ctx.Applies("grav.second-colony")) yield break;
        c = ctx.Begin("grav.second-colony").Subject(colonist);
        var otherTile = LandingTile(map.Tile, exclude: map.Tile);
        var otherHome = SettleUtility.AddNewHome(otherTile, Faction.OfPlayer);
        var otherMap = GetOrGenerateMapUtility.GetOrGenerateMap(otherTile, new IntVec3(75, 1, 75), otherHome.def);
        Current.Game.CurrentMap = map;
        Schedule.ActiveOn(otherMap.uniqueID);
        c.Note($"Settled a second colony (map {otherMap.uniqueID}) and opened its Schedule state");
        var engine = map.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        if (!c.Step(engine != null, "the landed ship's engine is on the map"))
        {
            c.Conclude();
            yield break;
        }
        var landingMap = Fly(engine, LandingTile(map.Tile, exclude: otherTile));
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        if (!c.Step(landingMap != null && colonist.Map == landingMap, $"the ship landed with {colonist.LabelShort} aboard"))
        {
            c.Conclude();
            yield break;
        }
        var links = LinksOf(colonist);
        c.Step(links.Count == 3 && links.All(l => (int)LinkMap.GetValue(l) == landingMap.uniqueID),
            $"{colonist.LabelShort}'s 3 Schedule links moved to the landing map ({string.Join(", ", links.Select(l => $"{BpcLink.Zone(l)}@{LinkMap.GetValue(l)}"))}; landing map {landingMap.uniqueID})");
        c.Step(BpcTab.Id(Schedule.Active) == BpcTab.Id(battle), $"'{Battle}' is still the active preset ({Schedule.Active.label})");
        c.Step(Saved(colonist, preset0, landingMap) == AreaA, $"the default preset holds the landing map's {AreaA} ({SavedText(colonist, preset0, landingMap)})");
        c.Step(Saved(colonist, battle, landingMap) == AreaB, $"'{Battle}' holds the landing map's {AreaB} ({SavedText(colonist, battle, landingMap)})");
        c.Conclude();
    }

    // Substructure under the whole rect and an engine in its middle, as a player-built gravship.
    internal static Building_GravEngine BuildShip(Map map, CellRect ship)
    {
        var substructure = DefDatabase<TerrainDef>.GetNamed("Substructure");
        foreach (var cell in ship)
        {
            foreach (var thing in cell.GetThingList(map).Where(t => t is Plant || t.def.category == ThingCategory.Item).ToList()) thing.Destroy();
            map.terrainGrid.SetFoundation(cell, substructure);
        }
        var engine = (Building_GravEngine)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("GravEngine"));
        engine.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(engine, ship.CenterCell, map);
        // The game reads the launch direction from the pilot console, so a ship without one throws during takeoff.
        var console = ThingMaker.MakeThing(ThingDefOf.PilotConsole);
        console.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(console, new IntVec3(ship.CenterCell.x, 0, ship.maxZ - 1), map, Rot4.North);
        return engine;
    }

    internal static Area_Allowed MakeArea(Map map, string label, CellRect cells)
    {
        if (!map.areaManager.TryMakeNewAllowed(out Area_Allowed area)) throw new SetupException("could not make allowed area " + label);
        area.RenamableLabel = label;
        foreach (var cell in cells) area[cell] = true;
        return area;
    }

    internal static void Apply(Pawn p, Area area, bool sleepMorning)
    {
        p.playerSettings.AreaRestrictionInPawnCurrentMap = area;
        for (int hour = 0; hour < 24; hour++)
            p.timetable.SetAssignment(hour, sleepMorning && hour < 8 ? TimeAssignmentDefOf.Sleep : TimeAssignmentDefOf.Anything);
    }

    // A settleable land tile next to the given one, for a short flight.
    internal static PlanetTile LandingTile(PlanetTile from, PlanetTile? exclude = null)
    {
        var near = new List<PlanetTile>();
        Find.WorldGrid.GetTileNeighbors(from, near);
        foreach (var ring in near.ToList())
        {
            var next = new List<PlanetTile>();
            Find.WorldGrid.GetTileNeighbors(ring, next);
            near.AddRange(next);
        }
        foreach (var tile in near.Distinct())
        {
            if (tile == from || tile == exclude || Find.WorldObjects.AnyWorldObjectAt(tile)) continue;
            if (TileFinder.IsValidTileForNewSettlement(tile)) return tile;
        }
        throw new SetupException("no settleable tile near " + from);
    }

    // A flight with no grav anchor, made of the same game calls WorldComponent_GravshipController makes, minus its cutscenes:
    // those wait on screen captures and camera pans the runner never completes, and the game froze in them. In order:
    // GenerateGravship (takeoff), AbandonMap and TravelTo (TakeoffEnded), ArriveNewMap (arrival, which generates the landing map
    // and its marker), and PlaceGravshipInMap at the marker (the landing; BPC patches this call).
    internal static Map Fly(Building_GravEngine engine, PlanetTile target)
    {
        var gravship = Launch(engine, target, abandon: true);
        GravshipUtility.ArriveNewMap(gravship);
        return Land(gravship, Find.Maps.FirstOrDefault(m => m.Tile == target));
    }

    // Takeoff as TakeoffEnded does it: without a grav anchor the launch map is abandoned, with one it stays.
    internal static Gravship Launch(Building_GravEngine engine, PlanetTile target, bool abandon)
    {
        var from = engine.Map;
        PlanetTile fromTile = from.Tile;
        engine.launchInfo = new LaunchInfo();
        var gravship = GravshipUtility.GenerateGravship(engine);
        if (abandon) GravshipUtility.AbandonMap(from);
        else GravshipUtility.UpdateBillDestinations(from);
        GravshipUtility.TravelTo(gravship, fromTile, target);
        return gravship;
    }

    // The landing at the map's marker, or at root when given (an existing map has no marker until the player places one).
    internal static Map Land(Gravship gravship, Map map, IntVec3? root = null)
    {
        if (map == null) return null;
        var marker = map.listerThings.ThingsOfDef(ThingDefOf.GravshipLandingMarker).FirstOrDefault();
        var at = root ?? marker?.Position ?? map.Center;
        if (marker is { Spawned: true }) marker.Destroy();
        ControllerMarker.SetValue(Find.GravshipController, null);
        GravshipPlacementUtility.PlaceGravshipInMap(gravship, at, map, out _);
        if (gravship.Spawned) Find.WorldObjects.Remove(gravship);
        if (Current.Game.Gravship == gravship) Current.Game.Gravship = null;
        Current.Game.CurrentMap = map;
        return map;
    }

    internal static List<Link> LinksOf(Pawn p) =>
        Schedule.Links.Cast<Link>().Where(l => l != null && ScheduleColonist.GetValue(l) == p).ToList();

    internal static string Live(Pawn p) => p.playerSettings.AreaRestrictionInPawnCurrentMap?.Label ?? "unrestricted";

    internal static Area SavedArea(Pawn p, Policy policy, Map map) =>
        (Area)LinksOf(p).Where(l => BpcLink.Zone(l) == BpcTab.Id(policy) && (int)LinkMap.GetValue(l) == map.uniqueID)
            .Select(l => ScheduleArea.GetValue(l)).FirstOrDefault();

    // The saved area's name when it belongs to the given map; anything else reads as a mismatch.
    internal static string Saved(Pawn p, Policy policy, Map map)
    {
        var area = SavedArea(p, policy, map);
        if (area == null) return "unrestricted";
        return area.Map == map ? area.Label : area.Label + " (other map)";
    }

    internal static string SavedText(Pawn p, Policy policy, Map map) => Describe(SavedArea(p, policy, map), map);

    internal static string Describe(Area area, Map map) =>
        area == null ? "unrestricted" : $"{area.Label} on map {area.Map?.uniqueID.ToString() ?? "none"}{(area.Map == map ? "" : ", not the landing map")}";
}
