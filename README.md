<p align="center">
  <img src="site/shared/icons/columns-light.png" alt="" width="96" height="96">
</p>

<h1 align="center">OpenBoard</h1>

<p align="center"><b>Plan. Organize. Execute.</b><br>
A small, native project manager for one person, on Windows, with room for your AI agents.</p>

<p align="center">
  <a href="https://github.com/igorsyrbu/openboard/releases/latest/download/OpenBoard-windows-x64.zip">Download for Windows</a> ·
  <a href="#build-from-source">Build from source</a> ·
  <a href="https://igorsyrbu.github.io/openboard/">Website</a>
</p>

No accounts, no cloud, no seats. Your data stays in one file on your computer, and you can export it
as JSON whenever you like.

OpenBoard runs on Windows only. The macOS and Linux apps have been removed from this repository.

## Features

- **Kanban or List.** Backlog as the first column, your own lanes after it; a new project starts
with Backlog, Planned, In Progress, and Done. Drag a card and the lane makes room; Ctrl ] and Ctrl [ move it a lane, Ctrl Enter marks it done.
- **Work items** with ids like `WEB-12`, four types, five priorities, colored labels, due dates,
modules, and notes. Click a title to rename it in place (Ctrl Shift R).
- **Issue keys.** Give a work item the key it has in another tracker, like `EVMP-1`, and the app
shows that in place of its own id. With the tracker's address in Settings › General
(`https://jira.example.com`), the key is a link that opens `https://jira.example.com/browse/EVMP-1`.
- **Task panel** beside the board with Details and **History**: every change to a work item, one
entry per change, what it was and what it became, with the time.
- **Links between work items** (Ctrl L).
- **Emails as work items.** Drag a message from the new Outlook for Windows onto a lane of the
board: it becomes a work item titled by its subject, with an Email button on the card and a link in
the task panel that open the message in Outlook on the web. Only the subject and a link are kept,
not the message itself. New work items from the Add work item button start in the Backlog.
- **Projects as spaces.** The sidebar shows one project at a time: Overview, Work items, Modules,
and Labels, then pins and folding sections. Ctrl Alt → and Ctrl Alt ← change project, Alt 1 to
Alt 9 go straight to one, and the window takes its colors.
- **A theme per project**: up to three colors, a light or dark sidebar, and an icon or any emoji
(Ctrl Shift T, Ctrl Alt I).
- **Home** (Ctrl 0): what's overdue, due this week, and in progress across every project. Each
project's Overview, Modules, and Labels show how much is done, and the Overview lists every open
item that is overdue.
- **A count on the taskbar button**: how many open work items, in all projects, are overdue or due
today. It follows every change, and the turn of the day.
- **Ctrl K** searches every project (titles, ids, notes, modules; words in any order, any
language), finds settings, and runs commands.
- **Window**: Ctrl S hides the sidebar; the page sits in a frame on the theme (Ctrl Alt F). Mica on
Windows 11.
- **Archive** work items: off the board and out of search, history kept, back in a click.
- **Your data**: one SQLite file, export everything or one project as JSON (Ctrl Shift E,
Ctrl Alt E), import merged or replacing (Ctrl Shift I), and a daily JSON backup.
- **Settings**: light, dark, or system; card density and what cards show; ten app icons in black
and white.
- **Agents**: the `openboard` command and its MCP server let Claude, Codex, or any agent list,
add, edit, move, and archive work items, and claim one so two agents never take the same item;
cards show which agent holds it. The app shows each change within a second. See
[AGENTS.md](AGENTS.md).
- **Command only, for now**: linking a Git repository and commits to work items
(`openboard repository WEB C:\path\to\repo`, `--commit-id abc1234`), connectors
(`openboard connector …`, see [CONNECTORS.md](CONNECTORS.md)), and restoring a single History
change. The app keeps what the command stores but has no screen for them yet.

Try it with test data: File › Import… and pick `samples/sample-data.json`.

## Install

Download `OpenBoard-windows-x64.zip` (or `-arm64`) from
[Releases](https://github.com/igorsyrbu/openboard/releases), unzip it anywhere, and run
`OpenBoard.exe`. It needs Windows 10 version 2004 or later (Windows 11 for Mica).
The archive includes the .NET and Windows App SDK runtimes; no separate redistributable is needed.
`bin\openboard.exe` is the agent command.
Settings › General › “Add openboard to PATH” makes it available in every terminal. Data lives in
`%APPDATA%\OpenBoard\OpenBoard.sqlite`, with a daily JSON backup beside it.

Updates will install themselves in a later release. Until then, download the new zip from
[Releases](https://github.com/igorsyrbu/openboard/releases) and replace the folder; your data stays
where it is.

To connect an MCP client, use the full path to `bin\openboard.exe` as the command and `mcp` as its
only argument. It uses the same local database as the app.

### WSL

There is no Linux build. From WSL, run the Windows `bin\openboard.exe` directly through WSL interop:

```bash
claude mcp add openboard -- /mnt/c/path/to/OpenBoard/bin/openboard.exe mcp
```

This talks directly to the Windows app's store. Don't point another build of the core at the store
through `/mnt/c/...`: SQLite WAL mode is not safe across the WSL filesystem bridge.

### Build from source

Install Rust 1.91 or later, the .NET 8 SDK, and Visual Studio 2022 Build Tools with the Desktop
development with C++ workload and the Windows SDK. Run these commands from a Developer PowerShell at
the repository root. `dotnet` runs from `windows/`, where `global.json` pins the SDK (dotnet looks
for it only in the current folder and its parents).

```powershell
Push-Location core
cargo build --release --locked --lib --bin openboard
Pop-Location
Push-Location windows
dotnet publish src/OpenBoard.App -c Release -r win-x64 -p:Platform=x64 -o ../dist/OpenBoard-windows-x64
Pop-Location
& .\dist\OpenBoard-windows-x64\OpenBoard.exe
```

## Agents

```powershell
openboard help                                  # the guide, for people and agents
openboard add WEB "Fix the footer links" --label Bug
openboard claim WEB-12 --agent claude           # no other agent can take it now
claude mcp add openboard -- openboard mcp       # or any MCP client
```

Agents use the same names and rules as the app, and archive instead of delete. The full guide is
[AGENTS.md](AGENTS.md).

## How it's built

A native Windows app on a Rust core (`core/`): models, rules, SQLite, export and import, and the
agent command.

| Part | Where | What |
| --- | --- | --- |
| Core | `core/` (Rust) | All logic and validation, the `openboard` command, the MCP server |
| App | `windows/` (C#, WinUI 3) | The window; calls the core through a JSON C ABI (`core/src/ffi.rs`) |

The website is in [site/](site/README.md). The second half of [AGENTS.md](AGENTS.md) is the map of
the code and its rules, for people and agents changing it.

## Contributing

Issues and pull requests are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md).

## Repo activity

![OpenBoard Repo Activity](https://repobeats.axiom.co/api/embed/c986704891da7946e12423e900b9b187aec0a350.svg "Repobeats analytics image")

## The people behind OpenBoard

[![OpenBoard contributors](https://contrib.rocks/image?repo=igorsyrbu/openboard)](https://github.com/igorsyrbu/openboard/graphs/contributors)

## License

[MIT](LICENSE)
