using Stillwake.Sim.Atmosphere;
using Stillwake.Sim.Chips;
using Stillwake.Sim.Grid;
using Stillwake.Sim.Items;
using Stillwake.Sim.Players;
using Stillwake.Sim.Sky;
using Diet = Stillwake.Content.Diet;
using Foods = Stillwake.Content.Foods;

namespace Stillwake.Sim.Crew;

/// <summary>
/// The sender's hero is at the spot (<c>X</c>, <c>Y</c>), clamped to <c>Space.Reach</c> past the grid: sent when the hero enters
/// another room as its client sees it, and first of all when it wakes, which brings it in with its air full, bare on its peer's
/// first hero; and as its report, at most every <c>Crew.ReportEvery</c> ticks while its body is at another spot than the sim's (0050).
/// </summary>
public sealed record Enter(int X, int Y) : Command;

/// <summary>
/// The sender's peer has left the session: its hero goes, and its colour with it; off the ship, what it carried
/// waits aboard for its seat (0076). The host sends it on the peer's behalf, hearing it go.
/// </summary>
public sealed record Leave : Command;

/// <summary>The sender's hero puts on suit colour <c>Colour</c>, if no other hero wears it, on any surface.</summary>
public sealed record PickColour(int Colour) : Command;

/// <summary>
/// The sender chooses <c>Look</c> for its hero, worn from the pod's next print of it (2026-10-28-looks-are-printed): with a
/// hero or none yet, never refused. Its client sends it before its first <see cref="Enter"/> and whenever its player
/// changes the look.
/// </summary>
public sealed record ChooseLook(Look Look) : Command;

/// <summary>
/// The sender's hero wears skins <c>Ids</c> from now on, in place of every one before (hero-skins): with a hero or none yet,
/// never refused, never checked. Its client sends the ones its player owns on every join and whenever a pick changes.
/// </summary>
public sealed record ChooseSkins(IReadOnlyList<string> Ids) : Command;

/// <summary>The sender's hero starts running (<c>On</c>), or stops: sent when it changes.</summary>
public sealed record Exert(bool On) : Command;

/// <summary>
/// The sender's hero starts thrusting with its jetpack (<c>On</c>), or stops: sent while its client's
/// thrust differs from the sim's, as <see cref="Exert"/> is.
/// </summary>
public sealed record Thrust(bool On) : Command;

/// <summary>The sender's hero breathes a canister it carries, refilling its air; then not again for <c>Crew.CanisterCooldown</c> ticks.</summary>
public sealed record Refill : Command;

/// <summary>
/// The sender's hero eats one <c>Item</c> it carries (satiety): its kcal fill the bar up to <c>Diet.Capacity</c>, the excess slowing
/// the drain for <c>Diet.SurplusTicks</c> ticks a kcal, up to <c>Diet.SurplusMost</c>. A full bar never refuses food.
/// </summary>
public sealed record Eat(string Item) : Command;

/// <summary>
/// The sender's hero passes out of its body's cold or heat (body-temperature): its client keeps the body, from the degrees the sim
/// says it feels, and sends this as it reaches <c>Temperature.ColdDeath</c> or <c>HeatDeath</c>.
/// </summary>
public sealed record Succumb : Command;

/// <summary>
/// Brings the sender's hunt near (tracker-catchers): its meter <c>Short</c> worth short of full, its need drawn if it has none; at 0
/// full, its alarm drawn. A dev command (<c>--catcher</c>), as <c>Release</c> is.
/// </summary>
public sealed record Track(int Short) : Command;

