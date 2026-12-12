---
name: rollback
description: Restore a previous version of a config file or plugin DLL on OPL Puck servers from local backups. Use when a deploy broke a server, a server won't start after an update, or the user asks to undo or revert a change.
---

# Roll back a server file

On the Testing/Dev Server (`syd2-pugs2`) only, skip the ASK steps for anything implicit in the user's request (see
CLAUDE.md Rule #1).

1. Find backups: list `backups\<alias>\` (folders are `yyyyMMdd-HHmmss`, newest last). Each one mirrors the remote path
   of the file that was overwritten at that time. If there's no backup (the deploy added a new file), the fix
   is deleting or renaming that file. Tell the user, because the scripts don't delete; it needs their go-ahead and a manual API call.
2. Dry run: `.\scripts\push.ps1 -Server <alias> -Path <remote path> -Local backups\<alias>\<stamp>\<path>` and show the diff.
3. **ASK** "Restore <file> from <stamp> on <servers>?" Then run the same command with `-Apply`.
   (The push itself backs up the broken version too.)
4. **ASK** to restart, then `.\scripts\power.ps1 -Server <alias> -Signal restart -Apply -Wait`.
5. Commit the mirror change: `rollback: <file> on <servers> to <stamp>`.
