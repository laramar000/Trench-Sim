using System.Collections.Immutable;
using System.Globalization;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;

namespace Sim;

// Random battlefields, generator version 2 ("Random battlefield" on the web page): a map from a seed for every scenario
// this build plays, in one of several layout styles. Version 1 (MapGenerator) stays as it was, so its ids still make the
// same maps. Version 3 (MapTrenches.cs) shares everything here but the trenches; a change that moves any version 2 or 3
// map must come with a new version.
//
// How a map is made, always from the seed alone (MapRandom, whole half inches, integer sums):
//   1. The scenario's own pieces and places first (Objectives, towers, pits, wagons, Bunkers, the defender's trenches,
//      Reliquary points), each varied only as far as the scenario allows.
//   2. The style's pieces round them. Every piece is laid down twice, once for each side: turned half round the middle of
//      the battlefield, or mirrored across it (one or the other for the whole map), so both sides face the same ground.
//      Only trenches stand in a deployment zone.
//   3. Walls or sandbags across any straight lane from zone to zone that nothing stands in.
//   4. The checks (Fits): no open lane, not too many clear lines of sight between the zones, a big base can get everywhere
//      on the ground, and the rules' own set-up checks (MapLayout.Check). A try that fails is thrown away and the next,
//      from the same seed, is made; after some tries the next style is used, so the number of tries is fixed too.
public static partial class MapBattlefields
{
    public const string TrenchLines = "Trench lines";
    public const string Village = "Ruined village";
    public const string NoMansLand = "Shelled ground";
    public const string Ruins = "City ruins";
    public const string Fortress = "Redoubt";
    public const string Graveyard = "Graveyard";
    public const string Works = "Shattered works";

    public static readonly ImmutableArray<string> Styles = [TrenchLines, Village, NoMansLand, Ruins, Fortress, Graveyard, Works];

    // Claim No Man's Land with climbable towers whatever the style (the "-towers" matches).
    public const string ClaimWithTowers = ClaimNoMansLand.ScenarioId + "-towers";

    public static readonly ImmutableArray<string> Kinds =
    [
        ClaimNoMansLand.ScenarioId, ClaimWithTowers, TrenchWarfare.ScenarioId, FieldsOfGlory.ScenarioId, GreatWar.ScenarioId, HighGround.ScenarioId,
        SupplyRaid.ScenarioId, RelicHunt.ScenarioId, FromBelow.ScenarioId, ArmouredTrain.ScenarioId, DragonHunt.ScenarioId, HuntForHeroes.ScenarioId, DontBreathe.ScenarioId,
    ];

    // The largest base a map is checked for: 60 mm across is 1.181" in radius.
    public static readonly Length DesignBaseRadius = Length.FromThousandths(1250);

    // Tries before the next style, and in all.
    private const int TriesEach = 40;
    private const int Tries = 40 * 14;

    // At most this many in a hundred of the lines between the two zones' front edges are clear of walls, towers and smoke.
    public const int MostOpenLines = 60;

    // The share of the ground between the zones that the pieces cover, in hundredths.
    private const int LeastGround = 14;
    private const int MostGround = 48;

