using System.Globalization;
using System.Collections.Immutable;
using Rules.Core.Geometry;
using Rules.Core.Scenarios;

namespace Sim;

// Random battlefields, generator version 3: the version 2 battlefields with whole trench networks, or with no trench at all.
// Two maps in three are dug (all of Fields of Glory, whose archetype asks for a line across; none of Dragon Hunt, whose
// Dragon stands anywhere). Trench Warfare and Don't Breathe always have the defender's lines; a dug map adds the field's.
//
// A network is dug on the west half, in half inches, one corridor at a time, and every piece has its twin on the east half
// (Twin), so both sides have the same trenches. A corridor is 2 1/2" or 3" wide (a 60 mm base passes), runs along x or y,
// and is dug only where it keeps 1" from the scenario's pieces and leaves at least 2" of ground between itself and any
// trench it does not open into. What is already dug is taken out of a new corridor, so sections touch and never overlap.
// Then come the pockets, the fire steps with their parapets (U237) and here and there a fallen-in passage.
public static partial class MapBattlefields
{
    public const string FrontAndSupport = "Front and support lines";
    public const string Zigzag = "Zigzag line";
    public const string Forward = "Communication trenches";
    public const string Crossroads = "Trench crossroads";
    public const string Strongpoint = "Strongpoint";

    // How deep a version 3 trench is (U239): an eye on its floor is just under the ground, so a corner blocks sight, and a
    // model on the floor and one far off on the ground do not see each other; from a fire step they do.
    public static readonly Length DugDepth = Length.FromThousandths(1250);

    // The networks, and the styles with no trench.
    public static readonly ImmutableArray<string> DugStyles = [FrontAndSupport, Zigzag, Forward, Crossroads, Strongpoint];
    public static readonly ImmutableArray<string> OpenStyles = [Village, NoMansLand, Ruins, Fortress, Graveyard, Works];

    // Trench Lines (p. 67): always a trench across, and 1" kept clear of the trenches, so no parapets and no rubble in them.
    private static bool Plainly(string kind) => kind == FieldsOfGlory.ScenarioId;

    private static MapDefinition GenerateDug(string kind, string id, int seed)
    {
        var fate = new MapRandom(0x7472656E63683333UL ^ ((ulong)(uint)seed << 32) ^ Salt(kind));
        var dug = Plainly(kind) || (kind != DragonHunt.ScenarioId && !fate.OneIn(3));
        var styles = Plainly(kind) ? [Crossroads, Zigzag, Crossroads, FrontAndSupport] : dug ? DugStyles : OpenStyles;
        var style = fate.Below(styles.Length);
        var salt = fate.Next();
        for (var attempt = 0; attempt < 4 * Tries; attempt++)
        {
            // Where the scenario leaves no room for a network, a map without one.
            var name = attempt / TriesEach is var turn && turn < 2 * styles.Length || Plainly(kind) ? styles[(style + turn) % styles.Length] : OpenStyles[(style + turn) % OpenStyles.Length];
            var field = new Field(kind, name, new MapRandom(salt + (ulong)attempt * 0x9E3779B97F4A7C15UL), dug: true);
            if (field.BuildDug() && field.Fits() && field.Map(id, $"{name} {seed.ToString(CultureInfo.InvariantCulture)}") is { } map)
            {
                return map;
            }
        }
        throw new InvalidOperationException($"The generator made no valid map for '{id}' in {4 * Tries} tries.");
    }

    private sealed partial class Field
    {
        // Version 3.
        private readonly bool _dug;

        // Where a trench is dug, both sides', by half inch.
        private readonly bool[,] _cells;

        // The west half's network: its pieces, and the straight north-south runs a fire step can open off.
        private List<Piece> _net = [];
        private List<Box> _runs = [];

        private int Middle => (_x1 + _x2) / 2;

        // The trenches between the zones only, where the zones hold the defender's.
        private int West => DefendedTrenches ? _x1 : 0;

        private bool Plain => Plainly(_kind);

        public bool BuildDug()
        {
            if (!Scenario())
            {
                return false;
            }
            if (!DugStyles.Contains(_style))
            {
                Open();
                return CloseLanes();
            }
            foreach (var box in _pieces.Where(p => p.Sort == Sort.Trench).SelectMany(p => p.Boxes))
            {
                Mark(_cells, box);
            }
            if (!Network())
            {
                return false;
            }
            Around();
            return CloseDugLanes();
        }

        // ---- digging ----

        private static void Mark(bool[,] cells, Box b)
        {
            for (var x = b.X1; x < b.X2; x++)
            {
                for (var y = b.Y1; y < b.Y2; y++)
                {
                    cells[x, y] = true;
                }
            }
        }

