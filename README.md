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

#### Tools & Items
- **Pickaxe**: The tool to destroy the terrain and collect the ore.
- **Torch**: A consumable item to light up the dark area.

---

### Player
A First-Person Player with a pickaxe and a torch.

### View 
First Person

---

### Technical Design
- **Engine**: Unity Engine 6  
- **Language**: C# (for Unity)  
- **Platform**: PC (Windows/macOS)  
- **Rendering Pipeline**: Universal Render Pipeline (URP) for dynamic lighting and performance scalability  
- **Lighting System**: Real-time global illumination managing brightness, heat, and energy decay  
- **Physics System**: Unity Physics 6 with collision and destructible terrain layers  
- **Audio**: 3D spatial sound with reverb zones for realistic cave acoustics  
- **Save System**: Persistent player upgrades and progress between attempts (ScriptableObject + JSON)  

---

### GamePlay Design
#### Lights Up
- **The Main Score Factor of the game**
- The light enough place are "Safe area" to avoid temperature drop, once energy is used up, one attempt is over.
- The percentage (probably) will be the main multiplier to the final score.
- If one did not get back in an attempt, the reward will be cut to half（or less）, and the torch you placed will be lost.

#### Collecting Bonus
- **The Secondary Score Factor of the game**
- There are some bonus in the cave that can be collected by destroying the ore block with a certain level of pickaxe.
- The bonus will be added to the score.

#### Energy System
- When you move, you consume your Energy Bar.
- Energy bar consumes slower as the environment gets lighter.
- Energy is a player's property that can be upgraded before an attempt.
- The energy will recover between 2 attempts.

---

### Additional Mechanics
#### Exploration Depth & Risk
- The cave is procedurally generated — the deeper you go, the rarer the ore, but the faster your energy depletes.
- Torches left behind mark explored zones and act as checkpoints for light recovery.

#### Environment Effects
- **Temperature Drop**: Staying in darkness for too long causes screen blur and slower movement.
- **Collapse Events**: Over-mining may trigger falling rocks or temporary blockades.

#### Tool & Torch Upgrades
- **Pickaxe Levels**: Affect mining speed, range, and ore type compatibility.
- **Torch Upgrades**: Extend burn time, radius, and can include special torches (e.g. crystal torches for infinite light but small radius).
- ****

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
