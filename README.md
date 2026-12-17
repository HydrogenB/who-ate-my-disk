# Who Ate My Disk?

**Your AI coding agents are eating your SSD.**

Find out what Claude Code, Claude Desktop and Codex / ChatGPT left on your PC, in plain words, and take the space back.

![My AI agents ate 29.52 GB of my disk](assets/bill.png)

- See every leftover, what it is, and what you lose if you delete it.
- Nothing is deleted until you approve a list.
- Logins, settings, skills, plugins and memory are never touched.
- Your data stays on your machine. No account, no API key, no telemetry, no network access.
- One `.exe`, about 150 KB. No installer, no runtime to download.

**How much did yours eat?**

## Try it

1. Download `WhoAteMyDisk.exe` from Releases and run it. It scans on start and deletes nothing.
2. Press **Share my bill** to get the image above for your own machine. It contains app names and sizes only: no paths, user names or project names.
3. Tick what you want gone, press **Clean**, confirm.

Windows SmartScreen may warn because the file is unsigned: *More info → Run anyway*, or build it yourself (below).
Close Claude and Codex before cleaning. Files they hold open are skipped and reported.

## What you can ask it

| You say | The app answers |
|---|---|
| "What is this folder? Can I delete it?" | Every item says what it is and what you lose, with a **Safe to delete** or **Check first** label. |
| "I just want my space back." | Only the safe items are pre-selected. One button cleans them. |
| "Show me the list first, I'll approve." | A confirmation lists every item and its size before anything happens. |
| "I quit Claude but still use Codex." | Items are grouped by app, with *Select all / none* per app. |
| "Don't break my login, skills or memory." | Those are not in the scan list at all. Default is the Recycle Bin, not permanent delete. |
| "What did I delete earlier?" | A summary after each cleanup, and a **History** log. |
| "Only the old stuff." | Age filter: any age, or older than 7 / 30 / 90 days. |

## What it scans

| App | Safe to delete | Check first |
|---|---|---|
| Claude Code | CLI cache, paste cache, shell snapshots, session env, debug, telemetry | Conversation transcripts, temp work files, uploads, file edit checkpoints |
| Claude Desktop | Web / GPU caches, crash dumps, logs | Cowork VM image, Cowork session files, bundled Claude Code downloads |
| Codex / ChatGPT | Cache, tmp, logs, app web / GPU caches | Session transcripts, archived sessions, generated images, temp git clones, artifact sessions, `Documents\Codex` work folders |

The exact folder list is the `Targets()` function at the top of [`src/WhoAteMyDisk.cs`](src/WhoAteMyDisk.cs). Adding an item is one line.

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
- History is written to `%LOCALAPPDATA%\WhoAteMyDisk\history.log`.

## Command line

```
WhoAteMyDisk.exe --bill bill.png     scan only, write the shareable image
WhoAteMyDisk.exe --selftest          exit code 0 = pass
```

## Build

Needs only Windows 10/11 (uses the C# compiler that ships with .NET Framework 4.x):

```
build.cmd
```

This compiles `WhoAteMyDisk.exe` and runs the self-test, which covers path expansion, the age filter, skipped folders, junction safety, both delete modes and empty-folder cleanup, inside a throwaway temp folder.

## Not built yet

Today the app looks at what is on disk now. It does not watch agents while they work, so it cannot say which session or command created a file. Planned, in this order:

1. Storage receipt per session: what one agent run downloaded, installed and left behind, with the command that caused it and a confidence level for each attribution.
2. Files agents create outside the project: Playwright browsers, package caches, virtual environments, downloaded models, Docker images. These are shared with your own work, so they will never be deleted automatically.
3. Storage budget and a warning on large downloads.
4. More agents (Cursor, Gemini CLI) and macOS.

Other limits: Windows x64 only, English UI only, and loose files directly in `%TEMP%` are not scanned. The mascot has a placeholder idle animation.

## License

MIT
