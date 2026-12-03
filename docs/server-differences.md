# Per-server config differences to preserve

Re-verified 2026-12-02 ~17:30 AEDT, after all 7 servers were on the new plugin DLLs. These differences are
**intentional**. A deploy must change only the keys it means to change (patch per key). Never copy one server's file
onto another.

## Server names

The in-game name and port come from each server's `/server_config.json`. The alias is what the scripts take as `-Server`.

| Name | Script alias | Role | Panel name | In-game name | Port |
|---|---|---|---|---|---|
| **League 1** | `syd4-league` | league | OPL \| Sydney 4 \| League Server | OPL \| League \| Sydney 360Hz | 20006 |
| **League 2** | `syd3-league2` | league | OPL \| Sydney 3 \| League 2 | OPL \| League 2 \| Sydney 360Hz | 20002 |
| **Pugs 1** | `syd2-pugs` | pugs | OPL \| Sydney 2 \| Pugs | OPL \| PUGS \| Sydney 360Hz | 20004 |
| **Pugs 2** | `syd2-pugs2` | pugs | OPL \| Sydney 2 \| Pugs 2 | OPL \| PUGS 2 \| Sydney 360Hz | 20001 |
| **Public 1** | `syd1-public` | public | OPL \| Sydney 1 \| Public | OPL \| Public 1 \| Sydney 360Hz | 20000 |
| **Public Brisbane** | `bne2-public` | public | OPL \| Brisbane 2 \| Public | OPL \| Public \| Brisbane 360Hz | 27002 |
| **RGM** | `sydx-public2` | public | OPL \| Sydney X \| Public 2 | OPL \| RGM \| Sydney 360Hz | 20003 |

**RGM and Pugs 2 are test servers. Leave them out of rollouts and fixes** (user, 2026-12-02); only touch them when the
user names them. RGM's panel name is still "Public 2", and its alias is `sydx-public2` with role `public`, so
`-Server public` includes it. Pugs 2 has role `pugs`, so `-Server pugs` includes it too.

## Layout note

The current plugin versions keep their configs in per-plugin subfolders and migrate old root files there on start:
`/config/OPLCompModsPatch/`, `/config/OPLServerOptimiser/`, `/config/ShootingDrill/`, `/config/OPLCelebrationStamina/`,
`/config/SmartAIGoalies/`, each with a `Backups/` folder. Retired configs (shootout, Goalie Bottles, Sprint Acceleration
Fix, and on Pugs 1 and Pugs 2 the replay mod) live in `/config/Archived Configs/`. Don't edit files in `Backups/` or
`Archived Configs/`.

## Identical on all 7 (safe to push one version everywhere)

`/start_server.sh`, `/public_game_mode_config.json`, `/config/PakSkatingConfig.json`, `/config/muteconfig.json`,
`/config/OPLServerOptimiser/OPLServerOptimiser.json`,
`/config/OPLCelebrationStamina/OPLCelebrationStamina.json`, `/config/OPLServerBanners/SettingsPresets.json`.

`/config/OPLCompModsPatch/OPLCompModsPatch.json` is identical on all 7 except `DisableCrouchTwist`, which is `false` on the
5 non-test servers and `true` on RGM and Pugs 2 (see "Settings that are the same everywhere by decision").

Plugin DLLs are the same build on all 7, with these exceptions:
- RGM: `OPLCelebrationStamina.dll.disabled` (disabled; enabled everywhere else). Intentional: RGM is a test server.
- Pugs 2: `SmartAIGoalies` plugin (only server that has it).

## Server identity: `/server_config.json`

`name` and `port` are in the table above. `password` is set on League 1, League 2, Pugs 1 and Pugs 2 (Pugs 2 has a
different one) and empty on Public 1, Public Brisbane and RGM. All other fields except the mod list are the same on all 7.

Mod list (Workshop IDs) is per server:

| Mod ID | League 1 | League 2 | Pugs 1 | Pugs 2 | Public 1 | Public Brisbane | RGM |
|---|---|---|---|---|---|---|---|
| 3571959574 | on, client-req | on, client-req | on, client-req | on, client-req | off | off | off |
| 3726818657 | on | on | off | – | – | – | – |
| 3630067097 | off | off | **on** | off | off | off | off |
| 3826793499 (likely OPLGamemodes) | – | – | on | on | – | – | on |
| 3823202581 | – | – | – | on | – | – | – |
| 3827499220 | – | – | – | – | – | – | off |
| 3683931648 | off | off | – | off | off | off | off |
| 3501446576 | on | on | on | on | on | on | **off** |
| 3721801263, 3608968085 | off | off | off | – | – | – | – |

## Competitive (League 1, League 2, Pugs 1) vs casual (Pugs 2, Public 1, Public Brisbane, RGM)

| Setting | League 1, League 2, Pugs 1 | Pugs 2, Public 1, Public Brisbane, RGM |
|---|---|---|
| `maxpractice.json` `GoalieAIPersistDuringGame` | false | true |
| `maxpractice.json` `EnableGoalieVoting` | false | true |
| `HardGoaliePractice.json` `SingleGoalieAutoSwitchAlwaysEnabled` | false | true |

