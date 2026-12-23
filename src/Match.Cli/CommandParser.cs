using System.Globalization;
using Rules.Core.Commands;
using Rules.Core.Geometry;
using Rules.Core.State;

namespace Match.Cli;

// Turns a typed line into a command for the player's own seat. Positions are in inches: "12.5,3".
public static class CommandParser
{
    public const string Help = """
        zone <id>                 choose a deployment zone     attacker One|Two      Trench Warfare: who attacks
        deploy <model>            deploy (no battlefield)      place <model> <x,y>   set up at a point
        first One|Two             choose who activates first   order One|Two         Morale order
        activate <model>          start an activation          end                   end the activation
        move <model> <x,y>...     move along waypoints         dash <model> <x,y>... dash
        shoot <model> <target>    ranged attack                markers <n>           spend Blood Markers
        charge <model> <target>   charge                       fight <model> <target> melee attack
        retreat <model> <x,y>...  retreat                      free <model>          take a free attack
        decline                   decline free attacks         friendly <model>      choose the friendly victim
        morale BecomeShaken|SoundRetreat                       answer a failed Morale Check
        scatter <x,y>             where a missed SCATTER attack lands
        bloodbath <n>             spend n Blood Markers (6, or 3 if Down) for a Bloodbath Roll
        carry / stop              carry a charge on to within 1" of another enemy, or stop in contact
        blast <model> <x,y>       aim a BLAST weapon at a point
        dive / jump               a charge down 3" or more: Diving Charge, or just jump (and Fall)
        priority <objective>      The High Ground: secretly pick a Top Priority Objective
        """;