/// <summary>What any module or the client may read of the heroes.</summary>
public interface ICrewQueries
{
    /// <summary>Where heroes are made: the lifepod's hatch, else the map's first S, or cell 0 on a map with neither.</summary>
    int Spawn { get; }
    /// <summary>Whether a hero at <paramref name="at"/> draws the lifepod's air: within <c>Crew.PodReach</c> of it.</summary>
    bool ByPod(Spot at);
    /// <summary>
    /// <paramref name="at"/>'s temperature in degrees (2026-11-14-temperature-in-degrees): <c>Temperature.Room</c> aired; afloat by
    /// the ship its altitude's alone, colder up the layers of space (space-layers), <c>Temperature.Hull</c> down the zone and falling
    /// under it, off the grid too; in a vessel's world space's past its field (body-temperature); on a planet its depth's (<c>Terrain.TemperatureOf</c>); <c>SkyNow.Chill</c> colder under
    /// the <see cref="OpenSky"/>. <c>Temperature.Deep</c> off a grid whose outside is solid, or that has no build zone. What moves a
    /// hero's body, which its client keeps.
    /// </summary>
    int TemperatureAt(Spot at);
    /// <summary>
    /// The id of the layer of space <paramref name="at"/> is in by its altitude (space-layers, <c>Content.SpaceLayers</c>): what
    /// the far field spawns there and the thermometer names; null on a surface without layers (a planet, a vessel).
    /// </summary>
    string? LayerAt(Spot at);
    /// <summary>
    /// The thousandths of its speed a hero walks and runs at <paramref name="at"/>: <c>SkyNow.Pace</c> where the sky's chill
    /// reaches (<see cref="TemperatureAt"/>'s open sky), so a storm slows it out in the open and not under a back wall; whole elsewhere.
    /// </summary>
    int PaceAt(Spot at);
    /// <summary>
    /// Whether the sky reaches <paramref name="at"/>: no back wall there (the grid's answer off it: open space on the ship), and on a
    /// planet in the top band. Night, the stretches and lightning reach only there (night-chills): a back wall or a cave deeper
    /// down shelters.
    /// </summary>
    bool OpenSky(Spot at);
    /// <summary>
    /// The coldest hero <paramref name="peer"/> withstands, in degrees: <c>Temperature.BareLow</c> plus its helmet's and body's
    /// <c>Low</c> (gear-roles), <c>Cape.Warmth</c> lower with the cape on.
    /// </summary>
    int LowOf(int peer);
    /// <summary>
    /// The degrees <paramref name="at"/> is colder than hero <paramref name="peer"/> withstands (<see cref="LowOf"/>), 0 within
    /// it, and 0 with no hero: each draws its body, kept by its client, <c>Temperature.Sway</c> hundredths under <c>Temperature.Normal</c> (body-temperature).
    /// </summary>
    int Felt(int peer, Spot at);
    /// <summary>
    /// The hottest hero <paramref name="peer"/> withstands, in degrees (2026-11-14-heat-limits): <c>Temperature.BareHigh</c> plus its
    /// helmet's and body's <c>High</c> (gear-roles), <c>Cape.Warmth</c> lower with the cape on.
    /// </summary>
    int HighOf(int peer);
    /// <summary>
    /// The degrees <paramref name="at"/> is hotter than hero <paramref name="peer"/> withstands (<see cref="HighOf"/>), 0 within
    /// it, and 0 with no hero: each draws its body, kept by its client, <c>Temperature.Sway</c> hundredths over <c>Temperature.Normal</c>, never felt
    /// with <see cref="Felt"/> at once (body-temperature).
    /// </summary>
    int Heat(int peer, Spot at);
    /// <summary>Why hero <paramref name="peer"/> cannot succumb to its body's cold or heat now (<see cref="Succumb"/>); null when it can.</summary>
    string? SuccumbProblem(int peer);
    /// <summary>Hero <paramref name="id"/>, played by that peer; null while the sim has none (TypeScript's <c>hero</c>).</summary>
    Hero? HeroOf(int id);
    /// <summary>Every hero, in id order: live and read-only, for counting who breathes where.</summary>
    IReadOnlyList<Hero> Heroes { get; }
    /// <summary>
    /// The most air hero <paramref name="peer"/> holds: the sum of its <see cref="PartsOf"/>. Its air is cut to it each tick.
    /// </summary>
    int CapacityOf(int peer);
    /// <summary>
    /// The parts of hero <paramref name="peer"/>'s air in order (air-segments): <c>Crew.Lungs</c>, the chips' air past them
    /// (chip-board), never below <c>Chips.AirFloor</c> in all; filled the first first, spent the last first. Dark lungs hold nothing;
    /// One breath (keystone-socket), one unit whatever they are.
    /// </summary>
    IReadOnlyList<AirPart> PartsOf(int peer);
    /// <summary>Whether hero <paramref name="peer"/> is hungry: awake, its satiety at 0, not creative; its running costs <c>Diet.HungrySprint</c>.</summary>
    bool Hungry(int peer);
    /// <summary>What hero <paramref name="peer"/> is doing as its chips read it (chip-board): running, in vacuum, on a planet, low on air, hungry.</summary>
    Situation SituationOf(int peer);
    /// <summary>What hero <paramref name="peer"/>'s chip board does now, in its <see cref="SituationOf"/>.</summary>
    Totals ChipsOf(int peer);
    /// <summary>
    /// The thousandths of its body's speed hero <paramref name="peer"/> runs and walks at by its chips (chip-board):
    /// <c>1000 + 10 × Run</c>, never below <c>Chips.RunFloor</c>. The client multiplies the body's speed by it.
    /// </summary>
    int RunOf(int peer);
    /// <summary>What hero <paramref name="peer"/>'s tracker bracelet shows of its wanted meter (tracker-catchers); <see cref="Signal.Calm"/> with no hero.</summary>
    Signal SignalOf(int peer);
    /// <summary>Whether hero <paramref name="peer"/>'s wanted meter is full: a catcher hunts it (tracker-catchers).</summary>
    bool Hunted(int peer);
}

/// <summary>How another module may change a hero.</summary>
public interface ICrewOps
{
    /// <summary>
    /// Hero <paramref name="peer"/>'s air pays <paramref name="units"/> at once, as the lava takes it:
    /// a ruin's resonator zapping it (0091). Air run dry starts its last breath, which the rest cuts; nothing in creative mode, nor for a hero out or none.
    /// Counted as a hurt of <paramref name="harm"/> (2026-11-08-hurts-are-shown); under One breath (keystone-socket) it passes the hero out at once.
    /// </summary>
    void Shock(int peer, int units, Harm harm);

    /// <summary>
    /// An enemy's blow of <paramref name="units"/> on hero <paramref name="peer"/>: a creature's ram or pounce, its bolt. A worn
    /// cape spares its share (<c>Cape.Guard</c>); the rest is paid as <see cref="Shock"/> pays (2026-10-27-the-cape-is-worn). A hurt of <paramref name="harm"/>.
    /// </summary>
    void Blow(int peer, int units, Harm harm);

    /// <summary>
    /// Hero <paramref name="peer"/> broke or killed what gave <paramref name="yield"/> (catcher-loot): its wanted meter fills by its worth,
    /// up to its need, the alarm drawn as it fills; nothing in creative mode, nor for a hero out or none.
    /// </summary>
    void Loot(int peer, IReadOnlyList<(string Item, int Count)> yield);

    /// <summary>
    /// Hero <paramref name="peer"/>'s hunt is over (tracker-catchers): its catcher out of time or dead. Its wanted meter empties, to fill
    /// again to a new need; nothing with no hero.
    /// </summary>
    void CallOff(int peer);

    /// <summary>
    /// A <c>Work</c> command of hero <paramref name="peer"/>'s, a building's or a repair's (food-and-the-body): its work rate, hungry
    /// <c>Diet.HungryWork</c>, fed <c>Diet.Work</c>, adds to <c>Worked</c>; the whole ticks it is worth, 0 or 1, come back.
    /// No hero, one out or creative: 1, <c>Worked</c> untouched.
    /// </summary>
    int Works(int peer);
}

