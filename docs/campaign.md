# Campaign play

Two players' warbands fight a series of matches in the browser, and what happens in one match stays with them in the
next. Main menu, **Campaign**. Hot-seat only.

- **Rules between matches:** `src/Roster/Campaign.cs` (operations), `CampaignTables.cs` (numbers), `CampaignState.cs`
  (what is saved), `CampaignMarks.cs` (what a skill or injury changes in a match). No engine rule changed.
- **Screen logic:** `src/Client.Core/CampaignPage.cs` (view, actions, a finished match turned into a report).
- **Page:** `src/Web.Host/CampaignHost.cs`, `web/src/campaign.ts`, `web/src/campaign.css`.
- **Tests:** `tests/Roster.Tests/CampaignTests.cs`, `tests/Client.Tests/CampaignPageTests.cs`,
  `tools/web/campaign-check.mjs` (whole campaign with real clicks).

## How it goes

1. **Start** from two saved rosters that are legal and playable. What they did not spend goes into their strongbox.
   A campaign is 3, 5, 8 or 12 matches.
2. **Next match.** The scenario is rolled from the table for that stage of the campaign; on a 6 the side with fewer wins
   chooses. Both players may agree on another one from the same table, or on a random battlefield. The last match is
   always The Great War. Each side may field up to its limit: the starting budget and 10 models, +100 ducats and +1 model
   for every match already played. The last match also takes the increment that used to land only after the campaign
   ended, so a 12-match campaign's last fight is 1,900 ducats and 22 models from a 700-ducat start (owner, 2027-01-01).
   Anyone can sit a match out.
3. **After the match**, once, as soon as it ends:
   - campaign points: 15 for a win, 10 for a draw, 7 for a loss; 1 Glory for each Glorious Deed;
   - models taken Out of Action: a trooper dies on a D6 of 1-2; an ELITE rolls D66 and may die, be captured, robbed,
     scarred with an injury, or recover. Three scars end its war;
   - **promotions:** one die, and one more for each deed. A 6 makes a trooper who fought an ELITE; after five failures the
     next die succeeds. Never more than 6 ELITES;
   - **experience:** 1 for each ELITE who fought, 2 with a deed. At 2, 4, 7, 10, 13 and 17 it earns a skill: pick two of
     four tables, roll on both, keep one;
   - **exploring:** 3 to 6 dice, one re-roll (two after a win). The total x 10 is the loot in ducats, and some exact totals
     find a place, once each per campaign. Or **reinforcements** instead: the arsenal and strongbox are given up and the
     warband is made up to the next limit with recruits;
   - **the camp:** hire, buy, move battlekit through the arsenal, sell at half price, buy upgrades, ransom, retire.
     Whatever was hired or bought in this camp can be taken back at its full price.
4. **The winner** has the most campaign points after the last match; level, whoever won the last match.

A match left half-way changes nothing and is fought again from the camp.

## Saving

The page keeps campaigns in its storage (`trenches.campaigns`) after every step, and exports and imports them as
`*.campaign.json`. The dice come from the campaign's seed and the number of rolls so far, so loading a save never changes a
roll. An imported file is checked in full (`Campaign.Parse`) before it is used; it is not signed, so a file edited by hand
within the rules is accepted.

A force goes to the match as an ordinary roster with `"campaign": true` and, on a model, `"marks": [...]`. For such a roster
the validator does not ask for the list's minimum models, required weapons or the Legionnaire ratio (the dead cannot be
replaced on the spot); every other limit holds. A roster without the flag may not have marks.

## Where our rules differ

Read from the campaign rules as shown on a public companion site; the official site refuses automated
reading. No rule text or price table is copied here. Names of skills, injuries and places are our own.

| Subject | What we play |
| --- | --- |
| Shorter campaigns | A campaign of 3, 5 or 8 matches walks through the same scenario tables faster. |
| Injuries that need new match rules (no deploying near friends; a forced dash) | Rolled again. |
| Injury to a weapon hand | -1 DICE with the model's first Melee Weapon. |
| Injury "deploys first, no infiltrating" | Only loses INFILTRATOR. |
| Leg injury | -2" Movement; the smaller Dash penalty is left out. |
| "Against that enemy" injuries | Always apply: there is only one enemy. |
| Capture | Half the model's price as ransom before the next match, or it is lost. |
| Skills the engine cannot play | Not in the tables; the roll goes to the next skill below, else above. |
| Patron skills (2 or 12) | Offer every skill left in that table. |
| Glory items, patrons, fireteams, the campaign-only units | Not built. |
| Places that give those | Find nothing. The marksman's place gives a long rifle up to 35 ducats. |
| Mercenaries | Fight and can be hurt, but gain no experience. |
| Equal points | The last match decides; if that was drawn, the campaign is. |
| A list with a 500-ducat start | Its limit stays 200 ducats lower, and reinforcing brings it 4 Glory. |
| Upgrades | Can be bought in any camp, not only when hiring. |

A model's own name shows on the campaign screen only: a match shows its unit, because figures are looked up by unit.
