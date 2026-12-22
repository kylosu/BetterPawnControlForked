using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;
using static BetterPawnControlForked.DevTests.GravshipBatch;

namespace BetterPawnControlForked.DevTests;

// Expected behaviour (CHANGELOG Unreleased, "Keep gravship presets through reloads and return trips"; Workshop report
// 2026-12-19: after several trips back and forth every Schedule preset's allowed area went back to the default's):
// - With a grav anchor the launch map stays. The colonist aboard takes its presets to the landing map; a colonist left behind
//   keeps its presets on the launch map.
// - Flying back to a colony that still holds older links for a traveller replaces them: one link per preset, holding the values
//   from the trip, and each preset applies them.
// - A save holding two links for one pawn, preset and map keeps the first after loading.
// - A save made while the ship is in flight, after the launch map was abandoned, still lands with the presets and their areas.
// - With Custom Base Framework, which generates the map of one of its settlements before the ship lands there, the same holds.
// Setup: the ship from bpc-gravship (9x9 substructure, grav engine, pilot console) with colonist A aboard and colonist B on
// the ground. A grav anchor is the TakeoffEnded branch that skips AbandonMap; the flights call the game's own steps without the
// cutscenes, as in bpc-gravship.
public class GravshipTripsBatch : Batch
{
    private const string Battle = "BPC trip Battle", Ground = "BPC trip Ground";
    private const string CbfPackage = "evileyeguy.custombaseframework";

    private static readonly Needs Odyssey = Needs.Packages("ludeon.rimworld.odyssey");
    private static readonly Needs OdysseyCbf = Needs.Packages("ludeon.rimworld.odyssey", CbfPackage);
    private static readonly string[] Seg1Cases = { "grav.dedupe-load", "grav.reload-midflight", "grav.cbf-site" };

