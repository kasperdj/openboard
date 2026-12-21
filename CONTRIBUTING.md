# Contributing

Thanks for helping. OpenBoard is kept small on purpose: one person's projects, on their own computer,
with no accounts or servers. Changes that keep it lean are the easiest to take.

## Before you start

- **Bugs:** open an issue with what you did, what you expected, and what happened. A screenshot
  helps for anything you see.
- **Features:** open an issue first, so we can agree it fits before you write it.
- **Small fixes** (typos, wording, a broken link) can go straight to a pull request.

## Making a change

1. Build it: see [Build from source](README.md#build-from-source).
2. Rules and data changes go in the Rust core (`core/`), each with a test: `cd core && cargo test`.
3. A new stored field needs a migration appended to `MIGRATIONS` in `core/src/db.rs`, so existing
   data keeps loading.
4. UI changes: run `windows/tests/ui/run.ps1` against the published app and look at the light and
   dark screenshots it saves.
5. Every new action gets a menu item and a keyboard shortcut (`windows/src/OpenBoard.App/Commands.cs`).

The second half of `AGENTS.md` (Working on OpenBoard's code) is the map of the code and its rules;
it's written for AI agents, and it's just as useful for people.

Tests and screenshots use a store in `%TEMP%`; they never touch your real data.

## Pull requests

Small pull requests get reviewed quickly; large ones wait. Each one should be something a reviewer
can read in one sitting.

### One thing per pull request

- A pull request does one thing: one fix, one feature, or one refactor. If you notice something else
  along the way, open a separate pull request (or an issue) for it.
- A change to the core and the app changes it needs may go together.
- Branch from `main`, not from another unmerged branch. Don't stack pull requests on top of each
  other: if one depends on another, wait until the first is merged, then rebase on `main`.
- Don't mix in unrelated formatting, renames, or moved files; they hide the real change.
- Write a sentence or two on what changed and why.

### Title prefix

Start the title with the part of OpenBoard it changes, then a colon:

| Prefix     | For                                                                 |
|------------|---------------------------------------------------------------------|
| `Core:`    | the Rust core in `core/`: rules, storage, migrations, export/import |
| `Windows:` | the Windows app in `windows/`                                       |
| `Agents:`  | the `openboard` command and MCP server, and `AGENTS.md`             |
| `Site:`    | the website in `site/`                                              |
| `Docs:`    | the README, this guide, and other documentation                     |
| `Build:`   | CI workflows and packaging                                          |

The release notes are made from these titles, so write them so they read well as a changelog line:
"Windows: Add due-date reminders", not "fix stuff". If a pull request seems to need two prefixes, it
probably should be two pull requests.

### Screenshots and recordings

If a pull request changes anything you can see, attach screenshots of before and after, in light
and dark mode. If it changes movement or interaction (dragging, animations, transitions, hover
states), also attach a screen recording if you can. Pull requests with visual changes and nothing
to look at will wait until they have one.

### Before you open it

- `cargo test` passes in `core/`, and from `windows/` `dotnet test tests/OpenBoard.Core.Tests` passes
  and `dotnet publish src/OpenBoard.App` builds.
- The branch is up to date with `main`.

By contributing you agree that your work is released under the [MIT license](LICENSE).
