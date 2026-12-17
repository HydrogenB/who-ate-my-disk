# Who Ate My Disk?

**Your AI coding tools are eating your SSD.**

A little assistant for Windows that shows what Claude Code, Claude Desktop and Codex / ChatGPT left on your PC, explains it in plain words, and clears what you approve. Made for people who build things with AI for fun, not for developers.

![My AI agents ate 29.52 GB of my disk](assets/bill.png)

- It looks, then tells you what it found and what it suggests. You say yes or no.
- Nothing is deleted until you approve a list. By default things go to the Recycle Bin first.
- Your logins, settings, skills, plugins and saved memory are never touched.
- No account, no API key, no telemetry. One `.exe`, about 300 KB, nothing to install.

**How much did yours eat?**

![The app](assets/screenshot.png)

## Try it

1. Download `WhoAteMyDisk.exe` from Releases and run it. It looks around and deletes nothing.
2. Press **Share my bill** for a picture of your own total. It has app names and sizes only: no file names, user names or project names.
3. Pick what you want: **Just the junk**, **I stopped using Claude**, **I stopped using Codex**, or **Everything**. Or add single items yourself.
4. Press **Clean up** and confirm.

Windows SmartScreen may warn because the file is unsigned: *More info → Run anyway*, or build it yourself (below).
Close Claude and Codex before cleaning. Files they are using are skipped and reported.

## Two kinds of things

| | What it is | Selected for you? |
|---|---|---|
| **Junk** | Temporary files the apps rebuild by themselves. You lose nothing. | Yes |
| **Your stuff** | Old chats, pictures and files the AI made for you, big downloads. Each one says what you lose. | Never. You decide. |

## Ask in your own words (optional)

Everything above works by itself. If Claude Code or Codex is installed, an **Ask Claude Code** / **Ask Codex** button appears. Turn it on and you can type questions in any language:

- "I need 10 GB back, what should go?"
- "What is the Cowork thing? Do I need it?"

How it works, and what it cannot do:

- It uses the tool you already have, signed in with your own account. No API key.
- It is sent the list of items (names and sizes, no file paths) and your question. Nothing else.
- It runs with its tools switched off and saves no chat of its own, so it leaves no new clutter.
- It can explain and change what is in the plan. It cannot delete anything. Only the **Clean up** button does, after you confirm.

The app itself never goes online. The only network traffic is that tool talking to its own service when you ask.

## What it looks at

| App | Junk | Your stuff |
|---|---|---|
| Claude Code | Cache, pasted text copies, terminal snapshots, session leftovers, debug and usage notes | Old chats, leftover work files, files you attached, undo history |
| Claude Desktop | App and graphics caches, crash reports, logs | Cowork's virtual computer, past Cowork tasks, built-in Claude Code downloads |
| Codex / ChatGPT | Cache, temporary files, logs, app and graphics caches | Old chats, archived chats, pictures Codex made, leftover downloads and work files, files Codex made for you |

The exact folder list is the `Targets()` function at the top of [`src/WhoAteMyDisk.cs`](src/WhoAteMyDisk.cs). Adding an item is one line.

## What it never touches

- Logins and tokens (`.credentials.json`, `auth.json`)
- Settings (`settings.json`, `config.toml`, `CLAUDE.md`, `AGENTS.md`)
- Skills, plugins, agents, hooks
- Memory: `memory` folders inside Claude Code projects are skipped even when old chats are deleted
- Anything reached through a junction or symlink
- Codex's SQLite databases

One exception to know about: *Past Cowork tasks* contain each task's own copy of its login file.

## Safety model

- Only the folders in `Targets()` are ever opened.
- "Your stuff" is never pre-selected by the app. A connected agent is told to add it only when you clearly ask.
- The Recycle Bin is the default. Space comes back when you empty it. Files too large for the bin are deleted directly by Windows.
- The result is counted from what is really gone afterwards, not from what was attempted.
- History is written to `%LOCALAPPDATA%\WhoAteMyDisk\history.log`.

## The mascot

The assistant is drawn as vector layers (`body`, `screen`, `eyes`, `mouth`, `pins`, `crumbs`) and has six states that follow the app: `idle`, `scanning`, `shocked`, `cleaning`, `done`, `error`. The motions live as `M_<state>` storyboards in the source and the layered artwork is in [`assets/mascot.svg`](assets/mascot.svg).

## Command line

```
WhoAteMyDisk.exe --bill bill.png     look only, write the shareable picture
WhoAteMyDisk.exe --selftest          exit code 0 = pass
```

## Build

Needs only Windows 10/11 (uses the C# compiler that ships with .NET Framework 4.x):

```
build.cmd
```

This compiles `WhoAteMyDisk.exe` and runs the self-test, which covers path expansion, the age filter, skipped folders, junction safety, both delete modes and empty-folder cleanup, inside a throwaway temp folder.

## Not built yet

Today the app looks at what is on disk now. It does not watch the AI tools while they work, so it cannot say which chat or command created a file. Planned, in this order:

1. A storage receipt per session: what one run downloaded, installed and left behind, and how sure we are about each line.
2. Things the tools install outside your project: browsers for testing, package caches, downloaded models, Docker images. These are shared with your own work, so they will never be removed automatically.
3. Letting a connected agent look for leftovers the built-in list does not know, read-only.
4. A storage budget and a warning on large downloads.
5. More tools (Cursor, Gemini CLI) and macOS.

Other limits: Windows x64 only, English interface (a connected agent answers in your language), and loose files directly in `%TEMP%` are not looked at.

## License

MIT
