namespace Client.Core;

// What this build of the rules does not do yet (M7 design §10), shown to playtesters from the match screen.
public static class RulesGaps
{
    public const string Title = "Rules in this build";

    public static IReadOnlyList<(string Gap, string Effect)> All { get; } =
    [
        ("The Victory or Death Glorious Deed is not played (U96).", "It is for campaign games only."),
        ("Jumping down a tower side of 3\" or more is a Fall (U172); no gaps to jump across and no ledge falls when taken Down (U167).", "Our tables have no gaps or open ledges."),
        ("Dangerous terrain has no effect.", "Moving through it is safe."),
        ("Many unit abilities and some keywords (FLYING, SKIRMISHER...) are named, not played; other equipment is refused.", "A roster with refused equipment cannot start a match."),
        ("Scenarios built: Claim No Man's Land, Trench Warfare, Fields of Glory, The High Ground and Great War (no halved ducats for the defender).", "Each is played on the maps made for it."),
        ("Charge routes are approximated (U57 to U65).", "Rarely, a charge the planner cannot find is refused with a reason."),
        ("Provisional rulings U31, U36, U40 and U32; open questions U50, U52, Q5 and Q6.", "Please note anything that looks wrong for playtest feedback."),
    ];

    public static string Text => Title + "\n" + string.Join("\n", All.Select(g => $"- {g.Gap} {g.Effect}"));
}
