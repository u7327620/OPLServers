# Match analyzer

Reads `.puckreplay` files and reports what changed in how each team played between games. Python 3 only, no packages.

```
python tools/match-analyzer/compare.py --before G1.puckreplay --after G2.puckreplay --teams Blue Red -o match-reports/out.html
```

`--before` and `--after` each take several replays, so losses vs wins works too. Teams are matched by roster (colours may
swap); the first `--teams` name is whoever played Blue in the first `--before` replay. `--labels` renames the two sides.
Reports and replays contain player names and Steam IDs: both are gitignored. Keep them out of the public repo.

| File | Does |
|---|---|
| `puckreplay.py` | Decodes the replay container (PRB1 v5-v7, written by PuckReplayMod and OPLReplayRecorder) |
| `analyze.py` | Possession, touches, passes, entries, exits, shots, turnovers and team shape for one game |
| `compare.py` | Style numbers for two sets of games, a noise test, the report |
| `report.html.tmpl` | The report page |

## Facts it relies on

- 30 frames/s of every body, stick and puck. x is across the rink (about +/-22.5 m), z is goal to goal. Blue lines are at
  |z| = 13, goal lines at about 40. Ends don't switch between periods.
- **The stats mod's play-by-play CSV has Blue and Red the wrong way round** (`team == 2 ? "Blue"`, but the game's enum is
  Blue = 1, Red = 2). Still so on 2026-12-12 (B1572). Its `_stats.json` is right. Coordinates are fine.

## Accuracy

Checked on one League 2 game with both a replay and a CSV (2026-12-03): 32 of 35 shots match a CSV shot, 15 of the mod's
17 on-net shots are found, and possession agrees in 87% of seconds where the CSV names a single team. Passes are counted
more strictly (84 vs 139; a pass here must travel 4 m). Entries, exits and turnovers have not been checked against video.

## Limits

- Changes are judged by resampling 45 s blocks of play. One game per side only shows large changes; pool more games.
- The score (playing from ahead or behind), opponent strength and extra time are not separated out.
- The replay mod has no B1572 build and is disabled on every server, so games since the 2026-12-08 update have only the CSV
  until `plugins/OPLReplayRecorder` is on that server. It records the same format (League, League 2 and Testing/Dev Server since 2026-12-13).
