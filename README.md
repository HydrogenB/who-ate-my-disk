<div align="center">

<img src="assets/mascot.gif" width="120" alt="Who Ate My Disk mascot: an orange SSD with a bite taken out of it">

# Who Ate My Disk?

**Your AI coding tools are eating your SSD. See how much, and get it back.**

A free disk cleaner for Windows that finds what Claude Code, Claude Desktop, Codex / ChatGPT, Gemini, Cursor and friends left on your PC, explains every item in plain words, and clears only what you approve.

<a href="https://github.com/HydrogenB/who-ate-my-disk/releases/latest/download/WhoAteMyDisk.exe"><img src="assets/button-download.svg" alt="Download WhoAteMyDisk.exe for Windows" width="262"></a>

<sub>Windows 10 / 11 · [Release notes](https://github.com/HydrogenB/who-ate-my-disk/releases/latest) · [ภาษาไทย](README.th.md)</sub>

[![Download](https://img.shields.io/github/v/release/HydrogenB/who-ate-my-disk?label=download&color=FF6A1A)](https://github.com/HydrogenB/who-ate-my-disk/releases/latest/download/WhoAteMyDisk.exe)
[![License: MIT](https://img.shields.io/badge/license-MIT-3DDC97)](LICENSE)
[![Stars](https://img.shields.io/github/stars/HydrogenB/who-ate-my-disk?color=FFC233)](https://github.com/HydrogenB/who-ate-my-disk/stargazers)
![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-6EA8FF)

![My AI agents ate 29.70 GB of my disk](assets/bill.png)

**How much did yours eat?**

<a href="https://github.com/HydrogenB/who-ate-my-disk/releases/latest/download/WhoAteMyDisk.exe"><img src="assets/button-download.svg" alt="Download WhoAteMyDisk.exe for Windows" width="262"></a>

</div>

---

## Why

You build things with AI for a few weeks. One day Windows says the disk is full. Somewhere there are gigabytes of old chats, caches, test browsers, downloaded models and a whole virtual computer you never asked for, spread over folders with names like `.claude`, `vm_bundles` and `npm-cache`.

**Who Ate My Disk?** looks in exactly those places, tells you what each thing is, and cleans what you say yes to. It is made for people who build with AI for fun, not only for developers.

![The main screen: a total, where it came from, and a list you decide on](assets/screens/main.png)

- **One file, about 600 KB.** No installer, no account, no API key, no telemetry.
- **Nothing is deleted until you approve a list.** Things go to the Recycle Bin first by default.
- **Your logins, settings, skills, plugins and saved memory are never touched.**
- **English and ไทย**, and adding a language is one text file.

## Get started

1. [**Download WhoAteMyDisk.exe**](https://github.com/HydrogenB/who-ate-my-disk/releases/latest/download/WhoAteMyDisk.exe) and open it. It only looks. Nothing is deleted.
2. Read the total. Pick what you want: **Just the junk**, **I stopped using Claude**, **I stopped using Codex**, **Tool downloads** or **Everything**. Or pick single items.
3. Press **Clean up**, read the list, confirm.

Windows SmartScreen may warn because the file is not signed: *More info → Run anyway*, or [build it yourself](#build-it-yourself) in one command.
Close your AI apps before cleaning. Files they are using are skipped and reported.

<p align="center"><a href="https://github.com/HydrogenB/who-ate-my-disk"><img src="assets/star.gif" width="480" alt="Give it a star on GitHub"></a><br><a href="https://github.com/HydrogenB/who-ate-my-disk"><img src="assets/button-star.svg" width="176" alt="Star on GitHub"></a></p>

## What you get

### It tells you what matters

Only things that **cannot be made again** carry a red warning, for example your old chats or pictures an AI made for you. Everything else either rebuilds itself or downloads again when needed.

![Items that cannot be made again are marked in red](assets/screens/warnings.png)

Before anything is deleted you see the full list, with the risky ones first. The focus starts on **Cancel**, so pressing Enter never deletes by accident.

![The confirmation list before anything is deleted](assets/screens/confirm.png)

### You see it working, then you get a slip

Once you confirm, the window shows only what you picked. Each item says where it is: **Waiting**, **Cleaning...**, **Cleaned ✓**, or how many files were skipped because something is using them. A bar fills and a file count goes up, also during one very large item.

![Only the picked items, each with its state](assets/screens/cleaning.png)

When it is done you get a slip: what you took back, per app. **Copy picture** or **Save picture** and post it.

| | |
|---|---|
| ![The slip after a clean, with copy and save](assets/screens/done.png) | <img src="assets/slip.png" width="300" alt="The slip: I took back 124.0 MB from my AI tools"> |

After that the result stays on screen. If things went to the Recycle Bin, it reminds you to empty it and has a button that opens it. **Every file is written down**: each clean gets its own log in `%LOCALAPPDATA%\WhoAteMyDisk\logs`, the window shows the path, and a button opens it. The disk is read again only when you press **Scan again**.

### Filter by tool and by age

Click a name under the bar to see only that tool, or open **From** to switch tools on and off. **When** limits everything to things older than a week, a month, three months or a year.

| By tool | By age |
|---|---|
| ![Filter by tool](assets/screens/filter-tools.png) | ![Filter by age](assets/screens/filter-time.png) |

### Ask in your own words (optional)

Everything above works by itself. If Claude Code, Codex, Gemini CLI or OpenCode is installed, an ask box appears. Type a question in any language:

- "I need 10 GB back. What should go?"
- "What is the Cowork thing? Do I need it?"

![Claude Code suggests what to clean and changes the plan](assets/screens/ask.png)

What the helper can and cannot do:

- It uses the tool you already have, signed in with your own account. No API key.
- It gets your question and the list of items: names and sizes, **no file paths**. You are asked once before anything is sent.
- It is asked only to answer, and it saves no chat of its own where the tool allows that.
- It can explain and change what is picked. **It cannot delete through this app.** Only the Clean up button does, after you confirm.

### Share your bill

**Share my bill** makes a picture from your own numbers: a tall one for phones and stories (copied to the clipboard) and a wide one like the top of this page. Both carry a QR code to this page.

<img src="assets/bill-tall.png" width="300" alt="The tall share picture for phones">

 It has app names and sizes only: no file names, user names or project names.

### In your language

![The app in Thai](assets/screens/th/main.png)

The globe button switches language without looking at the disk again. To add one, copy [`lang/en.txt`](lang/en.txt) to `lang/<code>.txt`, translate the text after each `=`, and put the file in a `lang` folder next to the exe (or add it to `build.cmd`). Pull requests with new languages are welcome.

## What it looks at

| From | Junk (safe to clear) | Yours to decide |
|---|---|---|
| **Claude Code** | Cache, pasted text copies, terminal snapshots, session leftovers, debug and usage notes | Old chats, leftover work files, files you attached, undo history |
| **Claude Desktop** | App and graphics caches, crash reports, logs | Cowork's virtual computer, past Cowork tasks, built-in Claude Code downloads |
| **Codex / ChatGPT** | Cache, temporary files, logs, app caches | Old chats, archived chats, pictures Codex made, leftover downloads, files Codex made for you |
| **Gemini CLI, Antigravity** | App caches, logs | Old chats, task notes and plans, browser recordings |
| **Cursor, Windsurf, OpenCode** | App caches, crash reports, logs | |
| **Package downloads** | | npm, pnpm, Yarn, Bun, Deno, pip, uv, Poetry, Conda, Rust (cargo), Go, NuGet, Gradle, Maven, node-gyp, Electron |
| **Test browsers** | | Playwright, Puppeteer, Cypress |
| **AI models** | | Hugging Face, Ollama, PyTorch |
| **WSL** | The same Claude Code and Codex junk inside each Linux distro | The same chats and package downloads inside each Linux distro |

Package downloads, test browsers and models are shared by every project on the PC, so they are never picked for you. Clearing them loses nothing of yours: a project downloads them again when it needs them.

The exact folder list is the `Targets()` function at the top of [`src/WhoAteMyDisk.cs`](src/WhoAteMyDisk.cs). Adding a place is one line.

## What it never touches

- Logins and tokens (`.credentials.json`, `auth.json`)
- Settings (`settings.json`, `config.toml`, `CLAUDE.md`, `AGENTS.md`)
- Skills, plugins, agents, hooks
- Memory: `memory` folders inside Claude Code projects are skipped even when old chats are deleted
- Anything reached through a junction or symlink
- Real project environments (Poetry's `virtualenvs`), toolchains and installed programs
- Databases of the apps (for example Codex's SQLite files)

One exception to know about: *Past Cowork tasks* contain each task's own copy of its login file.

## Safety and privacy

- Only the folders in `Targets()` are ever opened.
- Only junk is picked for you. Everything else waits for your choice.
- The Recycle Bin is the default, and space comes back when you empty it. Files too large for the bin are deleted directly by Windows. **WSL has no Recycle Bin**: things inside WSL are deleted for good, and the app says so before you confirm.
- The result is counted from what is really gone afterwards, not from what was attempted.
- A history of what was cleaned is kept in `%LOCALAPPDATA%\WhoAteMyDisk\history.log`.
![A button appears when a newer version is out](assets/screens/update.png)

- **Network:** at start the app asks GitHub once whether a newer version exists, and shows a button if so. It sends nothing about your PC. Apart from that the app does not go online. If you use the ask box, the AI tool you chose talks to its own service.

## Good to know

- Looking through package caches can take 10 to 30 seconds on a PC with many projects.
- Reading WSL folders starts a distro that was stopped. WSL support is new and has not yet been tried on a real WSL install: please [open an issue](https://github.com/HydrogenB/who-ate-my-disk/issues) with what you see.
- The Gemini, Antigravity, Cursor and OpenCode folders come from their documented layouts and have had less testing than Claude and Codex.
- Windows x64 only for now.

## Build it yourself

Needs only Windows 10 or 11. It uses the C# compiler that ships with Windows, so there is nothing to install:

```
build.cmd
```

```
WhoAteMyDisk.exe --bill bill.png     look only, write the shareable picture
```

### Tests

```
dotnet test tests/WhoAteMyDisk.Tests
```

Needs the [.NET SDK](https://dotnet.microsoft.com/download). 42 tests cover every line and every branch of the app (100%), including the real window, driven the way a person would use it. They run inside a throwaway folder: home, AppData, temp, settings, `PATH` and the WSL list all point there, and the run stops before it starts if any place the app looks is outside it. Fake `claude`, `codex`, `gemini` and `opencode` programs stand in for the real ones. The window opens off-screen, the test files the clean tests send to the Recycle Bin are taken out of it afterwards, and the clipboard is put back after the share test.

They check what matters most: only junk is picked for you, memory and junction targets are never touched, a file changed after the scan is left alone, a file in use is reported, nothing is deleted without the dialog, no file path reaches a helper, and every text exists in every language.

```
dotnet test tests/WhoAteMyDisk.Tests --collect "Code Coverage;Format=cobertura"
```

The whole app is one C# file with no dependencies. The mascot is vector artwork with named layers ([`assets/mascot.svg`](assets/mascot.svg)) and six states that follow the app: `idle`, `scanning`, `shocked`, `cleaning`, `done`, `error`.

## Questions people ask

**Why is my `.claude` folder so big?**
Mostly old chats in `.claude\projects` and leftover work files in your temp folder. Both show up here with their size.

**What is `vm_bundles` in the Claude folder, and can I delete it?**
It is the virtual computer Claude Desktop downloads to run Cowork, often more than 10 GB. It is safe to remove. If you use Cowork again it downloads again.

**Is it safe to delete the npm, pip or cargo cache?**
Yes. Nothing of yours is in there. The next install downloads what it needs again, which needs internet.

**Will I lose my Claude or Codex login, settings or memory?**
No. Those files are not on the list at all.

**Does it send my files anywhere?**
No. See [Safety and privacy](#safety-and-privacy).

## Roadmap

1. A storage receipt per session: what one AI run downloaded and left behind.
2. Docker images and other large things AI tools set up.
3. A warning when a tool is about to download something big.
4. More languages. macOS and Linux.

## Contributing

Bug reports, new places to look and translations are welcome. Please keep the rule that makes this app trustworthy: **it never deletes what the user has not seen and approved.**

<p align="center"><a href="https://github.com/HydrogenB/who-ate-my-disk"><img src="assets/star.gif" width="480" alt="Give it a star on GitHub"></a><br><a href="https://github.com/HydrogenB/who-ate-my-disk"><img src="assets/button-star.svg" width="176" alt="Star on GitHub"></a></p>

If this gave you disk space back, a star helps other people find it.

## License

[MIT](LICENSE). Thai text is set in Noto Sans Thai, included under the [SIL Open Font License](assets/fonts/OFL.txt).