    public static MapDefinition Generate(string kind, string id, int seed, int version)
    {
        if (version > 2)
        {
            return GenerateDug(kind, id, seed);
        }
        // The seed's own numbers choose the style and which way the sides match, so they stay the same from try to try.
        var fate = new MapRandom(0x7472656E63686573UL ^ ((ulong)(uint)seed << 32) ^ Salt(kind));
        var style = fate.Below(Styles.Length);
        var salt = fate.Next();
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            var name = Styles[(style + attempt / TriesEach) % Styles.Length];
            var field = new Field(kind, name, new MapRandom(salt + (ulong)attempt * 0x9E3779B97F4A7C15UL));
            if (field.Build() && field.Fits() && field.Map(id, $"{name} {seed.ToString(CultureInfo.InvariantCulture)}") is { } map)
            {
                return map;
            }
        }
        throw new InvalidOperationException($"The generator made no valid map for '{id}' in {Tries} tries.");
    }

    private static ulong Salt(string text) => text.Aggregate(0xCBF29CE484222325UL, (h, c) => (h ^ c) * 0x100000001B3UL);

    // What a piece is, for the generator: a class of terrain.
    private enum Sort
    {
        Wall,       // blocks sight and movement
        Cover,      // sandbags, wrecks, headstones: cover, crossed freely
        Ruin,       // a ruined building: cover, crossed freely, marked as a ruin
        Rough,      // difficult ground: craters, rubble, wire
        Hollow,     // open low ground (a shell hole that is an Objective)
        Trench,
        Tower,
        Smoke,
        Step,       // a fire step: a trench piece with a higher floor (version 3)
        Parapet,    // a low lip of sandbags along a trench's edge (version 3)
    }

    // A rectangle in half inches.
    private readonly record struct Box(int X1, int Y1, int X2, int Y2)
    {
        public int Width => X2 - X1;
        public int Height => Y2 - Y1;
        public Rect Rect => new(new Point2(H(X1), H(Y1)), new Point2(H(X2), H(Y2)));
        public Box Move(int x, int y) => new(X1 + x, Y1 + y, X2 + x, Y2 + y);
        public Box Turned => new(Y1, X1, Y2, X2);
        public bool Meets(Box b) => X1 < b.X2 && b.X1 < X2 && Y1 < b.Y2 && b.Y1 < Y2;
    }

    // One piece: its rectangles, and for a tower its height in half inches and whether its ladders stand west and east.
    private sealed record Piece(string Name, Sort Sort, ImmutableArray<Box> Boxes)
    {
        public int Tall { get; init; }
        public bool LaddersWestEast { get; init; } = true;
        public string? Id { get; init; }

        public Box Bounds => new(Boxes.Min(b => b.X1), Boxes.Min(b => b.Y1), Boxes.Max(b => b.X2), Boxes.Max(b => b.Y2));
        public bool Stops => Sort is Sort.Wall or Sort.Tower;
        public bool Hides => Sort is Sort.Wall or Sort.Tower or Sort.Smoke;
        public Piece With(Func<Box, Box> to) => this with { Boxes = [.. Boxes.Select(to)] };
        public Piece Turned() => With(b => b.Turned) with { LaddersWestEast = !LaddersWestEast };
        public bool Same(Piece other) => Boxes.Length == other.Boxes.Length && Boxes.All(other.Boxes.Contains);
    }

    private static Length H(int halves) => Length.FromThousandths(halves * 500L);

    private sealed partial class Field
    {
        private readonly string _kind;
        private readonly string _style;
        private readonly MapRandom _random;
        private readonly int _w;
        private readonly int _h;
        private readonly Box _west;
        private readonly Box _east;
        // The ground between the zones.
        private readonly int _x1;
        private readonly int _x2;
        // Each piece's twin is turned half round the middle (true) or mirrored across the north-south middle line.
        private readonly bool _turn;
        private readonly List<Piece> _pieces = [];
        private readonly List<string> _objectives = [];
        // Places nothing that stops a base may stand near: a box and the gap to keep, in half inches.
        private readonly List<(Box Box, int Gap)> _clear = [];
        // Pieces a model must be able to reach besides the Objectives.
        private readonly List<string> _reach = [];
        private readonly Dictionary<string, int> _named = new(StringComparer.Ordinal);
        // The longest trench section allowed outside the defender's zone (Trench Warfare scores every 8" section).
        private readonly int _longest;
        private bool _across;

        public Field(string kind, string style, MapRandom random, bool dug = false)
        {
            _dug = dug;
            _kind = kind;
            _style = style;
            _random = random;
            var big = kind is ArmouredTrain.ScenarioId or DragonHunt.ScenarioId or DontBreathe.ScenarioId;
            _w = _h = big ? 96 : 72;
            // Don't Breathe: the attacker's zone is 10" deep and the defender's 18"; either side of the table.
            var (west, east) = kind != DontBreathe.ScenarioId ? (12, 12) : random.OneIn(2) ? (20, 36) : (36, 20);
            _west = new Box(0, 0, west, _h);
            _east = new Box(_w - east, 0, _w, _h);
            _x1 = _west.X2;
            _x2 = _east.X1;
            _longest = DefendedTrenches ? 15 : 24;
            // A trench line right across is the same from both sides only when turned.
            _across = kind == FieldsOfGlory.ScenarioId || (kind == GreatWar.ScenarioId && style == TrenchLines);
            _turn = _across || random.OneIn(2);
            if (dug)
            {
                _across = false; // version 3 digs its own line across
            }
            _cells = dug ? new bool[_w, _h] : new bool[0, 0];
        }

        private bool DefendedTrenches => _kind is TrenchWarfare.ScenarioId or DontBreathe.ScenarioId;

        // ---- building ----

        public bool Build()
        {
            if (!Scenario() || (_across && !TrenchAcross()))
            {
                return false;
            }
            Style();
            return CloseLanes();
        }

        private Box Twin(Box b) => _turn
            ? new Box(_x1 + _x2 - b.X2, _h - b.Y2, _x1 + _x2 - b.X1, _h - b.Y1)
            : new Box(_x1 + _x2 - b.X2, b.Y1, _x1 + _x2 - b.X1, b.Y2);

        // The gap two pieces keep, in half inches: 2 1/2" between two that stop a base (a 60 mm base passes), else 1".
        private static int Gap(Piece a, Piece b) => a.Stops && b.Stops ? 5 : 2;

        // Closer than the gap, straight across or along.
        private static bool Near(Box a, Box b, int gap) => a.X1 < b.X2 + gap && b.X1 < a.X2 + gap && a.Y1 < b.Y2 + gap && b.Y1 < a.Y2 + gap;

        private static bool Clash(Piece a, Piece b)
        {
            var gap = Gap(a, b);
            return a.Boxes.Any(p => b.Boxes.Any(q => Near(p, q, gap)));
        }

        // The Dragon (U194) lands and stands anywhere, and nothing may stand in a tower or a trench: on its battlefield
        // they are shells of buildings and sunken rough ground instead.
        private Piece Flat(Piece p) => (_kind == DragonHunt.ScenarioId, p.Sort) switch
        {
            (true, Sort.Tower) => p with { Name = "house", Sort = Sort.Wall, Tall = 0 },
            (true, Sort.Trench) => p with { Name = "ditch", Sort = Sort.Rough },
            _ => p,
        };

        private bool Free(Piece p)
        {
            var b = p.Bounds;
            if (b.X1 < 0 || b.Y1 < 0 || b.X2 > _w || b.Y2 > _h)
            {
                return false;
            }
            var zoneGap = p.Sort == Sort.Trench ? DefendedTrenches ? 0 : -_w : 2;
            if (b.X1 < _x1 + zoneGap || b.X2 > _x2 - zoneGap)
            {
                return false;
            }
            return !(p.Stops && _clear.Any(c => p.Boxes.Any(q => Near(q, c.Box, c.Gap)))) && _pieces.All(o => !Clash(o, p));
        }

        // Lays a group of pieces and its twin, or nothing. A group standing on the middle that is its own twin is laid once.
        private bool Lay(IReadOnlyList<Piece> group)
        {
            // No ladder within 2" of the table's south or north edge: such a tower has its ladders west and east.
            group = [.. group.Select(Flat).Select(p => p.Sort == Sort.Tower && (p.Bounds.Y1 < 4 || p.Bounds.Y2 > _h - 4) ? p with { LaddersWestEast = true } : p)];
            var twins = group.Select(p => p.With(Twin)).ToList();
            var own = group.All(p => twins.Any(p.Same));
            if (!group.All(Free) || (!own && group.Any(p => twins.Any(t => Clash(p, t)))))
            {
                return false;
            }
            foreach (var p in group)
            {
                Add(p);
            }
            if (!own)
            {
                foreach (var t in twins)
                {
                    Add(t);
                }
            }
            return true;
        }

        private void Add(Piece p)
        {
            if (p.Id is null)
            {
                var n = _named[p.Name] = _named.GetValueOrDefault(p.Name) + 1;
                p = p with { Id = $"{p.Name}-{n.ToString(CultureInfo.InvariantCulture)}" };
            }
            _pieces.Add(p);
        }

        // Turns the group a random way round and lays it at a random spot of the west half, some tries.
        private bool Put(Func<List<Piece>> make, int tries = 40, bool mayTurn = true)
        {
            for (var t = 0; t < tries; t++)
            {
                var group = make();
                if (mayTurn && _random.OneIn(2))
                {
                    group = [.. group.Select(p => p.Turned())];
                }
                var w = group.Max(p => p.Bounds.X2);
                var h = group.Max(p => p.Bounds.Y2);
                if (_random.OneIn(2))
                {
                    group = [.. group.Select(p => p.With(b => new Box(w - b.X2, b.Y1, w - b.X1, b.Y2)))];
                }
                if (_random.OneIn(2))
                {
                    group = [.. group.Select(p => p.With(b => new Box(b.X1, h - b.Y2, b.X2, h - b.Y1)))];
                }
                var (low, high) = (_x1 + 2, (_x1 + _x2) / 2);
                if (_h - h < 0)
                {
                    continue;
                }
                var (x, y) = (_random.Between(low, high), _random.Between(0, _h - h));
                if (Lay([.. group.Select(p => p.With(b => b.Move(x, y)))]))
                {
                    return true;
                }
            }
            return false;
        }

        private void Some(int low, int high, Func<List<Piece>> make, bool mayTurn = true)
        {
            // The 48" tables have about twice the ground.
            var n = _random.Between(low, high);
            n += (_x2 - _x1) * _h > 48 * 72 * 3 / 2 ? (n + 1) / 2 : 0;
            for (var i = 0; i < n; i++)
            {
                Put(make, mayTurn: mayTurn);
            }
        }

        // ---- what each scenario needs ----

        private bool Scenario()
        {
            switch (_kind)
            {
                case ClaimNoMansLand.ScenarioId or ClaimWithTowers:
                    // The five Objectives on the printed marker places (U32), 3" to 5" across, the outer four alike.
                    var outer = _random.Below(3);
                    var size = 2 * _random.Between(3, 5);
                    var at = new[] { (24, 12), (24, 60), (48, 12), (48, 60), (36, 36) };
                    for (var i = 0; i < 5; i++)
                    {
                        var s = i == 4 ? 2 * _random.Between(3, 5) : size;
                        var sort = (i == 4 ? _random.Below(3) : outer) switch { 0 => Sort.Cover, 1 => Sort.Ruin, _ => Sort.Hollow };
                        Objective(new Piece("obj", sort, [Centred(at[i].Item1, at[i].Item2, s, s)]));
                    }
                    if (_kind == ClaimWithTowers)
                    {
                        Put(Tower);
                    }
                    break;
                case HuntForHeroes.ScenarioId:
                    // Four ruined buildings on the printed marker places, and the four defence works 5" from the side ones.
                    var (middle, side) = (2 * _random.Between(3, 5), 2 * _random.Between(3, 5));
                    Objective(new Piece("obj", Sort.Ruin, [Centred(36, 16, middle, middle)]));
                    Objective(new Piece("obj", Sort.Ruin, [Centred(36, 56, middle, middle)]));
                    Objective(new Piece("obj", Sort.Ruin, [Centred(22, 36, side, side)]));
                    Objective(new Piece("obj", Sort.Ruin, [Centred(50, 36, side, side)]));
                    var gunSouth = _random.OneIn(2);
                    foreach (var (y, gun) in new[] { (26, gunSouth), (46, !gunSouth) })
                    {
                        var west = new Piece("works", Sort.Ruin, [Centred(22, y, 6, 6)]) { Id = gun ? "works-g-west" : "works-m-west" };
                        Add(west);
                        Add(west.With(Twin) with { Id = gun ? "works-g-east" : "works-m-east" });
                    }
                    break;
                case HighGround.ScenarioId:
                    // Five towers at least 6" tall, the middle one the tallest, all with ladders on two sides.
                    var (dx, dy, wide, deep) = (_random.Between(9, 12), _random.Between(18, 25), _random.Between(6, 9), _random.Between(6, 9));
                    var (tall, sides, across) = (2 * _random.Between(6, 7), _random.OneIn(2), _random.OneIn(2));
                    foreach (var (x, y) in new[] { (36 - dx, 36 - dy), (36 + dx, 36 - dy), (36 - dx, 36 + dy), (36 + dx, 36 + dy) })
                    {
                        // Laid out from the middle line outward, so each has its match on the other side.
                        var x1 = x < 36 ? x - wide / 2 : 72 - (72 - x - wide / 2) - wide;
                        var y1 = y < 36 ? y - deep / 2 : 72 - (72 - y - deep / 2) - deep;
                        Objective(new Piece("obj", Sort.Tower, [new Box(x1, y1, x1 + wide, y1 + deep)]) { Tall = tall, LaddersWestEast = sides });
                    }
                    var top = 2 * _random.Between(3, 5);
                    Objective(new Piece("obj", Sort.Tower, [Centred(36, 36, top, top)]) { Tall = tall + 2 * _random.Between(1, 3), LaddersWestEast = across });
                    for (var i = 0; i < _pieces.Count; i++)
                    {
                        for (var j = 0; j < i; j++)
                        {
                            // Scenario XI: 3" or more apart.
                            if (Near(_pieces[i].Bounds, _pieces[j].Bounds, 6))
                            {
                                return false;
                            }
                        }
                    }
                    break;
                case TrenchWarfare.ScenarioId:
                    DefendersTrenches();
                    if (_dug)
                    {
                        JoinDefenders();
                    }
                    break;
                case DontBreathe.ScenarioId:
                    if (!BunkerLine())
                    {
                        return false;
                    }
                    break;
                case RelicHunt.ScenarioId:
                    foreach (var (_, p) in RelicHunt.Relics)
                    {
                        var (x, y) = ((int)(p.X.Thousandths / 500), (int)(p.Y.Thousandths / 500));
                        _clear.Add((new Box(x, y, x, y), 5));
                    }
                    break;
                case FromBelow.ScenarioId:
                    // Three Ichor Pits up to 5" across on (or, turned, either side of) the middle line; nothing within 1".
                    var (mid, ends) = (2 * _random.Between(3, 5), 2 * _random.Between(3, 5));
                    var shift = _turn ? _random.Between(-6, 6) : 0;
                    var out1 = _random.Between(18, 26);
                    foreach (var box in new[] { Centred(36 + shift, 36 - out1, ends, ends), Centred(36, 36, mid, mid), Centred(36 - shift, 36 + out1, ends, ends) })
                    {
                        Add(new Piece("pit", Sort.Rough, [box]));
                    }
                    _reach.AddRange(["pit-1", "pit-2", "pit-3"]);
                    break;
                case ArmouredTrain.ScenarioId:
                    Train();
                    break;
                case DragonHunt.ScenarioId:
                    // The Dragon comes in at the middle of the north or south edge: no wall or tower where it lands.
                    _clear.Add((new Box(43, 0, 53, 10), 1));
                    _clear.Add((new Box(43, _h - 10, 53, _h), 1));
                    break;
                case SupplyRaid.ScenarioId:
                    break;
                default:
                    break;
            }
            return true;
        }

        private static Box Centred(int x, int y, int w, int h) => new(x - w / 2, y - h / 2, x - w / 2 + w, y - h / 2 + h);

        private void Objective(Piece p)
        {
            var id = $"obj-{(_objectives.Count + 1).ToString(CultureInfo.InvariantCulture)}";
            _objectives.Add(id);
            Add(p with { Id = id });
        }

        // Trench Warfare (p. 162, U88): the defender's three sections, 8" to 10" long, all in one zone; now and then with a
        // bend. Nothing else stands in either zone.
        private void DefendersTrenches()
        {
            var x0 = _random.OneIn(2) ? 0 : _x2;
            var lengths = new[] { _random.Between(16, 20), _random.Between(16, 20), _random.Between(16, 19) };
            var least = _dug ? 5 : 4; // room for the passages that join them
            var spare = _h - lengths.Sum() - 2 * least;
            var cuts = new[] { _random.Between(0, spare), _random.Between(0, spare), _random.Between(0, spare) }.Order().ToArray();
            var y = cuts[0];
            for (var i = 0; i < 3; i++)
            {
                var width = _dug ? 6 : _random.Between(5, 6);
                var x = _random.Between(x0, x0 + 12 - width);
                var boxes = new List<Box> { new(x, y, x + width, y + lengths[i]) };
                // A short arm off one end, toward the zone's edge that has the room.
                var (left, right) = (x - x0, x0 + 12 - x - width);
                if (_random.OneIn(3) && Math.Max(left, right) >= 3)
                {
                    var foot = _random.OneIn(2) ? y : y + lengths[i] - 5;
                    boxes.Add(left > right ? new Box(x0, foot, x, foot + 5) : new Box(x + width, foot, x0 + 12, foot + 5));
                }
                Add(new Piece("trench", Sort.Trench, [.. boxes]));
                y += lengths[i] + least + (i < 2 ? cuts[i + 1] - cuts[i] : 0);
            }
        }

        // Don't Breathe (U179): in the defender's zone two columns, each of three trench sections 8" to 9" long with a
        // Bunker (4" square) in each of the two gaps, every section over 3" from a Bunker's centre.
        private bool BunkerLine()
        {
            var zone = _west.Width > _east.Width ? _west : _east;
            var trenches = 0;
            for (var column = 0; column < 2; column++)
            {
                var parts = new[] { _random.Between(16, 18), 8, _random.Between(16, 18), 8, _random.Between(16, 18) };
                var spare = _h - parts.Sum() - 4 * 3;
                if (spare < 0)
                {
                    return false;
                }
                var cuts = Enumerable.Range(0, 5).Select(_ => _random.Between(0, spare)).Order().ToArray();
                var y = cuts[0];
                for (var i = 0; i < 5; i++)
                {
                    var bunker = i % 2 == 1;
                    var width = bunker ? 8 : _random.Between(5, 6);
                    var x = zone.X1 + 1 + column * 20 + _random.Between(0, 16 - column - width);
                    var piece = new Piece(bunker ? "bunker" : "trench", bunker ? Sort.Ruin : Sort.Trench, [new Box(x, y, x + width, y + parts[i])]);
                    Add(piece);
                    if (bunker)
                    {
                        _reach.Add(_pieces[^1].Id!);
                    }
                    else
                    {
                        trenches++;
                    }
                    y += parts[i] + 3 + (i < 4 ? cuts[i + 1] - cuts[i] : 0);
                }
            }
            return trenches == DontBreathe.TrenchSections;
        }

        // The Armoured Train (U193): three 3" tall wagons down the 12" strip in the middle, a door (ladder) on each long
        // side, the gun wagon between the others; derailed, so the outer two may stand off the line.
        private void Train()
        {
            var (gun, ends, wide) = (2 * _random.Between(6, 9), 2 * _random.Between(7, 10), 2 * _random.Between(3, 4));
            var off = _turn ? _random.Between(-4, 4) : 0;
            var gap = _random.Between(5, 9);
            var half = gun / 2;
            Wagon(new Box(48 - wide / 2 + off, 48 - half - gap - ends, 48 + wide / 2 + off, 48 - half - gap));
            Wagon(new Box(48 - wide / 2, 48 - half, 48 + wide / 2, 48 + half));
            Wagon(new Box(48 - wide / 2 - off, 48 + half + gap, 48 + wide / 2 - off, 48 + half + gap + ends));
            _reach.AddRange(["wagon-1", "wagon-2", "wagon-3"]);
            void Wagon(Box b) => Add(new Piece("wagon", Sort.Tower, [b]) { Tall = 6 });
        }

        // The Trench Lines archetype (p. 67, U89): one line of sections from the west edge to the middle, with bends, and
        // the same line turned half round from there to the east edge; sometimes a crossing trench at the middle.
        private bool TrenchAcross()
        {
            var width = 6;
            var (u, v) = (0, _random.Between(8, _h - 8 - width));
            var boxes = new List<Box>();
            var middle = 36 - width / 2;
            // The middle section runs through the centre of the table; the line must come to its height by then.
            var core = _random.Between(4, 6) * 2;
            while (u < 36 - core)
            {
                var left = 36 - core - u;
                var length = left <= 20 ? left : _random.Between(12, 16);
                if (left - length is > 0 and < 8)
                {
                    length = left - 8;
                }
                if (length < 8)
                {
                    return false;
                }
                boxes.Add(new Box(u, v, u + length, v + width));
                u += length;
                var goal = u >= 36 - core ? middle : _random.Between(6, _h - 6 - width);
                var d = goal - v;
                if (Math.Abs(d) < 8 && d != 0)
                {
                    if (goal == middle)
                    {
                        return false;
                    }
                    continue;
                }
                // The cross section: at most 12" long, so a longer step is taken in two.
                while (d != 0)
                {
                    var step = Math.Min(Math.Abs(d), 24);
                    if (Math.Abs(d) - step is > 0 and < 8)
                    {
                        step -= 8;
                    }
                    boxes.Add(d > 0 ? new Box(u - width, v + width, u, v + width + step) : new Box(u - width, v - step, u, v));
                    v += d > 0 ? step : -step;
                    d = goal - v;
                }
            }
            var half = boxes.Select(b => new Piece("trench", Sort.Trench, [b])).ToList();
            var all = half.Concat(half.Select(p => p.With(Twin))).Append(new Piece("trench", Sort.Trench, [new Box(36 - core, middle, 36 + core, middle + width)])).ToList();
            if (_random.OneIn(3))
            {
                var arm = _random.Between(8, 20);
                all.Add(new Piece("trench", Sort.Trench, [new Box(middle, middle + width, middle + width, middle + width + arm)]));
                all.Add(new Piece("trench", Sort.Trench, [new Box(middle, middle - arm, middle + width, middle)]));
            }
            // Sections meet along edges and never overlap; two that are not next in line keep off each other.
            for (var i = 0; i < all.Count; i++)
            {
                for (var j = 0; j < i; j++)
                {
                    if (all[i].Bounds.Meets(all[j].Bounds))
                    {
                        return false;
                    }
                }
            }
            all.ForEach(Add);
            return true;
        }

        // ---- the styles ----

        private void Style()
        {
            // Dugouts in the zones, the same for both sides (not where the zones hold the defender's trenches).
            if (!DefendedTrenches && !_across && !_random.OneIn(_style == TrenchLines ? 8 : 3))
            {
                Dugouts();
            }
            StylePieces();
        }

        private void StylePieces()
        {
            switch (_style)
            {
                case TrenchLines:
                    if (!_across)
                    {
                        ForwardTrench();
                    }
                    Some(1, 2, () => [Wire()], mayTurn: false);
                    Some(2, 3, SandbagLine, mayTurn: false);
                    Some(1, 2, () => [Hole()]);
                    Some(1, 2, () => [Wall(6, 12)]);
                    Some(1, 1, () => [Wreck()]);
                    Maybe(3, Tower);
                    Maybe(3, () => [Smoke()]);
                    break;
                case Village:
                    Some(2, 3, House);
                    Some(1, 2, () => [Block()]);
                    Some(1, 2, () => [Wall(6, 12)]);
                    Some(0, 1, GardenWall);
                    Some(1, 1, () => [Rubble()]);
                    Some(0, 1, () => [Wreck()]);
                    Maybe(2, Tower);
                    break;
                case NoMansLand:
                    Some(3, 4, () => [Hole()]);
                    Some(1, 2, () => [Wire()]);
                    Some(2, 3, () => [Wreck()]);
                    Some(1, 2, () => [Wall(5, 10)]);
                    Some(1, 1, SandbagLine);
                    Some(1, 1, () => [Smoke()]);
                    Maybe(3, House);
                    break;
                case Ruins:
                    Some(3, 4, House);
                    Some(2, 2, () => [Corner()]);
                    Some(1, 2, () => [Rubble()]);
                    Some(1, 1, () => [Block()]);
                    Some(1, 2, () => [Wall(5, 9)]);
                    Maybe(3, Tower);
                    break;
                case Fortress:
                    Redoubt();
                    Some(1, 2, Tower);
                    Some(2, 3, SandbagLine);
                    Some(1, 2, () => [Wall(8, 14)]);
                    Some(1, 1, () => [Hole()]);
                    Some(0, 1, () => [Wire()], mayTurn: false);
                    Maybe(3, ForwardTrenchGroup);
                    break;
                case Graveyard:
                    Some(3, 4, Graves);
                    Some(1, 1, House);
                    Some(1, 2, GardenWall);
                    Some(1, 1, () => [Wall(6, 10)]);
                    Some(1, 2, () => [Hole()]);
                    Maybe(2, Tower);
                    Maybe(3, () => [Smoke()]);
                    break;
                default:
                    Some(1, 2, Platform);
                    Some(1, 1, Tower);
                    Some(1, 2, () => [Corner()]);
                    Some(2, 2, () => [Wreck()]);
                    Some(1, 2, () => [Wall(6, 12)]);
                    Some(1, 1, () => [Rubble()]);
                    Some(1, 1, () => [Smoke()]);
                    break;
            }
        }

        private void Maybe(int oneIn, Func<List<Piece>> make)
        {
            if (_random.OneIn(oneIn))
            {
                Put(make);
            }
        }

        private static Piece Of(string name, Sort sort, params Box[] boxes) => new(name, sort, [.. boxes]);

        // A straight wall 1" thick.
        private Piece Wall(int low, int high) => Of("wall", Sort.Wall, new Box(0, 0, 2, _random.Between(low, high)));

        // Two lengths of wall in line with a gate between.
        private List<Piece> GardenWall()
        {
            var (a, gate, b) = (_random.Between(4, 7), _random.Between(5, 7), _random.Between(4, 7));
            return [Of("wall", Sort.Wall, new Box(0, 0, 2, a)), Of("wall", Sort.Wall, new Box(0, a + gate, 2, a + gate + b))];
        }

        // A house shell: two or three standing walls 1" thick round a floor of rubble.
        private List<Piece> House()
        {
            var (w, h) = (_random.Between(8, 12), _random.Between(7, 11));
            var walls = new List<Box> { new(0, 0, w, 2), new(0, 2, 2, h) };
            if (_random.OneIn(2))
            {
                walls.Add(new Box(w - 2, 2, w, _random.Between(5, h)));
            }
            var house = new List<Piece> { new("house", Sort.Wall, [.. walls]) };
            if (!_random.OneIn(3))
            {
                // The floor lies against the back wall; the gaps to the others are the builder's own.
                var (x1, x2) = (_random.Between(2, 3), walls.Count == 3 ? w - 2 : w - _random.Between(0, 2));
                house.Add(Of("rubble", Sort.Rough, new Box(x1, 2, x2, _random.Between(5, h))));
            }
            return house;
        }

        // A broken corner of a building, half an inch to an inch thick.
        private Piece Corner()
        {
            var (a, b, thick) = (_random.Between(6, 10), _random.Between(6, 10), _random.Between(1, 2));
            return Of("corner", Sort.Wall, new Box(0, 0, a, thick), new Box(0, thick, thick, b));
        }

        // What is left of a building: cover a model can stand in.
        private Piece Block() => Of("ruin", Sort.Ruin, new Box(0, 0, _random.Between(6, 10), _random.Between(6, 9)));

        private Piece Wreck() => Of("wreck", Sort.Cover, new Box(0, 0, _random.Between(4, 6), _random.Between(3, 5)));

        private Piece Rubble() => Of("rubble", Sort.Rough, new Box(0, 0, _random.Between(5, 9), _random.Between(4, 7)));

        // A crater, its corners cut off.
        private Piece Hole()
        {
            var (w, h) = (_random.Between(6, 9), _random.Between(6, 9));
            return _random.OneIn(3) ? Of("hole", Sort.Rough, new Box(0, 0, w, h))
                : Of("hole", Sort.Rough, new Box(2, 0, w - 2, h), new Box(0, 2, 2, h - 2), new Box(w - 2, 2, w, h - 2));
        }

        private Piece Wire() => Of("wire", Sort.Rough, new Box(0, 0, _random.Between(2, 3), _random.Between(9, 16)));

        private Piece Smoke() => Of("smoke", Sort.Smoke, new Box(0, 0, _random.Between(5, 8), _random.Between(6, 10)));

        // Sandbags in a line, a hook or a horseshoe.
        private List<Piece> SandbagLine()
        {
            var h = _random.Between(7, 12);
            var boxes = new List<Box> { new(0, 0, 2, h) };
            if (_random.OneIn(2))
            {
                boxes.Add(new Box(2, 0, _random.Between(5, 6), 2));
                if (_random.OneIn(2))
                {
                    boxes.Add(new Box(2, h - 2, _random.Between(5, 6), h));
                }
            }
            return [new Piece("sandbags", Sort.Cover, [.. boxes])];
        }

        // A row or two of tombs and headstones, 1" apart.
        private List<Piece> Graves()
        {
            var (rows, count, long1) = (_random.Between(1, 2), _random.Between(2, 4), _random.Between(3, 4));
            var plots = new List<Piece>();
            for (var r = 0; r < rows; r++)
            {
                for (var i = 0; i < count; i++)
                {
                    // Here and there one is gone.
                    if (plots.Count > 0 && _random.OneIn(5))
                    {
                        continue;
                    }
                    plots.Add(Of("grave", Sort.Cover, new Box(r * (long1 + 3), i * 4, r * (long1 + 3) + long1, i * 4 + 2)));
                }
            }
            return plots;
        }

        // A watch tower 2" to 5" tall, 3" to 4" across, a ladder on two sides.
        private List<Piece> Tower() =>
            [Of("tower", Sort.Tower, new Box(0, 0, _random.Between(6, 8), _random.Between(6, 8))) with { Tall = 2 * _random.Between(2, 5), LaddersWestEast = _random.OneIn(2) }];

        // A low broad platform (a loading dock, a gun floor), 1 1/2" or 2" up.
        private List<Piece> Platform() =>
            [Of("platform", Sort.Tower, new Box(0, 0, _random.Between(7, 9), _random.Between(10, 14))) with { Tall = _random.Between(3, 4), LaddersWestEast = _random.OneIn(2) }];

        // One or two trench sections in each zone.
        private void Dugouts()
        {
            var n = _random.Between(1, 2);
            for (var i = 0; i < n; i++)
            {
                for (var t = 0; t < 20; t++)
                {
                    var (width, length) = (_random.Between(5, 6), _random.Between(8, 18));
                    var (x, y) = (_random.Between(0, 12 - width), _random.Between(0, _h - length));
                    if (Lay([Of("trench", Sort.Trench, new Box(x, y, x + width, y + length))]))
                    {
                        break;
                    }
                }
            }
        }

        // A trench in front of each side, along the front, with bends: as long as there is room for.
        private void ForwardTrench()
        {
            if (!Put(ForwardTrenchGroup, tries: 120, mayTurn: false))
            {
                Dugouts2();
            }
            void Dugouts2() => Put(() => [Of("trench", Sort.Trench, new Box(0, 0, _random.Between(5, 6), _random.Between(8, _longest)))], tries: 80, mayTurn: false);
        }

        private List<Piece> ForwardTrenchGroup()
        {
            var width = _random.Between(5, 6);
            var sections = _random.Between(2, 4);
            var boxes = new List<Box>();
            var (x, y) = (20, 0);
            for (var i = 0; i < sections; i++)
            {
                var length = _random.Between(8, Math.Min(_longest, 18));
                boxes.Add(new Box(x, y, x + width, y + length));
                y += length;
                if (i == sections - 1)
                {
                    break;
                }
                // Straight on, or a dog-leg: a cross section beside the end, 4" long with this one.
                if (_random.OneIn(3))
                {
                    continue;
                }
                var step = _random.Between(8, Math.Min(_longest, 10));
                var east = _random.OneIn(2);
                boxes.Add(east ? new Box(x + width, y - width, x + width + step, y) : new Box(x - step, y - width, x, y));
                x += east ? step : -step;
            }
            var left = boxes.Min(b => b.X1);
            return [.. boxes.Select(b => Of("trench", Sort.Trench, b.Move(-left, 0)))];
        }

        // Four corner walls round the middle with a gate on each side, and something to hold inside when the middle is free.
        private void Redoubt()
        {
            var cx = (_x1 + _x2) / 2;
            var cy = _h / 2;
            for (var t = 0; t < 12; t++)
            {
                var half = _random.Between(9, 13);
                var tall = _random.Between(9, 14);
                var (ax, ay) = (half - _random.Between(3, 4), tall - _random.Between(3, 4));
                var ring = new List<Piece>();
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                {
                    // The corner's two arms, from the outer corner inward.
                    var across = Span(cx + sx * half, sx * -ax, cy + sy * tall, sy * -2);
                    var along = Span(cx + sx * half, sx * -2, cy + sy * (tall - 2), sy * -(ay - 2));
                    ring.Add(Of("rampart", Sort.Wall, across, along));
                }
                if (Lay(ring))
                {
                    break;
                }
            }
            var heart = _random.Between(3, 5);
            var middle = _random.Below(3) switch
            {
                0 => Of("tower", Sort.Tower, Centred(cx, cy, 2 * _random.Between(3, 4), 2 * _random.Between(3, 4))) with { Tall = 2 * _random.Between(2, 4) },
                1 => Of("ruin", Sort.Ruin, Centred(cx, cy, 2 * heart, 2 * heart)),
                _ => Of("hole", Sort.Rough, Centred(cx, cy, 2 * heart, 2 * heart)),
            };
            Lay([middle]);
            static Box Span(int x, int dx, int y, int dy) => new(Math.Min(x, x + dx), Math.Min(y, y + dy), Math.Max(x, x + dx), Math.Max(y, y + dy));
        }

        // ---- the open lanes ----

        // The half-inch rows a straight shot from zone to zone would cross without meeting anything it could stop at or
        // that gives cover; the outer inch at each table edge is left out.
        private bool[] OpenRows()
        {
            var open = new bool[_h];
            for (var y = 2; y < _h - 2; y++)
            {
                open[y] = !_pieces.Any(p => (p.Hides || p.Sort is Sort.Cover or Sort.Ruin) && p.Boxes.Any(b => b.X2 > _x1 && b.X1 < _x2 && b.Y1 <= y && b.Y2 > y));
            }
            return open;
        }

        private bool CloseLanes()
        {
            for (var round = 0; round < 24; round++)
            {
                var open = OpenRows();
                var (at, run) = (0, 0);
                for (var y = 0; y < _h; y++)
                {
                    var n = 0;
                    while (y + n < _h && open[y + n])
                    {
                        n++;
                    }
                    if (n > run)
                    {
                        (at, run) = (y, n);
                    }
                    y += n;
                }
                if (run == 0)
                {
                    return true;
                }
                var closed = false;
                for (var t = 0; t < 60 && !closed; t++)
                {
                    var length = Math.Clamp(run + _random.Between(0, 2), 4, 12);
                    var y = Math.Clamp(at + (run - length) / 2 + _random.Between(-1, 1), 0, _h - length);
                    var x = _random.Between(_x1 + 2, _x2 - 5);
                    var piece = _random.Below(5) switch
                    {
                        0 or 1 when t < 40 => Of("wall", Sort.Wall, new Box(x, y, x + 2, y + length)),
                        2 when t < 40 => Of("ruin", Sort.Ruin, new Box(x, y, x + _random.Between(5, 7), y + length)),
                        3 => Of("wreck", Sort.Cover, new Box(x, y, x + 3, y + length)),
                        _ => Of("sandbags", Sort.Cover, new Box(x, y, x + 2, y + length)),
                    };
                    closed = Lay([piece]);
                }
                if (!closed)
                {
                    return false;
                }
            }
            return false;
        }

        // ---- the checks ----

        public bool Fits() => Ground() && Sight() && Passable();

        private bool Ground()
        {
            var total = (long)(_x2 - _x1) * _h;
            var covered = _pieces.SelectMany(p => p.Boxes).Sum(b => (long)Math.Max(0, Math.Min(b.X2, _x2) - Math.Max(b.X1, _x1)) * b.Height);
            return covered * 100 >= total * LeastGround && covered * 100 <= total * MostGround;
        }

        // The share of lines between points 2" apart on the two zones' front edges with no wall, tower or smoke across.
        private bool Sight()
        {
            var span = (long)(_x2 - _x1);
            var hiding = _pieces.Where(p => p.Hides).SelectMany(p => p.Boxes).ToList();
            var (lines, clear) = (0, 0);
            for (var a = 2; a <= _h - 2; a += 4)
            {
                for (var b = 2; b <= _h - 2; b += 4)
                {
                    lines++;
                    clear += hiding.Any(r =>
                    {
                        var (p, q) = (a * span + (b - a) * (long)(r.X1 - _x1), a * span + (b - a) * (long)(r.X2 - _x1));
                        return Math.Min(p, q) < r.Y2 * span && Math.Max(p, q) > r.Y1 * span;
                    }) ? 0 : 1;
                }
            }
            return clear * 100 <= lines * MostOpenLines;
        }

        // On the ground a base of DesignBaseRadius can go from anywhere it fits to anywhere else it fits (square corners, so
        // a little stricter than the rules).
        private bool Passable()
        {
            var free = new bool[_w + 1, _h + 1];
            var cells = 0;
            for (var x = 1; x < _w; x++)
            {
                for (var y = 1; y < _h; y++)
                {
                    free[x, y] = !_pieces.Any(p => p.Stops && p.Boxes.Any(b => x > b.X1 - 3 && x < b.X2 + 3 && y > b.Y1 - 3 && y < b.Y2 + 3));
                    cells += free[x, y] ? 1 : 0;
                }
            }
            var queue = new Queue<(int X, int Y)>();
            for (var y = 1; y < _h && queue.Count == 0; y++)
            {
                if (free[_x1, y])
                {
                    queue.Enqueue((_x1, y));
                    free[_x1, y] = false;
                }
            }
            var seen = queue.Count;
            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (free[nx, ny])
                    {
                        free[nx, ny] = false;
                        seen++;
                        queue.Enqueue((nx, ny));
                    }
                }
            }
            return cells > 0 && seen == cells;
        }

        // ---- the finished map ----

        private TerrainBlock Block(Piece p)
        {
            var id = p.Id!;
            var footprint = p.Boxes.Length == 1 ? Footprint.Of(p.Boxes[0].Rect) : Footprint.Join(p.Boxes.Select(b => b.Rect));
            return p.Sort switch
            {
                Sort.Wall => new TerrainBlock(id, footprint, TerrainProfile.Wall),
                Sort.Cover or Sort.Ruin => new TerrainBlock(id, footprint, TerrainProfile.Cover),
                Sort.Rough => new TerrainBlock(id, footprint, TerrainProfile.Low, TerrainKind.Difficult),
                Sort.Hollow => new TerrainBlock(id, footprint, TerrainProfile.Low),
                Sort.Step => new TerrainBlock(id, footprint, TerrainProfile.Low) { Depth = TerrainBlock.MinTrenchDepth },
                Sort.Parapet => new TerrainBlock(id, footprint, TerrainProfile.Low),
                Sort.Trench => new TerrainBlock(id, footprint, TerrainProfile.Low) { Depth = _dug ? DugDepth : Length.Inch },
                Sort.Smoke => new TerrainBlock(id, footprint, TerrainProfile.Low) { Smoke = true },
                _ => new TerrainBlock(id, footprint, TerrainProfile.Wall, surface: SurfaceLevel.High, walkable: true) { Climb = new Climb(H(p.Tall), Ladders(id, p)) },
            };
        }

        private static Ladder[] Ladders(string id, Piece p)
        {
            var b = p.Bounds;
            Point2 At(long x2, long y2) => new(Length.FromThousandths(x2 * 250), Length.FromThousandths(y2 * 250));
            return p.LaddersWestEast
                ? [new($"{id}-west", At(2 * b.X1, b.Y1 + b.Y2)), new($"{id}-east", At(2 * b.X2, b.Y1 + b.Y2))]
                : [new($"{id}-south", At(b.X1 + b.X2, 2 * b.Y1)), new($"{id}-north", At(b.X1 + b.X2, 2 * b.Y2))];
        }

        // The map, or null when it breaks the rules' own set-up checks or does not fit its scenario.
        public MapDefinition? Map(string id, string name)
        {
            var battlefield = new Battlefield(H(_w), H(_h), _pieces.Select(Block),
                [new DeploymentZone(ClaimNoMansLand.West, Footprint.Of(_west.Rect)), new DeploymentZone(ClaimNoMansLand.East, Footprint.Of(_east.Rect))]);
            var scenario = _kind == ClaimWithTowers ? ClaimNoMansLand.ScenarioId : _kind;
            // The archetype is named only when the map keeps its rules; one with a trench out in the open names none.
            var archetype = _kind == FieldsOfGlory.ScenarioId ? "trench-lines"
                : _kind == HighGround.ScenarioId || _pieces.Any(p => p.Sort == Sort.Trench && p.Bounds.X2 > _x1 && p.Bounds.X1 < _x2) ? null : "no-mans-land";
            var map = new MapDefinition(id, name, archetype, [scenario], battlefield, [.. _objectives.Order(StringComparer.Ordinal)])
            {
                RuinIds = [.. _pieces.Where(p => p.Sort == Sort.Ruin).Select(p => p.Id!).Order(StringComparer.Ordinal)],
            };
            return MapLayout.Check(battlefield, [.. _objectives, .. _reach], DesignBaseRadius, map.ArchetypeKind, map.RuinIds).IsEmpty
                && ScenarioSetups.Definitions[scenario].Unmet(map.ToScenario(), map.ArchetypeKind).IsEmpty
                ? map : null;
        }
    }
}
