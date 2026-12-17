# AI Cleaner

A small Windows app that shows what **Claude** (Claude Code, Claude Desktop) and **Codex / ChatGPT** left on your disk, explains each item in plain words, and deletes only what you approve.

One `.exe`, about 100 KB. No installer, no runtime to download, no network access.

## Who it is for

| You say | The app answers |
|---|---|
| "What is this folder? Can I delete it?" | Every item says what it is and what you lose, with a **Safe to delete** or **Check first** label. |
| "I just want my space back." | It scans on start and pre-selects only the safe items. One button cleans them. |
| "Show me the list first, I'll approve." | Nothing is deleted before a confirmation that lists every item and its size. |
| "I quit Claude but still use Codex." | Items are grouped by app, with *Select all / none* per app. |
| "Don't break my login, skills or memory." | Those are not in the scan list at all. Default is the Recycle Bin, not permanent delete. |
| "What did I delete earlier?" | A summary after each cleanup, and a **History** log. |
| "Only the old stuff." | Age filter: any age, or older than 7 / 30 / 90 days. |

## Use

1. Download `AICleaner.exe` from Releases and run it. Windows SmartScreen may warn because the file is unsigned: *More info → Run anyway*, or build it yourself (below).
2. Review the list. Tick what you want gone.
3. Press **Clean** and confirm.

Close Claude and Codex first. Files they hold open are skipped and reported.

## What it scans

| App | Safe to delete | Check first |
|---|---|---|
| Claude Code | CLI cache, paste cache, shell snapshots, session env, debug, telemetry | Conversation transcripts, temp work files, uploads, file edit checkpoints |
| Claude Desktop | Web / GPU caches, crash dumps, logs | Cowork VM image, Cowork session files, bundled Claude Code downloads |
| Codex / ChatGPT | Cache, tmp, logs, app web / GPU caches | Session transcripts, archived sessions, generated images, temp git clones, artifact sessions, `Documents\Codex` work folders |

The exact folder list is the `Targets()` function at the top of [`src/AICleaner.cs`](src/AICleaner.cs). Adding an item is one line.

## What it never touches

- Logins and tokens (`.credentials.json`, `auth.json`)
- Settings (`settings.json`, `config.toml`, `CLAUDE.md`, `AGENTS.md`)
- Skills, plugins, agents, hooks
- Memory: `memory` folders inside Claude Code projects are skipped even when transcripts are deleted
- Anything reached through a junction or symlink
- Codex's SQLite databases

One exception to know about: *Cowork session files* (marked **Check first**) contain each session's own copy of its login file.

## Safety model

- Only the folders in `Targets()` are ever opened.
- **Check first** items are never pre-selected.
- Recycle Bin is the default. Space comes back when you empty the bin. Files too large for the bin are deleted directly by Windows.
- The result is counted from what is really gone afterwards, not from what was attempted.
- History is written to `%LOCALAPPDATA%\AICleaner\history.log`.

## Build

Needs only Windows 10/11 (uses the C# compiler that ships with .NET Framework 4.x):

```
build.cmd
```

This compiles `AICleaner.exe` and runs the self-test (`AICleaner.exe --selftest`, exit code 0 = pass). The self-test covers path expansion, the age filter, skipped folders, junction safety, both delete modes and empty-folder cleanup, inside a throwaway temp folder.

## Limits

- Windows x64 only.
- English UI only.
- Loose files directly in `%TEMP%` (for example `claude_*.py`) are not scanned, only the folders listed.

## License

MIT