        // Ground between two trenches less than 2" across, or two that meet only at a corner.
        private static bool Thin(bool[,] cells)
        {
            var (w, h) = (cells.GetLength(0), cells.GetLength(1));
            for (var x = 0; x < w; x++)
            {
                var last = -9;
                for (var y = 0; y < h; y++)
                {
                    if (cells[x, y])
                    {
                        if (y - last is > 1 and <= 4)
                        {
                            return true;
                        }
                        last = y;
                        if (x + 1 < w && !cells[x + 1, y] && ((y > 0 && cells[x + 1, y - 1] && !cells[x, y - 1]) || (y + 1 < h && cells[x + 1, y + 1] && !cells[x, y + 1])))
                        {
                            return true;
                        }
                    }
                }
            }
            for (var y = 0; y < h; y++)
            {
                var last = -9;
                for (var x = 0; x < w; x++)
                {
                    if (cells[x, y])
                    {
                        if (x - last is > 1 and <= 4)
                        {
                            return true;
                        }
                        last = x;
                    }
                }
            }
            return false;
        }

        // What is left of a box when the others are taken out: rectangles that do not overlap.
        private static List<Box> Without(Box box, IEnumerable<Box> others)
        {
            var left = new List<Box> { box };
            foreach (var o in others)
            {
                left = [.. left.SelectMany(b => !b.Meets(o) ? [b] : new[]
                {
                    new Box(b.X1, b.Y1, b.X2, Math.Min(b.Y2, o.Y1)),
                    new Box(b.X1, Math.Max(b.Y1, o.Y2), b.X2, b.Y2),
                    new Box(b.X1, Math.Max(b.Y1, o.Y1), Math.Min(b.X2, o.X1), Math.Min(b.Y2, o.Y2)),
                    new Box(Math.Max(b.X1, o.X2), Math.Max(b.Y1, o.Y1), b.X2, Math.Min(b.Y2, o.Y2)),
                }.Where(r => r.Width > 0 && r.Height > 0))];
            }
            return left;
        }

        private static bool Joined(Box a, Box b) =>
            ((a.X1 == b.X2 || a.X2 == b.X1) && Math.Min(a.Y2, b.Y2) > Math.Max(a.Y1, b.Y1))
            || ((a.Y1 == b.Y2 || a.Y2 == b.Y1) && Math.Min(a.X2, b.X2) > Math.Max(a.X1, b.X1));

        // How far two boxes run edge to edge.
        private static int Beside(Box a, Box b) =>
            a.X1 == b.X2 || a.X2 == b.X1 ? Math.Min(a.Y2, b.Y2) - Math.Max(a.Y1, b.Y1)
            : a.Y1 == b.Y2 || a.Y2 == b.Y1 ? Math.Min(a.X2, b.X2) - Math.Max(a.X1, b.X1) : 0;

        private static List<List<Box>> Pieces(List<Box> boxes)
        {
            var rest = boxes.ToList();
            var groups = new List<List<Box>>();
            while (rest.Count > 0)
            {
                var group = new List<Box> { rest[0] };
                rest.RemoveAt(0);
                for (var i = 0; i < group.Count; i++)
                {
                    group.AddRange(rest.Where(r => Joined(r, group[i])));
                    rest.RemoveAll(group.Contains);
                }
                groups.Add(group);
            }
            return groups;
        }

        private static bool Trenched(Piece p) => p.Sort is Sort.Trench or Sort.Step;

        // Digs one box of the network, or nothing. It must open into what is dug already, unless it starts a line.
        private bool Dig(string name, Box box, bool start = false, bool toMiddle = false, Sort sort = Sort.Trench)
        {
            box = new Box(box.X1, Math.Max(0, box.Y1), box.X2, Math.Min(_h, box.Y2));
            var own = Twin(box) == box;
            if (box.X1 < West || box.X2 > (own ? _w : toMiddle ? Middle : Middle - 2) || box.Width < 4 || box.Height < 4)
            {
                return false;
            }
            var dug = _net.Where(Trenched).SelectMany(p => p.Boxes).ToList();
            if (!start && !dug.Any(b => b.Meets(box) || Joined(b, box)))
            {
                return false;
            }
            // Not along the side of another trench: that would only make it wider (a bend's two runs touch for 3").
            if (sort == Sort.Trench && name != "bay" && dug.Any(b => Beside(b, box) > 6))
            {
                return false;
            }
            var groups = Pieces(Without(box, dug));
            // No sliver of a section: a corridor keeps its whole width.
            var least = sort == Sort.Step ? 4 : 5;
            if (groups.Count == 0 || groups.Any(g => Math.Min(g.Max(b => b.X2) - g.Min(b => b.X1), g.Max(b => b.Y2) - g.Min(b => b.Y1)) < least))
            {
                return false;
            }
            // Nor partly over a trench that runs the same way: a pocket is the only place dug wider.
            if (name != "bay" && groups.SelectMany(g => g).Any(b => Math.Min(b.Width, b.Height) < least && Math.Max(b.Width, b.Height) > 6))
            {
                return false;
            }
            // Nor into the side of the defender's trenches by less than a passage's width.
            if (Blocked(box, 2) || _pieces.Where(p => p.Sort == Sort.Trench).SelectMany(p => p.Boxes).Any(b => Beside(b, box) is > 0 and < 5 || Beside(b, Twin(box)) is > 0 and < 5))
            {
                return false;
            }
            var cells = (bool[,])_cells.Clone();
            Mark(cells, box);
            Mark(cells, Twin(box));
            if (Thin(cells))
            {
                return false;
            }
            foreach (var g in groups)
            {
                foreach (var part in g.Count == 1 ? Sections(g[0]) : [g])
                {
                    _net.Add(new Piece(name, sort, [.. part]));
                }
            }
            Mark(_cells, box);
            Mark(_cells, Twin(box));
            return true;
        }

