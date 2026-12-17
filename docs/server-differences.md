# Per-server config differences to preserve

Re-verified 2026-12-11 on the 4 running servers, after the game update to **Puck B1572.4**. These differences are
**intentional**. A deploy must change only the keys it means to change (patch per key). Never copy one server's file
onto another.

## Servers

The in-game name and port come from each server's `/server_config.json`. The alias is what the scripts take as `-Server`.

| Name | Script alias | Role | Panel name | In-game name | Port |
|---|---|---|---|---|---|
| **League 1** | `syd4-league` | league | OPL \| Sydney 4 \| League Server | OPL \| League \| Sydney 360Hz | 20006 |
| **League 2** | `syd3-league2` | league | OPL \| Sydney 3 \| League 2 | OPL \| League 2 \| Sydney 360Hz | 20002 |
| **Pugs 1** | `syd2-pugs` | pugs | OPL \| Sydney 2 \| Pugs | OPL \| PUGS \| Sydney 360Hz | 20004 |
| **Public 1** | `syd1-public` | public | OPL \| Sydney 1 \| Public | OPL \| Public 1 \| Sydney 360Hz | 20000 |
| **Pugs 2** (test) | `syd2-pugs2` | test | OPL \| Sydney 2 \| Pugs 2 | OPL \| Testing/Dev Server \| Sydney 360Hz | 20001 |

**Pugs 2 is a test server. Leave it out of rollouts and fixes** unless the user names it. Its role is `test` (since
2026-12-11), so `-Server pugs` no longer includes it; `-Server all` still does.

### Offline (since 2026-12-07)

Still on the panel but stopped, on old game build B1235. Public Brisbane is back in `servers.json` since 2026-12-12 to be
updated. RGM is not: add its entry (identifier below) and `pull` before touching it.

Public Brisbane is on a much smaller host plan than the rest: 700 MiB disk and 700 MiB memory (Sydney: about 10000 / 2000).

| Name | Alias | Panel name | Identifier | Port |
|---|---|---|---|---|
| Public Brisbane | `bne2-public` | OPL \| Brisbane 2 \| Public | `28fadb12` | 27002 |
| RGM (test) | `sydx-public2` | OPL \| Sydney X \| Public 2 | `5324df51` | 20003 |

## League and League 2 must match

Decided by the user 2026-12-12: League and League 2 have the **same settings except `name` and `port`** in
`/server_config.json`. Any settings change to one goes to the other too. This overrides "never copy one server's file
onto another" for this pair. Done and checked on 2026-12-12, after League 2's first start on B1572.4. The tables below
don't list League 2; read its values from the League column. The admin lists match too since 2026-12-12. OPL Stats adds another `post`/`crossbar` pair to `PostNameFilters` in
`doma_stats/serverconfig.json` on every start, so that list differs harmlessly. Per-server data stays separate: `doma_stats/domastats_*.json`, `BlockCounter.json`, `/stats/`.

## Identical on all 4

`/public_game_mode_config.json`, `/config/PakSkatingConfig.json`, `/config/muteconfig.json`,
`/config/OPLServerBanners/SettingsPresets.json`.

`/config/OPLSkating.json` and `/config/OPLServerBanners/serverconfig.json` too, since Pugs 2 was aligned on 2026-12-12
(the user asked for it; it also got the shared `CompetitiveAdjustments.json` values).

Identical on the non-test servers: `/MessageBoard/board.json` (Pugs 2 has an older one without the Season 5 page).

## Plugins (`/Plugins/`)

The old OPL plugin DLLs (OPLCompModsPatch, OPLServerOptimiser, OPLCelebrationStamina, ShootingDrill, ServerProfiler,
DomaGoaliePracTough) were packed into `.tar.gz` archives on 2026-12-08..10 on League 1, Pugs 1 and Public 1. Their
`/config/<Plugin>/` folders are still on disk but nothing reads them.

| | League 1 | Pugs 1 | Public 1 | Pugs 2 |
|---|---|---|---|---|
| SingleGoalieDoma | ✅ (`/Plugins/SingleGoalie/`) | ✅ since 2026-12-17 (`/Plugins/SingleGoalieDoma/`) | ✅ | ✅ |
| Old OPL plugins | archived | archived | archived | `.dll.disabled` since 2026-12-08 |
| SmartAIGoalies | – | – | – | `.dll.disabled` |

