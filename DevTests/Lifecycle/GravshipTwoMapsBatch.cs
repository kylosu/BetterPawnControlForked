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

// Expected behaviour (Workshop report on 2.11.1, 2026-12-22: with a grav anchor and the home map kept, Schedule presets' allowed
// areas went back to the default preset's after a few round trips; with one map they held):
// - After round trips home -> new tile -> home, with the home map kept, each Schedule preset gives a traveller the area it had
//   before the trips, by name, including areas with no cells on the ship.
// - Editing only the default preset's area does not change another preset's area.
// - The colonist who stays home keeps its presets.
// Setup: the bpc-gravship ship with two colonists aboard and one on the ground. Areas: base (ship and ground), ship (ship only),
// field and hospital (ground only, so they don't come along). Each flight keeps the launch map, as with a grav anchor, except
// leaving the new tile, which is abandoned. Between flights the cases use the Schedule tab's save-then-load flow (BpcTab.Select)
// as a player switching presets does, and edit the default preset once on the new tile and once at home. Trip 1 saves and
// reloads on the new tile.
public class GravshipTwoMapsBatch : Batch
{
    private const string Base = "BPC base", Ship = "BPC ship", Field = "BPC field", Hospital = "BPC hospital";
    private const string WorkPreset = "BPC two Work", NightPreset = "BPC two Night";

    private static readonly Needs Odyssey = Needs.Packages("ludeon.rimworld.odyssey");
    private static readonly FieldInfo LostLabel = AccessTools.Field(typeof(Link), "lostAreaLabel");
    private static readonly FieldInfo Tracks = AccessTools.Field(typeof(Link), "tracksDefault");
    private static readonly FieldInfo Inherited = AccessTools.Field(typeof(Link), "inheritedFromDefault");

    public override string Id => "bpc-gravship-twomaps";
    public override int SegmentCount => 2;
    public override int MapSize => 100;
    public override IReadOnlyList<PlannedCase> Plan { get; } = new[]
    {
        new PlannedCase("twomaps.trip1", Levels.Mechanical, "after a round trip with a save on the new tile, each preset gives the travellers their own area again", Odyssey),
        new PlannedCase("twomaps.trip2", Levels.Mechanical, "after a second round trip, each preset still gives the travellers their own area", Odyssey),
    };

    // Per traveller: preset -> area name before the trips. The default changes during the trips; see the cases.
    private static readonly Dictionary<string, string>[] Start =
    {
        new() { ["0"] = Field, [WorkPreset] = Hospital, [NightPreset] = Ship },
        new() { ["0"] = Base, [WorkPreset] = Field, [NightPreset] = Ship },
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx) => index == 0 ? Setup(ctx) : Trips(ctx);