        // Too near one of the scenario's own pieces (its trenches apart: those are joined), itself or its twin.
        private bool Blocked(Box box, int gap)
        {
            var twin = Twin(box);
            return _pieces.Any(p => p.Sort != Sort.Trench && p.Boxes.Any(b => Near(b, box, gap) || Near(b, twin, gap)));
        }

        // A long corridor is several sections, each 4" to 12" long (p. 62), under 8" where 8" would score.
        private IEnumerable<List<Box>> Sections(Box b)
        {
            var along = b.Height >= b.Width;
            var length = along ? b.Height : b.Width;
            var n = (length + _longest - 1) / _longest;
            for (var i = 0; i < n; i++)
            {
                var (from, to) = (length * i / n, length * (i + 1) / n);
                yield return [along ? new Box(b.X1, b.Y1 + from, b.X2, b.Y1 + to) : new Box(b.X1 + from, b.Y1, b.X1 + to, b.Y2)];
            }
        }

        // A corridor along its middle line, its two ends squared off past the end points so that a bend is whole.
        private static Box Corridor(int x1, int y1, int x2, int y2, int width) =>
            new(Math.Min(x1, x2) - width / 2, Math.Min(y1, y2) - width / 2, Math.Max(x1, x2) + width - width / 2, Math.Max(y1, y2) + width - width / 2);

        // All the digging or none of it.
        private bool Whole(Func<bool> dig)
        {
            var (net, runs, cells) = (_net.ToList(), _runs.ToList(), (bool[,])_cells.Clone());
            if (dig())
            {
                return true;
            }
            (_net, _runs) = (net, runs);
            Array.Copy(cells, _cells, cells.Length);
            return false;
        }

        // A north-south line that steps from side to side every few inches, as far as there is room. Its length dug.
        private int Line(int x, int low, int high, int from, int to, int width)
        {
            var (y, start) = (from, from);
            var first = true;
            while (to - y >= 8)
            {
                var next = to - y < 26 ? to : y + _random.Between(10, 17);
                var run = Corridor(x, y, x, next, width);
                // As far as there is room; a line that cannot start here starts further on.
                var dug = Dig("trench", run, start: first);
                while (!dug && next - y >= 10)
                {
                    next -= 2;
                    run = Corridor(x, y, x, next, width);
                    dug = Dig("trench", run, start: first);
                }
                if (!dug)
                {
                    if (!first)
                    {
                        break;
                    }
                    (y, start) = (y + 3, y + 3);
                    continue;
                }
                _runs.Add(run);
                (first, y) = (false, next);
                if (to - y < 8 || _random.OneIn(5))
                {
                    continue;
                }
                var step = _random.Between(6, Math.Max(6, Math.Min(9, high - low)));
                var east = x + step <= high && (x - step < low || _random.OneIn(2));
                if (!east && x - step < low)
                {
                    continue;
                }
                var turned = x + (east ? step : -step);
                if (!Dig("trench", Corridor(x, y, turned, y, width)))
                {
                    continue;
                }
                x = turned;
            }
            return y - start;
        }

        // ---- the networks ----

        private bool Network()
        {
            for (var t = 0; t < 12; t++)
            {
                if (Whole(() => (_style switch
                {
                    FrontAndSupport => Lines(),
                    Zigzag => Single(),
                    Forward => Heads(),
                    Crossroads => Cross(),
                    _ => Ring(),
                }) && _runs.Count > 0 && OneNetwork()))
                {
                    Details();
                    LinkDefenders();
                    return Settle();
                }
            }
            return false;
        }

        // The west half is one network: from any section every other is reached along the trenches.
        private bool OneNetwork()
        {
            var boxes = _net.Where(Trenched).SelectMany(p => p.Boxes).ToList();
            return boxes.Count > 0 && Pieces(boxes).Count == 1;
        }

