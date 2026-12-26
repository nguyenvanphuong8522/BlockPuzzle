# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

"Pal Rush Survivors": an original portrait (1080x1920) survivors-like made in Unity 6000.3.18f1. The folder and
solution are still named BlockPuzzle; ignore that name. All game code is in `Assets/Scripts/Survivor`, in the
`Survivor` namespace and assembly (`Survivor.asmdef`). Scenes: `Assets/Scenes/Home.unity` (start) and
`Assets/Scenes/Main.unity` (the run, loaded through Addressables).

The user writes in Vietnamese: reply in Vietnamese. Code, comments and tooltips stay in English. Text the
player sees goes through localization (see below).

## Working rules

- The user often has the Editor in Play mode. Before compiling, running scripts or entering Play, check
  `Application.isPlaying`. Never stop or change their Play session. If it is playing, write the code and say
  it will compile when they leave Play.
- Changes made in Play mode to ScriptableObject assets persist. Restore any value you change for a test,
  using `try/finally`.
- Commit only when asked.

## Driving the Editor (Unity CLI)

Use the `unity` CLI against the running Editor. These calls need the sandbox disabled.

```
unity --no-banner command --project-path "<project>" --caller plugin --skill unity-cli --timeout 120 "script eval" --code '<C#>'
unity ... "editor.playmode start" | "editor.playmode stop"
unity ... "capture game_view" --output-path <png>
unity ... "console get" --level error
```

**Compile:**
1. Run `UnityEditor.AssetDatabase.Refresh()`.
2. Poll `EditorApplication.isCompiling` until it is false.
3. Check `EditorUtility.scriptCompilationFailed`. The console keeps old `error CS` lines, so do not trust it alone.
4. After a domain reload the CLI briefly reports "No Pipeline instance": wait, then retry.

**Running systems from a script:** resolve them from the container:

```csharp
var c = UnityEngine.Object.FindFirstObjectByType<Survivor.GameLifetimeScope>().Container;
var x = VContainer.IObjectResolverExtensions.Resolve<Survivor.EnemySystem>(c);
```

`GameController` is not a MonoBehaviour, so resolve it as well.

**Play-mode testing:**
- Play starts on Home.unity. To get into a run, call the private `HomePopup.Play` by reflection (costs energy;
  `EnergyService.Refill()` afterwards), then wait for Main.unity; resolve the run systems from `GameLifetimeScope`
  and the Home ones from `HomeLifetimeScope`.
- A level-up pauses the game. Call `GameController.ChooseUpgrade(0)` to continue.
- When the Editor is not focused, the game can stay stuck on frame 1. Check the numbers (for example
  `GameStats.Elapsed`) instead of trusting a screenshot.
- To zoom in, temporarily change `PlayerTuning.CameraViewWidth`; the normal value is 18.
- The "Time" slider next to the Play button (`Editor/TimeScaleToolbar.cs`) sets `EditorTimeScale.Multiplier`, which
  `GameController` multiplies into `Time.timeScale` every frame (setting `Time.timeScale` alone is undone next frame).
  It is the user's: do not leave it changed after a test.

## Commands

- **Tests:** PlayMode tests in `Assets/Tests` (`SurvivorSmokeTests.asmdef`). `SurvivorSmokeTest.GameRunsAndScales`
  is a smoke test of the whole game; `SurvivorProfileTest` measures system timings. Run them in Test Runner.