**SingleGoalieDoma builds:** since 2026-12-12 Pugs 2, League 1, League 2 and Public 1 (and Pugs 1 since 2026-12-17) all run the same patched build (sha256 `bb330c3e...`;
it logs `AI goalie rules active, no delay` and `Goalie practice ready`). It has the goalie rules below plus hard goalie practice (`/gp`, F6 menu),
which reads `/config/HardGoaliePractice.json`. The build before it, without practice, is `0c86f0b8...`. They replaced the original 2.0.0 (`0a2de27a...`), which counts MaxPractice's AI goalies as real goalies, so a lone goalie doesn't switch sides while an AI goalie is on the ice.

Goalie rules decided by the user 2026-12-12 (during matches, with single goalie mode on): 1 human goalie = no AI goalies
and the human swaps sides; 2 human goalies = no AI, no swapping; no human goalies = AI goalies (where they're enabled),
back at once, with no delay (also in warmup).

## Server identity: `/server_config.json`

`password` is set on League 1, Pugs 1 and Pugs 2 and empty on Public 1. Mod list (Workshop IDs):

| Mod ID | Mod | League 1 | Pugs 1 | Public 1 | Pugs 2 |
|---|---|---|---|---|---|
| 3571959574 | DomaStatsBranch | on, client-req | on, client-req | off | off |
| 3683931648 | DomaWaterBottle | off (listed twice) | off (listed twice) | on, client-req | listed twice: off, then on ¹ |
| 3670938826 | CompetitiveSkating (replaced by OPLSkating) | off | off | – | – |
| 3726818657 | PuckReplayMod | off | off | off | – |
| 3630067097 | ShootoutMod | **on** (since 2026-12-11 07:33 UTC) | off | off | off |
| 3823202581, 3826793499 | OPLSkillTrees, OPLGamemodes | – | – | – | off |

¹ Pugs 2 loads it. The duplicate entries are harmless on the others but untidy.

The rest are **on** on all 4: 3501446576 ruleset, 3646785422 MaxPractice, 3689734278 CompetitiveAdjustments
(client-req), 3645580203 MuteMod, 3726105987 OPLServerBanners (client-req), 3746424801 DomaSpeedometer,
3852831074 OPLSkating (client-req).

## Competitive (League 1, Pugs 1) vs casual (Public 1, Pugs 2)

| Setting | League 1, Pugs 1 | Public 1, Pugs 2 |
|---|---|---|
| `maxpractice.json` `GoalieAIPersistDuringGame` | false | true |
| `maxpractice.json` `EnableGoalieVoting` | false | true |
| `HardGoaliePractice.json` `SingleGoalieAutoSwitchAlwaysEnabled` | false | true |
| `SingleGoalieDoma.json` `SingleGoalieAutoSwitchAlwaysEnabled` | false | true |

## Ruleset: `oomtm450_ruleset_serverconfig.json`

Same on League 1, Public 1 and Pugs 2. Pugs 1: `PushGoalGraceMilliseconds` 250 (200 elsewhere).

## Pugs 1

- OPLGamemodes swaps the live `CompetitiveAdjustments.json` between `CompetitiveAdjustments.default.json` and
  `CompetitiveAdjustments.tweaks.json`. Edit the `.default`/`.tweaks` sources as well as the live file. Note: the
  sources are still `ConfigVersion` 18 while the live file is 34, and OPLGamemodes itself is not in the mod list any
  more, so the swap may no longer happen. Unverified.
- `doma_stats/serverconfig.json` has a `RemoteUploadAuthToken`. **Secret: never commit it** (gitignored).

## Settings that are the same everywhere by decision

Decided 2026-12-02; apply to the non-test servers. Checked 2026-12-11 on League 1, Pugs 1 and Public 1, after the
CompetitiveAdjustments config upgrade to v34:

| Setting | Must be | 2026-12-11 |
|---|---|---|
| `CompetitiveAdjustments.json` `Dashfall.EnableTwistWhileSliding` | false | false on all 3 |
| `CompetitiveAdjustments.json` `CompAdjust.StickSpinFatigueEnabled` | false | false on all 3 |
| `doma_stats/serverconfig.json` `WriteNetworkPerformanceJson` | false | false on League 1, Pugs 1; **true on Public 1** (DomaStats is off there, so no effect) |

## Not differences

- `CompetitiveAdjustments_<date>_upgrade.json`: copies the mod leaves when it upgrades its config. Don't push to them.
- `/config/Archived Configs/`, `/config/*/Backups/`: not live.