/// <summary>
/// Heroes inside the sim: where each one is, as its client says, and how it breathes вЂ” room air in a
/// cell holding it, its own air anywhere else (its lungs and its chips'), passing out when that runs dry
/// (packages/sim/src/modules/crew).
/// </summary>
public sealed partial class CrewModule : Module<CrewState>, ICrewQueries, ICrewOps, ICarries
{
    public override string Id => "crew";

    private readonly IAtmosphereQueries _air;
    private readonly IGridQueries _grid;
    private readonly IItemsQueries _items;
    private readonly IItemsOps _itemsOps;
    private readonly IPlayersQueries _players;
    private readonly IPlayersOps _playersOps;
    private readonly ISkyQueries _sky;
    private readonly IChipsQueries _chips;

    private static readonly IReadOnlyList<(string Item, int Count)> Canister = [(Content.Crew.Canister, 1)];

    public CrewModule(
        IAtmosphereQueries air, IAtmosphereOps atmosphere, IGridQueries grid, IItemsQueries items, IItemsOps itemsOps, IPlayersQueries players,
        IPlayersOps playersOps, ISkyQueries sky, IChipsQueries chips)
    {
        _players = players;
        _playersOps = playersOps;
        _sky = sky;
        _chips = chips;
        _air = air;
        _grid = grid;
        _items = items;
        _itemsOps = itemsOps;
        Handles<Enter>(_ => null, c =>
        {
            var hero = HeroOf(c.From);
            var at = new Spot(c.X, c.Y).Reached(_grid.Width, _grid.Height);
            if (hero != null)
            {
                hero.At = at;
                return;
            }
            hero = new Hero { Id = c.From, At = at };
            Add(hero);
            _playersOps.Dress(c.From);
            _playersOps.Print(c.From);
            _itemsOps.Kit(c.From);
            // Printed full in what it wears and hungry: bare as a peer's first hero, in its kept helmet coming back after Leave.
            hero.Air = CapacityOf(c.From);
        });
        Handles<Leave>(
            c => HeroOf(c.From) == null ? "crew.noHero" : null,
            c =>
            {
                State.Heroes.RemoveAll(h => h.Id == c.From);
                _playersOps.Undress(c.From);
                // Its inventory stays for its seat; a tool it ran or a toy on would drain the belt with no one at it.
                _itemsOps.StopRunning(c.From);
                _itemsOps.StopToys(c.From);
                // Its player comes back aboard, whatever surface it left from: its inventory waits there (0076).
                if (Surfaces.Here != 0) Surfaces.Send(c.From, 0);
            });
        Handles<PickColour>(c => ColourProblem(c.From, c.Colour), c => _playersOps.Wear(c.From, c.Colour));
        Handles<ChooseLook>(_ => null, c => _playersOps.Choose(c.From, c.Look));
        Handles<ChooseSkins>(_ => null, c => _playersOps.Skin(c.From, c.Ids));
        Handles<Exert>(c => HeroOf(c.From) == null ? "crew.noHero" : null, c => HeroOf(c.From)!.Exerting = c.On);
        Handles<Thrust>(ThrustProblem, c => HeroOf(c.From)!.Thrusting = c.On);
        Handles<Refill>(c => RefillProblem(c.From), c =>
        {
            _itemsOps.Take(c.From, Canister);
            var hero = HeroOf(c.From)!;
            hero.Air = Math.Min(CapacityOf(c.From), hero.Air + Content.Crew.CanisterRefill);
            if (!_items.Creative(c.From)) hero.CanisterIn = Content.Crew.CanisterCooldown;
        });
        Handles<Eat>(c => EatProblem(c.From, c.Item), c =>
        {
            _itemsOps.Take(c.From, [(c.Item, 1)]);
            var hero = HeroOf(c.From)!;
            int kcal = Foods.Of(c.Item)!.Kcal, room = Diet.Capacity - hero.Satiety;
            // What a full bar cannot hold slows the drain instead: nothing eaten is wasted outright.
            hero.Satiety += Math.Min(kcal, room);
            hero.Surplus = Math.Min(Diet.SurplusMost, hero.Surplus + Math.Max(0, kcal - room) * Diet.SurplusTicks);
            // A fruit eaten raw draws the rolls its crushing would: its seed back now and then (fruit-not-biomass).
            if (Content.Items.Get(c.Item).Byproducts is { } kept && Loots.Roll(kept, Random) is { Count: > 0 } back)
                _itemsOps.GiveOrDrop(c.From, back, hero.At);
        });
        Handles<Succumb>(c => SuccumbProblem(c.From), c => PassOut(HeroOf(c.From)!));
        Handles<Track>(c => HeroOf(c.From) == null ? "crew.noHero" : null, c => Track(HeroOf(c.From)!, c.Short));
        // After atmosphere in the simulation phase, so a breath reads this tick's air.
        System(Phase.Simulation, () =>
        {
            State.Clock += 1;
            bool breath = State.Clock % Content.Crew.BreathEvery == 0;
            foreach (var hero in State.Heroes)
            {
                if (hero.CanisterIn > 0) hero.CanisterIn -= 1;
                if (hero.Out > 0)
                {
                    // A thrust, a run or a toy sent before passing out lands on a hero already out: it thrusts and runs nothing.
                    hero.Thrusting = false;
                    _itemsOps.StopRunning(hero.Id);
                    _itemsOps.StopToys(hero.Id);
                    hero.Out -= 1;
                    if (hero.Out == 0)
                    {
                        hero.At = _grid.SpotOf(State.Spawn);
                        _playersOps.Print(hero.Id);
                        // Printed again in what it died in, hungry: the suit is gear (2026-10-27-suits-are-worn).
                        (hero.Air, hero.Shape) = (CapacityOf(hero.Id), null);
                        // Off the ship a hero wakes aboard, at the pod; its body stays where it fell (0076).
                        if (Surfaces.Here != 0) Surfaces.Send(hero.Id, 0);
                    }
                    continue;
                }
                Digest(hero);
                // Each part keeps what it held: one gone or shrunk, as the chips' air going dark, takes its air with it; one new
                // comes empty (air-segments).
                var parts = PartsOf(hero.Id);
                if (hero.Shape is not { } was || !Same(was, parts))
                {
                    if (hero.Shape != null) hero.Air = Kept(hero.Air, hero.Shape, parts);
                    hero.Shape = [.. parts];
                }
                int capacity = CapacityOf(hero.Id);
                hero.Air = Math.Min(hero.Air, capacity);
                Thrusts(hero);
                // The alarm runs out whatever the hero does, creative or not.
                if (breath && hero.Coming > 0) hero.Coming -= 1;
                if (breath) Drain(hero);
                if (_items.Creative(hero.Id))
                {
                    // A creative peer's air is endless, and its hero takes no room's air.
                    hero.Air = capacity;
                    hero.Gasp = 0;
                    continue;
                }
                // One breath (keystone-socket): air held whole, so no breath, thrust or sprint takes it and no room gives it, lungs or
                // none; a last breath ends. The lava's burn is a hurt, and a hurt passes the hero out.
                if (OneBreath(hero.Id))
                {
                    (hero.Air, hero.Gasp) = (capacity, 0);
                    if (breath && Burns(hero.At))
                    {
                        Hurt(hero, Harm.Burn);
                        PassOut(hero);
                    }
                    continue;
                }
                // Dark lungs (chip-board): no breath, the room's or the pod's, ends the last breath; run down, the hero passes out.
                if (!_chips.On(hero.Id, Content.Organ.Lungs))
                {
                    hero.Air = 0;
                    if (hero.Gasp == 0) hero.Gasp = Content.Crew.LastBreath;
                    else if (--hero.Gasp == 0) PassOut(hero);
                    continue;
                }
                // The last breath (2026-11-05-the-last-breath): any air back ends it; run down, the hero passes out.
                if (hero.Air > 0) hero.Gasp = 0;
                else if (hero.Gasp > 0 && --hero.Gasp == 0)
                {
                    PassOut(hero);
                    continue;
                }
                if (!breath) continue;
                // The pod's air first, for the breath and the suit alike; then one draw from the room for
                // what is left of both, the room's refill as before. What the air falls short of the breath the
                // hero's own air pays, and the cold after that, its own air alone.
                // A breath costs a share of a unit (food-and-the-body), paid whole as the shares add up.
                int owed = hero.Owed + BreathCost(hero);
                int breathes = owed / 1000;
                int lack = capacity - hero.Air;
                int pod = ByPod(hero.At) ? Math.Min(Content.Crew.PodRefill, breathes + lack) : 0;
                int want = Math.Min(breathes + Math.Min(FillOf(capacity), lack), breathes + lack - pod);
                // Off the grid there is no room air to draw: only a cell holds it.
                int? cell = _grid.CellOf(hero.At);
                int taken = want > 0 && cell is int c ? atmosphere.Breathe(c, want) : 0;
                int net = pod + taken - breathes;
                // Whether air made the breath, so a hero with none of its own breathes on: room air, the pod's, a regen chip.
                bool covered = net >= 0;
                // Thin air (0076): what the air falls short of the breath, paid one breath in ThinAir.
                bool beat = Rules.ThinAir is not int every || State.Clock / Content.Crew.BreathEvery % every == 0;
                if (net < 0 && !beat) net = 0;
                // Off the beat a breath owes only where air made it: in vacuum the shares move on the beat alone, or they would pile
                // up off it and every beat would pay whole.
                if (beat || covered && (cell is int aired && _air.AiredAt(aired) || ByPod(hero.At))) hero.Owed = owed % 1000;
                // Regen chips give back what the breath took, up to their sum, paid from the belt after any tool's draw; never the
                // grit (chip-board, once the regen suit's).
                if (net < 0 && ChipsOf(hero.Id).Regen is > 0 and var regen)
                {
                    int made = Math.Min(regen, -net);
                    if (_itemsOps.Drain(hero.Id, made * Content.Chips.RegenCost * Content.Charge.Scale)) net += made;
                    covered = net >= 0;
                }
                // A storm's grit grinds out the suit's own air, thin air or not; the cold and the heat move the body, not the air
                // (body-temperature).
                int cold = GritAt(hero.At);
                int burn = Burns(hero.At) ? Content.Lava.Burn : 0;
                if (burn > 0) Hurt(hero, Harm.Burn);
                int left = hero.Air + net - cold;
                hero.Air = Math.Max(0, left - burn);
                if (hero.Air > 0)
                {
                    hero.Gasp = 0;
                    continue;
                }
                // With no air of its own, a breath air made ends the last breath where no grit grinds; one short of it, or the
                // grit, starts it; the lava past what the air held cuts it.
                if (covered && cold == 0 && burn == 0) hero.Gasp = 0;
                else if (net < 0 || cold > 0 || burn > 0) Gasps(hero, burn - Math.Max(0, left));
            }
        });
    }