        // Where the front line may stand, and the line behind it.
        private (int Low, int High) FrontAt => (Math.Max(_x1 + 6, Middle - 24), Middle - 12);
        private (int Low, int High) SupportAt => (3, _x1 - 3 + (_w > 72 ? 3 : 0));

        // A line's first place across: where it can step aside when there is little room.
        private int Start((int Low, int High) at) => at.High - at.Low >= 12 ? _random.Between(at.Low, at.High) : _random.OneIn(2) ? at.Low : at.High;

        private (int From, int To) Stretch(int least)
        {
            // Edge to edge, or a part of the front with open flanks.
            if (Plain || _random.OneIn(3))
            {
                return (0, _h);
            }
            var length = _random.Between(least, _h - 8);
            var from = _random.Between(4, _h - 4 - length);
            return (from, from + length);
        }

        private bool Lines()
        {
            if (DefendedTrenches)
            {
                return Single(); // the zone holds the line behind
            }
            var (low, high) = FrontAt;
            var (from, to) = Stretch(_h * 5 / 9);
            var first = Line(Start((low, high)), low, high, from, to, 6);
            // Something of the scenario's stands in the way: another line past it, joined to this one by the passages.
            var past = _runs.Count > 0 ? _runs.Max(r => r.Y2) + 6 : _h;
            var second = to - past >= 14 ? Line(Start((low, high)), low, high, past, to, 6) : 0;
            if (first + second < _h / 3)
            {
                return false;
            }
            var front = _runs.ToList();
            (low, high) = SupportAt;
            (from, to) = Stretch(_h / 2);
            if (Line(Start((low, high)), low, high, from, to, 5) < _h / 4)
            {
                return false;
            }
            var support = _runs.Except(front).ToList();
            var joined = 0;
            var wanted = _random.Between(2, _h > 72 ? 4 : 3);
            for (var t = 0; t < 30 && (joined < wanted || !OneNetwork()); t++)
            {
                joined += Passage(support[_random.Below(support.Count)], front[_random.Below(front.Count)]) ? 1 : 0;
            }
            return joined > 0;
        }

        // A communication trench between two runs, straight or with a dog-leg.
        private bool Passage(Box back, Box front)
        {
            var (x1, x2) = (Centre(back.X1, back.X2), Centre(front.X1, front.X2));
            var (y1, y2) = (Between(back), Between(front));
            if (y1 is not { } a || y2 is not { } b)
            {
                return false;
            }
            var bend = x2 - x1 >= 16 && Math.Abs(b - a) is >= 6 and <= 20;
            if (!bend)
            {
                b = Math.Clamp(a, front.Y1 + 3, Math.Max(front.Y1 + 3, front.Y2 - 3));
                if (b != a)
                {
                    return false;
                }
                return Whole(() => Dig("comm", Corridor(x1, a, x2, a, 5)));
            }
            var turn = Centre(back.X2, front.X1) + _random.Between(-1, 1);
            return Whole(() => Dig("comm", Corridor(x1, a, turn, a, 5)) && Dig("comm", Corridor(turn, a, turn, b, 5)) && Dig("comm", Corridor(turn, b, x2, b, 5)));
        }

        private static int Centre(int low, int high) => low + (high - low) / 2;

        // Somewhere along a run, off its ends.
        private int? Between(Box run) => run.Height >= 8 ? _random.Between(run.Y1 + 3, run.Y2 - 4) : null;

        private bool Single()
        {
            var (low, high) = FrontAt;
            var (from, to) = Stretch(_h * 5 / 9);
            if (Line(Start((low, high)), low, high, from, to, 6) < _h / 3)
            {
                return false;
            }
            var want = _random.Between(1, 3);
            for (var t = 0; t < 20 && want > 0; t++)
            {
                want -= Spur(_runs[_random.Below(_runs.Count)]) ? 1 : 0;
            }
            return true;
        }

        // A branch to the rear, to a dead end: sometimes with a bend, often with a pocket at the end.
        private bool Spur(Box run)
        {
            if (Between(run) is not { } y)
            {
                return false;
            }
            var x = Centre(run.X1, run.X2);
            var end = x - _random.Between(9, 18);
            var bend = _random.OneIn(2) ? (_random.OneIn(2) ? 1 : -1) * _random.Between(7, 12) : 0;
            if (!Whole(() => Dig("comm", Corridor(end, y, x, y, 5)) && (bend == 0 || Dig("comm", Corridor(end, y, end, y + bend, 5)))))
            {
                return false;
            }
            if (!_random.OneIn(3))
            {
                Bay(end, y + bend);
            }
            return true;
        }

