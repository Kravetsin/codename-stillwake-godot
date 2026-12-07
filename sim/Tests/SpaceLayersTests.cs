using System.Text.Json.Nodes;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Stillwake.Sim.Crew;
using Stillwake.Sim.Debris;
using Stillwake.Sim.Items;
using Xunit;
using AroundHeroes = Stillwake.Content.AroundHeroes;
using Body = Stillwake.Sim.Debris.Body;
using DebrisSpec = Stillwake.Content.Debris;
using Layers = Stillwake.Content.SpaceLayers;

namespace Stillwake.Sim.Tests;

/// <summary>
/// Layers of space (space-layers, B-1): above the build zone space is split into <c>home</c>, <c>rime</c> and <c>frost</c> by altitude,
/// colder the higher with no step at a line and the same in every column; a far piece keeps the layer it spawned in, and the far
/// field draws richer kinds in the higher ones.
/// </summary>
public class SpaceLayersTests
{
    /// <summary>A lifepod in a room with no air, centred in a new world's build zone, as a world's wreck is.</summary>
    private const string PodRoom = """
        ###########
        #.........#
        #..OOO...S#
        #..OOO....#
        #..OOO....#
        ###########
        """;

    private const int Unit = Rays.Cell;
    private static readonly Content.Layering Ship = Layers.Ship;
    private static readonly AroundHeroes Around = (AroundHeroes)DebrisSpec.Far.Anchor;

    private static Scenario World() => new(Layout.Parse(PodRoom).Doubled().InWorld());

    /// <summary>One world, never stepped, for the queries alone.</summary>
    private static readonly Lazy<Scenario> Still = new(World);

    /// <summary>The spot at <paramref name="altitude"/> in column <paramref name="x"/> of the still world.</summary>
    private static Spot At(int x, int altitude) => new(x, Still.Value.M.Grid.Zone.Top - altitude);

    private static int DegreesAt(int x, int altitude) => Still.Value.M.Crew.TemperatureAt(At(x, altitude));

    /// <summary>Columns on the grid and far off it either way.</summary>
    private static readonly int[] Columns = [0, 300, 700, -5000, 9000, -200_000];

    // The cold.

    [Theory]
    // home's anchor at the zone's top, the hull's; some −116 at rime's line; rime's anchor; frost's line; frost's anchor; then 10° a 64 rows.
    [InlineData(0, -100)]
    [InlineData(127, -116)]
    [InlineData(128, -116)]
    [InlineData(384, -150)]
    [InlineData(639, -184)]
    [InlineData(640, -185)]
    [InlineData(896, -220)]
    [InlineData(960, -230)]
    [InlineData(1024, -240)]
    [InlineData(10_000, -1642)]
    public void TheDegreesAtEachLineAndAnchorAreTheLayersInEveryColumnOnTheGridAndOff(int altitude, int degrees)
    {
        Assert.Equal(degrees, Altitudes.DegreesAt(Ship, altitude));
        foreach (int x in Columns)
            Assert.Equal(degrees, DegreesAt(x, altitude));
    }

    [Fact]
    public void TheLayersLinesAndIdsAreTheChipsOnes()
    {
        // The chip session keys its drop tables on these ids (space-layers): kept exactly.
        Assert.Equal(["home", "rime", "frost"], Ship.Layers.Select(l => l.Id));
        Assert.Equal((Layers.Home, Layers.Home, Layers.Rime, Layers.Rime, Layers.Frost, Layers.Frost),
            (Altitudes.LayerAt(Ship, -10_000).Id, Altitudes.LayerAt(Ship, 127).Id, Altitudes.LayerAt(Ship, 128).Id,
                Altitudes.LayerAt(Ship, 639).Id, Altitudes.LayerAt(Ship, 640).Id, Altitudes.LayerAt(Ship, 900_000).Id));
    }

    [Fact]
    public void NeverWarmerGoingUpAndNoStepAtALine()
    {
        for (int altitude = 0; altitude < 3000; altitude++)
            Assert.InRange(Altitudes.DegreesAt(Ship, altitude) - Altitudes.DegreesAt(Ship, altitude + 1), 0, 1);
    }

    [Fact]
    public void TheZonesRowsReadTheHullsAndUnderItTheFieldsFallInEveryColumn()
    {
        var zone = Still.Value.M.Grid.Zone;
        foreach (int x in Columns)
        {
            Assert.Equal(Content.Temperature.Hull, DegreesAt(x, -1));
            Assert.Equal(Content.Temperature.Hull, Still.Value.M.Crew.TemperatureAt(new Spot(x, zone.Bottom)));
            Assert.Equal(-150, Still.Value.M.Crew.TemperatureAt(new Spot(x, zone.Bottom + Content.Field.Margin / 2)));
        }
    }

