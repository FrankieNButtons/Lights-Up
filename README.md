# <center>Game Design Document for "Lights Up"</center>
## <center>by Frankie WAN</center>



### Game Name
Lights Up

### Genre
Racing/Adventure

---

### Game Elements
#### Scene Construction
- **Stones**: The Main terrain element of the game that made up the cave.
- **Ore**: The Bonus terrain element to be destroyed and collected.
- **Edge Walls**: Hazard boundary walls that define play area and prevent escape.

#### Tools & Items
- **Pickaxe**: The tool to destroy the terrain and collect the ore.
- **Torch**: A consumable item to light up the dark area.
- **Upgrades**: Persistent boosts bought with ore (energy, pickaxe, torch).
- **UI Indicators**: Light percentage, ore bonus, and energy feedback.

---

### Player
A First-Person Player with a pickaxe and a torch.

### View 
First Person

### Core Loop
1. Enter the cave from a surface entrance.
2. Explore and place torches to increase lit coverage.
3. Mine ores to increase bonus score and fund upgrades.
4. Decide whether to return safely or push deeper.
5. Return to the entrance to cash in; failure reduces rewards.

---

### Technical Design
- **Engine**: Unity Engine 6  
- **Language**: C# (for Unity)  
- **Platform**: PC (macOS/Windows(Support on ))  
- **Rendering Pipeline**: Universal Render Pipeline (URP) for dynamic lighting and performance scalability  
- **Lighting System**: Real-time lights (torches + ambient) with flicker and occlusion checks  
- **Physics System**: Unity Physics 6 with collision and destructible terrain layers  
- **Audio**: 3D spatial sound with reverb zones for realistic cave acoustics  
- **Save System**: Persistent player upgrades and progress between attempts.  
  - Current: PlayerPrefs (credits, torches, pickaxe ownership/current, energy drinks) + daily profit/reset.  
  - <!-- Planned: ScriptableObject + JSON -->

---

### GamePlay Design
#### Lights Up
- **The Main Score Factor of the game**
- Lit surfaces are **Safe Areas**. Darkness causes faster energy drain and risk.
- Light coverage percentage is the **primary score multiplier**.
- If the player fails to return, rewards are reduced (half or less) and torches are lost.
- Natural/ambient light counts toward the baseline (start is not 0%).

#### Collecting Bonus
- **The Secondary Score Factor of the game**
- There are some bonus in the cave that can be collected by destroying the ore block with a certain level of pickaxe.
- The bonus will be added to the score.
- Ore types have different rarity, depth ranges, and pickaxe requirements.

#### Energy System
- When you move, you consume your Energy Bar.
- Energy bar consumes slower as the environment gets lighter.
- Energy is a player's property that can be upgraded before an attempt.
- The energy will recover between 2 attempts.
- Sprint/dash consumes extra energy.

#### Current Mechanism (Implemented, 2026-01-20)
- **Round flow**: a round ends when endurance reaches 0 or the player quits; safe return is detected by sky exposure (upward raycast).
- **Endurance**: base 500 each round. Drain per second: Stand 1, Walk 2, Jump 3, Dig 4. Unlit areas double the drain.
- **Lighting**: Light Up Rate is computed from cave surface sampling; ambient light is included as baseline.
- **Ore spawn**: weighted by type and depth, avoids sky-exposed blocks, and prefers solid neighbors; bonus values follow the current ore table.
- **Credits**: Credit Earned = OreBonus * (LightUpRate + EnduranceConsumeRate) / 2. Safe return = x1, unsafe return = x0.5.
- **Torches**: global inventory, start 100, buy/sell 1 credit, refund torches placed in a round if return is unsafe, reset to 100 on a new day.
- **Energy Drink**: +50 endurance for the next round, stackable, 25 credits each.
- **Pickaxe**: tiers with costs (Stone 99, Iron 199, Gold 499, Diamond 999). Owned picks can be switched with Prev/Next. Resets to wood on a new day or reset.
- **Super Miner Intuition**: mining wireframe color indicates ore within pick reach, even if you cannot mine it yet.
- **Persistence**: credits, torches, pickaxe ownership/current, and pending drinks persist across sessions; credits gain 2% profit on a new day.
- **Pause / Quit**: quit from pause triggers unsafe end-of-round and shows the mission report.