        // A pocket: the end of a passage or a junction dug out to 4" or 5" square, room for two big bases to pass.
        private bool Bay(int x, int y)
        {
            var (w, h) = (_random.Between(4, 5), _random.Between(4, 5));
            return Dig("bay", new Box(x - w, y - h, x + w, y + h));
        }

        // Passages from a line in the rear up to short fighting trenches that do not join each other.
        private bool Heads()
        {
            if (DefendedTrenches)
            {
                return Single();
            }
            var (low, high) = SupportAt;
            var (from, to) = Stretch(_h * 5 / 9);
            if (Line(Start((low, high)), low, high, from, to, 5) < _h / 3)
            {
                return false;
            }
            var support = _runs.ToList();
            var heads = 0;
            var wanted = _random.Between(2, _h > 72 ? 4 : 3);
            for (var t = 0; t < 40 && heads < wanted; t++)
            {
                var back = support[_random.Below(support.Count)];
                if (Between(back) is not { } y)
                {
                    continue;
                }
                var (x, length) = (_random.Between(FrontAt.Low, FrontAt.High), _random.Between(12, 20));
                var top = y - _random.Between(4, length - 4);
                var head = Corridor(x, top, x, top + length, 6);
                if (head.Y1 < 0 || head.Y2 > _h)
                {
                    continue;
                }
                if (Whole(() => Dig("comm", Corridor(Centre(back.X1, back.X2), y, x, y, 5)) && Dig("trench", head)))
                {
                    _runs.Add(head);
                    heads++;
                }
            }
            return heads >= 2;
        }

        // One trench from side to side through the middle, with bends, and fighting trenches off it.
        private bool Cross()
        {
            // A turned map's line passes the middle of the table; a mirrored one's anywhere.
            var y = _turn ? _h / 2 : _random.Between(12, _h - 12);
            var half = _random.Between(5, 8);
            if (!Dig("trench", new Box(Middle - half, y - 3, Middle + half, y + 3), start: true))
            {
                return false;
            }
            var x = Middle - half + 3;
            var end = Plain ? 0 : DefendedTrenches ? _x1 : _random.Between(0, 5);
            var bends = new List<Box>();
            while (x > end + 3)
            {
                var next = x - end < 24 ? end : x - _random.Between(10, 15);
                // The last stretch runs off the table's edge, or to a dead end.
                var stretch = Corridor(next, y, x, y, 6);
                if (!Dig("trench", stretch with { X1 = Math.Max(end, stretch.X1) }))
                {
                    return false;
                }
                x = next;
                if (x == end)
                {
                    break;
                }
                for (var t = 0; t < 6; t++)
                {
                    var to = y + (_random.OneIn(2) ? 1 : -1) * _random.Between(12, 20);
                    var bend = Corridor(x, y, x, to, 6);
                    if (to >= 6 && to <= _h - 6 && Dig("trench", bend))
                    {
                        _runs.Add(bend);
                        y = to;
                        break;
                    }
                }
            }
            // Fighting trenches crossing it, or off one side.
            var wanted = _random.Between(1, 2);
            var hosts = _net.Where(p => p.Name == "trench").Select(p => p.Bounds).Where(b => b.Width > b.Height && b.X1 > _x1 - 6 && b.X1 < Middle - 7).ToList();
            for (var t = 0; t < 30 && wanted > 0 && hosts.Count > 0; t++)
            {
                var host = hosts[_random.Below(hosts.Count)];
                var at = _random.Between(host.X1, Math.Min(host.X2, Middle - 7));
                var line = Centre(host.Y1, host.Y2);
                var dug = 0;
                foreach (var side in _random.OneIn(2) ? new[] { 1, -1 } : [_random.OneIn(2) ? 1 : -1])
                {
                    var arm = Corridor(at, line, at, line + side * _random.Between(12, 28), 6);
                    if (arm.Y1 >= 0 && arm.Y2 <= _h && Dig("trench", arm))
                    {
                        _runs.Add(arm);
                        dug++;
                    }
                }
                wanted -= dug > 0 ? 1 : 0;
            }
            var spurs = _random.Between(0, 2);
            for (var t = 0; t < 12 && spurs > 0 && _runs.Count > 0; t++)
            {
                spurs -= Spur(_runs[_random.Below(_runs.Count)]) ? 1 : 0;
            }
            return true;
        }