## Private (leagues, pugs) vs open (Public 1, Public Brisbane, RGM)

| Setting | League 1, League 2, Pugs 1, Pugs 2 | Public 1, Public Brisbane, RGM |
|---|---|---|
| `ShootingDrill/ShootingDrillConfig.json` `Server.RequestCooldownSeconds` | 0.5 | 1.0 |
| `ShootingDrill/ShootingDrillConfig.json` `Server.PlayerCountDisableThreshold` | 8 | 10 |

## RGM is the test server (custom game modes)

- `oomtm450_ruleset_serverconfig.json`: rules **on** (offside, icing, high-stick, goalie interference, all penalties,
  `Faceoff.EnableViolations`, `LowerBarriers`). Off on every other server.
- `CompetitiveAdjustments.json` `CompTweaks.FixedDeltaTime` = 0.008 (0.01 elsewhere). Survived the v19 upgrade.
- Own configs: `OPLFights.json`, `OPLLARPExtensions.json`, `OPLNerdStats.json`, `OPLSkillTrees.json`.
- `OPLGamemodes.json`: CTP and roguelite on, its own rarity values.
- `OPLCelebrationStamina` plugin disabled (`.dll.disabled`).

## Pugs servers

- **Pugs 1**: OPLGamemodes swaps the live `CompetitiveAdjustments.json` between `CompetitiveAdjustments.default.json`
  and `CompetitiveAdjustments.tweaks.json` (they differ only in `EnablePuckThroughBodies`). Edit the
  `.default`/`.tweaks` sources as well as the live file, or the swap overwrites the change.
- **Pugs 1**: only server with a live `shootout_config.json` (newer format with vote fields). Archived everywhere else.
- **Pugs 1**: `doma_stats/serverconfig.json` has a `RemoteUploadAuthToken` set and `LogInfo: false`.
  **The token is a secret: never pull this file into `mirror\` unredacted or commit it.**
- **Pugs 2**: `CompTweaks.EnablePuckThroughBodies: true`, `maxpractice.json` `RinkSheetNetsEatPucks: true`,
  `SmartAIGoalies` plugin and config.
- Pugs 1 and Pugs 2 each have their own `OPLGamemodes.json` values (roguelite/tweaks on or off, vote length, rarity
  chances). Pugs 2 has its own `OPLSkillTrees.json`.

## Leagues

- `puck_replay_mod_config.json` is live only on League 1 and League 2 (archived on Pugs 1 and Pugs 2).

## `doma_stats/serverconfig.json`

- Public 1, Public Brisbane and RGM are on an older, shorter version of this file (no
  `WriteNetworkPerformanceJson`/`RemoteUploadGameType`, shorter `PostNameFilters`). Unchanged since September; probably
  drift, not intent.

## Settings that are the same everywhere by decision

All decided 2026-12-02. These apply to the 5 non-test servers; RGM and Pugs 2 are excluded.

| Setting | Must be |
|---|---|
| `CompetitiveAdjustments.json` `Dashfall.EnableTwistWhileSliding` | false |
| `CompetitiveAdjustments.json` `CompAdjust.StickSpinFatigueEnabled` | false |
| `doma_stats/serverconfig.json` `WriteNetworkPerformanceJson` | false |
| `OPLCompModsPatch.json` `RestorationPatches.CompetitiveAdjustments.Movement.DisableCrouchTwist` | false (decided 2026-12-03) |

Uploaded 2026-12-02 19:52 to League 1, League 2, Pugs 1 (live, `.default`, `.tweaks`), Public 1 and Public Brisbane.
In effect on all 5: League 2 restarted 2026-12-02 22:27, the other 4 on 2026-12-03 09:40, all with clean plugin loads.

`DisableCrouchTwist`: when `true`, OPLCompModsPatch skips CompetitiveAdjustments' sliding-twist handler entirely, so
`EnableTwistWhileSliding` is ignored. League 2 was switched live on 2026-12-03 00:34 UTC with the in-game admin command
`/set DisableCrouchTwist false` (applies at once and saves the file). League 1, Pugs 1, Public 1 and Public Brisbane had
the file uploaded 2026-12-03 11:41 AEDT without a restart: they load it on their next start.

`WriteNetworkPerformanceJson` is absent from the older `doma_stats` file on Public 1 and Public Brisbane. Whether a
missing key means off isn't verified; check their logs or add the key as `false`.

## Not yet confirmed as intentional

Nothing open as of 2026-12-02.

## Resolved since the first snapshot

- `CompetitiveAdjustments.json` v18 on RGM and Public Brisbane: both are now v19.
- `OPLCompModsPatch.json` `AirCapApplication` (true on Public Brisbane only): the migrated config no longer has this key
  and the file is identical on all 7.
- Leftover `*_upgrade.json`, `*.previous` and `CompetitiveAdjustments copy.json` files on Public 1, Public Brisbane and
  RGM: gone (moved to `Backups/` or removed).

## Not differences

- `/server_configuration.json`: empty on League 1, League 2 and Public Brisbane; unused.
- `server_config (Temp).json` (Pugs 2): old copy.