    /// <summary>
    /// A hero with no air left takes <paramref name="hit"/> units of a hit past it (2026-11-05-the-last-breath): its last
    /// breath starts if it has not, and loses <c>Crew.LastBreathPerUnit</c> ticks a unit, passing it out once spent.
    /// </summary>
    private void Gasps(Hero hero, int hit)
    {
        if (hero.Gasp == 0) hero.Gasp = Content.Crew.LastBreath;
        hero.Gasp = Math.Max(0, hero.Gasp - Math.Max(0, hit) * Content.Crew.LastBreathPerUnit);
        if (hero.Gasp == 0) PassOut(hero);
    }

    /// <summary>
    /// An awake hero's satiety drains a tick (satiety): held full in creative, else 1 kcal on each <see cref="IntervalOf"/>-th tick
    /// of the clock while it has any; its surplus counts down whatever the bar holds.
    /// </summary>
    private void Digest(Hero hero)
    {
        if (_items.Creative(hero.Id)) hero.Satiety = Diet.Capacity;
        else if (hero.Satiety > 0 && State.Clock % IntervalOf(hero) == 0) hero.Satiety -= 1;
        if (hero.Surplus > 0) hero.Surplus -= 1;
    }

    /// <summary>
    /// Ticks per kcal <paramref name="hero"/>'s satiety loses: <c>Diet.DrainEvery</c>, <c>Diet.SlowEvery</c> while a surplus lasts;
    /// shortened by its chips' hunger share, <c>interval × 100 / (100 + Hunger)</c> rounded down, never below
    /// <c>Diet.ShortestDrain</c>, a negative share counting as none (chip-board). A share changing mid-interval makes one lumpy step.
    /// </summary>
    private int IntervalOf(Hero hero)
    {
        int interval = hero.Surplus > 0 ? Diet.SlowEvery : Diet.DrainEvery;
        int hunger = Math.Max(0, ChipsOf(hero.Id).Hunger);
        return Math.Max(Diet.ShortestDrain, interval * 100 / (100 + hunger));
    }

