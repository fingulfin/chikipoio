# Malbers Shared Controls

One Controls screen and one rebinding system for every Malbers product. Inventory V3 and QuestForge both ship it and use it. A fix here reaches every product that ships this folder.

This folder has the same GUIDs in every package that ships it. Don't move or rename its files.

## What players get

- **One Controls screen** for everything installed: **Character** (the player's own buttons), **Inventory**, **Hotbar**, **QuestForge**. Only buttons the game really uses are listed.
- **Saved once, everywhere.** Rebinds go to `<persistentDataPath>/Malbers/controls.json` and survive restarts and input-asset updates.
- **Always a way out.** Start (menus), Submit and Back are locked and can't be rebound.
- **Clash checks across products.** A button used at the same time by another action asks **Swap** or **Cancel**. Menu buttons may share with gameplay buttons, since they're never live together.
- **Pad brands.** Button names and icons for Xbox, PlayStation (✕ ○ □ △) and Switch.

## Assemblies

| Assembly | Folder | Holds |
|---|---|---|
| `MalbersAnimations.Controls` | `Runtime` | The store, the listener, providers, clash checks, the clash layout, brand names |
| `MalbersAnimations.Controls.Malbers` | `Malbers` | The provider for a Malbers character (`MInputLink` + `PlayerInput`) |
| `MalbersAnimations.Controls.UI` | `UI` | The shared Controls screen (uGUI + TextMeshPro) |
| `MalbersAnimations.Controls.Editor` | `Editor` | The bindings report used by each product's Helper |

The runtime assembly depends only on the Input System and `Shared/ControlPrompts`, never on a product.

## The pieces

- **`ControlSettingsStore`**: the shared file. Rebinds are stored by provider, action, device, slot and control path, never by binding ID: maps built in code get new IDs every launch. Writes are atomic, with a `.bak` fallback. `Changed` fires on every change.
- **`IControlBindingProvider`**: one per product (or per character). It lists its rows (`ControlBindingRow`: action, label, section, contexts, locks, read-only, off reason) and applies, resets and saves rebinds. Register it with `ControlBindingProviders.Register` and unregister it on disable.
- **`InputActionBindingProvider`**: a ready provider for any `InputAction` set. It applies, in order: the asset's defaults, then the clash layout, then the player's rebinds. It removes its overrides again on `Dispose`. `PlayerInputBindingProvider` wraps a Unity `PlayerInput`.
- **`ControlCharacter`**: the current player character. `ControlCharacter.Use(gameObject)` makes its provider (a Malbers character gets `MalbersCharacterBindingProvider`); `Release` removes it.
- **`ControlRebindListener`**: listens for one control. It waits for the starting press to be released, pauses EventSystem navigation while listening, takes keys and mouse buttons (keyboard column) or gamepad buttons, and Esc or Start cancels.
- **`ControlConflicts`**: finds rows that share a control while both are live (by `ControlContext`). A row may name rows that can share its controls in `SharesWith`: another row of the same product by action name, or another product's as `"provider/action"` (QuestForge's Submit lists `"character/AdvanceDialogue"`: in a conversation A both continues and picks a choice).
- **`ControlLayouts`**: runtime default changes that settle known clashes between products without touching an input asset. A product sets rules under its own owner object and removes them when it goes. For example, V3 switches off a Malbers character's holster buttons while its hotbar owns the D-pad.
- **`ControlSections`**: lets a product claim another provider's rows for its own heading (QuestForge's rows on the character are listed under QuestForge).
- **`ControlNames`**: short, brand-aware names such as "A" / "✕" / "B", "L Shift", "Mouse 4" or "D-pad ↑".
- **`ControlsScreen`** (UI): the screen itself. A product hosts it with `IControlsScreenHost`, supplying its style (`ControlsStyle`), text (`IControlsText`) and command buttons. `ControlsScreenHosts.Open(...)` opens the preferred host (the highest `Priority`: Inventory V3 100, QuestForge 50). Every entry point in every product opens the same screen, and only one is ever open. `ControlsScreen.AnyOpened` / `AnyClosed` let a product track it (QuestForge reports its Controls state while another product shows the screen). The screen has its own canvas sorting (`SortingOrder`, 500), so no product's HUD draws over it.
- **`MalbersCameraInput`** (Malbers): pauses the camera's own input (`MInputLinkLook`: look and wheel zoom) while a product's screen is open; several products can hold it, and only what it paused comes back. Inventory V3 and QuestForge hold it while their screens block gameplay.
- **`InputActionBindingProvider.AdoptOverrides()`**: takes overrides other code put on the actions (a game restoring its own saved JSON) as the player's choices, and saves them.

## Adding your own buttons to the screen

Derive from `InputActionBindingProvider` and list your rows; each row carries its `InputAction` in `Tag`.

```csharp
public sealed class MyGameBindingProvider : InputActionBindingProvider
{
    private readonly InputActionMap map;

    public MyGameBindingProvider(InputActionMap map) : base("my-game", "My Game", 50) => this.map = map;

    protected override List<ControlBindingRow> BuildRows()
    {
        var rows = new List<ControlBindingRow>();
        foreach (InputAction action in map.actions)
            rows.Add(new ControlBindingRow { Action = action.name, Label = Tidy(action.name), Section = "my-game",
                                             Contexts = ControlContext.World, Tag = action });
        return rows;
    }
}

var provider = new MyGameBindingProvider(myMap);
provider.Load();                         // reads saved rebinds, applies defaults, layout and rebinds
ControlBindingProviders.Register(provider);
// …when it goes:
ControlBindingProviders.Unregister(provider);
provider.Dispose();                      // removes its overrides from the actions
```

A character with a Unity `PlayerInput` needs no code: `ControlCharacter.Use(player)` lists its buttons. Use a stable provider id, because it is the key in the shared file.

## Helper report

`ControlBindingsReport.Build()` returns every product's rows (with their control paths, for icons), the clashes between them, and each product's checks, with a Fix where a safe one exists. A product adds its part with an `[InitializeOnLoad]` class implementing `IControlBindingsReportSource`. In edit mode, sources build short-lived providers that never read or write saved rebinds and leave no overrides on assets; when two sources make a provider with the same id (both products list the player), the first is used.

`ControlBindingsReport.FindUserOf(path, device, contexts, ignore…)` answers "does another installed product use this control at the same time?" for setup tools that add default controls, so a Fix never creates a clash (QuestForge's player setup uses it).

## Versioning

`SharedControlsVersion.Current` goes up when something here changes in a way a product relies on. A product checks it with `SharedControlsVersion.AtLeast(n)`, and its Helper warns when an older copy of this folder is installed. Both products must ship the same version.

| Version | Changes |
|---|---|
| 1 | First release (Inventory V3). |
| 2 | QuestForge adopts it: `AdoptOverrides`, cross-product `SharesWith`, `FindUserOf` and `RemoveSource` in the report, control paths on report rows, the screen's own sorting and edit-mode-safe rebuilding. |
| 3 | `MalbersCameraInput`: the camera's look and wheel zoom pause behind every product's screens. |