        // A ring round the middle, held by nobody at first, with a passage back on each side.
        private bool Ring()
        {
            var cy = _h / 2;
            var (rx, ry) = (_random.Between(9, Math.Max(9, Math.Min(18, Middle - _x1 - 11))), _random.Between(11, 20));
            var x = Middle - rx;
            var side = Corridor(x, cy - ry, x, cy + ry, 6);
            if (!Dig("trench", side, start: true)
                || !Dig("trench", new Box(x - 3, cy - ry - 3, Middle, cy - ry + 3), toMiddle: true)
                || !Dig("trench", new Box(x - 3, cy + ry - 3, Middle, cy + ry + 3), toMiddle: true))
            {
                return false;
            }
            _runs.Add(side);
            var (low, high) = SupportAt;
            var support = new List<Box>();
            if (!DefendedTrenches && _random.OneIn(2))
            {
                Whole(() =>
                {
                    var before = _runs.ToList();
                    var (from, to) = (Math.Max(4, cy - _random.Between(12, 30)), Math.Min(_h - 4, cy + _random.Between(12, 30)));
                    if (Line(Start((low, high)), low, high, from, to, 5) < 16)
                    {
                        return false;
                    }
                    support = [.. _runs.Except(before)];
                    var ways = 0;
                    for (var t = 0; t < 16 && ways < 2; t++)
                    {
                        ways += Passage(support[_random.Below(support.Count)], side) ? 1 : 0;
                    }
                    return ways > 0;
                });
            }
            var want = _random.Between(1, 2);
            for (var t = 0; t < 12 && want > 0; t++)
            {
                want -= Spur(side) ? 1 : 0;
            }
            return true;
        }

        // ---- what stands in and on them ----

        private void Details()
        {
            // Saps: short passages out toward the other side, where there is room.
            for (var i = _random.Between(0, 2); i > 0; i--)
            {
                var run = _runs[_random.Below(_runs.Count)];
                if (run.X1 >= _x1 - 3 && Between(run) is { } y && Centre(run.X1, run.X2) + 9 <= Middle - 5)
                {
                    var tip = _random.Between(Centre(run.X1, run.X2) + 9, Middle - 5);
                    Dig("comm", Corridor(Centre(run.X1, run.X2), y, tip, y, 5));
                }
            }
            // Pockets off the back of a line, out of the way of whoever passes.
            var pockets = _random.Between(0, 2);
            for (var t = 0; t < 10 && pockets > 0; t++)
            {
                var run = _runs[_random.Below(_runs.Count)];
                var (deep, wide) = (_random.Between(5, 6), _random.Between(7, 10));
                if (run.Height >= wide + 2)
                {
                    var y = _random.Between(run.Y1 + 1, run.Y2 - 1 - wide);
                    pockets -= Dig("bay", new Box(run.X1 - deep, y, run.X1, y + wide)) ? 1 : 0;
                }
            }
            // Fire steps on the side the enemy comes from, a parapet in front; a fortified stretch has a parapet all along.
            var steps = 0;
            foreach (var run in _runs.Where(r => r.X2 > _x1 - 2 && r.Height >= 9).ToList())
            {
                if (_random.OneIn(4))
                {
                    continue;
                }
                var length = _random.Between(6, Math.Min(10, run.Height - 2));
                var y = _random.Between(run.Y1 + 1, run.Y2 - 1 - length);
                var step = new Box(run.X2, y, run.X2 + 4, y + length);
                if (!Dig("step", step, sort: Sort.Step))
                {
                    continue;
                }
                steps++;
                Parapet(new Box(step.X2, step.Y1 - 1, step.X2 + 2, step.Y2 + 1));
                if (_random.OneIn(2))
                {
                    Parapet(new Box(run.X2, run.Y1, run.X2 + 2, step.Y1));
                    Parapet(new Box(run.X2, step.Y2, run.X2 + 2, run.Y2));
                }
            }
            if (!Plain && _random.OneIn(3))
            {
                for (var t = 0; t < 8 && !Collapse(); t++)
                {
                }
            }
        }

        private void Parapet(Box b)
        {
            b = new Box(b.X1, Math.Max(0, b.Y1), b.X2, Math.Min(_h, b.Y2));
            if (Plain || b.Height < 4 || b.X2 > Middle - 1 || Blocked(b, 2) || (DefendedTrenches && b.X1 < _x1))
            {
                return;
            }
            _net.Add(new Piece("parapet", Sort.Parapet, [b]));
        }