    private IEnumerable<Wait> Setup(BatchContext ctx)
    {
        if (!ctx.Applies("twomaps.trip1"))
        {
            ctx.Applies("twomaps.trip2");
            yield break;
        }
        Kit.RemoveStartingColonists(ctx);
        var home = ctx.Map;
        var rect = Kit.Area(ctx, ShipSize + 8, ShipSize + 8);
        var ship = CellRect.CenteredOn(rect.CenterCell, ShipSize / 2);
        var ground = new CellRect(rect.minX, rect.minZ, rect.Width, 2);
        var engine = BuildShip(home, ship);
        var t1 = Kit.Worker(ctx, ship.Min + new IntVec3(1, 0, 1), WorkTypeDefOf.Hauling);
        var t2 = Kit.Worker(ctx, ship.Min + new IntVec3(2, 0, 1), WorkTypeDefOf.Hauling);
        var stayer = Kit.Worker(ctx, ground.Min + new IntVec3(1, 0, 0), WorkTypeDefOf.Hauling);
        var baseArea = MakeArea(home, Base, ship);
        foreach (var cell in ground) baseArea[cell] = true;
        MakeArea(home, Ship, ship);
        MakeArea(home, Field, new CellRect(ground.minX, ground.minZ, ground.Width / 2, 2));
        MakeArea(home, Hospital, new CellRect(ground.minX + ground.Width / 2, ground.minZ, ground.Width - ground.Width / 2, 2));

        var travellers = new[] { t1, t2 };
        var all = new List<Pawn> { t1, t2, stayer };
        var work = Schedule.Add(WorkPreset);
        var night = Schedule.Add(NightPreset);
        // Each preset gets its own area per pawn; the stayer holds base / hospital / field.
        var stayerAreas = new Dictionary<string, string> { ["0"] = Base, [WorkPreset] = Hospital, [NightPreset] = Field };
        foreach (var (policy, key) in new[] { (Schedule.Find(0), "0"), (work, WorkPreset), (night, NightPreset) })
        {
            Schedule.Select(all, policy);
            for (int i = 0; i < 2; i++) Apply(travellers[i], home.areaManager.GetLabeled(Start[i][key]), false);
            Apply(stayer, home.areaManager.GetLabeled(stayerAreas[key]), false);
            Schedule.Select(all, policy);
        }
        Schedule.Select(all, work);
        ctx.Setup($"Ship with {t1.LabelShort} and {t2.LabelShort} aboard, {stayer.LabelShort} on the ground. Areas: '{Base}' ship and ground, '{Ship}' ship only, " +
            $"'{Field}' and '{Hospital}' ground only. {t1.LabelShort}: default {Field}, Work {Hospital}, Night {Ship}. {t2.LabelShort}: default {Base}, Work {Field}, Night {Ship}. " +
            $"{stayer.LabelShort}: default {Base}, Work {Hospital}, Night {Field}. Work active.");

        var c = ctx.Begin("twomaps.trip1").Subject(t1, t2);
        Dump(c, "before the trips", home, travellers, stayer, home);
        int homeId = home.uniqueID;
        var enginePos = engine.Position;
        var gravship = Launch(engine, LandingTile(home.Tile), abandon: false);
        GravshipUtility.ArriveNewMap(gravship);
        var away = Land(gravship, Find.Maps.FirstOrDefault(m => m.Tile == gravship.destinationTile));
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        if (!c.Step(away != null && t1.Map == away && t2.Map == away && Find.Maps.Contains(home), "trip 1 out: both travellers landed and home stayed"))
        {
            c.Conclude();
            ctx.Applies("twomaps.trip2");
            yield break;
        }
        Dump(c, "trip 1, landed on the new tile", away, travellers, stayer, home);
        OnNewTile(c, away, travellers, stayer, home, editDefaultTo: Base);
        ctx.Remember("home", homeId.ToString());
        ctx.Remember("engine", $"{enginePos.x},{enginePos.z}");
        ctx.Remember("pawns", string.Join(",", travellers.Select(p => p.ThingID)) + "," + stayer.ThingID);
        ctx.Remember("work", BpcTab.Id(work).ToString());
        ctx.Remember("night", BpcTab.Id(night).ToString());
        Current.Game.CurrentMap = away;
        yield return Wait.Reload();
    }

    private IEnumerable<Wait> Trips(BatchContext ctx)
    {
        if (ctx.Recall("pawns") == null)
        {
            ctx.Applies("twomaps.trip2");
            yield break;
        }
        var away = ctx.Map;
        var home = Find.Maps.FirstOrDefault(m => m.uniqueID.ToString() == ctx.Recall("home"));
        var ids = ctx.Recall("pawns").Split(',');
        var pawns = Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned).ToList();
        var travellers = ids.Take(2).Select(id => pawns.FirstOrDefault(p => p.ThingID == id)).ToArray();
        var stayer = pawns.FirstOrDefault(p => p.ThingID == ids[2]);
        var xz = ctx.Recall("engine").Split(',');
        var enginePos = new IntVec3(int.Parse(xz[0]), 0, int.Parse(xz[1]));

