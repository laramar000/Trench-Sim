# Trench Sim automated tests (full)

**Result: FAIL.** 5 PASS, 1 FAIL, 3 NOT RUN.

At least one check failed: see FAIL below. The logs folder holds every program's full output.

| | |
|---|---|
| Trench Sim version (commit) | b8a98bb0acde172cb8f96d41ac1eb200ca13b408 (downloaded folder Trench-Sim-b8a98bb0acde172cb8f96d41ac1eb200ca13b408) |
| Folder | <repo> |
| Computer | <computer>; Microsoft Windows 10.0.26300; .NET 10.0.13 |
| .NET SDK | 10.0.402 |
| Godot | <appdata>\TrenchSim\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe (remembered from an earlier run; reports 4.7.2.stable.mono.official.ed1daf0bf) |
| Started | 2026-12-11 23:26:30 |
| Ended | 2026-12-11 23:47:41 (21.2 minutes) |

## FAIL

| Check | Detail |
|---|---|
| Windows UI checks (real Godot windows, full matches) | exit 1: Verdict: FAIL (447 PASS, 2 FAIL, 19 NOT TESTED). Exit code 1. Summary: <repo>\test-results\20261211-232630-automated\ui-check\windows-20261211-233506\summary.md |

## NOT RUN

| Check | Detail |
|---|---|
| Linux UI checks (real Godot windows, full matches) | this computer runs Windows |
| Mouse, title-bar X, Copy code, Copy final hash, readability | need a person: menu option 2, Play a test match |
| Build and Play buttons in the Godot editor | need a person: menu option 3, Check the Godot editor |

## PASS

| Check | Detail |
|---|---|
| Build (Debug, warnings are errors) | exit 0, 0 warnings, 0 errors |
| Build (Release, warnings are errors) | exit 0, 0 warnings, 0 errors |
| Test suite (Debug) | 2,688 passed, 0 failed of 2,688 |
| Test suite (Release) | 2,688 passed, 0 failed of 2,688 |
| Authority checks (the client never resolves, rolls or applies anything itself) | 24 passed, 0 failed of 24 |

## INFO

| Check | Detail |
|---|---|
| Windows UI check detail: abilities-exit | abilities Godot exit code 1 (0 = all its checks passed) |
| Windows UI check detail: abilities: abilities-court-inferno | a2 "Burning Inferno, 3 Sin" from the Combat menu; not taken: REFUSED BY THE RULES: Refused by the rules: Friendly DEMONIC models on the battlefield hold fewer than 3 SIN MARKERs. (rule: rules 1.1, Goetic Powers) |
| Windows UI check detail: pvp-a: activation-ends-itself | automated check that did not report in this run (the run stopped before it, or it was not reached). |

Logs: `<repo>\test-results\20261211-232630-automated\logs`