    /// <summary>A hurt taken, counted with its kind, for the client to show (2026-11-08-hurts-are-shown).</summary>
    private static void Hurt(Hero hero, Harm harm)
    {
        hero.Hurts += 1;
        hero.Hurt = harm;
    }

    /// <summary>Passing out is death (0061): what it carried stays where it fell, on the grid or floating off it (open-space).</summary>
    private void PassOut(Hero hero)
    {
        // Out of the cold with air left, it holds none while out: a part swapped then never holds more than it may.
        (hero.Air, hero.Gasp) = (0, 0);
        hero.Out = Content.Crew.PassOut;
        // The pod prints a new person: what the body ate and was waiting on goes with it.
        hero.CanisterIn = 0;
        (hero.Satiety, hero.Surplus) = (0, 0);
        hero.Owed = 0;
        hero.Worked = 0;
        CallOff(hero);
        hero.Exerting = false;
        hero.Thrusting = false;
        _itemsOps.StopRunning(hero.Id);
        _itemsOps.StopToys(hero.Id);
        _itemsOps.LeaveBody(hero.Id, hero.At);
    }

    public void Shock(int peer, int units, Harm harm)
    {
        if (HeroOf(peer) is not { Out: 0 } hero || _items.Creative(peer) || units <= 0) return;
        Hurt(hero, harm);
        // One breath (keystone-socket): any hurt passes the hero out at once, with no last breath.
        if (OneBreath(peer))
        {
            PassOut(hero);
            return;
        }
        // The air pays what it holds; the last breath, what it falls short by.
        int beyond = units - hero.Air;
        hero.Air = Math.Max(0, hero.Air - units);
        if (hero.Air == 0) Gasps(hero, beyond);
    }

    public void Blow(int peer, int units, Harm harm)
    {
        if (HeroOf(peer) is not { Out: 0 } hero || _items.Creative(peer) || units <= 0) return;
        Shock(peer, Soften(hero, units, Content.Cape.Guard), harm);
    }

    /// <summary>
    /// What is left of <paramref name="units"/> once <paramref name="hero"/>'s cape has spared its <paramref name="share"/> of
    /// them, in thousandths: spared units rounded down, the rest of one kept in <see cref="Hero.Spared"/> for the next. All of
    /// them without a cape, the remainder untouched (2026-10-27-the-cape-is-worn).
    /// </summary>
    private int Soften(Hero hero, int units, int share)
    {
        if (units <= 0 || !_items.Equipped(hero.Id, Content.Cape.Item)) return units;
        int thousandths = units * share + hero.Spared;
        hero.Spared = thousandths % 1000;
        return units - thousandths / 1000;
    }

    /// <summary>
    /// A conscious hero thrusting pays its air a unit every <c>Jetpack.TicksPerUnit</c> ticks of thrust,
    /// the ticks short of a unit kept for the next burst; never below nothing. One that no longer wears a
    /// jetpack, or stands where nothing floats, stops thrusting.
    /// </summary>
    private void Thrusts(Hero hero)
    {
        if (!hero.Thrusting) return;
        // Under gravity everywhere the jetpack, an air-thrust suit for space, lifts nothing and vents nothing (0076).
        if (!Rules.Floats || !_items.Equipped(hero.Id, Content.Jetpack.Item))
        {
            hero.Thrusting = false;
            return;
        }
        hero.ThrustTicks += 1;
        if (hero.ThrustTicks < Content.Jetpack.TicksPerUnit) return;
        hero.ThrustTicks = 0;
        hero.Air = Math.Max(0, hero.Air - 1);
    }

    private string? ThrustProblem(Thrust c)
    {
        if (HeroOf(c.From) == null) return "crew.noHero";
        return c.On && !_items.Equipped(c.From, Content.Jetpack.Item) ? "crew.noJetpack" : null;
    }

    /// <summary>
    /// Why hero <paramref name="peer"/> could not breathe a canister now: none or passed out, its lungs dark (not creative, not One
    /// breath), its air already full (One breath's always is), the last
    /// canister too recent (<c>crew.canisterCooling</c>), or no canister carried (<c>items.notEnough</c>); creative mode
    /// skips the last two. Null when it could.
    /// </summary>
    public string? RefillProblem(int peer)
    {
        var hero = HeroOf(peer);
        if (hero is null or { Out: > 0 }) return "crew.noHero";
        if (!_chips.On(peer, Content.Organ.Lungs) && !_items.Creative(peer) && !OneBreath(peer)) return "crew.noLungs";
        if (hero.Air >= CapacityOf(peer)) return "crew.suitFull";
        if (hero.CanisterIn > 0 && !_items.Creative(peer)) return "crew.canisterCooling";
        return _items.ShortOf(peer, Canister);
    }

