using Rules.Core.State;

namespace Rules.Core;

// Rules 1.1 (U151): the Goetic spells' names, as the rules write them.
public static class Spells
{
    public static string Name(SpellKind spell) => spell switch
    {
        SpellKind.BlackHeart => "Black Heart",
        SpellKind.BloodMagic => "Blood Magic",
        SpellKind.RainingBlood => "Raining Blood",
        SpellKind.BurningInferno => "Burning Inferno",
        SpellKind.SerpentMoon => "Blessing of the Serpent Moon",
        SpellKind.Slavemaster => "Slavemaster",
        SpellKind.ShadowWalker => "Shadow-walker",
        SpellKind.OracleCloak => "Oracle Beast Cloak",
        SpellKind.LeftHandPath => "Left-Hand Path",
        SpellKind.WhatIsYours => "What is Yours is Mine",
        SpellKind.ExquisitePain => "Exquisite Pain",
        SpellKind.CovetedPosition => "Coveted Position",
        SpellKind.TooProud => "Too Proud to Fall",
        SpellKind.LightOfSamael => "Light of Samael",
        SpellKind.CharmOfAcedia => "Charm of Acedia",
        SpellKind.CallOfTheFlesh => "Call of the Flesh",
        SpellKind.UncaringGluttony => "Uncaring Gluttony",
        _ => spell.ToString(),
    };

    public const string Ref = "rules 1.1, Goetic Powers";
}
