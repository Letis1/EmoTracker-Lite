# Explicit Deletions — EmoTracker Re-Engineering

This document tracks components that were intentionally removed during the re-engineering effort. Entries are ordered by session.

---

## Source Generator Infrastructure

**Removed:** `EmoTracker.SourceGenerators/` and `EmoTracker.SourceGenerators.Tests/` (projects removed from `.sln`; directories still exist on disk as orphans).

The Roslyn source generator auto-generated property boilerplate from `[KV]`-attributed partial properties. All generated partial properties were replaced with plain backing fields.

---

## KV Attribute / Key-Value Store System

**Files deleted:**
- `EmoTracker.Core/DataModel/IDeepCopyable.cs`
- `EmoTracker.Core/DataModel/ImmutableKeyValueStore.cs`
- `EmoTracker.Core/DataModel/KVAttributes.cs`
- `EmoTracker.Core/DataModel/KeyValueStoreInternal.cs`
- `EmoTracker.Core/DataModel/MutableKeyValueStore.cs`

The `[KV]` attribute system was the compile-time contract between the source generator and domain models. Removing it was the prerequisite for removing the generator itself.

---

## Transaction / Undo System

**Files deleted:**
- `EmoTracker.Data/Core/DataModel/SmokeTest/Phase1SmokeModelType.cs`
- `EmoTracker.Data/Core/DataModel/TransactableModelTypeBase.cs`
- `EmoTracker.Data/Core/Transactions/Processors/LocalTransactionProcessorWithUndo.cs`

`TransactableModelTypeBase` added undo-able transaction scopes (`OpenTransaction()`) to model objects. `LocalTransactionProcessorWithUndo` was the concrete undo stack. All call sites (item click handlers, location click handlers, voice recognition "undo that", Ctrl+Z shortcut) were stripped. The `IUndoableTransactionProcessor` interface was removed from `TrackerState.Transactions`. Undo is intentionally unsupported.

---

## Bundle / BundleService Save System

**Files deleted:**
- `EmoTracker/Sessions/Bundle.cs`
- `EmoTracker/Sessions/BundleService.cs`

`BundleService` provided `SaveBundleInteractiveAsync` / `LoadBundleInteractiveAsync` as an alternative workspace save format. Neither method was wired to any command, menu item, or keyboard shortcut — completely dead code.

---

## MCP Server Extension

**Directory deleted:** `EmoTracker/Extensions/McpServer/` (17 files)

An ASP.NET Core HTTP server on port 27125 exposing AI-control tooling via the Model Context Protocol. Included tools for reading/writing pack state, controlling the UI, taking screenshots, and running Lua. Only compiled in `Debug` builds; discovered via runtime reflection, never explicitly registered. Unwanted.

**Also removed from `EmoTracker.csproj`:**
- `<FrameworkReference Include="Microsoft.AspNetCore.App" />`
- `<PackageReference Include="ModelContextProtocol" />`
- `<PackageReference Include="ModelContextProtocol.AspNetCore" />`

---

## Tab System (Multi-State / Multi-Window)

**Files deleted:**
- `EmoTracker/UI/StateTabStripControl.axaml` + `.axaml.cs` — VS Code-style tab strip; supported click-to-switch, middle-click-to-close, drag-to-reorder, drag-to-tear-off-into-new-window.
- `EmoTracker/UI/DragPreviewWindow.cs` — borderless "ghost" window that followed the cursor during a tab drag.
- `EmoTracker/UI/WindowMergeTracker.cs` — polled `GetAsyncKeyState(VK_LBUTTON)` at 30 ms to detect title-bar drag release; merged all source-window tabs into the target window on drop.

**Removed from `WindowContext`:**
- `OpenStates` (`ObservableCollection<TrackerState>`) — the per-window tab collection.
- `AddState()`, `RemoveState()`, `ReplaceActiveState()`, `OpenStateInNewWindow()`.

**Removed from `ApplicationModel`:**
- `NewEmptyTabCommand` / `NewEmptyTab()` — Ctrl+T new-empty-tab flow.
- `OpenStateInNewWindow()` — tear-off into new window.
- `PromoteAlternativeMainWindowIfNeeded()` — prevented app shutdown when the OS MainWindow was the one being torn off or merged.
- `FindWindowContextAtScreenPoint()`, `FindTabStripAtScreenPoint()` — screen-hit-test helpers for drag routing.
- `OnActiveStateSwitched()` — re-pointed `ActivePackageInstance` and re-acquired layouts when the tab strip switched state; no longer needed because state only changes on pack load.
- Multi-window loops in `BuildWorkspaceJObject` / `RestoreWorkspaceFromJObject` — workspace format simplified to a single window with a single state.

**Removed from `MainWindow`:**
- `mMergeTracker` (WindowMergeTracker instance).
- `GetTabStrip()` helper.
- `seedWithPrimaryState` constructor parameter (was `false` for tear-off windows).
- Ctrl+T keyboard handler.

Each window now holds exactly one `TrackerState` directly as `WindowContext.ActiveState`. Multiple windows are no longer creatable at runtime.

---

## PluginManager

**File deleted:** `EmoTracker/PluginManager.cs`

A reflection-based plugin loader scanning assemblies for `IPlugin` implementations (`EmoTracker.Extensibility` namespace). Already excluded from compilation via `<Compile Remove="PluginManager.cs" />` in the csproj; the `EmoTracker.Extensibility` namespace it references no longer exists. Pure dead code.

---

## Fork Command + CreateAdditionalState

**Removed from `DeveloperTerminalPackToolsExtension`:** `/fork` terminal command (`CmdFork` method + command registration).

**Removed from `ApplicationModel`:** `CreateAdditionalState(PackageInstance, string)` method.

Fork created an empty `TrackerState` and set it as the window's `ActiveState`. Without tabs, this just blanked the active window — losing the loaded pack state. The command made no sense post-tab-removal.

---

## `partial` Keyword Leftovers

**Removed `partial` from:** `StaticItem`, `CompositeToggleItem`, `SectionChestsProxyItem`, `BlankItem`, `Layout`.

These were marked `partial` to support the source generator's auto-generated property companion files. No companion files exist post-generator removal; `partial` was a harmless but misleading leftover.