    [Fact]
    public void CrewNamesTheLayerAtASpotOnTheShipAndNoneOnAPlanet()
    {
        // What the thermometer's hover names (space-layers): by altitude alone on the ship, nothing where space has no layers.
        var w = World();
        var zone = w.M.Grid.Zone;
        Assert.Equal((Layers.Home, Layers.Home, Layers.Rime, Layers.Frost), (w.M.Crew.LayerAt(new Spot(0, zone.Bottom + 500)),
            w.M.Crew.LayerAt(At(-9000, 127)), w.M.Crew.LayerAt(At(9000, 128)), w.M.Crew.LayerAt(At(0, 640))));
        w.M.Crew.Where = new TemperatureTests.On(Content.Surfaces.TestStrip);
        Assert.Null(w.M.Crew.LayerAt(At(0, 640)));
    }

    // The gear (gear-roles, body-temperature): a body passes out once its target, 0.2° a degree felt under normal, is past 28°.

    /// <summary>The degrees felt past which a body freezes: its target under <c>Temperature.ColdDeath</c>.</summary>
    private const int Freezes = (Content.Temperature.Normal - Content.Temperature.ColdDeath) / Content.Temperature.Sway;

    /// <summary>The world with hero 0 in the basic pair and hero 1 in the heated helmet over the basic suit.</summary>
    private static readonly Lazy<Scenario> Geared = new(() =>
        World().Wear(1, Content.Helmet.Heated).Do(new EnterCell(0) { From = 0 }).Do(new EnterCell(0) { From = 1 }).Run());

    private static int Felt(int peer, int altitude) => Geared.Value.M.Crew.Felt(peer, new Spot(-3000, Geared.Value.M.Grid.Zone.Top - altitude));

    [Fact]
    public void TheBasicPairHoldsMostOfHomeIsSlowedBelowRimesLineAndFreezesALittlePastRimesMiddle()
    {
        Assert.Equal((-110, -150), (Geared.Value.M.Crew.LowOf(0), Geared.Value.M.Crew.LowOf(1)));
        // Holds to altitude 84 (−110°), felt from 85: some 43 rows under rime's line, not at it as the plan guessed.
        Assert.Equal((0, 1), (Felt(0, 84), Felt(0, 85)));
        Assert.InRange(Felt(0, 128), 1, Freezes);
        // Lives to 427 (−155°), freezes from 428: 44 rows past rime's middle.
        Assert.Equal((Freezes, Freezes + 1), (Felt(0, 427), Felt(0, 428)));
    }

    [Fact]
    public void TheHeatedHelmetHoldsHalfOfRimeLivesThroughItAndFreezesSome80RowsIntoFrost()
    {
        // Felt from 392 (−151°), just past rime's middle; never frozen in rime; frozen from 721, 81 rows past frost's line at 640.
        Assert.Equal((0, 1), (Felt(1, 391), Felt(1, 392)));
        Assert.InRange(Felt(1, 639), 1, Freezes);
        Assert.InRange(Felt(1, 640), 1, Freezes);
        Assert.Equal((Freezes, Freezes + 1), (Felt(1, 720), Felt(1, 721)));
    }

    // Pieces.

    private static DebrisState Debris(Scenario w) => (DebrisState)w.M.Debris.Slice;
    private static IEnumerable<Piece> FarPieces(Scenario w) => w.M.Debris.Pieces.Where(p => p.Zone == DebrisSpec.Far.Id);
    private static Spot SpotOf(Piece p) => Spot.Under(p.X, p.Y);
    private static HashSet<string> KindsOf(string layer) => [.. DebrisSpec.Far.KindsIn(layer)!.Select(k => k.Item)];

    /// <summary>A world with heroes at <paramref name="spots"/>, in creative mode so the air lasts, run <paramref name="ticks"/> ticks.</summary>
    private static Scenario Out(int ticks, params Spot[] spots)
    {
        var w = World();
        for (int i = 0; i < spots.Length; i++) w.Do(new SetCreative(true) { From = i }).Do(new Enter(spots[i].X, spots[i].Y) { From = i });
        return w.Run(ticks);
    }

    /// <summary>A spot at <paramref name="altitude"/>, 2000 columns aside of the zone: out of every stream's box.</summary>
    private static Spot Aloft(int altitude, int aside = -2000) => At(aside, altitude);

