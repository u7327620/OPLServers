# Running mods as of 2026-12-03

What each of the 7 OPL Puck servers had loaded on 2026-12-03.

Sources, read live from each server: `/server_config.json` (Workshop mod list), `/Plugins/`,
`/steamapps/workshop/content/2994020/` and `/Logs/Puck.log` from the server's last start. No log has errors,
exceptions, failures, unloads or `Deactivated` lines, and on every server the number of Workshop mods the server said it
was waiting for matches the number that loaded.

| Server | Alias | Last start (UTC) | Plugin DLLs | Workshop mods |
|---|---|---|---|---|
| League 1 | `syd4-league` | 2026-12-02 22:40 | 6 | 9 |
| League 2 | `syd3-league2` | 2026-12-02 11:27 | 6 | 9 |
| Pugs 1 | `syd2-pugs` | 2026-12-02 22:40 | 6 | 10 |
| Pugs 2 (test) | `syd2-pugs2` | 2026-12-02 10:20 | 7 | 10 |
| Public 1 | `syd1-public` | 2026-12-02 22:40 | 6 | 7 |
| Public Brisbane | `bne2-public` | 2026-12-02 22:40 | 6 | 7 |
| RGM (test) | `sydx-public2` | 2026-12-02 06:22 | 5 | 7 |

Key: ✅ loaded · `off` listed in `server_config.json` with `isEnabled: false` · blank: not in `server_config.json`.

## Plugin DLLs (`/Plugins/<Name>/`)

| Plugin | Version | League 1 | League 2 | Pugs 1 | Pugs 2 | Public 1 | Brisbane | RGM |
|---|---|---|---|---|---|---|---|---|
| DomaGoaliePracTough | — ¹ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| OPLCelebrationStamina | 1.2.5 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | `off` ² |
| OPLCompModsPatch | 1.1.1 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| OPLServerOptimiser | 1.19.1 (Pugs 2: **1.22.0**) | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| ServerProfiler | 0.11.2 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| ShootingDrill | 1.14.7 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| SmartAIGoalies | 1.8.105 | | | | ✅ | | | |

¹ Doesn't log `Plugin: Loaded`; it logs `[HardGoaliePractice] Enabled.`<br>
² The DLL is renamed `OPLCelebrationStamina.dll.disabled` on RGM, deliberately.

## Workshop mods (`server_config.json`)

"Client" means `isClientRequired: true` (players must have it installed) on the servers where it's enabled.

| Workshop ID | Mod (DLL) | Client | League 1 | League 2 | Pugs 1 | Pugs 2 | Public 1 | Brisbane | RGM |
|---|---|---|---|---|---|---|---|---|---|
| 3501446576 | oomtm450PuckMod_Ruleset | no | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | `off` |
| 3646785422 | MaxPractice | no | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3670938826 | CompetitiveSkating (v1041) | **yes** | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3689734278 | CompetitiveAdjustments | **yes** | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3645580203 | MuteMod | no | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3726105987 | OPLServerBanners (1.2.0) | **yes** | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3746424801 | DomaSpeedometer (0.1.0) | no | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3571959574 | DomaStatsBranch | **yes** | ✅ | ✅ | ✅ | ✅ | `off` | `off` | `off` |
| 3726818657 | PuckReplayMod | no | ✅ | ✅ | `off` | | | | |
| 3826793499 | OPLGamemodes | **yes** | | | ✅ | ✅ | | | ✅ |
| 3823202581 | OPLSkillTrees | **yes** | | | | ✅ | | | |
| 3630067097 | ShootoutMod (v3.0.0) | no | `off` | `off` | ✅ | `off` | `off` | `off` | `off` |
| 3683931648 | DomaWaterBottle | no | `off` | `off` | | `off` | `off` | `off` | `off` |
| 3608968085 | oomtm450PuckMod_Stats | no | `off` | `off` | `off` | | | | |
| 3721801263 | unknown (not downloaded on any server) | no | `off` | `off` | `off` | | | | |
| 3827499220 | OPLLARPExtensions | no | | | | | | | `off` |

Some `off` entries have no folder on disk (for example DomaWaterBottle on Pugs 2 and RGM). That's harmless: disabled
mods aren't downloaded.

## Leftover Workshop folders

These are on disk but not in `server_config.json`, so they don't load. They're old downloads that can be ignored.

| Server | Workshop ID: DLL |
|---|---|
| League 1 | none |
| League 2 | 3491056040: GAFURIXCustomMOTD · 3493574112: ToasterConnectWhileFull · 3497097214: VotePause · 3497344177: VoteForfeit · 3499508717: GoalieAutoSwitcher · 3502174926: oomtm450PuckMod_SteamIdFix · 3510279802: CompetitivePuckTweaks · 3510279949: CompetitiveCompanion · 3561076649: oomtm450PuckMod_Stats · 3563507313: FasterStickSpeed · 3570169977: Doma_StatsMod · 3573683763: VotePause_DomaAlt · 3611917376: Dashfall · 3664560403: ShotTracker · 3672759933: (no DLL) · 3672761027: SprintAccelerationFix · 3675882707: MyPuckMod · 3767844366: AIGoalies |
| Pugs 1 | none |
| Pugs 2 | 3726818657: PuckReplayMod |
| Public 1 | 3493574112: ToasterConnectWhileFull · 3497344177: VoteForfeit · 3499508717: GoalieAutoSwitcher · 3561076649: oomtm450PuckMod_Stats · 3573683763: VotePause_DomaAlt |
| Brisbane | 3491056040: GAFURIXCustomMOTD · 3493574112: ToasterConnectWhileFull · 3497344177: VoteForfeit · 3499508717: GoalieAutoSwitcher · 3502174926: oomtm450PuckMod_SteamIdFix · 3573683763: VotePause_DomaAlt · 3765651660: DomaWaterBottle (a second copy) |
| RGM | 3771611279: NetworkPerfServer · 3796023079: AiDefenderMod |