---

### Additional Mechanics
#### Exploration Depth & Risk
- The cave is procedurally generated — the deeper you go, the rarer the ore, but the faster your energy depletes.
- Torches left behind mark explored zones and act as checkpoints for light recovery.
- Entrances allow safe exit and reset points.

#### Environment Effects
- **Temperature Drop**: Staying in darkness for too long causes screen blur and slower movement.
- **Collapse Events**: Over-mining may trigger falling rocks or temporary blockades.
- **Visibility**: Fog and darkness force strategic torch placement.

#### Tool & Torch Upgrades
- **Pickaxe Levels**: Affect mining speed, range, and ore type compatibility.
- **Torch Upgrades**: Extend burn time, radius, and can include special torches (e.g. crystal torches for infinite light but small radius).
- **Energy Upgrades**: Increase max energy and reduce drain in dim areas.

#### Score System
| Factor | Description | Effect |
|---------|--------------|--------|
| **Light Up Percentage** | Proportion of cave illuminated | Main multiplier |
| **Ore Bonus** | Total value of mined ore | Secondary score |
| **Failed to Return** | Successfully returning to entrance | 0.5× total score |
| **Total Score** | The Final Score you get |  |

#### Upgrade System
- Use collected ore to buy permanent upgrades:
  - Energy capacity  
  - Pickaxe power  
  - Torch efficiency  
  - Environmental resistance  
- Upgrade menu appears before each attempt (prep phase).

---

### Game Flow
1. **Preparation Phase** — Upgrade tools, check torch stock, and plan the attempt.
2. **Exploration Phase** — Enter the cave, mine ores, place torches, and monitor energy.
3. **Decision Phase** — Choose whether to continue deeper or safely return.
4. **Return Phase** — Exit the cave to claim rewards or collapse if energy runs out.
5. **Upgrade Phase** — Use collected ore to enhance player attributes for the next run.

---

### User Interface (UI)
- **HUD Elements**
  - Energy Bar (top center)
  - Torch Count (bottom right)
  - Ore Score (top right)
  - Light Up Percentage (bottom left)
- **Menus**
  - Main Menu (Start / Settings / Quit)
  - Upgrade Menu (Pickaxe, Torch, Energy)
  - Results Screen (Score, Ore, Depth)
- **Visual Feedback**
  - Flickering lights in dark areas
  - Frost and heartbeat effects when energy is low
  - Soft sound cues for nearby ore or danger
  - On‑screen prompts when pickaxe tier is too low

#### Current HUD (2026-01-20)
- Endurance bar bottom-left with numeric value.
- Light Up bar above endurance, showing coverage percent.
- Torch counter bottom-right ("Torch: X").
- Ore leaderboard panel on the left with Ore Bonus and per-ore counts.
- Mission Report overlay on round end with credit count-up.

---

### Summary
**Lights Up** is a first-person cave adventure that combines **light-based survival** with **exploration and risk management**.  
Players must balance their **torch placement**, **energy consumption**, and **greed for deeper treasures** — only those who return safely will bring the light back to the surface.

---


