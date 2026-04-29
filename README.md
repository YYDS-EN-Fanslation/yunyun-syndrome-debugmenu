# YunDebugMenu

**v1.0.1** — MelonLoader mod for Yunyun Syndrome  
In-game localization editor with live string editing, lang file patching, scene jumping, and JSON export for translation workflows.

---

## Requirements

- [MelonLoader](https://melonwiki.xyz/) installed on Yunyun Syndrome
- `keys.json` placed next to `YunDebugMenu.dll` in the `Mods` folder (for m_Id resolution)
- `lang_strings.json` placed next to the DLL (for Lang tab browsing)

## Installation

1. Install MelonLoader
2. Drop `YunDebugMenu.dll` into `Yunyun_Syndrome/Mods/`
3. Drop `keys.json` and `lang_strings.json` into the same folder
4. Launch the game

Press **F1** to open/close the menu.

---

## Interface

The menu has three tabs across the top: **Scenes**, **Strings**, and **Lang**.

The global toolbar (visible on all tabs) has:

| Button | What it does |
|---|---|
| ⟳ Refresh | Scans all loaded string tables and adds new entries to the Strings editor |
| ↓ Export All | Exports all pending string edits to `pending_edits.json` and `yun_overrides.json` |
| ✕ | Closes the menu |

---

## Scenes Tab

Browse and jump to any scene in the game. Scenes are grouped into categories:

- **Main Story** — primary chapter scenes
- **Endings** — ending branches
- **Mini / Misc** — side content and miscellaneous scenes
- **Conspiracy** — conspiracy theory talk scenes
- **★ Favs** — scenes you've starred
- **⟳ History** — recently visited scenes (last 10)

Each scene row has two buttons: a **jump button** (▷) that loads the scene immediately, and a **star button** (☆) to add it to favourites.

The search bar filters all scenes in the current tab by name.

> **Note:** The menu suppresses game input while open. Close it before trying to interact with the game normally.

---

## Strings Tab

Live editor for Unity Localization string tables. Entries are loaded directly from the game's in-memory tables — no external file required.

### Layout

The left sidebar lists all known tables. Selecting one filters the entry list on the right. Tables with pending edits are highlighted in amber.

Known tables: `Text`, `ScoreData`, `ConspiracyTheory`, `ConspiracyTheoryTalk`, `PostFukidashi`, `Wiki`, `Dialog`, `Header`, `HUDMessage`, `KaibunshoPost`, `Error`, `Sprite`

### Loading entries

String tables load lazily — the game only loads a table when something needs it. If the editor shows no entries, navigate to a scene with dialogue and press **⟳ Refresh** in the toolbar.

### Editing

Click any entry to open the detail window. The detail window shows:

- **Key** — the string identifier (e.g. `No16/Lv3/2/TEXT`)
- **Table** — which table it belongs to
- **orig** — the original value currently in the game
- **Translation** — editable text area

Changes are not applied until you press **Apply**. Applying writes the new value directly to the game's string table and refreshes all UI binders immediately — you'll see the change in-game without restarting.

### Toolbar buttons

| Button | What it does |
|---|---|
| Apply all | Applies every modified entry to the game |
| Revert all | Reverts all entries to their original values |
| Export JSON | Saves edits to `pending_edits.json` (for the YYSRP patcher) and `yun_overrides.json` (auto-loaded next session) |

### Manual entry

Use the **Table** + **Key/m_Id** fields to load a specific entry by name or numeric m_Id. If you type a numeric m_Id, it resolves automatically using `keys.json`. The **?** button opens a key search panel.

### Persistence

On startup the mod loads `yun_overrides.json` and re-applies any saved edits automatically. You don't need to re-enter translations between sessions.

---

## Lang Tab

Editor for ANovel `.lang` text asset files. These are separate from Unity Localization and contain dialogue and narrative text.

### Layout

The left panel lists all lang files loaded from `lang_strings.json`. Selecting a file shows its lines on the right. Files with active patches are sorted to the top.

Each line shows its hex key and current text. Lines with active patches are highlighted in amber.

### Editing

Click any line to open the detail window. Edit the **Translation** field and press **Apply** to register the patch in memory. Patched entries are stored in `LangPatchTable` and written to `lang_overrides.json` on export.

> **Note:** Lang patches are stored in memory only. The live intercept that injected patches into `Resources.Load` has been removed to prevent crashes. To permanently apply lang edits, export them and use the YYSRP patcher.

### Toolbar buttons

| Button | What it does |
|---|---|
| Revert all | Clears all lang patches from memory |
| Export | Saves all patches to `lang_overrides.json` |
| Load overrides | Loads a previously saved `lang_overrides.json` back into memory |

---

## Output Files

All output files are saved to:

```
%AppData%\..\LocalLow\AllianceArts\Yunyun_Syndrome\YunDebugMenu\
```

| File | Contents |
|---|---|
| `pending_edits.json` | String edits in YYSRP patcher format (`{ "table::key": { table, entry, value } }`) |
| `yun_overrides.json` | Flat string overrides auto-loaded on next session (`{ "table::key": "value" }`) |
| `lang_overrides.json` | Lang patches (`{ "baseName::hexKey": "value" }`) |

---

## Building

```bat
build.bat
```

Compiles and copies the DLL to the Mods folder. The game must be closed before running or the copy will fail (DLL is locked by the process).

Requires .NET SDK with `netstandard2.1` support.

---

## Notes

- The menu suppresses `click`, `submit`, `decide`, `next`, and `advance` input events from `App.InputUtil` while open, so the game won't advance dialogue when you're clicking around the editor.
- String table edits are live — changes appear in-game immediately after Apply without a restart.
- Lang edits require the YYSRP patcher to be permanently applied to the game files.
- `keys.json` is required for m_Id resolution. Without it you can still use key names directly.
- `lang_strings.json` is required for Lang tab browsing. Without it the Lang tab shows an empty file list.
