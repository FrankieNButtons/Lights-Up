# Report: Lights Up (Project Status Report)

## Introduction
Lights Up is a first‑person cave exploration game built around a simple narrative: a lone miner enters an unstable cave system to recover rare ores and restore light to the underground. The player’s survival depends on light placement, resource management, and the choice of how deep to explore before returning safely. This report summarizes the project up to now, following the required template, and captures the implemented systems, the technical decisions, and the unresolved issues.

## Planning
Planning was guided by the original GDD and a rolling set of implementation tasks. The development approach was iterative: build a prototype of a system, test in‑engine, then optimize or re‑implement when behavior diverged from expectations. Core milestones were:
- Terrain generation using Marching Cubes
- Destructible terrain and mining workflow
- Cave generation and entrances
- Torch lighting and flicker + sparks
- Ore system and collection
- UI elements and menu flows
- Light coverage (“Lights Up” system)

Practical planning used a task list mindset (similar to Trello) to prioritize: terrain → mining → caves → lighting → UI → polish. Major pivots (e.g., menu preview rendering) were documented in the Implementation Log in README.

## Modelling
### Structure
- The cave terrain is generated procedurally using Marching Cubes (3D voxel grid sampled into a mesh).
- Terrain is editable (carve/fill) for mining interactions.
- Ores are placed as separate mesh instances, influenced by cave adjacency and depth.

### Textures and Lighting
- Terrain uses a material suitable for URP with two‑sided shadows to reduce light leaks.
- Edge‑of‑world walls are generated procedurally and textured with a yellow/black stripe texture.
- Lighting is primarily real‑time: torches are point lights with flicker and optional sparks.

## 3D Physics
Physics is used in three main places:
1. **Character movement**: A CharacterController drives player locomotion, gravity, coyote time, and dash.
2. **Mining**: Raycasts from the camera detect terrain surface for carve/fill actions and torch placement.
3. **Placement/visibility**: Torch placement uses raycast hits to align and offset lights from the surface.

The cave mesh also includes a MeshCollider so the player interacts with the carved geometry.

## Script (Example + Explanation)
Below is a representative snippet from `Assets/Scripts/PlaceTorch.cs` that shows how torches are placed and configured at runtime:

```csharp
if (Physics.Raycast(ray, out hit, maxPlaceDistance))
{
    Vector3 spawnPos = hit.point + hit.normal * surfaceOffset;

    GameObject lightObj = new GameObject("TorchLight");
    Light pt = lightObj.AddComponent<Light>();
    pt.type = LightType.Point;
    pt.range = 8f;
    pt.intensity = lightIntensity;
    pt.shadows = LightShadows.Soft;
    pt.color = torchColor;

    lightObj.transform.position = spawnPos;
    lightObj.transform.rotation = Quaternion.LookRotation(-hit.normal, Vector3.up);
    lightObj.transform.SetParent(hit.collider.transform);

    var flicker = lightObj.AddComponent<TorchFlicker>();
    flicker.baseIntensity = lightIntensity;
    flicker.color = torchColor;
}
```

**Explanation**: A raycast finds the cave surface, then a new `Light` is created at the hit point and offset slightly along the surface normal to avoid z‑fighting. The torch is aligned to the surface, attached to the terrain, and given a flicker behavior. This demonstrates runtime object creation, component composition, and a practical gameplay mechanic.

## Multimedia
- **Particles**: Torch sparks use a particle system built at runtime. Flicker and warm color gradients enhance visual feedback.
- **Lighting**: Torches create localized lighting pockets, essential for visibility and gameplay.
- **UI**: The ore bonus and light coverage are displayed using TextMeshPro for clarity.

Audio is planned but not yet a primary focus; placeholders are acceptable in this stage.

## Highlights (Beyond Lab Material)
1. **Marching Cubes Terrain**: Full dynamic terrain generation with local edit remeshing and vertex welding to reduce light leaks.
2. **Cave Generation and Entrances**: Automated carving with entrance detection and spawn points.
3. **Light Coverage System**: Surface sampling to compute a “lit percentage” of the cave, forming the game’s core scoring metric.
4. **Menu System Iterations**: A complex menu flow with a rotating map background and a camera‑locked miner preview (“puppet”).
5. **Ore System**: Depth‑biased, cave‑adjacent ore placement with mining restrictions by pickaxe tier.

## Summary
Lights Up is currently a playable prototype of a lighting‑driven cave exploration game. The procedural cave terrain, mining, ore bonuses, and torch lighting are functional. The player can place lights, mine, and track ore bonuses and light coverage. UI and menu systems are in place, with some ongoing refinement.

**Critique / Current Issues**:
- **Menu preview rendering** has been a recurring challenge due to camera stacking and transparency. The latest approach uses a camera‑locked puppet model.
- **Lighting performance**: too many torch lights can trigger shadow atlas warnings. A final policy on shadow use is needed.
- **JobTempAlloc warning**: suspected allocation leak in job systems; requires a diagnostic callstack to resolve.
- **Edge wall stripes**: stripe width control is present but can require refresh logic to update at runtime.

## Future Work
- Stabilize the menu preview rendering (possibly move menu to a dedicated scene).
- Implement proper audio (ambient cave, torch crackle, mining effects).
- Add upgrade and settings menus with real functionality.
- Improve the light coverage calculation (optimize sampling and performance).
- Resolve JobTempAlloc warning using the Unity diagnostic flag.
- Add a results screen with final score breakdown.

## Appendix A: GDD
See `README.md` (Game Design Document section).

## Appendix B: Source Code Repository
**Repository link**: _[add your repo URL here]_

## Appendix C: Scripts
Key scripts include:
- `Assets/Scripts/MarchingCubes.cs`
- `Assets/Scripts/GenerateCaves.cs`
- `Assets/Scripts/GenerateOres.cs`
- `Assets/Scripts/PlayerMovements.cs`
- `Assets/Scripts/PlaceTorch.cs`
- `Assets/Scripts/TorchFlicker.cs`
- `Assets/Scripts/CaveLightCoverage.cs`
- `Assets/Scripts/StartMenuController.cs`

## Appendix D: Asset References
- Miner model based on: https://sketchfab.com/3d-models/miner-e7e6abeac3b0442b8e7851c542806175
- Other assets: terrain textures, UI fonts, and icons (list specific assets here if used).

## Appendix F: Report References
- Unity Manual and Scripting API (Unity 6 / URP)
- Marching Cubes references and lookup tables