        private bool Holds(Box b)
        {
            for (var x = b.X1; x < b.X2; x++)
            {
                for (var y = b.Y1; y < b.Y2; y++)
                {
                    if (_cells[x, y])
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // A passage blocked by fallen earth: rough ground for 2" to 3" between its two ends. Nothing else opens there.
        private bool Collapse()
        {
            var long1 = _net.Where(p => p.Sort == Sort.Trench && p.Name == "comm" && p.Boxes.Length == 1 && Math.Max(p.Bounds.Width, p.Bounds.Height) >= 12).ToList();
            if (long1.Count == 0)
            {
                return false;
            }
            var piece = long1[_random.Below(long1.Count)];
            var b = piece.Bounds;
            var along = b.Height > b.Width;
            var length = along ? b.Height : b.Width;
            var fall = _random.Between(4, Math.Min(6, length - 8));
            var at = _random.Between(4, length - 4 - fall);
            Box Part(int from, int to) => along ? new Box(b.X1, b.Y1 + from, b.X2, b.Y1 + to) : new Box(b.X1 + from, b.Y1, b.X1 + to, b.Y2);
            var rubble = Part(at, at + fall);
            if (_net.Where(p => p != piece).Any(p => p.Boxes.Any(q => Near(q, rubble, 1))))
            {
                return false;
            }
            _net.Remove(piece);
            _net.Add(piece with { Boxes = [Part(0, at)] });
            _net.Add(piece with { Boxes = [Part(at + fall, length)] });
            _net.Add(new Piece("collapse", Sort.Rough, [rubble]));
            return true;
        }

        // Trench Warfare: short passages join the defender's three sections into one line (each under 8", so none scores).
        private void JoinDefenders()
        {
            var sections = _pieces.Where(p => p.Sort == Sort.Trench).Select(p => p.Boxes[0]).OrderBy(b => b.Y1).ToList();
            for (var i = 0; i + 1 < sections.Count; i++)
            {
                var (a, b) = (sections[i], sections[i + 1]);
                var (from, to) = (a.Y2, b.Y1);
                var (low, high) = (Math.Max(a.X1, b.X1), Math.Min(a.X2, b.X2));
                var way = new List<Box>();
                if (high - low >= 5)
                {
                    way.Add(new Box(low, from, low + 5, to));
                }
                else if (to - from >= 5)
                {
                    way.Add(new Box(Math.Min(a.X1, b.X1), from, Math.Max(a.X2, b.X2), from + 5));
                    if (to - from > 5)
                    {
                        way.Add(new Box(b.X1, from + 5, b.X1 + 5, to));
                    }
                }
                foreach (var part in way.SelectMany(Sections))
                {
                    Add(new Piece("comm", Sort.Trench, [.. part]));
                }
            }
        }

        // The defender's trenches joined to the front between the zones: a passage on each side as far as the zone, and on
        // the defender's side on to one of its sections.
        private void LinkDefenders()
        {
            if (!DefendedTrenches)
            {
                return;
            }
            var east = _pieces.Any(p => p.Sort == Sort.Trench && p.Bounds.X1 >= _x2);
            var sections = _pieces.Where(p => p.Sort == Sort.Trench && p.Boxes.Length == 1 && p.Bounds.Height >= 16).Select(p => east ? Twin(p.Bounds) : p.Bounds).ToList();
            var links = 0;
            for (var t = 0; t < 40 && links < 2 && sections.Count > 0; t++)
            {
                var section = sections[_random.Below(sections.Count)];
                var run = _runs[_random.Below(_runs.Count)];
                if (Between(section) is not { } y || y < run.Y1 + 2 || y > run.Y2 - 3)
                {
                    continue;
                }
                var inside = new Box(section.X2, y - 2, _x1, y + 3);
                var there = east ? Twin(inside) : inside;
                if (inside.Width > 0 && _pieces.Any(p => p.Boxes.Any(b => p.Sort == Sort.Trench ? b.Meets(there) : Near(b, there, 2))))
                {
                    continue;
                }
                if (!Whole(() =>
                {
                    if (inside.Width > 0)
                    {
                        Mark(_cells, there);
                    }
                    return Dig("comm", new Box(_x1, y - 2, Centre(run.X1, run.X2), y + 3)) && !Thin(_cells);
                }))
                {
                    continue;
                }
                if (inside.Width > 0)
                {
                    foreach (var part in Sections(there))
                    {
                        Add(new Piece("comm", Sort.Trench, [.. part]));
                    }
                }
                links++;
            }
        }

        // The network and its twin, onto the table.
        private bool Settle()
        {
            // No parapet in a trench dug after it, or over another.
            foreach (var p in _net.Where(p => p.Sort == Sort.Parapet).ToList())
            {
                var b = p.Bounds;
                if (Holds(b) || _net.Any(o => o != p && o.Sort == Sort.Parapet && (o.Bounds.Meets(b) || Twin(o.Bounds).Meets(b))) || Twin(b).Meets(b))
                {
                    _net.Remove(p);
                }
            }
            var pairs = _net.Select(p => (Piece: p, Twin: p.With(Twin))).ToList();
            foreach (var (p, _) in pairs)
            {
                if (pairs.Any(o => !(p.Same(o.Twin) && p.Same(o.Piece)) && p.Boxes.Any(a => o.Twin.Boxes.Any(a.Meets))))
                {
                    return false;
                }
            }
            foreach (var (p, _) in pairs)
            {
                Add(p);
            }
            foreach (var (p, twin) in pairs.Where(q => !q.Piece.Same(q.Twin)))
            {
                Add(twin);
            }
            return true;
        }

        // ---- the ground round them ----

        // Walls, ruins or sandbags across every straight lane from zone to zone, wherever there is room between the trenches:
        // the longest lane first, the longest piece that fits. A narrow lane with no room for one stays when a trench runs across
        // it: whoever comes down it can stop there, in cover.
        private bool CloseDugLanes()
        {
            var left = new bool[_h];
            for (var round = 0; round < 40; round++)
            {
                var open = OpenRows();
                for (var y = 0; y < _h; y++)
                {
                    open[y] &= !left[y];
                }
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
                if (CloseLane(at, run))
                {
                    continue;
                }
                if (run > NarrowLane || Enumerable.Range(at, run).Any(y => !Enumerable.Range(_x1, _x2 - _x1).Any(x => _cells[x, y])))
                {
                    return false;
                }
                Array.Fill(left, true, at, run);
            }
            return false;
        }

        // 3": a big base in it still meets the pieces beside it.
        private const int NarrowLane = 6;

        private bool CloseLane(int at, int run)
        {
            var standing = _pieces.SelectMany(p => p.Boxes.Select(b => (Box: b, p.Stops))).ToList();
            var columns = Enumerable.Range(_x1 + 2, _x2 - _x1 - 6).ToList();
            for (var i = columns.Count - 1; i > 0; i--)
            {
                var j = _random.Below(i + 1);
                (columns[i], columns[j]) = (columns[j], columns[i]);
            }
            for (var length = Math.Clamp(run + 1, 4, 12); length >= 4; length -= 2)
            {
                foreach (var y in new[] { at + (run - length) / 2, at, at + 1 - length, at - length / 2 }.Select(y => Math.Clamp(y, 0, _h - length)).Distinct())
                {
                    foreach (var x in columns)
                    {
                        var piece = _random.Below(5) switch
                        {
                            0 or 1 => Of("wall", Sort.Wall, new Box(x, y, x + 2, y + length)),
                            2 => Of("ruin", Sort.Ruin, new Box(x, y, x + _random.Between(5, 7), y + length)),
                            3 => Of("wreck", Sort.Cover, new Box(x, y, x + 3, y + length)),
                            _ => Of("sandbags", Sort.Cover, new Box(x, y, x + 2, y + length)),
                        };
                        // Lay's own test on the one box, without its lists.
                        var box = piece.Boxes[0];
                        if (box.X2 <= _x2 - 2 && !standing.Any(s => Near(s.Box, box, s.Stops && piece.Stops ? 5 : 2)) && Lay([piece]))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        // The pieces round a network: fewer than on open ground, one of four mixes.
        private void Around()
        {
            if (_style == Strongpoint)
            {
                var (cx, cy, heart) = (Middle, _h / 2, _random.Between(3, 4));
                Lay([_random.Below(3) switch
                {
                    0 => Of("tower", Sort.Tower, Centred(cx, cy, 2 * heart, 2 * heart)) with { Tall = 2 * _random.Between(2, 4) },
                    1 => Of("ruin", Sort.Ruin, Centred(cx, cy, 2 * heart, 2 * heart)),
                    _ => Of("hole", Sort.Rough, Centred(cx, cy, 2 * heart, 2 * heart)),
                }]);
            }
            Some(1, 2, () => [Wall(6, 11)]);
            Some(1, 2, SandbagLine, mayTurn: false);
            switch (_random.Below(4))
            {
                case 0:
                    Some(1, 2, House);
                    Some(1, 1, () => [Rubble()]);
                    Some(0, 1, GardenWall);
                    break;
                case 1:
                    Some(1, 3, () => [Hole()]);
                    Some(1, 2, () => [Wire()], mayTurn: false);
                    Some(1, 1, () => [Wreck()]);
                    break;
                case 2:
                    Some(1, 2, () => [Corner()]);
                    Some(1, 1, () => [Block()]);
                    Some(0, 1, () => [Rubble()]);
                    break;
                default:
                    Some(1, 1, () => [Wire()], mayTurn: false);
                    Some(1, 2, () => [Wreck()]);
                    Some(0, 1, Graves);
                    break;
            }
            Maybe(3, Tower);
            Maybe(3, () => [Smoke()]);
            Maybe(3, () => [Hole()]);
        }

        // A style of version 2 with every trench left out.
        private void Open()
        {
            switch (_style)
            {
                case Fortress:
                    Redoubt();
                    Some(1, 2, Tower);
                    Some(2, 3, SandbagLine);
                    Some(1, 2, () => [Wall(8, 14)]);
                    Some(1, 1, () => [Hole()]);
                    Some(0, 1, () => [Wire()], mayTurn: false);
                    break;
                default:
                    StylePieces();
                    break;
            }
        }
    }
}
