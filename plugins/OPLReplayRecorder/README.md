# OPLReplayRecorder

Server-only plugin that records every game to a `.puckreplay` file. It replaces the recording half of the Workshop mod
PuckReplayMod (3726818657), which can't load on B1572. Files are in the same format, so the mod's own loader and
the match analyzer (separate repo, `opl-match-analyzer`) read them. There is no replay viewer, no voting and no manual start.

- Starts when a game leaves warmup, stops at game over, on a return to warmup, or when the server stops.
- Saves to `/PuckReplayMod/Replays/server_replay_<UTC date>_<UTC time>.puckreplay`, about 2 MB per minute of 5v5.
- A game that ends early is kept if it ran at least `minimumReplayTimeSeconds`.
- After a crash or kill, the next start keeps what was recorded as `..._partial.puckreplay`. It has no index, so the
  analyzer reads it but PuckReplayMod's loader does not.
- Any recording error stops that recording with a log warning and leaves the game alone.

Settings come from PuckReplayMod's `/config/puck_replay_mod_config.json`, read once at start and never written. Used keys:
`recordingRate`, `storageLimitMb` (oldest replays are deleted past it), `announceRecordingStatus`,
`startRecordingOnGameStart.enabled` / `.minimumPlayersRequired` (bots don't count), and
`endRecordingOnGameEnd.minimumReplayTimeSeconds`. With no config file it records every game with at least 1 player.

League and League 2 use `storageLimitMb` 6000, because their disks are limited to 10,000 MB (the old 10240 would never prune).

Replays hold player names and Steam IDs. Never commit them (`*.puckreplay` is gitignored).

## Public replay list

League match replays are shared publicly in the Google Drive folder
[OPL S5 Replays](https://drive.google.com/drive/folders/1lganpF5uXWffEvudsmbSWopbXSXxMZTM?usp=drive_link)
(subfolders `Division 1` and `Division 2`). It's owned by the `oplstatsshare` account, anyone with the link can
view it, and uploads are manual: nothing here writes to it.

## Build

Copy `/Puck_Data/Managed/Puck.dll` and `Puck.Core.dll` from a live server into one folder, then from this folder:

```powershell
dotnet build -c Release -p:Live="C:\path\to\that\folder" -o ..\..\artifacts\OPLReplayRecorder
```

Deploy to `/Plugins/OPLReplayRecorder/OPLReplayRecorder.dll` and restart. The log should show
`[OPLReplayRecorder] Recording every game at 30 Hz` and `Enabled 1.0.0.`

## Tested 2026-12-13

- Three real league replays rewritten through `ReplayWriter` and read back with PuckReplayMod 1.0.1's loader: every value equal.
- Bot games on a private local B1572 server: full game, short game (discarded), early end, shutdown and hard kill mid-game.
  About 200 fps with 9 bots while recording, the same as without.
- One-minute game with one player on the Testing/Dev Server. Not yet tested with a full 5v5 of real players.
