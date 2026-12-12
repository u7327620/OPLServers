# Running mods as of 2026-12-11 (Puck B1572.4)

Read live from each server's `/Logs/Puck.log`, `/Plugins/` and `/server_config.json`. The previous snapshot is
`running-mods-2026-12-03.md` (7 servers, before the update).

**Update 2026-12-12 (23:44 to 23:50 UTC on the 11th):** League 2 was updated and started with League's mods and settings.
League, Pugs 1, Public 1 and Pugs 2 were restarted to load the MaxPractice update of 2026-12-11. All 5 are ready on
B1572.4 with every mod enabled, and Pugs 2 is now on the same mod versions as the rest. The tables below are from before that.

| Server | Alias | Last start (UTC) | State |
|---|---|---|---|
| League 1 | `syd4-league` | 2026-12-11 07:33 | running, 9 server mods (ShootoutMod turned on at this restart) |
| Pugs 1 | `syd2-pugs` | 2026-12-11 00:14 | running, all 8 server mods ready |
| Public 1 | `syd1-public` | 2026-12-11 00:14 | running, all 8 server mods ready |
| Pugs 2 (test) | `syd2-pugs2` | 2026-12-09 12:15 | running, all 8 server mods ready |
| League 2, Public Brisbane, RGM | | | **offline**, stopped 2026-12-07 11:44, still on game build B1235 |

## Workshop mods (enabled)

| Workshop ID | Mod | Version | League 1 | Pugs 1 | Public 1 | Pugs 2 |
|---|---|---|---|---|---|---|
| 3852831074 | OPLSkating (Competitive Skating v1041 physics) | 1.1.2 (Pugs 2: 1.1.1) | ✅ | ✅ | ✅ | ✅ |
| 3689734278 | CompetitiveAdjustments (config v34) | | ✅ | ✅ | ✅ | ✅ |
| 3726105987 | OPLServerBanners | 1.3.0 | ✅ | ✅ | ✅ | ✅ |
| 3746424801 | DomaSpeedometer | 0.1.0 | ✅ | ✅ | ✅ | ✅ |
| 3645580203 | MuteMod | | ✅ | ✅ | ✅ | ✅ |
| 3646785422 | MaxPractice | | ✅ | ✅ | ✅ | ✅ |
| 3501446576 | oomtm450_ruleset | built for 1572 ¹ | ✅ | ✅ | ✅ | ✅ |
| 3571959574 | DomaStatsBranch | | ✅ | ✅ | | |
| 3630067097 | ShootoutMod | 3.0.0 | ✅ | | | |
| 3683931648 | DomaWaterBottle | 1.1.1 (Pugs 2: 1.1.0) | | | ✅ | ✅ |

¹ Logs `Server game version is 1572.4 and not 1572 !` on every server but enables. On Public 1 it throws repeated
`NullReferenceException`s in `Player_Server_SpawnCharacter_Patch` / `FaceOffPlayerUnfreezer.RegisterPlayerDelayed`
(~100 since start). It's a Workshop mod, so the fix has to come from its author.

No longer loaded anywhere: CompetitiveSkating (3670938826, replaced by OPLSkating), OPLGamemodes, OPLSkillTrees,
PuckReplayMod. The last three have no `B1572/` build (not updated since October or earlier). The message board is part
of OPLServerBanners (OPL Companion), so it's still available.

## Plugins

New loader behaviour in B1572: the game looks for `/Plugins/<Name>/B1572/` (and `/steamapps/.../<id>/B1572/`) first and
logs a harmless `has no B1572 directory, loading ... instead` warning when the files are in the folder root.

| Plugin | League 1 | Pugs 1 | Public 1 | Pugs 2 |
|---|---|---|---|---|
| SingleGoalieDoma | ✅ fixed build, since 2026-12-12 (League 2 too) | ❌ folder empty | ✅ fixed build, since 2026-12-12 | ✅ fixed build, since 2026-12-12 |
| DomaGoaliePracTough, OPLCelebrationStamina, OPLCompModsPatch, OPLServerOptimiser, ServerProfiler, ShootingDrill, SmartAIGoalies | archived (`Old Plugins Compiled.tar.gz`) | archived (`EthOldPlugins.tar.gz`) | archived (`ETH Old Optimisation Mods + ShootingDrill.tar.gz`) | `.dll.disabled`, not loaded |

On League 1 the loader also treats `/Plugins/Old Plugins/` (holding only the archive) as a plugin; harmless.

## Other errors in the logs

- `[ServerManager] Error parsing message from <ip>`: internet scanners hitting the game port. Harmless.
- Pugs 1: 8 `NullReferenceException`s in the game's own `Stick/PlayerBody.ApplyCustomizations`. Not mod-related.