    /// <summary>
    /// Why hero <paramref name="peer"/> could not eat a <paramref name="item"/> now: none or passed out, not a food, its stomach dark, or none carried
    /// (never in creative). Null when it could: a full bar never refuses.
    /// </summary>
    public string? EatProblem(int peer, string item)
    {
        if (HeroOf(peer) is not { Out: 0 }) return "crew.noHero";
        if (Foods.Of(item) is null) return "crew.notFood";
        if (!_chips.On(peer, Content.Organ.Stomach)) return "crew.noStomach";
        return _items.ShortOf(peer, [(item, 1)]);
    }

    /// <summary>Why hero <paramref name="peer"/> could not pass out of its body's cold or heat: none, out or creative (<c>crew.noHero</c>). Null when it could.</summary>
    // A creative hero never freezes: its client keeps its body well, so one sent anyway is a stale one.
    public string? SuccumbProblem(int peer) => HeroOf(peer) is not { Out: 0 } || _items.Creative(peer) ? "crew.noHero" : null;

    /// <summary>The map's first lifepod makes heroes at its hatch; a map without one wakes them at its first S.</summary>
    protected override CrewState Init(Layout layout)
    {
        var pods = layout.Machines().Where(m => Content.Machines.Get(m.Kind) is { Fixed: true } spec && spec.Is(Content.MachineTrait.AirSource)).Select(m => m.Cell).ToList();
        if (pods.Count == 0) return new() { Spawn = layout.CellsOf('S').DefaultIfEmpty(0).First() };
        var (x, y) = Content.Crew.PodHatch;
        return new() { Pod = pods[0], Spawn = pods[0] + y * layout.Width + x };
    }

    /// <summary>Whether <paramref name="at"/> is within <c>Crew.PodReach</c> cells of every side of the pod, either way.</summary>
    public bool ByPod(Spot at)
    {
        if (State.Pod is not int pod || _grid.MachineAt(pod) is not { } machine) return false;
        var spec = Content.Machines.Get(machine.Kind);
        var (left, top) = _grid.SpotOf(pod);
        int dx = Math.Max(0, Math.Max(left - at.X, at.X - (left + spec.Width - 1)));
        int dy = Math.Max(0, Math.Max(top - at.Y, at.Y - (top + spec.Height - 1)));
        return Math.Max(dx, dy) <= Content.Crew.PodReach;
    }

    /// <summary>
    /// Whether a hero reported at <paramref name="at"/> touches lava: a wall of it there or up to <c>Lava.Reach</c> rows under
    /// it, where the feet of a hero standing on it are. Off the grid nothing burns.
    /// </summary>
    public bool Burns(Spot at)
    {
        if (_grid.CellOf(at) is not int cell) return false;
        int width = _grid.Width, size = width * _grid.Height;
        for (int under = cell, i = 0; i <= Content.Lava.Reach && under < size; i++, under += width)
            if (_grid.WallAt(under) is { Hurts: true }) return true;
        return false;
    }

    public int TemperatureAt(Spot at)
    {
        int? cell = _grid.CellOf(at);
        // Off a grid whose outside is solid, a planet's or a vessel's, or one with no build zone to measure from: the deep, as ever.
        if (cell is null && (_grid.Solid(at) || NoZone)) return Content.Temperature.Deep;
        if (cell is int aired && _air.AiredAt(aired)) return Content.Temperature.Room;
        int degrees = Rules is Content.PlanetType planet ? Terrain.TemperatureOf(planet, at.Y) : Rules.Floats ? Afloat(at) : Rules.Temperatures[0];
        return OpenSky(at) ? degrees - _sky.Now.Chill : degrees;
    }

    public string? LayerAt(Spot at) => Rules.Layers is { } layers ? Altitudes.LayerAt(layers, _grid.AltitudeOf(at)).Id : null;

    public int PaceAt(Spot at) => Aired(at) || !OpenSky(at) ? 1000 : _sky.Now.Pace;

    /// <summary>Units of a hero's own air a breath the running storm's grit grinds out at <paramref name="at"/>: under the open sky, unaired; 0 elsewhere.</summary>
    public int GritAt(Spot at) => Aired(at) || !OpenSky(at) ? 0 : _sky.Now.Grit;

    public bool OpenSky(Spot at) =>
        _grid.BackAt(at) == null && (Rules is not Content.PlanetType deep || Terrain.BandOf(deep, at.Y) == 0);

    /// <summary>Whether <paramref name="at"/> is a cell holding room air; never off the grid.</summary>
    private bool Aired(Spot at) => _grid.CellOf(at) is int cell && _air.AiredAt(cell);

    /// <summary>Whether the grid has no build zone of its own: a test map's, its zone the whole grid.</summary>
    private bool NoZone => _grid.Zone == new Box(0, 0, _grid.Width - 1, _grid.Height - 1);

    /// <summary>
    /// An airless spot's degrees afloat. On a kind with layers (the ship's, space-layers) by its altitude alone, any column: by the
    /// layers from the zone's top up, <c>Temperature.Hull</c> down to the zone's bottom, and under it the field's fall by depth.
    /// Elsewhere (a vessel's) <c>Temperature.Hull</c> in the zone, falling straight to the kind's own (space's,
    /// <c>Temperature.Space</c>) at the field's line, <c>Field.Margin</c> cells out by the farther axis; past it on to
    /// <c>Temperature.Deep</c> <c>Field.Deep</c> cells further, by the deeper axis's share of the way there (body-temperature), on the
    /// grid or off it. Rounded toward the warmer.
    /// </summary>
    private int Afloat(Spot at)
    {
        var zone = _grid.Zone;
        int far = Rules.Temperatures[0], near = Content.Temperature.Hull, margin = Content.Field.Margin;
        var deep = Content.Field.Deep;
        if (Rules.Layers is { } layers)
        {
            int altitude = _grid.AltitudeOf(at);
            if (altitude >= 0) return Altitudes.DegreesAt(layers, altitude);
            int under = at.Y - zone.Bottom;
            if (under <= margin) return near + (far - near) * Math.Max(0, under) / margin;
            return far + (Content.Temperature.Deep - far) * Share(under - margin, deep.Y) / 1000;
        }
        int beyond = Math.Max(Math.Max(zone.Left - at.X, at.X - zone.Right), Math.Max(zone.Top - at.Y, at.Y - zone.Bottom));
        if (beyond <= margin) return near + (far - near) * Math.Max(0, beyond) / margin;
        int left = zone.Left - margin, right = zone.Right + margin, top = zone.Top - margin, bottom = zone.Bottom + margin;
        int share = Math.Max(Math.Max(Share(left - at.X, deep.X), Share(at.X - right, deep.X)),
            Math.Max(Share(top - at.Y, deep.Y), Share(at.Y - bottom, deep.Y)));
        return far + (Content.Temperature.Deep - far) * share / 1000;
    }