- **Builds:** the `Build/...` menus in `Assets/Scripts/Editor/BuildScript.cs`.
  - Android (CI): `-executeMethod BuildScript.BuildAndroid`, used by `codemagic.yaml` on every push to master.
  - Android Development (`BuildAndroidDevelopment`, menu "Build/Build Android (Development)"): `Build/AndroidDev/PalRush-dev.apk`,
    debug panel + full logs + profiler; same package id as the release app.
  - `Tools/BuildMenu.ps1` (Desktop shortcut "Pal Rush Build", `-CreateShortcut` recreates it): a window with one button
    per platform and a "Development" box that switches them to the development builds (a platform without one is greyed
    out). Editor open on the project = it invokes the `Build/...` menu there; closed = Unity batch mode, log in
    `Logs/build-<Method>.log`. A new build = one entry in its `$platforms` list.
  - Windows and WebGL.
  - Scripting defines for the mobile builds (`FIREBASE_ANALYTICS`, `FIREBASE_CRASHLYTICS`) are ticked in menu
    "Survivor/Flags" (`Editor/DefineFlagsMenu.cs`, Android + iOS together). A new flag = a const + two menu methods there.
  - Android signing: menu "Survivor/Android Signing" (`Editor/AndroidSigningWindow.cs`). The keystore passwords are
    saved in EditorPrefs on each machine (`Editor/BuildPasswordStore.cs`, never in the repo), filled into Player
    Settings at Editor start and before every Android build; CI can pass `ANDROID_KEYSTORE_PASS` / `ANDROID_KEYALIAS_PASS`.
  - Analytics events: `AnalyticsService` (Firebase / DataBuckets / Console), listed in `Analytics/AnalyticsEvents.md`.
  - Release (non-Development) builds drop Log / Warning at runtime (`Core/ReleaseLogging.cs`, errors kept) and
    `BuildScript` builds them without Log / Warning / Assert stack traces (restored after the build).
  - Before building Addressables, builds run `AddressablesDupeReport.FixBundleDuplicates` (menu "Survivor/Addressables/Fix
    Duplicates"): art shared by the popups and the Main scene goes to the "Shared Assets" group, so it is packed once.
    "Survivor/Addressables/Duplicate Report" writes `Logs/AddressablesDupeReport.txt`.
  - Pictures the UI prefabs use directly live in `Assets/Art/UI`, packed in their own `UiSprites` atlas (ArtGen `PU()`),
    outside the `GameSprites` atlas so a
    prefab never pulls the whole game atlas into a bundle (the game atlas is only in the build once, via Resources).
    `SpriteCatalog` uses its own copies in `Art/Sprites` (ui_arrow, ui_star, ui_icon_ring), never the UI atlas.
- **WebGL:**
  - Test locally: `powershell -ExecutionPolicy Bypass -File Tools/serve-webgl.ps1`, then http://localhost:8080
    (also the `webgl` entry in `.claude/launch.json`).
  - Publish: `Tools/publish-itch.ps1` (uses butler).
- **Placeholder art and sound:** `powershell -ExecutionPolicy Bypass -File Tools/AssetGen/generate.ps1`.
  - This compiles `Tools/AssetGen/*.cs` with `csc` (C# 5, System.Drawing) into `Assets/Art`, `Assets/Audio`, the loading
    screen, the app icon (`Art/youtube_avatar.png`) and `DigitFont.png`. `-Only crab,fx_boom` redraws only the jobs whose name contains one of these (`-Only ","` =
    all the art, no sounds); `-Out <folder>` draws somewhere else to look first.
  - `ArtCanvas.cs` = the core. Everything is flat (`Canvas.Flat`, `jobFlat` in `ArtGen.AddJobs`): one color + one hard-edged
    shade per part, no gloss, `Glow` does nothing, `Gradient` = one color (flat bands on tall shapes), even near-black outline
    2.3-2.9 % of the sprite's size (do not make it thicker). `Patch` = shaded without outline, `Fill` / `Line` = paint on the
    surface below. The look is tough, not cute: muted earthy colors (`Calm` for characters, `CalmUi` for UI, items and props;
    `Canvas.OwnColors` = colors picked by hand, not graded), chiselled shapes (`Paint.Boxy`: big ellipses become facets, never
    rounded squares), small blank eyes for animals / two dark dots for people, no blush, no smile. `Paint.Round` = a true
    ellipse. UI, icons, items and pickups use `Paint.Cut` (`jobCut` in `ArtGen.AddJobs`): boxes get straight cut corners (`Paint.Chamfer`),
    curves become facets, no shine spots or sparkles; coins, clocks and medals stay round. New UI pictures follow it. Every picture is brightened a little at the end (`ArtGen.Lift`, `Canvas.Lift`; effects and
    grounds half): change that one number when the whole game looks too dark or too bright. Companions get longer bodies and smaller heads with `Canvas.Body()` / `Head()` / `Whole()` (`Whole` = hands and
    weapons). Tint colors in the UI prefabs and builders follow the same muted palette. Hero + big bosses `ArtHero.cs`, normal enemies `ArtMinions.cs` (simple on purpose: seen at 40-60 px, check changes at that size; only bosses get details), chapter 2 bosses and loading-screen enemies `ArtEnemies.cs`, effects `ArtFx.cs`, grounds and
    props `ArtWorld.cs`, UI `ArtUi.cs`, Home icons, panels and page backgrounds `ArtHome.cs` (`Assets/Art/UIBackground`), companions, weapons and items `ArtGen.cs`,
    looks of companion levels 2-5 (`T(l1..l5)` colors + gear hooks, files `level<n>_<name>_<frame>`) `ArtLevels.cs`, fusion gear and aura `ArtFusions.cs`.
  - Pictures replaced by hand are listed in `ArtGen.HandMade` and never overwritten: add a name there after replacing one.
  - `Canvas.OutScale` sets the output size. `level*` pictures are smaller (frame 0 = card icon, larger). All game sprites must fit one 4096 atlas page (World sorting is per texture). The atlas has mipmaps (small web canvas), padding 8.
  - Then run `ArtSetup.Run()` (menu "Survivor/Setup Art & Audio") to fill `SpriteCatalog`.
  - "Survivor/Apply UI Skin" (`Editor/UiSkin.cs`, safe to run again) puts the panel and background pictures on the UI prefabs.
  - Enemy art files are named `enemy{index}_<name>_<frame>`, where index is the position in `GameConfig.Enemies`.
- **UI font:** `Assets/Art/Fonts/UiFont SDF.asset`, made from Chakra Petch Bold (OFL, cut corners like the UI) by menu
  "Survivor/Fonts/Rebuild UI Font" (`Editor/UiFontSwap.cs`): run it after new characters are added to the texts. Damage
  numbers do not use a font: `DigitAtlas` in `ArtUi.cs` draws them.
- **Editor setup menus (`Survivor/...`):**
  - `UiPrefabBuilder`: builds the UI prefabs once; existing ones are not overwritten.
  - `HudBossSetup`, `LevelUpCardSetup`, `UpgradeDataSetup`: create the upgrade assets.
  - `LocalizationSetup`.

## Architecture

**Composition and loop**
- `GameLifetimeScope` (VContainer) registers every system as a singleton, plus the ScriptableObject configs
  (`RegisterInstance(X.LoadOrDefault())`). Messages use MessagePipe (`EnemyKilledEvent`).
- A new system is a plain class registered there and ticked or drawn from `GameController`.
- `GameController` runs the whole frame in a fixed order: input, player, spawner and event systems, enemies,
  boss skills and arena, weapons and companions, then draw.
- No per-object `Update`. `GameStats.Elapsed` stops while a boss is alive.

**Enemies (`Enemies/EnemySystem.cs`)**
- Data is stored as arrays: NativeArrays plus Burst jobs for movement, grid separation and drawing.
- Removal is swap-remove. Any new per-enemy array must be added to `Spawn`, `RemoveAt`, `Grow` and `Dispose`.
- Special enemies are flags on that same data, not separate objects: ranged keep-distance (`keep`),
  flyers (`fly`), elites (`elite`). The boss is one entry, found by `BossIndex`.
- On-death hazards are per type: `Leaves Poison` in `<Id>_Settings` makes `PoisonPoolSystem` drop a poison pool (listens
  to `EnemyKilledEvent`) that hurts the hero standing in it (used by the poison spider, NhenDoc).

**Rendering (`Rendering/InstancedRenderer.cs`)**
- Everything in the world is drawn with GPU instancing: no SpriteRenderers.
- Calls are made each frame: `Sprite`, `SpriteRotated`, `Circle`, `Ring` (thickness is a fraction of the
  radius), `Line`, `Rect`, `Bar`.
- Layers are drawn in the `RenderLayer` order. Shapes come from `Resources/Shaders/InstancedShape.shader`.
- UI is uGUI + TextMeshPro, as prefabs in `Assets/Prefabs/UI`. Popups load through Addressables via `PopupCatalog`.

**Config assets in `Assets/Resources`, editable during Play.** Each one has a `LoadOrDefault()` that falls back
to code defaults.
- **Stats versus behaviour.** Numbers used for balancing are kept apart from rules and visuals:
  - Bosses: each boss (an `IsBoss` entry in `GameConfig.Enemies`) has `Resources/Bosses/<Id>/<Id>_Stats.asset`
    (`BossStats`: HP, speed, damage) and `<Id>_Settings.asset` (`BossSettings`: skill rules by distance, timing,
    arena, visuals).
  - `Resources/Bosses/BossSchedule.asset` sets which boss comes at which second (a chapter can have its own).
  - `BossSkillSystem` runs six skills in turn: dash, claw swipe, bullet burst, orbit (circling bullets fired one by
    one), summon (minions of `Summon Enemy`) and roots (waves bursting under the hero); each is switched on and tuned
    per boss in its `_Settings`.
  - `BossRoster` serves the current boss's assets: the living boss, or else the next one. Boss systems read
    `roster.Stats` / `roster.Settings`, never a single global asset.
  - Each normal enemy type: `Resources/Enemies/<Id>/<Id>_Stats.asset` and `<Id>_Settings.asset`.
    `EnemyDefinition` reads them live after `GameConfig` calls `LoadAssets()`.
  - Rules shared by all types: `EnemyStats` / `EnemySettings` (horde interval, elite schedule, swarm shape / speed, knockback). Flying swarms only come from `Swarm` events in `SpawnTimeline` (no automatic swarm).
  - `GameConfig.Enemies` keeps only identity: Id, name, color, xp, IsBoss, IsRanged.
- **Other config assets:**
  - `PlayerTuning`: the hero, camera, companions, level-up, numbers.
  - `SpawnTimeline`: `Phases` = the only source of normal enemies (types + weights, rate start -> end, max alive, HP; a gap
    keeps the phase before it, after the last phase the last one goes on; elites and `Auto` events/hordes use the current
    phase's types) and `Events` (scripted moments
    at set seconds). A chapter can use its own (`ChapterData.Timeline`).
  - `EnemyDropSettings`, `GemPickupSettings`, `GunSettings`, `SpriteCatalog`, `AudioCatalog`.
- **Game Config window** (menu "Survivor/Game Config", `Editor/GameConfigWindow.cs`): every config is edited there. It
  scans every ScriptableObject in `Assets/Resources` and searches field names too. A new config type goes under
  `Assets/Resources` and into a group of `GameConfigWindow.Rules` (otherwise it is grouped by its folder).
- **Editor previews:** companions, items, enemy types and bosses (`_Stats` and `_Settings`) have a `PreviewImage`
  (`EditorPreview`, `IHasEditorPreview`): a picture shown in the Game Config list / header and the Inspector, editor only.
  It stores a GUID + file id, not an object reference, so it never pulls art into a build; the game must not read it.
  A new kind of config with a picture: add the field + interface. "Survivor/Editor Previews/Fill Empty" fills them from
  the game's art (`Editor/EditorPreviewTools.cs`).

**Home screen, chapters, energy (`Meta/`)**
- Two scenes (`SceneFlow`, menu "Survivor/Setup Scenes"):
  - `Home.unity`: the start scene, the only one in Build Settings. `HomeLifetimeScope` + `HomeController`: sound,
    energy, chapters, Home / Settings popups.
  - `Main.unity`: the run. An Addressable ("Scenes/Main") referenced by `HomeSettings.GameScene` (AssetReference),
    loaded with `Addressables.LoadSceneAsync` on Play. `GameController` starts the run at once.
  - Back to Home: Home is loaded additively, then the run scene is unloaded through Addressables (frees its assets).
    The pause menu (menu "Survivor/Build Pause Menu", `PauseMenuBuilder`) shows the picked companions / items and has
    Continue, DPS, Home and Sound (options panel); no Restart.
  - `ScreenFader` (DontDestroyOnLoad) covers the screen during every scene change.
  - "Survivor/Play From Home" (on by default) makes Editor Play always start from Home.unity.
  - Tests load the run with `SceneFlow.LoadGame(HomeSettings.LoadOrDefault())`.
- `HomeSettings.asset`: max energy (60), cost per run (5), refill time, chapter list. `EnergyService` and
  `ChapterService` keep their state in the player save (below); chapter N opens when N-1 has been survived.
- **Player save (`Save/`)**: all progress (gems, gold, energy, chapters + claimed rewards, patrol, profile, talents,
  shop) is one `PlayerSaveData` (JSON, `Version` / `Revision`) held by `SaveService.Shared`, registered in both
  lifetime scopes so Home and the run share one copy. Services read/write `save.Data` and call `save.Commit()`;
  never PlayerPrefs. Local copy (`ILocalSaveStore`): `FileSaveStore` = `persistentDataPath/player.sav`, encrypted by
  `SaveCodec` (AES + HMAC, edited files are refused), safe writes via `.tmp` / `.bak`; on WebGL `PrefsSaveStore`
  (encrypted PlayerPrefs "save.player.enc"). `LegacySaveMigration` builds it once from the old per-key PlayerPrefs
  (or the first plain-JSON "save.player"). Menu "Survivor/Save/..." logs the JSON, opens the folder, deletes it.
  Cloud (UGS later): `SyncAsync(ISaveStore)` uploads / downloads / settles conflicts. Gems and gold change only
  through `CurrencyService.TrySpend` / `Add` (with a reason). Device settings (audio, language, display, haptics,
  debug) stay in plain PlayerPrefs.
- `ChapterData` (`Resources/Chapters/`): name key, preview, survive seconds, its own `BossSchedule`, scenery (ground
  tile + look, `Decorations` drawn by `DecorationSystem`; empty = the beach), and difficulty
  scales applied in `EnemySystem.Spawn` (HP), `Player.TryHurt` (damage taken) and `EnemySpawner` (spawn rate).
  `BossRoster` reads the played chapter's schedule.
- Home tabs: Trang bị = `HeroPage` (hero, ATK / HP, detail panel); Cường hóa = `TalentPage` (talent path built at runtime
  from templates). Rules: `TalentService` + `Resources/TalentSettings.asset` (one round of `Cycle` nodes per player level,
  bought in order with gold; milestones on the right). Bonuses apply to every run in the `Player` constructor
  (`TalentService.ApplyTo`); ATK becomes damage x (ATK / Base Atk). Menu "Survivor/Add hero + talent pages to Home UI".
- Gear (`Equipment/`, on the Trang bị page): six `EquipSlot`s, `Rarity` Common..Mythic. Pieces are `EquipmentData` assets
  in `Resources/Equipment` (asset name = save id and `equip.<name>.name` key), rules in `Resources/EquipmentSettings.asset`.
  `EquipmentService` (both scopes, save: `PlayerSaveData.Equipment`): wear, merge `MergeCount` equal pieces (same item and
  rarity) into the next rarity, salvage into that slot's materials, upgrade the slot (gold + materials, capped by the worn
  piece's rarity; the level stays with the slot). Worn stats go on the Permanent layer after talents (`Player`
  constructor); `EquipmentService.Hero` = what Home shows. `RewardKind.Equipment` gives random Common pieces.
  UI: menu "Survivor/Add equipment to hero page" (`EquipmentUiBuilder`); icons from ArtGen `UiEquipIcons`.
- Tutorials (`Tutorial/`): `Resources/TutorialSettings.asset` (menu "Survivor/Tutorial/Setup") lists sequences:
  StartOn signal, Requires, Steps (Target id, text key, hand, block, pause, complete on TapTarget / TapAnywhere /
  Signal). Code only calls `TutorialService.Signal(...)` (`TutorialSignals`: home.shown, run.started, player.moved,
  levelup.shown, `tutorial.done.<id>` to chain); targets are `TutorialTarget` components or `TutorialTarget.Mark`.
  `TutorialOverlay` (built in code) dims the screen and lifts the target above it with an override-sorted canvas.
  Finished ids are saved in `PlayerSaveData.Tutorial`; "Survivor/Tutorial/Reset progress" shows them all again.
- The language is only changed in `SettingsPopup` (Home); the pause menu has Quit instead.
- Prefabs: "Survivor/Build Home UI" (`HomeUiBuilder`, reuses the `UiPrefabBuilder` helpers).

**Hero stats (`Player/HeroStat.cs`, `PlayerStats.cs`)**
- One `HeroStat` enum for talents, items, cards, companions and the detail panel. Its numbers are saved in assets:
  only add at the end. Names, percent display and caps live in `HeroStats`.
- `PlayerStats` stacks layers: base (`PlayerTuning`, live) -> `Permanent` (talents) -> `Run` (items, cards,
  companions), each `(value + add) x (1 + %)`. Write with `Stats.Add(stat, layer, add, percent)`; read with
  `Get` or the named properties (`Might`, `MaxHp`, `CritChance`...).
- A new stat: enum entry + `HeroStats` (name key, format, cap) + its base in `PlayerStats.Base` + the place that uses it.

**Companions and upgrades**
- One `CompanionData` ScriptableObject per companion, in `Resources/Upgrades/Companions`. Each has a
  `Companion` subclass in `Companions/`.
- `CompanionKind` (enum in `PlayerTuning.cs`) and `SpriteCatalog` must get an entry for each new one.
  `UpgradeDataSetup` creates the asset.
- Card texts are short on purpose (what changes, no damage numbers) and must match the assets: check `Localization.csv`
  after changing counts (bounces, bolts, arrows...). The "ATK/s" line is computed live by `CompanionData.AttackPerSecond`
  (every new companion must implement it). Card sizes, trays: menu "Survivor/Apply Level-Up Card Layout" (`LevelUpCardSetup`,
  overwrites moves made by hand). Card colors: Themes of `LevelUpPopup`; only fusion cards (chest theme) differ. The trays
  above the cards (`OwnedTrayView`) list `UpgradeService.OwnedCompanions` / `OwnedItems`.
- Tapping a recipe strip under a card opens `FusionDetailView` (a child of `LevelUpPopup`, made by menu "Survivor/Setup Fusion Detail");
  the strip has its own `TapButton`, so nothing is picked. `FusionRecipe` carries its texts and the owned levels.
- Fusions (for example Wukong = max Monkey + max Otter) use `CompanionData.FusionOf`, `MaxLevel` and
  `ConsumeIngredients`, and are handled in `UpgradeService`. A companion may be an ingredient of several fusions
  (BearRifle: Cowboy and FlameBear; ChiPheo: Rocketeer and FlameBear): every ready fusion is offered, the one picked
  takes the ingredients.
- Each level of a 5-level companion has its own look: `SpriteCatalog.LevelLooks` (filled by `ArtSetup`), read with
  `Companion.LevelLook` / `LevelWeapon` and `SpriteCatalog.CompanionIcon(data, level)`. Fusions have one look plus a burning aura
  (`CompanionSystem.DrawFusionAura`, `PlayerTuning.FusionAura*`).
- Items are `ItemData` assets.
- Fusion diagram: menu "Survivor/Companions/Export Fusion Diagram" (`Editor/FusionDiagramExport.cs`, batch:
  `-executeMethod FusionDiagramExport.Run`) writes `Logs/FusionDiagram.html` (tree, recipes, checks) from the
  `CompanionData` assets and opens it. Companion pictures come from `SpriteCatalog.CompanionIcon` (also used by the cards).

**Localization (`Localization/`)**
- `Loc.Get(key)` / `Loc.Format(key, args)` read `Resources/Localization/Localization.csv`. Columns:
  Key, Description, English, Vietnamese, Japanese.
- Languages are set in `Resources/LocalizationSettings.asset`. Each language has a list of font rules. The first
  rule whose From Font / From Material matches a text's original font and material wins, and the text switches
  to To Font / To Material.
- Replacement fonts and materials are Addressables (`LocFonts`). They load when the language is chosen and the
  previous language's are released once the new ones are in.
- Every string the player sees must be a CSV key:
  - Fixed labels in prefabs use the `LocalizedText` component.
  - Text set from code uses `Loc` and refreshes on `Loc.Changed`. The `TMP_Text` gets a `LocalizedFont`.
  - Text fields in assets hold keys and are read with `Loc.Text()`.
- Companion and item text: keys are derived from the asset name (`companion.<asset>.name/.desc/.level2..5`,
  `item.<asset>.name/.desc`).
- After adding UI labels, run "Survivor/Localization/Setup". The debug panel, tooltips and headers are not
  localized.
- The team edits the table in a Google Sheet. "Survivor/Localization/Download from Google Sheet" overwrites the
  CSV from `LocalizationSettings.GoogleSheetUrl`. This is one way only and Editor only.

## Pitfalls

- When editing files from the shell, use the Edit tool or `sed`. Do not use perl `s|...|...|` with `\|\|` in the
  pattern; it has corrupted files before.
- On the instanced shader, a white flash on a half-transparent sprite shows the whole quad as a rectangle.
- `ArtGen.cs` must stay C# 5 (old `csc`).
- The project path has a space ("Unity Documents"): the Firebase resolver's local Maven repo URI then breaks Gradle 9
  ("Cannot convert URI ... to a file"). `Editor/GradleRepoPathFix.cs` encodes it as %20 in the generated settings.gradle;
  do not fix it in `settingsTemplate.gradle` (EDM4U rewrites that block).
- Every ScriptableObject / MonoBehaviour class needs its own file named like the class. Otherwise its assets are saved
  with `m_Script: {fileID: 0}`: they still work in the Editor, but in a build they have no script and load as null.