# Development Log
### 2025-10-02
**Started Game Design Document**: Come up with the `Minecraft-Like` design of *Lights Up* due to my experience as a private sever owner
### 2025-10-08
**Generally Finished Game Design Document**: 
### 2025-10-10
**Getting down to `Marching Cube Algorithm` implementation in Unity**: Implementation for a destructive terrain in Unity, for destructive terrain is a essential part ok game design.
### 2025-10-15
**Finished Terrain Generation & Rendering System**: Being able to generate terrain automatically and render it with a material in Unity.
### 2025-10-17
**Started to implement the `Destroy` system**: Implementation for a destroy system in Unity, for pickaxe is a essential part ok game design, And realized the build test today.
![first destruction test](images/image.png)
### 2025-10-20
**Modifing the `Destroy` system to a Interval-timed One**:
### 2025-10-25
**Finish Rescaling the world and make Marching Cube Editing an partial update to fix the performance issue**: 
### 2025-10-29
**Setting Up light system and destroying particle system**:
### 2025-10-30
**Bad Trial on Cave System**:
![alt text](images/badcave.png)
### 2025-11-01
**Modeling for Miner Player and Pickaxes**: 
### 2025-11-07
**Finally Got the Pickaxe and Miner Player, rendered out from Blender**: The miner is modified from this [model](https://sketchfab.com/3d-models/miner-e7e6abeac3b0442b8e7851c542806175)
### 2025-11-13
**All Animation keyyed**: With three animation of Miner: Walk, Idle, Breaking made, waiting for animator to set up.
### 2025-11-20
**Finally got Animator Fixed**: With the help of Creed, I got the Loop of Animation setted, and folloe the instruction of the documentation of animator, I fix the transition and scripts, the player animatuion.
### 2025-11-27
**Ore system update**: A relatively complete Ore bonus system updated, with an dig out and collection animation system and ore light system added.(rendered as sphere for now).
### 2025-12-01
**Finally fix the Shadow problem**: the procession is so simple: making the shadow mode from `on` to `two-sided`, and add a dictionary to track the vertMap, to avoid light leakage, and an further reduce to the environmental light, an dark scary cave is all set!!!!!!!
### 2025-12-02
**A Try on setting up the UI for player**: an simple Ore Bonus count is added to the Player's screen.
### 2025-12-06
**Cave and Ore Generation Update + Optimization**: Added a single large branching cave generator with Marching Cubes batch carving to avoid per-step remesh. Updated ore generation to avoid sky-exposed top surfaces while biasing ore toward cave-adjacent voxels and increasing vein sizes near caves. The workflow now favors carving first, then ore placement for better cave-reveal behavior.
### 2025-12-08
**Mining Progression + Ore Rules + Cave Performance**: Added pickaxe tier system (speed/radius/ore permissions), ore-aware carve blocking, and dynamic wireframe/feedback with flashing red and floating “XX pick required to collect XX” text. Optimized cave generation by batching carve edits and remeshing once. Updated ore placement to avoid sky-exposed top surfaces, reduce floating ore via neighbor checks, and keep random scatter independent of caves unless explicitly enabled.
### 2025-12-20
**C\Codex Setup**: Set up Codex when transfer in Cairo Airport and accelerated implementation to finish the following tasks within 10 days, covering boundary walling, cave entrance spawning, dash controls, and ore placement cleanups.
### 2025-12-30
**Torch Flicker + Sparks vs Tutorial Behavior**: Added flickering torch lights with orange glow and spark particles; results differed from the engine behavior shown in the teacher’s tutorial after following the same steps, so custom code-based flicker and particles were implemented to match the intended feel, as the background of texture wasn't correctly removed.

---

## Implementation Log (Codex Sessions)
This section records the concrete implementation path, the pivots we took, and the problems that remain. It is intentionally detailed so we can retrace decisions later.

### 2025-12-30
**Menu baseline + torch VFX stabilization**
- Implemented the main menu overlay inside the gameplay scene to avoid a new scene split.
- Added the initial menu layout (Play/Settings/Quit + title).
- Fixed torch particle warning by forcing velocity over lifetime curves to consistent mode (x/y/z set explicitly).
### 2025-12-31
**Menu preview puppet + camera stacking**
- Kept the rotating map as the base camera (terrain-only culling) and overlaid a full-screen player-only camera (depth-only clear) for the floating miner preview.
- Parent the miner to the preview camera with a fixed offset/rotation/scale so it stays in a consistent screen position.
**Menu preview puppet + single camera**
- Switched to a single menu camera that renders both terrain and player layers, with the miner parented to the menu camera so it appears as a floating preview without a split viewport.
- Outcome: menu usable but preview strategy still undecided; VFX warning resolved.
**Preview iteration 1: split camera viewport**
- Added a menu camera on the right side, targeting the player layer only.
- Issue: right panel turned fully black in some runs because the background map camera didn’t consistently render behind it.
- Attempted fixes: clear flags + depth ordering changes; inconsistent results across runs.
- Decision: park split‑viewport approach and try a different rendering strategy.

### 2025-01-01
**Preview iteration 2: RenderTexture + RawImage (abandoned)**
- Built a RenderTexture preview and displayed it with a UI RawImage.
- Result: black/white output and transparency failure in this project’s setup.
- Decision: revert RawImage approach, return to camera‑only rendering.

### 2026-01-02
**Preview iteration 3: “puppet” anchored to menu camera**
- Parented the miner to the menu camera while the menu is open.
- Set fixed local offset/rotation/scale to mimic a static preview model (Minecraft‑style).
- Disabled the CharacterController during menu and restored transforms on Play.
- Outcome: preview improved, but black background could still appear depending on camera stacking.

### 2026-01-03
**Pause menu + Quit flow**
- Added Esc pause menu with Continue / Settings / Upgrade / Quit Menu.
- Time scale set to 0 while paused; cursor unlocked.
- Wired main menu Quit to `Application.Quit()` (editor logs instead of quitting).
- Outcome: menu interactions functional; Settings/Upgrade left as placeholders.

### 2026-01-04
**“Lights Up” coverage system + UI**
- Implemented surface sampling on the cave mesh to estimate lit coverage.
- Included ambient light so baseline coverage is not 0%.
- Added a UI text readout (“Lighted Up: xx.x%”) alongside Ore Bonus.
- Trade‑off: sampling density vs runtime cost; configurable intervals and sample counts.

### 2026-01-05
**Edge wall stripes + lighting warnings (partial)**
- Added stripe width control to the edge wall shader texture pipeline.
- Attempted diagonal stripe style, reverted to straight vertical bands when squares appeared.
- Observed Unity shadow atlas warnings from too many torch lights casting shadows.
- Decision pending: disable torch shadows vs reduce shadow resolution vs increase atlas size.

### 2026-01-06
**Round flow + endurance + summary panel**
- Added endurance drain (stand/walk/jump/dig) and round end when it reaches 0.
- Added "Return Safe" check via sky raycast; unsafe return halves credits.
- Built Mission Report summary with formula and credit count-up animation.
- Issue noted: early-quit report overlapped the start menu (fixed later).

### 2026-01-07
**Start menu UI + leaderboard**
- Added Ore Bonus leaderboard panel with per-ore counts on the gameplay HUD.
- Wired summary "Finish Today's Work" flow back to the start menu.
- Back button text issue: "<" glyph not visible in TMP; switched to "Back" only.
- Layering trial: forced panels to front via `SetAsLastSibling` to fix text draw order.

### 2026-01-08
**Status HUD + darkness penalty**
- Replaced legacy text indicators with endurance/light bars and icon HUD.
- Added unlit endurance multiplier (darkness doubles drain).
- Issue found: bar fill width did not change (root cause fixed on 01-10).

### 2026-01-09
**Pause menu + unsafe quit warning**
- Added pause settings full-screen panel and quit warning dialog (Cancel/Sure).
- Quit from pause triggers unsafe end-of-round report.
- Settings in pause hide the main pause menu content.

### 2026-01-10
**UI bar fill fix (endurance/light bars)**
- Root cause: `Image.Type.Filled` ignores `fillAmount` when Source Image is null.
- Fix: added `GetWhiteSprite()` to create a tiny white sprite and assigned it to both background and fill images.
- Result: fillAmount now shrinks the colored bar to reveal the grey base; tinting works as expected.

### 2026-01-11
**Torch inventory migration**
- Moved torch counts and buy/sell logic into `PlaceTorch` (global, persistent).
- Added torch refund for unsafe rounds by tracking torches placed this round.
- Removed torch counters from round-scoped UI.

### 2026-01-12
**Energy drink + pickaxe upgrades**
- Added Energy Drink upgrade (stackable +50 endurance next round).
- Added pickaxe tiers with buy + Prev/Next switch among owned picks.
- Stored pickaxe ownership and current tier in persistent progress.

### 2026-01-13
**Settings + tutorial groundwork**
- Added master volume slider, body visibility toggle, torch flicker toggle.
- Added tutorial panel and back button fixes; later converted to scrollable sections.
- Puppet hides when Settings/Upgrade/Tutorial panels are open.

### 2026-01-14
**Persistence + daily rules**
- Added `GameProgress` to persist credits, torches, pickaxes, and energy drinks.
- Implemented daily profit (2%) and daily reset for torches and pickaxe to wood.
- Added reset button to clear progress and re-apply defaults.
- Fixed Mission Report so it stays on gameplay view instead of overlapping the menu.

### 2026-01-15
**Polish + build reliability**
- Mission Report now hides the ore leaderboard and forces the miner to idle.
- Tutorial updated with ore spawn rules and darkness endurance penalty.
- Ensured edge walls spawn in builds by auto-attaching `EdgeOfWorldWall` at runtime.

### 2026-01-16
**Tutorial scroll mask fix + back button issue (partial)**
- Issue: the ScrollRect viewport used a Mask with a fully transparent Image, so the Mask alpha clipped all content.
- Fix: set the viewport Image to Color.white and keep `mask.showMaskGraphic = false` so it masks without drawing a visible box.
- Back button: changing "< Back" to "Back" and forcing mesh update did not restore visibility; likely the TMP child RectTransform is collapsed.
- Next trial (pending): force the TMP RectTransform to stretch to its parent (anchor min/max 0..1, offsets zero).

### 2026-01-17
**Striped warning edge wall (effort log)**
- Removing special symbols: kept runtime asset names ASCII (`EdgeWall_RuntimeMat`, `EdgeWall_Stripes`) to avoid build stripping quirks.
- Matching render pipeline: tried URP/Unlit, Unlit/Texture, and Standard shader fallbacks via `Shader.Find`.
- Create runtime material in scripts: generated a procedural stripe texture, assigned it to `_BaseMap` / `_MainTex`, and scrolled UVs.
- Style trials: diagonal stripes produced square artifacts, reverted to straight warning bands.
- Outcome: black-yellow stripes still inconsistent in build; kept runtime auto-attach for walls but appearance needs further work.

### 2026-01-20
**Invite-friends test update (ready for full build)**
- Raised default endurance to 500 and documented the updated rule in the tutorial.
- Stone pickaxe can now mine bronze; pickaxe prices rebalanced (99/199/499/999).
- Added "Super Miner Intuition" tutorial note about wireframe color revealing nearby ore reach (even if not minable yet).
- Status: ready to build the full game.

### Persistent issues / open items
- **Preview black background**: still appears in some runs; likely camera stacking/culling order. Next step: dedicated menu scene or standardized camera stack.
- **JobTempAlloc warning**: unresolved without callstack from `-diag-job-temp-memory-leak-validation`.
- **Edge wall stripe refresh**: width changes can require forced rebuild if texture caching persists.
- **Back button text**: still missing in some panels; likely TMP child RectTransform collapsed and needs anchor stretch.

---

# Known Hardships and Trade-offs (Summary)
- **Menu preview rendering**: multiple paradigm switches (viewport camera -> RenderTexture -> puppet model).
- **Lighting**: torch shadows cause atlas warnings; disabling shadows is a trade-off for stability.
- **Core metric**: lit-coverage is approximate and depends on sampling density (accuracy vs performance).
- **JobTempAlloc warning**: requires profiling data; cannot be fixed blindly.