    [Fact]
    public void AFarPieceSpawnedInRimeCarriesRimeAndItsKinds()
    {
        var w = Out(300, Aloft(384));
        var far = FarPieces(w).ToList();
        Assert.True(far.Count > 50, $"{far.Count} far pieces");
        var rime = KindsOf(Layers.Rime);
        Assert.All(far, p => Assert.Equal((Layers.Rime, Layers.Rime, true), (p.Layer, w.M.Debris.LayerOf(p), rime.Contains(p.Item))));
        // Rime's own: the outer tier's derelicts and rock, and ice; nothing of it in home's tiers.
        Assert.Contains("iceBlock", rime);
        Assert.DoesNotContain(DebrisSpec.Far.Tiers, t => t.Kinds.Any(k => k.Item == "iceBlock"));
    }

    [Fact]
    public void AFarPieceSpawnedInFrostCarriesFrostAndItsKinds()
    {
        var w = Out(300, Aloft(1000));
        var far = FarPieces(w).ToList();
        Assert.True(far.Count > 50, $"{far.Count} far pieces");
        var frost = KindsOf(Layers.Frost);
        Assert.All(far, p => Assert.Equal((Layers.Frost, true), (w.M.Debris.LayerOf(p), frost.Contains(p.Item))));
    }

    [Fact]
    public void FrostsKindsAreRimesWithDerelictsAndRichRockDoubledPlainSalvageHalvedAndMoreIce()
    {
        var outer = DebrisSpec.Far.Tiers[^1].Kinds.ToDictionary(k => k.Item, k => k.Weight);
        var rime = DebrisSpec.Far.KindsIn(Layers.Rime)!.ToDictionary(k => k.Item, k => k.Weight);
        var frost = DebrisSpec.Far.KindsIn(Layers.Frost)!.ToDictionary(k => k.Item, k => k.Weight);
        Assert.Equal(outer.Append(new("iceBlock", 4)).OrderBy(k => k.Key, StringComparer.Ordinal), rime.OrderBy(k => k.Key, StringComparer.Ordinal));
        Assert.Equal(rime.Keys.Order(StringComparer.Ordinal), frost.Keys.Order(StringComparer.Ordinal));
        foreach (var (item, weight) in rime)
        {
            int expected = item switch
            {
                "engineBlock" or "cargoHold" or "podCluster" or "asteroidRich" => 2 * weight,
                "scrapChunk" or "hullPlate" => weight / 2,
                "iceBlock" => 8,
                _ => weight,
            };
            Assert.True(expected == frost[item], $"{item}: {frost[item]}, not {expected}");
        }
        Assert.Null(DebrisSpec.Far.KindsIn(Layers.Home));
    }

    [Fact]
    public void TwoHeroesEach96RowsFromALineGetOnlyTheirOwnLayersPieces()
    {
        // Past the spawn ring's 84 rows and a report's lag: each hero's ring lies in its own layer alone.
        var (home, rime) = (Aloft(128 - 96, aside: -2000), Aloft(128 + 96, aside: 3000));
        var w = Out(300, home, rime);
        var far = FarPieces(w).ToList();
        var nearHome = far.Where(p => Math.Abs(SpotOf(p).X - home.X) <= Around.Hard.X).ToList();
        var nearRime = far.Where(p => Math.Abs(SpotOf(p).X - rime.X) <= Around.Hard.X).ToList();
        Assert.True(nearHome.Count > 30 && nearRime.Count > 30, $"{nearHome.Count}, {nearRime.Count}");
        Assert.All(nearHome, p => Assert.Equal(Layers.Home, w.M.Debris.LayerOf(p)));
        Assert.All(nearRime, p => Assert.Equal(Layers.Rime, w.M.Debris.LayerOf(p)));
        Assert.DoesNotContain(nearHome, p => p.Item == "iceBlock");
        // A home far piece saves as before layers, with no layer written; a rime one writes its own.
        var saved = JsonNode.Parse(w.World.Save())!["slices"]!["debris"]!["pieces"]!.AsArray().ToDictionary(p => (int)p!["id"]!, p => p!["layer"]);
        Assert.All(nearHome, p => Assert.Null(saved[p.Id]));
        Assert.All(nearRime, p => Assert.Equal(Layers.Rime, (string?)saved[p.Id]));
    }

