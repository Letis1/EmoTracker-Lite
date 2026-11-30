# EmoTracker Lite

A stripped-down fork of [EmoTracker](https://github.com/EmoTracker-Community/EmoTracker) that I vibe coded for my own
use. It runs the same game packs from the community pack repository, with fewer features, better performance and a
number of bug fixes. It is published as is, in case it is useful to someone else. All credit belongs to the original
authors.

Builds are on the Releases page.

## Differences from EmoTracker

Removed:

- Undo
- Multiple trackers in tabs and windows, and the bundles that saved them together
- Save All and workspace files
- Voice recognition
- Twitch chat control
- The MCP server
- The built-in updater
- NDI output without an open broadcast view
- Location groups
- The variant switcher in the status bar
- The VS Code extension

Changed:

- Added Button to switch orientation (F9)
- Packs are installed as folders instead of `.zip` archives.
- A pack cannot open files outside its own folder, and its UID has to be a valid folder name.
- The `required_app_version` of packs is ignored.
- The status bar menus are reorganized.
- Pack scripts see `_VERSION` as "Lua 5.3" by default. This can be turned off under Application.
- `AutoTracker.SelectedConnectorType` is available to pack scripts. SNI reports it as "SD2SNES" in the FxPakPro address
  space, which can be turned off in the SNI provider options.
- User data is stored separately from EmoTracker's.

## User Data

Packs, saves, and settings are stored in:

- Windows: `%APPDATA%\EmoTracker Lite`
- macOS: `~/Library/Application Support/EmoTracker Lite`
- Linux: `$XDG_DATA_HOME/emotracker-lite`, which defaults to `~/.local/share/emotracker-lite`

Logs are in a `logs` folder inside it, except on Windows, where they are in `%LOCALAPPDATA%\EmoTracker Lite\logs`.

Starting the app with `-dev` uses a `dev` folder inside each of these.