    /// <summary><paramref name="beyond"/> cells past the field's line of the <paramref name="span"/> from it to the deep, in thousandths, rounded down; none inside.</summary>
    private static int Share(int beyond, int span) => beyond <= 0 || span <= 0 ? 0 : (int)Math.Min(1000, (long)beyond * 1000 / span);

    public int LowOf(int peer) => Caped(peer, Content.Temperature.BareLow + (Worn(peer, Content.Helmet.Slot)?.Low ?? 0) + (Worn(peer, Content.Suit.Slot)?.Low ?? 0));

    public int HighOf(int peer) => Caped(peer, Content.Temperature.BareHigh + (Worn(peer, Content.Helmet.Slot)?.High ?? 0) + (Worn(peer, Content.Suit.Slot)?.High ?? 0));

    /// <summary>The item hero <paramref name="peer"/> wears in the <paramref name="slot"/>, its helmet or suit; null bare.</summary>
    private Content.ItemSpec? Worn(int peer, string slot) => _items.WornIn(peer, slot) is { } item ? Content.Items.Get(item) : null;

    /// <summary>A limit with the cape's warmth taken off it, cold's or heat's alike (2026-11-14-heat-limits).</summary>
    private int Caped(int peer, int limit) => _items.Equipped(peer, Content.Cape.Item) ? limit - Content.Cape.Warmth : limit;

    public int Felt(int peer, Spot at) => HeroOf(peer) == null ? 0 : Math.Max(0, LowOf(peer) - TemperatureAt(at));

    public int Heat(int peer, Spot at) => HeroOf(peer) == null ? 0 : Math.Max(0, TemperatureAt(at) - HighOf(peer));

    private string? ColourProblem(int peer, int colour)
    {
        if (HeroOf(peer) == null) return "crew.noHero";
        if (colour < 0 || colour >= Content.Crew.Colours) return "crew.noSuchColour";
        // Worn by a hero on any surface: they may meet.
        foreach (var w in _players.Worn)
            if (w.Peer != peer && w.Colour == colour) return "crew.colourTaken";
        return null;
    }

    public void Loot(int peer, IReadOnlyList<(string Item, int Count)> yield)
    {
        if (HeroOf(peer) is not { Out: 0 } hero) return;
        long worth = 0;
        foreach (var (item, count) in yield) worth += (long)Content.Market.WorthOf(item) * count;
        if (worth <= 0) return;
        // No catcher hunts a hero in creative mode.
        if (!_items.Creative(peer)) Fill(hero, worth);
    }

    /// <summary>
    /// A breath of <paramref name="hero"/> in the starting belt (catchers-space), where things float: its meter, not full, loses
    /// <c>Wanted.Drain</c>, never below none. Out of the belt, or full with its catcher coming, nothing.
    /// </summary>
    private void Drain(Hero hero)
    {
        if (!Rules.Floats || hero.Wanted == 0 || hero.Wanted >= hero.Need || !InBelt(hero.At)) return;
        hero.Wanted = Math.Max(0, hero.Wanted - Content.Wanted.Drain);
    }

    /// <summary>Whether <paramref name="at"/> lies in <c>Wanted.Belt</c> round the middle of the build zone, on a grid of any size.</summary>
    private bool InBelt(Spot at)
    {
        var zone = _grid.Zone;
        return Math.Abs(at.X - (zone.Left + zone.Right + 1) / 2) <= Content.Wanted.Belt.X && Math.Abs(at.Y - (zone.Top + zone.Bottom + 1) / 2) <= Content.Wanted.Belt.Y;
    }

    /// <summary>Fills <paramref name="hero"/>'s meter by <paramref name="worth"/>, never past its need, drawn first; filled now, its alarm drawn.</summary>
    private void Fill(Hero hero, long worth)
    {
        Draw(hero);
        if (hero.Wanted >= hero.Need) return;
        hero.Wanted = (int)Math.Min(hero.Need, hero.Wanted + worth);
        if (hero.Wanted == hero.Need)
            hero.Coming = Content.Wanted.ComingLeast + (int)Random.Below(Content.Wanted.ComingMost - Content.Wanted.ComingLeast + 1);
    }

    private void Track(Hero hero, int @short)
    {
        Draw(hero);
        if (hero.Wanted >= hero.Need) return;
        hero.Wanted = Math.Max(0, hero.Need - Math.Max(@short, 1));
        // Filled as loot fills it: its alarm drawn.
        if (@short <= 0) Fill(hero, 1);
    }

    /// <summary>A need drawn for <paramref name="hero"/> if it has none: how much activity its next hunt takes.</summary>
    private void Draw(Hero hero)
    {
        if (hero.Need == 0) hero.Need = Content.Wanted.NeedLeast + (int)Random.Below(Content.Wanted.NeedMost - Content.Wanted.NeedLeast + 1);
    }

    public void CallOff(int peer)
    {
        if (HeroOf(peer) is { } hero) CallOff(hero);
    }

    public int Works(int peer)
    {
        if (HeroOf(peer) is not { Out: 0 } hero || _items.Creative(peer)) return 1;
        int worked = hero.Worked + (hero.Satiety == 0 ? Diet.HungryWork : Diet.Work);
        hero.Worked = worked % 1000;
        return worked / 1000;
    }

