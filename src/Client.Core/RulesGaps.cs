namespace Client.Core;

// What this build of the rules does not do yet (M7 design §10), shown to playtesters from the match screen.
public static class RulesGaps
{
    public const string Title = "Rules in this build";

    public static IReadOnlyList<(string Gap, string Effect)> All { get; } =
    [
        ("The Victory or Death Glorious Deed is not played.", "It is for campaign games only."),
        ("There are no gaps to jump across.", "Jumping 3\" or more down from a tower is a Fall."),
        ("Dangerous terrain has no effect.", "Moving through it is safe."),
        ("Some unit abilities and keywords are listed but not played.", "A roster with equipment the game cannot play cannot start a match."),
        ("The train's banks and bridge are flat, and the Dragon cannot be climbed.", "Those two scenarios are simplified there."),
        ("Great War does not halve the defender's ducats.", "Both sides bring full warbands."),
        ("Charge routes are approximated.", "Rarely, a possible charge is refused."),
        ("Some rules are our own reading where the book is unclear.", "Tell us if something looks wrong."),
    ];

    public static string Text => Title + "\n" + string.Join("\n", All.Select(g => $"- {g.Gap} {g.Effect}"));
}