    [Fact]
    public void APieceTowedDownKeepsItsLayerAndAHomePieceTowedUpStaysHome()
    {
        var w = Out(100, Aloft(384), Aloft(32, aside: 3000));
        var prize = FarPieces(w).First(p => p.Layer == Layers.Rime);
        var junk = FarPieces(w).First(p => w.M.Debris.LayerOf(p) == Layers.Home);
        w.Do(new Hook(prize.Id, 0, 0) { From = 0 }).Do(new Hook(junk.Id, 0, 0) { From = 1 }).Run();
        Assert.Empty(w.Refusals);
        // The host's physics carries them on their lines: the prize down into the zone's rows, the junk up into rime.
        var zone = w.M.Grid.Zone;
        w.Do(new Moved(w.M.Debris.Clock, [new Body(prize.Id, prize.X, (zone.Top + 100) * Unit, 0, 0, 0, 0), new Body(junk.Id, junk.X, (zone.Top - 400) * Unit, 0, 0, 0, 0)], [])).Run(50);
        Assert.Same(prize, w.M.Debris.PieceById(prize.Id));
        Assert.Same(junk, w.M.Debris.PieceById(junk.Id));
        Assert.Equal((zone.Top + 100, Layers.Rime), (SpotOf(prize).Y, w.M.Debris.LayerOf(prize)));
        Assert.Equal((zone.Top - 400, Layers.Home), (SpotOf(junk).Y, w.M.Debris.LayerOf(junk)));
    }

    [Fact]
    public void StreamBandAndStretchPiecesAreHomes()
    {
        var w = World();
        foreach (var beat in Debris(w).Beats) beat.Next = 1;
        w.Do(new Sky.StretchNow(Content.Stretches.IceBelt.Id)).Run(Content.Stretches.IceBelt.Warning + 400);
        var zones = w.M.Debris.Pieces.Select(p => p.Zone).ToHashSet();
        Assert.Contains(DebrisSpec.Ship.Id, zones);
        Assert.Contains(DebrisSpec.Asteroids.Id, zones);
        Assert.Contains(Content.Stretches.IceBelt.Zone!.Id, zones);
        Assert.All(w.M.Debris.Pieces, p => Assert.Equal(((string?)null, Layers.Home), (p.Layer, w.M.Debris.LayerOf(p))));
    }

    [Fact]
    public void APieceFromBeforeTheLayersReadsHomeAndALayerOutlivesASave()
    {
        var w = Out(100, Aloft(384));
        var old = new Piece { Id = Debris(w).NextId++, Zone = DebrisSpec.Far.Id, Item = "cargoCrate", X = 5000, Y = 5000, Start = 5000, SeenAt = Debris(w).Clock };
        Debris(w).Pieces.Add(old);
        Assert.Equal(Layers.Home, w.M.Debris.LayerOf(old));
        var prize = FarPieces(w).First();
        var again = World().Reload(w.World.Save()).M.Debris;
        Assert.Equal(Layers.Rime, again.LayerOf(again.PieceById(prize.Id)!));
        Assert.Equal(Layers.Home, again.LayerOf(again.PieceById(old.Id)!));
    }

    // Invariants.

    [Property(MaxTest = 1000)]
    public Property TheLayersTileTheAltitudesEveryOneInExactlyOne()
    {
        var lines = Ship.Layers.Skip(1).SelectMany(l => new[] { l.From - 1, l.From, l.From + 1 }).ToArray();
        var altitudes = Gen.OneOf(Gen.Elements(lines), Gen.Choose(-2000, 2000), Gen.Choose(int.MinValue, int.MaxValue));
        return Prop.ForAll(altitudes.ToArbitrary(), altitude =>
        {
            var all = Ship.Layers;
            var holding = all.Where((l, i) => l.From <= altitude && (i == all.Count - 1 || altitude < all[i + 1].From)).ToList();
            return (holding.Count == 1 && holding[0] == Altitudes.LayerAt(Ship, altitude)).Label($"{altitude}: {holding.Count}");
        });
    }

    [Property(MaxTest = 300)]
    public Property AnAltitudesDegreesAreTheSameInEveryColumnAndNeverWarmerAbove()
    {
        var spots = from x in Gen.Choose(-Content.Space.Reach, Content.Space.Reach) from altitude in Gen.Choose(0, 50_000) select (x, altitude);
        return Prop.ForAll(spots.ToArbitrary(), s =>
        {
            int degrees = DegreesAt(s.x, s.altitude);
            return (degrees == Altitudes.DegreesAt(Ship, s.altitude) && DegreesAt(s.x, s.altitude + 1) <= degrees).Label($"{s}: {degrees}");
        });
    }
}
