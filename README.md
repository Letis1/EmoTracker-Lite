# EmoTracker Lite

EmoTracker Lite is an item and location tracker for randomized games, based on EmoTracker. It uses EmoTracker game packs from the community pack repository.

## Features

### Item & Location Tracking
Track items with toggle, progressive, and consumable states. Locations are organized into sections with item counts and logic-based accessibility rules that update in real time as your inventory changes.

### Interactive Maps
Visualize your progress on in-game maps with location highlighting and accessibility indicators.

### Game Packs
Install packs from the pack repository and switch between packs and variants at any time. Pack files can be overridden locally and the overrides exported.

### Auto Tracking
Connect to an emulator or console through SNI or NWA, and pack scripts update the tracker from game memory.

### Broadcasting
Show a separate broadcast view and send it over NDI.

### Notes
Keep Markdown notes next to your tracker. Notes are saved with your progress.

### Developer Tools
A Lua developer terminal and, in dev mode, a Lua debug server (DAP) help with writing packs.

## Differences from EmoTracker

Removed:

- Undo
- Multiple trackers in tabs and windows, and the bundles that saved them together
- Save All and workspace files. Existing workspace files still open like any save.
- Voice recognition
- Twitch chat control
- The MCP server
- The built-in updater. New versions are downloaded manually.
- NDI output without an open broadcast view
- Location groups, which packs could declare but which never had an effect

Changed:

- Packs are installed as folders. Packs installed as `.zip` archives have to be downloaded again.
- A pack cannot open files outside its own folder, and a pack whose UID is not a valid folder name does not load.
- The `required_app_version` of packs is ignored.
- User data lives in a new location and is not taken over from `Documents\EmoTracker`.

## User Data

Packs, saves, settings, and logs are stored in:

- Windows: `%APPDATA%\EmoTracker Lite`
- macOS: `~/Library/Application Support/EmoTracker Lite`
- Linux: `$XDG_DATA_HOME/emotracker-lite`, which defaults to `~/.local/share/emotracker-lite`

Starting the app with `-dev` uses a `dev` folder inside it.