    public static Command Parse(string line, Seat seat)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            throw new FormatException("Empty command.");
        }
        var args = words[1..];
        return words[0].ToLowerInvariant() switch
        {
            "zone" => new ChooseDeploymentZone(seat, One(args)),
            "deploy" => new DeployModel(seat, Model(One(args))),
            "place" => new PlaceModel(seat, Model(Arg(args, 0)), Point(Arg(args, 1))),
            "first" => new ChooseFirstActivation(seat, SeatName(One(args))),
            "attacker" => new ChooseAttacker(seat, SeatName(One(args))),
            "order" => new ChooseMoraleOrder(seat, SeatName(One(args))),
            "activate" => new ActivateModel(seat, Model(One(args))),
            "end" => new EndActivation(seat),
            "move" => new MoveModel(seat, Model(Arg(args, 0)), [.. args[1..].Select(Point)]),
            "dash" => new DashModel(seat, Model(Arg(args, 0)), [.. args[1..].Select(Point)]),
            "retreat" => new RetreatModel(seat, Model(Arg(args, 0)), [.. args[1..].Select(Point)]),
            "shoot" => new Shoot(seat, Model(Arg(args, 0)), Model(Arg(args, 1))),
            "charge" => new ChargeModel(seat, Model(Arg(args, 0)), Model(Arg(args, 1))),
            "fight" => new FightModel(seat, Model(Arg(args, 0)), Model(Arg(args, 1))),
            "markers" => new SpendMarkers(seat, int.Parse(One(args), CultureInfo.InvariantCulture)),
            "bloodbath" => new SpendMarkers(seat, int.Parse(One(args), CultureInfo.InvariantCulture)) { Bloodbath = true },
            "free" => new FreeFight(seat, Model(One(args))),
            "decline" => new DeclineFreeFights(seat),
            "friendly" => new ChooseFriendlyTarget(seat, Model(One(args))),
            "scatter" => new ScatterAttack(seat, Point(One(args))),
            "talisman" => new UseTalisman(seat),
            "keep" => new DeclineTalisman(seat),
            "carry" => new CarryOnCharge(seat),
            "stop" => new StopCharge(seat),
            "guard" => new GuardHit(seat, Model(One(args))),
            "noguard" => new DeclineGuard(seat),
            "slip" => new SlipAway(seat, Point(One(args))),
            "stay" => new StayPut(seat),
            "pull" => new PullStrings(seat, Point(One(args))),
            "split" => new SplitThroughTime(seat, Model(Arg(args, 0)), Model(Arg(args, 1)), Point(Arg(args, 2))),
            "splitto" => new NameSplitTarget(seat, Model(Arg(args, 0))),
            "nosplit" => new DeclineSplit(seat),
            "cloud" => new ShootCloud(seat, Model(Arg(args, 0)), Arg(args, 1), args.Length > 2 ? int.Parse(Arg(args, 2), System.Globalization.CultureInfo.InvariantCulture) : 0),
            "pervert" => new PervertLaw(seat, int.Parse(One(args), CultureInfo.InvariantCulture)),
            "spell" => new CastSpell(seat),
            "nospell" => new DeclineSpell(seat),
            "moon" => new InvokeSerpentMoon(seat, int.Parse(One(args), CultureInfo.InvariantCulture)),
            "slave" => new CommandFiend(seat, Model(Arg(args, 0)), Model(Arg(args, 1))),
            "command" => new OrderFiend(seat, Enum.Parse<FiendOrder>(One(args), ignoreCase: true)),
            "rain" => new RainBlood(seat, Model(Arg(args, 0)), [.. Arg(args, 1).Split(',').Select(t => Model(t))]),
            "bless" => new SpendBlessings(seat, int.Parse(One(args), CultureInfo.InvariantCulture)),
            "blast" => new ShootPoint(seat, Model(Arg(args, 0)), Point(Arg(args, 1))),
            "priority" => new ChoosePriority(seat, One(args)),
            "mark" => new ChooseMark(seat, Model(One(args))),
            "asset" => new ChooseAsset(seat, One(args) == "none" ? null : Model(One(args))),
            "terrain" => One([Arg(args, 0)]) == "done" ? new FinishTerrain(seat) : new PlaceTerrain(seat, Arg(args, 0), Point(Arg(args, 1)), args.Length > 2 && Arg(args, 2) == "turned"),
            "cache" => new PlaceCache(seat, Point(One(args))),
            "claim" => new TakeSelfAction(seat, Model(One(args)), SelfActionKind.ClaimRelic),
            "sample" => new HandleSamples(seat, Model(Arg(args, 0)), Enum.Parse<SampleKind>(Arg(args, 1), ignoreCase: true), int.Parse(Arg(args, 2), CultureInfo.InvariantCulture))
                { Target = args.Length > 3 ? Model(Arg(args, 3)) : null },
            "crate" => new HandleCrate(seat, Model(Arg(args, 0)), Enum.Parse<CrateKind>(Arg(args, 1), ignoreCase: true)),
            "dragon" => new AttackDragon(seat, Model(Arg(args, 0)), Enum.Parse<AttackKind>(Arg(args, 1), ignoreCase: true), args.Length > 2 ? int.Parse(Arg(args, 2), CultureInfo.InvariantCulture) : 0),
            // Rules 1.1 (U204): rite <model> <SelfActionKind or Rites> [target].
            "rite" => Rite(seat, args),
            "unlock" => new TakeSelfAction(seat, Model(One(args)), SelfActionKind.UnlockWagon),
            "draw" => new TakeSelfAction(seat, Model(One(args)), SelfActionKind.DrawSupplies),
            "reinforce" => new Reinforce(seat, Model(Arg(args, 0)), Point(Arg(args, 1))),
            "raid" => new AttackCache(seat, Model(Arg(args, 0)), Arg(args, 1), Arg(args, 2).ToLowerInvariant() switch
            {
                "melee" => AttackKind.Melee,
                "ranged" => AttackKind.Ranged,
                _ => throw new FormatException("Expected melee or ranged."),
            }, args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 0),
            "demo" => new PlaceDemo(seat, Model(One(args))),
            "detonate" => new DetonateDemo(seat, Model(One(args))),
            "dive" => new DiveCharge(seat),
            "jump" => new JumpCharge(seat),
            "morale" => new ResolveFailedMorale(seat, Enum.Parse<MoraleFailureChoice>(One(args))),
            _ => throw new FormatException($"Unknown command '{words[0]}'. Type 'help'."),
        };
    }

    private static string One(string[] args) => args.Length == 1 ? args[0] : throw new FormatException("Expected one argument.");

    private static string Arg(string[] args, int index) => index < args.Length ? args[index] : throw new FormatException("Missing argument.");

    private static Command Rite(Seat seat, string[] args)
    {
        ModelId? target = args.Length > 2 ? Model(args[2]) : null;
        return Enum.TryParse<SelfActionKind>(Arg(args, 1), ignoreCase: true, out var action)
            ? new TakeSelfAction(seat, Model(args[0]), action) { Target = target }
            : new UseRite(seat, Model(args[0]), Enum.Parse<Rites>(args[1], ignoreCase: true)) { Target = target };
    }

    private static ModelId Model(string text) => new(text);

    private static Seat SeatName(string text) => Enum.Parse<Seat>(text, ignoreCase: true);

    private static Point2 Point(string text)
    {
        var parts = text.Split(',');
        if (parts.Length != 2)
        {
            throw new FormatException($"'{text}' is not a point; write x,y in inches.");
        }
        return new Point2(Inches(parts[0]), Inches(parts[1]));
    }

    private static Length Inches(string text) =>
        Length.FromThousandths((long)Math.Round(decimal.Parse(text, NumberStyles.Number, CultureInfo.InvariantCulture) * 1000m));
}