        var c = ctx.Begin("twomaps.trip1").Subject(travellers.Where(p => p != null).ToArray());
        if (!c.Step(home != null && travellers.All(p => p?.Map == away) && stayer?.Map == home, "after the reload both maps and all three colonists are back"))
        {
            c.Conclude();
            ctx.Applies("twomaps.trip2");
            yield break;
        }
        Dump(c, "trip 1, after the reload on the new tile", away, travellers, stayer, home);
        // Default for traveller 1 is now base (edited on the new tile).
        var expected1 = new[] { new Dictionary<string, string>(Start[0]) { ["0"] = Base }, Start[1] };
        foreach (var wait in FlyHome(c, away, home, enginePos)) yield return wait;
        if (!c.Step(travellers.All(p => p.Map == home), "trip 1 back: both travellers are home"))
        {
            c.Conclude();
            ctx.Applies("twomaps.trip2");
            yield break;
        }
        Dump(c, "trip 1, back home", home, travellers, stayer, home);
        Check(c, home, travellers, expected1, stayer);
        // At home the player switches presets and edits traveller 1's default to field.
        AtHome(c, home, travellers, stayer, editDefaultTo: Field);
        c.Conclude();

        if (!ctx.Applies("twomaps.trip2")) yield break;
        c = ctx.Begin("twomaps.trip2").Subject(travellers);
        var engine = home.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        // At home the travellers' Work areas are ground-only again, so they walk off the ship; put them back aboard.
        for (int i = 0; i < travellers.Length; i++)
        {
            travellers[i].jobs?.StopAll();
            travellers[i].Position = engine.Position + new IntVec3(i - 1, 0, -2);
            travellers[i].Notify_Teleported();
        }
        var gravship = Launch(engine, LandingTile(home.Tile, exclude: away.Tile), abandon: false);
        GravshipUtility.ArriveNewMap(gravship);
        var away2 = Land(gravship, Find.Maps.FirstOrDefault(m => m.Tile == gravship.destinationTile));
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
        if (!c.Step(away2 != null && travellers.All(p => p.Map == away2), "trip 2 out: both travellers landed"))
        {
            c.Conclude();
            yield break;
        }
        Dump(c, "trip 2, landed on the new tile", away2, travellers, stayer, home);
        OnNewTile(c, away2, travellers, stayer, home, editDefaultTo: null);
        foreach (var wait in FlyHome(c, away2, home, enginePos)) yield return wait;
        if (!c.Step(travellers.All(p => p.Map == home), "trip 2 back: both travellers are home"))
        {
            c.Conclude();
            yield break;
        }
        Dump(c, "trip 2, back home", home, travellers, stayer, home);
        var expected2 = new[] { new Dictionary<string, string>(Start[0]) { ["0"] = Field }, Start[1] };
        Check(c, home, travellers, expected2, stayer);
        c.Conclude();
    }

    // On the new tile: switch to Night and back, edit the default if asked, and switch presets at home for the stayer.
    private static void OnNewTile(CaseScope c, Map away, Pawn[] travellers, Pawn stayer, Map home, string editDefaultTo)
    {
        var list = travellers.ToList();
        var work = Schedule.Policies.First(p => p.label == WorkPreset);
        var night = Schedule.Policies.First(p => p.label == NightPreset);
        Current.Game.CurrentMap = away;
        Schedule.Select(list, night);
        Schedule.Select(list, work);
        if (editDefaultTo != null)
        {
            Schedule.Select(list, Schedule.Find(0));
            Apply(travellers[0], away.areaManager.GetLabeled(editDefaultTo), false);
            Schedule.Select(list, work);
            c.Note($"On the new tile, {travellers[0].LabelShort}'s default set to {editDefaultTo} ({Live(travellers[0])} live before switching back)");
        }
        Current.Game.CurrentMap = home;
        Schedule.Select(new List<Pawn> { stayer }, night);
        Schedule.Select(new List<Pawn> { stayer }, work);
        Current.Game.CurrentMap = away;
        Dump(c, "after using the Schedule tab on the new tile", away, travellers, stayer, home);
    }

    private static void AtHome(CaseScope c, Map home, Pawn[] travellers, Pawn stayer, string editDefaultTo)
    {
        var all = travellers.Append(stayer).ToList();
        var work = Schedule.Policies.First(p => p.label == WorkPreset);
        var night = Schedule.Policies.First(p => p.label == NightPreset);
        Current.Game.CurrentMap = home;
        Schedule.Select(all, night);
        Schedule.Select(all, Schedule.Find(0));
        Apply(travellers[0], home.areaManager.GetLabeled(editDefaultTo), false);
        Schedule.Select(all, work);
        c.Note($"At home, {travellers[0].LabelShort}'s default set to {editDefaultTo}");
        Dump(c, "after using the Schedule tab at home", home, travellers, stayer, home);
    }

    // The new tile is abandoned on leaving, as a player does without an anchor there; home is an existing map.
    private static IEnumerable<Wait> FlyHome(CaseScope c, Map away, Map home, IntVec3 enginePos)
    {
        var engine = away.listerBuildings.allBuildingsColonist.OfType<Building_GravEngine>().FirstOrDefault();
        if (engine == null)
        {
            c.Step(false, "the ship's engine is on the new tile");
            yield break;
        }
        var gravship = Launch(engine, home.Tile, abandon: true);
        Land(gravship, home, enginePos);
        yield return Wait.Seconds(0.5, simulate: true, speed: 1);
    }

    private static void Check(CaseScope c, Map home, Pawn[] travellers, Dictionary<string, string>[] expected, Pawn stayer)
    {
        var all = travellers.Append(stayer).ToList();
        for (int i = 0; i < travellers.Length; i++)
        {
            var p = travellers[i];
            var links = LinksOf(p);
            c.Step(links.Count == 3 && links.Select(BpcLink.Zone).Distinct().Count() == 3 && links.All(l => (int)LinkMap.GetValue(l) == home.uniqueID),
                $"{p.LabelShort} has one link per preset, all at home ({string.Join(", ", links.Select(l => $"{BpcLink.Zone(l)}@{LinkMap.GetValue(l)}"))})");
            foreach (var policy in Schedule.Policies)
            {
                string key = BpcTab.Id(policy) == 0 ? "0" : policy.label;
                if (!expected[i].TryGetValue(key, out var want)) continue;
                c.Step(Saved(p, policy, home) == want, $"{p.LabelShort}'s '{policy.label}' holds {want} ({SavedText(p, policy, home)})");
            }
        }
        foreach (var policy in Schedule.Policies)
        {
            Schedule.Select(all, policy);
            string key = BpcTab.Id(policy) == 0 ? "0" : policy.label;
            for (int i = 0; i < travellers.Length; i++)
                if (expected[i].TryGetValue(key, out var want))
                    c.Step(Live(travellers[i]) == want, $"selecting '{policy.label}' gives {travellers[i].LabelShort} {want} ({Live(travellers[i])})");
        }
        Schedule.Select(all, Schedule.Policies.First(p => p.label == WorkPreset));
        var stayerWant = new Dictionary<string, string> { ["0"] = Base, [WorkPreset] = Hospital, [NightPreset] = Field };
        c.Step(Schedule.Policies.All(policy => Saved(stayer, policy, home) == stayerWant[BpcTab.Id(policy) == 0 ? "0" : policy.label]),
            $"{stayer.LabelShort}, who stayed, keeps base / hospital / field ({string.Join("; ", Schedule.Policies.Select(policy => SavedText(stayer, policy, home)))})");
    }

    private static void Dump(CaseScope c, string when, Map map, Pawn[] travellers, Pawn stayer, Map home)
    {
        string Active(Map m) => m == null ? "-" : $"{m.uniqueID}:{Schedule.ActiveOn(m.uniqueID)?.label}";
        c.Note($"[{when}] active {Active(map)}{(map != home ? ", home " + Active(home) : "")}");
        foreach (var p in travellers.Append(stayer))
        {
            if (p == null) continue;
            var parts = LinksOf(p).Select(l =>
            {
                var area = (Area)ScheduleArea.GetValue(l);
                var lost = LostLabel?.GetValue(l) as string;
                var inherited = Inherited.GetValue(l) as List<string>;
                return $"{BpcLink.Zone(l)}@{LinkMap.GetValue(l)}={(area == null ? "null" : area.Label + "@" + (area.Map?.uniqueID.ToString() ?? "?"))}" +
                    (lost != null ? $" lost:{lost}" : "") + ((bool)Tracks.GetValue(l) ? " T" : "") + (inherited.NullOrEmpty() ? "" : " inh:" + string.Join("+", inherited));
            });
            c.Note($"    {p.LabelShort} (map {p.MapHeld?.uniqueID}, live {Live(p)}): {string.Join(" | ", parts)}");
        }
    }
}