    public override string Id => "bpc-gravship-trips";
    public override int SegmentCount => 3;
    public override int MapSize => 100;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("grav.anchor", Levels.Mechanical, "with the launch map kept, the colonist aboard takes its presets along and the one left behind keeps its own", Odyssey),
        new PlannedCase("grav.return", Levels.Mechanical, "flying back to the colony replaces the traveller's older links: one per preset, holding the trip's values, and an area left behind comes back", Odyssey),
        new PlannedCase("grav.dedupe-load", Levels.Mechanical, "a save with two links for one pawn, preset and map keeps the first after loading", Odyssey),
        new PlannedCase("grav.reload-midflight", Levels.Mechanical, "a save made in flight after the launch map was abandoned lands with the presets and their areas", Odyssey),
        new PlannedCase("grav.cbf-site", Levels.Mechanical, "landing at a Custom Base Framework settlement, whose map CBF generates first, keeps the presets and their areas", OdysseyCbf),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx) => index switch
    {
        0 => AnchorAndReturn(ctx),
        1 => Midflight(ctx),
        _ => Landed(ctx),
    };

    private IEnumerable<Wait> AnchorAndReturn(BatchContext ctx)
    {
        if (!ctx.Applies("grav.anchor"))
        {
            ctx.Applies("grav.return");
            yield break;
        }
        Kit.RemoveStartingColonists(ctx);
        var home = ctx.Map;
        var rect = Kit.Area(ctx, ShipSize + 8, ShipSize + 8);
        var ship = CellRect.CenteredOn(rect.CenterCell, ShipSize / 2);
        var ground = new CellRect(rect.minX, rect.minZ, rect.Width, 2);
        var engine = BuildShip(home, ship);
        var enginePos = engine.Position;
        var traveller = Kit.Worker(ctx, ship.Min + new IntVec3(1, 0, 1), WorkTypeDefOf.Hauling);
        var stayer = Kit.Worker(ctx, ground.Min + new IntVec3(1, 0, 0), WorkTypeDefOf.Hauling);
        var both = new List<Pawn> { traveller, stayer };
        var areaA = MakeArea(home, AreaA, ship);
        var areaB = MakeArea(home, AreaB, ship);
        var areaGround = MakeArea(home, AreaGround, ground);

        var preset0 = Schedule.Find(0);
        var battle = Schedule.Add(Battle);
        var groundPreset = Schedule.Add(Ground);
        foreach (var p in both) Apply(p, areaA, false);
        Schedule.Select(both, battle);
        foreach (var p in both) Apply(p, areaB, true);
        Schedule.Select(both, groundPreset);
        foreach (var p in both) Apply(p, areaGround, false);
        Schedule.Select(both, battle);
        ctx.Setup($"9x9 ship with {traveller.LabelShort} aboard and {stayer.LabelShort} on the ground. Schedule presets for both: default = {AreaA}, " +
            $"'{Battle}' = {AreaB} (active), '{Ground}' = {AreaGround} (off the ship)");

        // ---- Launch map kept, as with a grav anchor.
        var c = ctx.Begin("grav.anchor").Subject(traveller);
        var gravship = Launch(engine, LandingTile(home.Tile), abandon: false);
        GravshipUtility.ArriveNewMap(gravship);
        var away = Land(gravship, Find.Maps.FirstOrDefault(m => m.Tile == gravship.destinationTile));
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        bool landed = away != null && traveller.Map == away && Find.Maps.Contains(home);
        c.Step(landed, $"the ship landed with {traveller.LabelShort} aboard and the launch map stayed (maps: {string.Join(", ", Find.Maps.Select(m => m.uniqueID))})");
        if (!landed)
        {
            c.Conclude();
            Kit.SkipRemaining(ctx, this, "the gravship did not land", CoverageReasons.SetupFailed);
            yield break;
        }
        CheckLinks(c, traveller, away, "the traveller");
        c.Step(Saved(traveller, preset0, away) == AreaA, $"the default preset holds the landing map's {AreaA} ({SavedText(traveller, preset0, away)})");
        c.Step(Saved(traveller, battle, away) == AreaB, $"'{Battle}' holds the landing map's {AreaB} ({SavedText(traveller, battle, away)})");
        c.Step(Saved(traveller, groundPreset, away) == "unrestricted", $"'{Ground}', whose area stayed behind, is unrestricted ({SavedText(traveller, groundPreset, away)})");
        CheckLinks(c, stayer, home, "the colonist left behind");
        c.Step(Saved(stayer, preset0, home) == AreaA && Saved(stayer, battle, home) == AreaB && Saved(stayer, groundPreset, home) == AreaGround,
            $"{stayer.LabelShort} keeps the launch map's areas ({SavedText(stayer, preset0, home)}; {SavedText(stayer, battle, home)}; {SavedText(stayer, groundPreset, home)})");
        c.Step(BpcTab.Id(Schedule.ActiveOn(away.uniqueID)) == BpcTab.Id(battle) && BpcTab.Id(Schedule.ActiveOn(home.uniqueID)) == BpcTab.Id(battle),
            $"'{Battle}' is active on both maps ({Schedule.ActiveOn(away.uniqueID)?.label}, {Schedule.ActiveOn(home.uniqueID)?.label})");
        var one = new List<Pawn> { traveller };
        Schedule.Select(one, preset0);
        c.Step(Live(traveller) == AreaA && traveller.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == away,
            $"selecting the default preset restricts {traveller.LabelShort} to the landing map's {AreaA} ({Describe(traveller.playerSettings.AreaRestrictionInPawnCurrentMap, away)})");
        c.Conclude();

        // ---- Back home. Change a non-active preset on the trip, and leave older links for the traveller at home, as BPC 2.11.0
        // did when nothing moved with a grav anchor.
        if (!ctx.Applies("grav.return")) yield break;
        c = ctx.Begin("grav.return").Subject(traveller);
        Apply(traveller, away.areaManager.GetLabeled(AreaB), false);
        Schedule.Select(one, battle);
        c.Step(Saved(traveller, preset0, away) == AreaB, $"on the trip the default preset was changed to {AreaB} ({SavedText(traveller, preset0, away)})");
        foreach (var policy in new[] { preset0, battle, groundPreset })
            Schedule.Links.Add(new ScheduleLink(BpcTab.Id(policy), traveller, areaGround, new List<TimeAssignmentDef>(traveller.timetable.times), home.uniqueID));
        c.Note($"Added 3 older links for {traveller.LabelShort} on the home map, each holding {AreaGround}");

        var awayEngine = away.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        if (!c.Step(awayEngine != null, "the landed ship's engine is on the landing map"))
        {
            c.Conclude();
            yield break;
        }
        // Landing at an existing map goes through ArriveExistingMap and the player placing the marker; BPC patches only the
        // placement, which here is at the engine's old spot (empty since the takeoff).
        gravship = Launch(awayEngine, home.Tile, abandon: true);
        var back = Land(gravship, home, enginePos);
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        if (!c.Step(back == home && traveller.Map == home, $"the ship landed back home with {traveller.LabelShort} aboard"))
        {
            c.Conclude();
            yield break;
        }
        var links = LinksOf(traveller);
        var perZone = links.GroupBy(BpcLink.Zone).ToDictionary(g => g.Key, g => g.Count());
        c.Step(links.Count == 3 && perZone.Values.All(n => n == 1) && links.All(l => (int)LinkMap.GetValue(l) == home.uniqueID),
            $"{traveller.LabelShort} has one link per preset, all at home ({Text(links)})");
        c.Step(Saved(traveller, preset0, home) == AreaB, $"the default preset holds the trip's {AreaB}, not the older {AreaGround} ({SavedText(traveller, preset0, home)})");
        c.Step(Saved(traveller, battle, home) == AreaB, $"'{Battle}' holds {AreaB} ({SavedText(traveller, battle, home)})");
        c.Step(Saved(traveller, groundPreset, home) == AreaGround, $"'{Ground}', whose area stayed behind, holds {AreaGround} again ({SavedText(traveller, groundPreset, home)})");
        CheckLinks(c, stayer, home, "the colonist who stayed");
        c.Step(BpcTab.Id(Schedule.ActiveOn(home.uniqueID)) == BpcTab.Id(battle), $"the home map keeps '{Battle}' active ({Schedule.ActiveOn(home.uniqueID)?.label})");
        Schedule.Select(one, preset0);
        c.Step(Live(traveller) == AreaB, $"selecting the default preset applies {AreaB} ({Live(traveller)})");
        Schedule.Select(one, groundPreset);
        c.Step(Live(traveller) == AreaGround, $"selecting '{Ground}' applies {AreaGround} ({Live(traveller)})");
        Schedule.Select(one, battle);
        c.Step(Live(traveller) == AreaB, $"selecting '{Battle}' applies {AreaB} ({Live(traveller)})");
        c.Conclude();

        // ---- A duplicate, older link saved: append one for the default preset holding another area.
        if (ctx.Applies("grav.dedupe-load"))
        {
            Schedule.Links.Add(new ScheduleLink(0, traveller, areaGround, new List<TimeAssignmentDef>(traveller.timetable.times), home.uniqueID));
            ctx.Remember("dedupe", "1");
        }
        ctx.Remember("traveller", traveller.ThingID);
        ctx.Remember("battle", BpcTab.Id(battle).ToString());
        ctx.Remember("ground", BpcTab.Id(groundPreset).ToString());
        yield return Wait.Reload();
    }

    private IEnumerable<Wait> Midflight(BatchContext ctx)
    {
        if (ctx.Recall("traveller") == null)
        {
            foreach (var id in Seg1Cases) ctx.Applies(id);
            yield break;
        }
        var home = ctx.Map;
        var traveller = home.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.ThingID == ctx.Recall("traveller"));
        var preset0 = Schedule.Find(0);
        var battle = Schedule.Find(int.Parse(ctx.Recall("battle")));
        var one = new List<Pawn> { traveller };

        if (ctx.Recall("dedupe") != null)
        {
            var c = ctx.Begin("grav.dedupe-load").Subject(traveller);
            var defaults = LinksOf(traveller).Where(l => BpcLink.Zone(l) == 0 && (int)LinkMap.GetValue(l) == home.uniqueID).ToList();
            c.Step(defaults.Count == 1, $"one default-preset link is left for {traveller?.LabelShort} ({Text(defaults)})");
            c.Step(Saved(traveller, preset0, home) == AreaB, $"it is the first one, holding {AreaB} ({SavedText(traveller, preset0, home)})");
            c.Conclude();
        }

        if (!ctx.Applies("grav.reload-midflight"))
        {
            ctx.Applies("grav.cbf-site");
            yield break;
        }
        // Default back to area A, so each preset holds a different area at landing. Battle held the same area as the default, so
        // it follows the default (2.10's inheritance) and needs area B set again as its own.
        Schedule.Select(one, preset0);
        Apply(traveller, home.areaManager.GetLabeled(AreaA), false);
        Schedule.Select(one, battle);
        Apply(traveller, home.areaManager.GetLabeled(AreaB), true);
        Schedule.Select(one, battle);

        // The runner needs a map to save and load, so another colony stays while the ship flies from an abandoned launch map.
        var other = SettleUtility.AddNewHome(LandingTile(home.Tile, exclude: home.Tile), Faction.OfPlayer);
        var otherMap = GetOrGenerateMapUtility.GetOrGenerateMap(other.Tile, new IntVec3(75, 1, 75), other.def);
        var engine = home.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        if (engine == null) throw new SetupException("the ship's engine is not on the home map after the reload");
        var target = LandingTile(home.Tile, exclude: other.Tile);
        int launchId = home.uniqueID;
        string beforeLaunch = $"live {Live(traveller)}, default {SavedText(traveller, preset0, home)}, '{Battle}' {SavedText(traveller, battle, home)}";
        Launch(engine, target, abandon: true);
        Current.Game.CurrentMap = otherMap;
        ctx.Setup("At launch: " + beforeLaunch);
        ctx.Setup($"Default preset set back to {AreaA}; second colony settled (map {otherMap.uniqueID}); ship launched from map {launchId}, which was " +
            $"abandoned, toward tile {target}; saved and reloaded in flight. BPC's recorded launch map before the save: {LaunchMapId()}");
        ctx.Remember("launch", launchId.ToString());
        ctx.Remember("launchBeforeSave", LaunchMapId().ToString());
        yield return Wait.Reload();
    }

    private IEnumerable<Wait> Landed(BatchContext ctx)
    {
        if (ctx.Recall("launch") == null)
        {
            foreach (var id in Seg1Cases.Skip(1)) ctx.Applies(id);
            yield break;
        }
        var preset0 = Schedule.Find(0);
        var battle = Schedule.Find(int.Parse(ctx.Recall("battle")));
        var groundPreset = Schedule.Find(int.Parse(ctx.Recall("ground")));
        var c = ctx.Begin("grav.reload-midflight");
        var gravship = Find.WorldObjects.AllWorldObjects.OfType<Gravship>().FirstOrDefault();
        var traveller = gravship?.Pawns.FirstOrDefault(p => p.ThingID == ctx.Recall("traveller"));
        c.Step(LaunchMapId().ToString() == ctx.Recall("launch"),
            $"BPC's recorded launch map survived the reload ({LaunchMapId()}; {ctx.Recall("launchBeforeSave")} before the save, launch map {ctx.Recall("launch")})");
        if (!c.Step(gravship != null && traveller != null, $"the ship is in flight with {traveller?.LabelShort ?? "the traveller"} aboard"))
        {
            c.Conclude();
            ctx.Applies("grav.cbf-site");
            yield break;
        }
        c.Subject(traveller);
        int launchId = int.Parse(ctx.Recall("launch"));
        c.Note($"Before landing: {Text(LinksOf(traveller))}; areas {string.Join(", ", LinksOf(traveller).Select(l => ((Area)ScheduleArea.GetValue(l))?.Label ?? "none"))}");
        GravshipUtility.ArriveNewMap(gravship);
        var map = Land(gravship, Find.Maps.FirstOrDefault(m => m.Tile == gravship.destinationTile));
        if (map != null)
            c.Note($"Just after landing: live {Live(traveller)}, default {SavedText(traveller, preset0, map)}, '{Battle}' {SavedText(traveller, battle, map)}");
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        if (!c.Step(map != null && traveller.Map == map, $"the ship landed with {traveller.LabelShort} aboard"))
        {
            c.Conclude();
            ctx.Applies("grav.cbf-site");
            yield break;
        }
        CheckPresets(c, traveller, map, preset0, battle, groundPreset);
        c.Step(!Schedule.Links.Cast<Link>().Any(l => l != null && (int)LinkMap.GetValue(l) == launchId && ScheduleColonist.GetValue(l) == traveller),
            "no link of the traveller is left on the abandoned launch map");
        c.Conclude();

        if (!ctx.Applies("grav.cbf-site")) yield break;
        foreach (var wait in CbfSite(ctx, traveller, map, preset0, battle, groundPreset)) yield return wait;
    }

    private IEnumerable<Wait> CbfSite(BatchContext ctx, Pawn traveller, Map from, Policy preset0, Policy battle, Policy groundPreset)
    {
        var c = ctx.Begin("grav.cbf-site").Subject(traveller);
        var isHost = AccessTools.Method("CustomBaseFramework.WorldObjectComp_Plan:IsCBFHost", new[] { typeof(MapParent) });
        if (!c.Step(isHost != null, "Custom Base Framework's WorldObjectComp_Plan.IsCBFHost is found"))
        {
            c.Conclude();
            yield break;
        }
        var site = Find.WorldObjects.Settlements
            .Where(s => s.Faction != Faction.OfPlayer && !s.HasMap && (bool)isHost.Invoke(null, new object[] { s }))
            .OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(s.Tile, from.Tile))
            .FirstOrDefault();
        if (site == null)
        {
            c.EnvironmentUnavailable("no settlement in this world is generated by Custom Base Framework");
            yield break;
        }
        var engine = from.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        if (!c.Step(engine != null, "the landed ship's engine is on the map"))
        {
            c.Conclude();
            yield break;
        }
        c.Note($"Target: {site.LabelCap} of {site.Faction?.Name} at tile {site.Tile}, generator {site.MapGeneratorDef?.defName}");
        var gravship = Launch(engine, site.Tile, abandon: true);
        GravshipUtility.ArriveNewMap(gravship);
        c.Step(!site.HasMap && LongEventHandler.AnyEventNowOrWaiting, "CBF took over the arrival: the map is not there yet and its long events are queued");
        // The runner does not run while a long event is pending, so each frame here is one after the events have run.
        int frames = 0;
        while ((LongEventHandler.AnyEventNowOrWaiting || !site.HasMap) && frames++ < 600) yield return Wait.Frames(1);
        var map = site.HasMap ? site.Map : null;
        if (!c.Step(map != null, $"CBF generated the settlement's map ({frames} frame(s))"))
        {
            c.Conclude();
            yield break;
        }
        map = Land(gravship, map);
        if (!c.Step(traveller.Map == map, $"the ship landed at {site.LabelCap} with {traveller.LabelShort} aboard"))
        {
            c.Conclude();
            yield break;
        }
        CheckPresets(c, traveller, map, preset0, battle, groundPreset);
        c.Conclude();
    }

    // The three presets after landing on a new map: their areas, the active preset, and that each applies.
    private static void CheckPresets(CaseScope c, Pawn traveller, Map map, Policy preset0, Policy battle, Policy groundPreset)
    {
        CheckLinks(c, traveller, map, traveller.LabelShort);
        c.Step(BpcTab.Id(Schedule.ActiveOn(map.uniqueID)) == BpcTab.Id(battle), $"'{Battle}' is the active preset ({Schedule.ActiveOn(map.uniqueID)?.label})");
        c.Step(Saved(traveller, preset0, map) == AreaA, $"the default preset holds the landing map's {AreaA} ({SavedText(traveller, preset0, map)})");
        c.Step(Saved(traveller, battle, map) == AreaB, $"'{Battle}' holds the landing map's {AreaB} ({SavedText(traveller, battle, map)})");
        c.Step(Saved(traveller, groundPreset, map) == "unrestricted", $"'{Ground}' is unrestricted ({SavedText(traveller, groundPreset, map)})");
        var one = new List<Pawn> { traveller };
        Schedule.Select(one, preset0);
        c.Step(Live(traveller) == AreaA && traveller.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == map,
            $"selecting the default preset applies the landing map's {AreaA} ({Describe(traveller.playerSettings.AreaRestrictionInPawnCurrentMap, map)})");
        Schedule.Select(one, battle);
        c.Step(Live(traveller) == AreaB && traveller.playerSettings.AreaRestrictionInPawnCurrentMap?.Map == map,
            $"selecting '{Battle}' applies the landing map's {AreaB} ({Describe(traveller.playerSettings.AreaRestrictionInPawnCurrentMap, map)})");
    }

    private static void CheckLinks(CaseScope c, Pawn p, Map map, string who)
    {
        var links = LinksOf(p);
        c.Step(links.Count == 3 && links.Select(BpcLink.Zone).Distinct().Count() == 3 && links.All(l => (int)LinkMap.GetValue(l) == map.uniqueID),
            $"{who} has one link per preset, all on map {map.uniqueID} ({Text(links)})");
    }

    private static string Text(IEnumerable<Link> links) =>
        string.Join(", ", links.Select(l => $"{BpcLink.Zone(l)}@{LinkMap.GetValue(l)}"));

    private static readonly PropertyInfo LaunchMap =
        AccessTools.Property(AccessTools.TypeByName("BetterPawnControlForked.LastMapManager"), "gravshipLaunchMapId");

    private static int LaunchMapId() => (int)LaunchMap.GetValue(null);
}
