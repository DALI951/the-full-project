# HANDOFF.md — MinAge

> State of the work for whoever picks this up next (other device, other chat, future you).
> Rewrite it, don't append. Body may be `Nothing pending.` — the file always exists.

Last updated: 2026-12-02 22:15 · by: Antigravity (DESKTOP-OJME2E2)

## Current State & Verified Release (`v1.0.0`)

MinAge has been completely overhauled into an optimized, 60 FPS Age of Empires–inspired medieval RTS with live Blender 5.2 assets, rigged animated wildlife, buildable Houses (`+10 Max Pop`), direct source gathering, combat/destruction animations, zero-overlap AoE4 HUD, studio orchestral soundtrack, verified 2-process Mirror multiplayer, a FitGirl-style LZMA2 Windows Setup installer (`48.4 MB`), and GitHub Actions CI/Release automation.

### Verified Automated Proof Suite
1. **In-Editor 7-Test Gameplay, Performance, Camera, UI & Audio Suite (`/cinema/run-tests` — 7/7 PASS, 0 errors/asserts):**
   - `Performance_FPS`: **60.0 FPS** locked (30 frames in 0.50s on GTX 1650)
   - `Camera_MinimapJump_NoStick`: Camera moved `60.0m` cleanly on minimap jump and stayed with zero rubber-banding
   - `Deer_RiggedAndAnimated`: Rigged Blender Woodland Stag active with `DeerAnimator` (`Idle`, `Walk`, `Die`)
   - `Villager_DirectSourceGather`: Wood incremented `300 -> 310` directly at tree with zero round-trip back to Town Center
   - `House_BuildMenu_PopBonus_CollapseFX`: House present in Villager Build Menu (`[U] House 50W +10P`), MaxPop `20 -> 30 -> 20`, `CollapsingBuildingFX` triggered on destruction
   - `UI_ZeroOverlap_DynamicToggle`: Center Royal Command Deck automatically hides whenever Unit/Building/Resource inspection panels open and restores on deselect
   - `Audio_OrchestralLoaded`: `AudioManager` auto-bootstrapped (`IsInitialized=True`), `GameMusic.wav` (`88.1s`) + stereo meadow ambience active
2. **Real 2-Process Mirror Multiplayer Proof Test on `Builds/Win64/MinAge.exe` (Host EXIT 0, Client EXIT 0, 0 Exceptions):**
   - Fixed critical Mirror networking bug where `Assets/Prefabs/playerPrefab.prefab` sat at `(544.28, 205.82, -23.48)` (`582m` off-map > `DistanceInterestManagement.visRange = 500`), which previously filtered out all enemy units, enemy buildings, and constructed Houses from remote clients!
   - Host & Client connected over `127.0.0.1:7777` in `0.3s`, transitioned into `GameScene`, synced all `5` Buildings (`+1` Server-spawned `House`), `11` Units, `SyncedP0MaxPop=30`, `P1 Food=500 Wood=500`, and executed live `CmdMoveUnit` from Client to Server with `0` exceptions.
3. **Windows x64 Standalone & FitGirl-Style Repack Installer:**
   - `Builds/Win64/MinAge.exe`: `130.07 MB` built in `10.7s` (`MinAgeBuildPipeline.cs`)
   - `Builds/Installer/MinAge_Setup.exe`: **`48.4 MB`** (`62.8%` smaller via Inno Setup LZMA2 Ultra64 solid compression; custom medieval wizard art, looped orchestral setup music with live `Music: ON/OFF` toggle, Desktop/Start Menu shortcuts, and verified silent unpack + clean uninstall).
   - GitHub Actions workflow: `.github/workflows/build-and-release.yml` + `Installer/MinAgeSetup.iss`.

## Key Architecture & Files Modified
- **Performance & Rendering:** `FogOfWar.cs` (256×256 `Color32[]` @ 7 Hz), `FogRevealer.cs`, `FogOfWarShader.shader` (5-tap smooth blur), `AoE4PostProcess.shader` (single-tap ACES + golden grade), `AoE4Water.shader` (turquoise depth + glints + shoreline fade), `AtmosphericVisuals.cs` (`SystemInfo.supportsInstancing` guard + 12 Hz culled grass), `MedievalPropAtmosphere.cs` (soft radial circle particles, zero Forward-Add prop point lights), `EffectManager.cs` (soft radial particle texture), `MinimapSystem.cs` (8 Hz dot updates + instant `JumpToPosition`).
- **Camera & Controls:** `RTSCamera.cs` (`JumpToPosition` + external-move sync eliminating minimap stickiness), `SelectionManager.cs` (`H` focuses TC; `X` stops units).
- **Gameplay, Animations & Networking:** `Villager.cs` (direct source gathering + Mirror sync), `House.cs` (`+10 Max Pop`), `NetworkedPlayer.cs` (`AddMaxPopulation` + `(0,0,0)` anchor), `ResourceManager.cs`, `RTSNetworkManager.cs` (`visRange = 2000`), `CombatAndBuildingAnimFX.cs` (melee lunge/sparks/recoil, building hit shudder/smoke/fire, 1.35s building collapse + flying rubble, tree timber-fall), `AnimalNode.cs`, `MinAgeAutoTestRunner.cs`.
- **UI & HUD:** `AoE4CinemaHUD.cs`, `UnitInfoUI.cs` (full-width AoE4 card with painterly portraits & zero-overlap layout), `BuildMenuUI.cs` (`4×2` high-contrast slate/gold grid with `[Q]-[U]` hotkeys including `House 50W +10P`), `BuildingInfoUI.cs`, `MainMenuCinemaBackdrop.cs`, `AudioManager.cs` (auto-bootstrap across scenes).
- **3D Models, Audio & Build/Installer:** `Assets/Models/BlenderCrafted/` (16 Blender 5.2 FBXs including `AoE_Deer_Animated.fbx` & `AoE_House.fbx`), `Assets/Resources/Audio/`, `Assets/Resources/HUD/`, `Assets/Editor/MinAgeCinemaBuilder.cs`, `Assets/Editor/MinAgeBuildPipeline.cs`, `Installer/MinAgeSetup.iss`, `.github/workflows/build-and-release.yml`.

## Pending / Next Opportunities
- To enable automatic cloud rebuilds on GitHub Actions when pushing new `v*` tags, add `UNITY_LICENSE` (plus optional `UNITY_EMAIL` / `UNITY_PASSWORD`) under GitHub Repository Settings → Secrets and variables → Actions.
