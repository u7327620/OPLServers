---
name: deploy
description: Deploy a config change or plugin .dll to one or more OPL Puck servers and restart them so it loads. Use when the user wants to update, change, install or roll out a config, mod or plugin on the servers.
---

# Deploy config / DLL to OPL Puck servers

A deployment is always: **pull → edit or stage → dry-run → ASK → push -Apply → ASK → restart → verify**.
Never skip an ASK step (see CLAUDE.md Rule #1). If the user already said "deploy and restart" in this same request,
still show the dry run and get a yes before the first `-Apply`.

**Testing/Dev Server (`syd2-pugs2`) exception:** skip the ASK steps for anything implicit in the user's request, and
ask only for what isn't (see CLAUDE.md Rule #1). Run it in its own `-Apply` command, separate from other servers.

Read `docs/server-differences.md` first. It lists the per-server values that must survive every deploy.

## 1. Resolve targets
Map what the user said to `-Server` values (alias / role / `all`). The user names servers like this:

| User's name | Alias | Role |
|---|---|---|
| League 1 | `syd4-league` | league |
| League 2 | `syd3-league2` | league |
| Pugs 1 | `syd2-pugs` | pugs |
| Pugs 2 | `syd2-pugs2` | pugs |
| Public 1 | `syd1-public` | public |
| Public Brisbane | `bne2-public` | public |
| RGM | `sydx-public2` | public |

- **RGM and Pugs 2 are test servers: leave them out** unless the user names them. Roles and `all` include them
  (`-Server public` includes RGM, `-Server pugs` includes Pugs 2), so pass an explicit alias list instead, e.g.
  `syd4-league,syd3-league2,syd2-pugs,syd1-public,bne2-public`.
- Some settings must be the same on every server (see "Settings that are the same everywhere by decision" in the doc).
  When touching one of those files, check those keys too and mention any server still wrong.
- If it's ambiguous, ask which servers. Run `.\scripts\status.ps1 -Server <targets>` to confirm state and uptime.

## 2. Get the current live file
Others change the servers through the panel, outside this repo. Pull right before editing, even if `mirror\` already
has a copy from earlier in the session.

- **Config change:** `.\scripts\pull.ps1 -Server <targets> -Path <remote path>`, then edit `mirror\<alias>\<path>`.
  - **Patch only the keys you mean to change**, on each server's own copy. Never copy one server's config over
    another's. Values deliberately differ by server, e.g. goalie AI/voting (competitive vs casual), RGM's rule set and
    `FixedDeltaTime`, ShootingDrill cooldowns (private vs public). See the doc.
  - Plugin configs live in subfolders: `/config/OPLCompModsPatch/OPLCompModsPatch.json`,
    `/config/OPLServerOptimiser/OPLServerOptimiser.json`, `/config/ShootingDrill/ShootingDrillConfig.json`,
    `/config/OPLCelebrationStamina/OPLCelebrationStamina.json`, `/config/SmartAIGoalies/SmartAIGoalies.json` (Pugs 2).
    Root-level `CompetitiveAdjustments.json`, `maxpractice.json`, `HardGoaliePractice.json`,
    `oomtm450_ruleset_serverconfig.json` etc. stay in `/config/`. Never edit `Backups/` or `Archived Configs/`.
  - **Pugs 1 (`syd2-pugs`) CompetitiveAdjustments:** OPLGamemodes swaps the live file with
    `CompetitiveAdjustments.default.json` / `.tweaks.json`. Edit all three or the change gets reverted.
  - If the user decides a value should be the same everywhere, check every server, not only the ones that look wrong.
- **New DLL:** the user provides the file. Copy it into `artifacts\` and use `-Local artifacts\<name>.dll`.
  Check the remote folder with `ls.ps1` first. Keep each server's enabled/disabled state: some plugins are
  deliberately `.dll.disabled` (e.g. OPLCelebrationStamina on RGM). Upload to the name that's actually there or ask.
  All servers normally run the same DLL build; if one is behind, say so.

## 3. Dry run
`.\scripts\push.ps1 -Server <targets> -Path <remote path> [-Local ...]` (no `-Apply`). Show the user:
- the diff per server (text) or old→new size and hash (DLL), and confirm only the intended lines change
- the list of servers, flagging league servers (matches may be running)
- that a restart will follow, and that players on those servers will be disconnected

`-Apply` re-downloads and uploads straight away; it doesn't compare against what the dry run showed. If time has
passed since the dry run, run it again right before applying.

## 4. ASK, then upload
Ask: "Upload this to <servers>?" Wait for an explicit yes. Then run the same command with `-Apply`.
Report the backup paths and "UPLOADED + VERIFIED" per server. If any server fails verification, stop and report.
Don't restart anything.

## 5. ASK, then restart
Before asking, check what a restart will pull in: **Steam Workshop mods update themselves on server start**, but
plugin DLLs only change when uploaded. If a server's DLLs are older than the other servers', a restart can make its
plugins reject the new Workshop build (Public 1, 2026-12-01: `OPLCompModsPatch Plugin: Deactivated | Required
dependency did not become ready`). Warn the user and pair the DLL update with that restart.

Ask: "Restart <servers> now to load it?" (the user may want to wait until a match ends). On yes:
`.\scripts\power.ps1 -Server <targets> -Signal restart -Apply -Wait`. Report the final state per server.
If a server isn't `running` after the wait, say so and offer a rollback (the `rollback` skill). Don't retry restarts on your own.

## 6. Verify
Read `/Logs/Puck.log` on each restarted server (the log starts fresh on every start; timestamps are UTC). Check:
- `Plugin: Loaded | version=...` for every plugin, with the versions you expect
- no `Plugin: Deactivated`, no `Builds.Find` / `Feature validation failed`
- config migration lines (`Config: Migrated`, `COMPADJUST ... upgraded`) if a new plugin version was deployed;
  then re-pull the migrated config and confirm per-server values survived.

## 7. Record
- Commit the changed `mirror\` files with a message like `deploy: <what> to <servers>`. That's local git only, never push.
  Before committing, check the staged files for secrets: `password` in `server_config.json` (set on leagues and pugs),
  `EditorPassword` in `CompetitiveAdjustments*.json` (set on every server), `RemoteUploadAuthToken` in
  `doma_stats/serverconfig.json` (Pugs 1). Stop and ask if any are staged.
- If an intentional difference changed or the user decided something, update `docs/server-differences.md`.
- If you learned something about the server file layout, update the "Server file layout" section in CLAUDE.md.