    /// <summary>Empties <paramref name="hero"/>'s wanted meter, its need drawn again once it fills.</summary>
    private static void CallOff(Hero hero)
    {
        hero.Wanted = 0;
        hero.Need = 0;
        hero.Coming = 0;
    }

    public Signal SignalOf(int peer) => HeroOf(peer) switch
    {
        { Need: > 0, Coming: > 0 } hero when hero.Wanted >= hero.Need => Signal.Coming,
        { Need: > 0 } hero when hero.Wanted >= hero.Need => Signal.Hunted,
        _ => Signal.Calm,
    };

    public bool Hunted(int peer) => SignalOf(peer) == Signal.Hunted;

    // Queries.

    public int Spawn => State.Spawn;
    public Hero? HeroOf(int id) => State.Heroes.Find(h => h.Id == id);
    public IReadOnlyList<Hero> Heroes => State.Heroes;

    public int CapacityOf(int peer)
    {
        int capacity = 0;
        foreach (var part in PartsOf(peer)) capacity += part.Size;
        return capacity;
    }

    public IReadOnlyList<AirPart> PartsOf(int peer)
    {
        // One breath (keystone-socket): one unit, whatever the lungs and the chips.
        if (OneBreath(peer)) return [new(AirPart.Lungs, Content.Keystones.OneBreathAir)];
        // Dark lungs hold nothing; creative mode breathes on whatever is dark (chip-board).
        if (!_chips.On(peer, Content.Organ.Lungs) && !_items.Creative(peer)) return [new(AirPart.Lungs, 0)];
        int capacity = Math.Max(Content.Chips.AirFloor, Content.Crew.Lungs + ChipsOf(peer).Air);
        int lungs = Math.Min(Content.Crew.Lungs, capacity);
        return capacity > lungs ? [new(AirPart.Lungs, lungs), new(AirPart.Chips, capacity - lungs)] : [new(AirPart.Lungs, lungs)];
    }

    /// <summary>What an aired room gives a hero's air of <paramref name="capacity"/> units a breath: full from empty in <c>Crew.FillBreaths</c>, rounded up.</summary>
    public static int FillOf(int capacity) => (capacity + Content.Crew.FillBreaths - 1) / Content.Crew.FillBreaths;

    private static bool Same(List<AirPart> was, IReadOnlyList<AirPart> now)
    {
        if (was.Count != now.Count) return false;
        for (int i = 0; i < was.Count; i++)
            if (was[i].Key != now[i].Key || was[i].Size != now[i].Size) return false;
        return true;
    }

    /// <summary>
    /// <paramref name="air"/> laid in the parts it <paramref name="was"/> in, the first filled first, each part's kept as far as
    /// the part is still there <paramref name="now"/>, at its size now: a part gone takes what it held.
    /// </summary>
    private static int Kept(int air, List<AirPart> was, IReadOnlyList<AirPart> now)
    {
        int left = air, kept = 0;
        foreach (var part in was)
        {
            int held = Math.Min(left, part.Size);
            left -= held;
            int size = 0;
            foreach (var p in now)
                if (p.Key == part.Key) size = p.Size;
            kept += Math.Min(held, size);
        }
        return kept;
    }

    public bool Hungry(int peer) => HeroOf(peer) is { Out: 0, Satiety: 0 } && !_items.Creative(peer);

    public Situation SituationOf(int peer)
    {
        if (HeroOf(peer) is not { } hero) return default;
        // Off the grid nothing is aired: it is vacuum. Under One breath air is never low: its one unit is all there is.
        bool low = hero.Air < Content.Chips.LowAir && !OneBreath(peer);
        return new(hero.Exerting, _grid.CellOf(hero.At) is not int cell || !_air.AiredAt(cell), Rules is Content.PlanetType, low, Hungry(peer));
    }

    /// <summary>Whether hero <paramref name="peer"/> has One breath seated (keystone-socket): air held at one unit, any hurt passing it out.</summary>
    private bool OneBreath(int peer) => _chips.KeystoneOf(peer) == Content.Chips.OneBreath;

    public Totals ChipsOf(int peer) => _chips.TotalsOf(peer, SituationOf(peer));

    public int RunOf(int peer) => Math.Max(Content.Chips.RunFloor, 1000 + 10 * ChipsOf(peer).Run);

    /// <summary>Thousandths of a unit a breath costs <paramref name="hero"/>: at rest or running, dearer running hungry.</summary>
    private static int BreathCost(Hero hero) => !hero.Exerting ? Diet.Rest : hero.Satiety == 0 ? Diet.HungrySprint : Diet.Sprint;

    // Carried between surfaces (0076).

    /// <summary>The hero of <paramref name="peer"/>, gone from this surface; null when it has none here.</summary>
    public object? Depart(int peer)
    {
        var hero = HeroOf(peer);
        if (hero != null)
        {
            State.Heroes.Remove(hero);
            // A hunt ends with the surface it was on: launching home is an escape (tracker-catchers).
            CallOff(hero);
        }
        return hero;
    }

    /// <summary>
    /// Takes the hero <paramref name="carried"/> as it left, air, breath and thrust, at <paramref name="at"/> (clamped to <c>Space.Reach</c>) or the
    /// spawn. A peer with no hero brings none: its client sends <see cref="Enter"/> as anywhere.
    /// </summary>
    public void Arrive(int peer, object? carried, Spot? at)
    {
        if (carried is not Hero hero) return;
        // A seat's hero is on one surface only: one here already is our bug.
        if (HeroOf(peer) != null) throw new InvalidOperationException($"crew: peer {peer} arrives where its hero is already");
        hero.At = at is { } spot ? spot.Reached(_grid.Width, _grid.Height) : _grid.SpotOf(State.Spawn);
        Add(hero);
    }

    private void Add(Hero hero)
    {
        State.Heroes.Add(hero);
        State.Heroes.Sort((a, b) => a.Id.CompareTo(b.Id));
    }
}
