# OPL server change notes: 12 December 2026

Times are Sydney time (AEDT). All five Sydney servers are running on Puck B1572.4.

## Short version for players

- **League 2 is back online**, updated to the new version of Puck, with the same mods and settings as League.
- **Goalie practice is back** on League, League 2 and Public 1. In warmup, take a goalie spot and type `/gp` to start or stop.
  Press F6 for the settings.
- **Goalie side swapping is fixed** on Public 1. If you're the only goalie, you now swap sides properly.
- **AI goalies on Public 1 follow simple rules during a match:**
  - One or two human goalies: no AI goalies.
  - No human goalies: an AI goalie in each net. They come back as soon as the last human leaves goal.

## Changes by server

| Server | What changed | Last restart |
|---|---|---|
| **League** | Fixed goalie plugin, goalie practice mode | 12:17 |
| **League 2** | Updated to B1572.4 and brought back online; settings, mods and admins matched to League; fixed goalie plugin, goalie practice mode | 12:17 |
| **Public 1** | Fixed goalie plugin, goalie practice mode | 12:17 |
| **PUGS** | Restarted to load the latest MaxPractice update; no settings changed | about 10:50 |
| **Testing/Dev Server** | Fixed goalie plugin, 7 settings aligned with the other servers, one admin added, goalie practice mode | 12:13 |

League, Public 1 and the Testing/Dev Server also got the MaxPractice update at about 10:50.

## Goalie plugin (SingleGoalieDoma)

**The problem:** since the game update, the plugin counted MaxPractice's AI goalies as real ones. A lone human goalie
didn't swap sides while an AI goalie was on the ice.

**The fix:** a patched build, now on League, League 2, Public 1 and the Testing/Dev Server. PUGS doesn't run this plugin.

| Humans in goal | AI goalies | Side swapping |
|---|---|---|
| 1 | None | Yes |
| 2 | None | No |
| 0 | One in each net | – |

- These rules apply during matches while single-goalie mode is on. It's always on for Public 1 and the Testing/Dev Server,
  and off by default on League and League 2.
- AI goalies only appear where they're enabled. They're off on League and League 2.
- In warmup, an AI goalie can still be in the other net while one human practises. If a human leaves goal, that net
  refills straight away instead of after up to 5 seconds.
- During the pre-game countdown, AI goalies come back at the faceoff, when the players spawn.
- A goalie keeps their stamina when they're swapped.

## Goalie practice mode

The old plugin's hard goalie practice, ported to B1572 and added to the goalie plugin. It's on
League, League 2, Public 1 and the Testing/Dev Server. PUGS doesn't run this plugin.

- In warmup, a goalie types `/goaliepractice` or `/gp` to start or stop. Pucks are passed and shot at their net after a
  3-second countdown, with unlimited stamina and a save count.
- Press F6 to change shots, passes, speed and timing (the menu is part of OPL Companion).
- It stops when the goalie leaves goal or disconnects, or when the match starts.
- Settings are in `/config/HardGoaliePractice.json`, the same file as before.
- First test, one player for 20 seconds: four pucks fired, all cleared, no errors, and the AI goalie came back at once
  when the player left. Not tested in game yet: the F6 menu, stopping with `/gp`, and longer sessions.

## League 2

- Updated from the old game build (B1235), which it had been stopped on since 7 December, and started again at 10:44.
- League and League 2 now have the same settings, apart from server name and port. Future changes go to both.
- It has the current message board, including the Season 5 page.

## Testing/Dev Server settings

Changed to match League, PUGS and Public 1:

| File | Setting | Old | New |
|---|---|---|---|
| `OPLSkating.json` | `PowerStanceTurnBoost` | 1.4 | 0.95 |
| `OPLSkating.json` | `TackleSpeedThreshold` | 8.5 | 7.9 |
| `OPLSkating.json` | `TackleForceThreshold` | 7.0 | 5.0 |
| `OPLSkating.json` | `TackleForceMultiplier` | 0.07 | 0.5 |
| `maxpractice.json` | `RinkSheetNetsEatPucks` | true | false |
| `CompetitiveAdjustments.json` | `EnableTwistWhileSliding` | true | false |
| `CompetitiveAdjustments.json` | `SoftenBodyHits` | false | true |

## Still to do

- **Goalie plugin:** tested by one player on the Testing/Dev Server. Check Public 1's log after a few real matches,
  especially with two human goalies.
- **Goalie practice:** confirm the F6 menu, stopping with `/gp`, and longer sessions in game.
- **Public (Brisbane):** still offline. Its 700 MiB memory and disk limits are probably too small for the new version, so
  the host needs to raise them first.
- **RGM:** still offline, waiting for an OPLGamemodes version that supports B1572.
- **Ruleset mod:** still logs errors when AI goalies spawn. They come from the mod itself, so its author needs to fix them.
- **Testing/Dev Server:** still has the older message board without the Season 5 page.
