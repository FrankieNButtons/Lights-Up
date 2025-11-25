using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Handles ore placement, ore exposure, ore collection, ore reveal feedback,
/// ore mesh rendering, and weighted spawn probabilities.
/// This script MUST be placed as a CHILD of the MarchingCubes GameObject.
public class GenerateOres : MonoBehaviour
{
    // ------------------------------------------------------------
    //  Ore Types
    // ------------------------------------------------------------
    public enum OreType
    {
        None,
        Coal,
        Bronze,
        Iron,
        Gold,
        Diamond
    }

    [System.Serializable]
    public struct OreInfo
    {
        public Color color;      // debug visualization
        public float radius;     // reveal radius & highlight distance
        public int bonus;        // mining difficulty / value
    }

    private MarchingCubes mc;
    private OreType[,,] oreGrid;

    // ore metadata dictionary
    private Dictionary<OreType, OreInfo> oreDict;
    private float maxRevealRadius; // Cached max radius for optimization

    // spawned ore meshes
    private Transform oreVisualRoot;
    private Dictionary<Vector3Int, GameObject> oreVisuals =
        new Dictionary<Vector3Int, GameObject>();

    // ------------------------------------------------------------
    //  Inspector Settings
    // ------------------------------------------------------------
    [Header("Ore Settings")]
    public int oreCount = 500;

    [Tooltip("Once all surrounding voxels become air, the ore is collected.")]
    public float collectCheckRadius = 1.5f;

    [Tooltip("The ore visual is shown if closer than this distance to the surface.")]
    public float revealDistance = 0.5f;


    [System.Serializable]
    public class OreSpawnEntry
    {
        public OreType type;
        public float weight;
    }

    [Header("Ore Spawn Probabilities (sum does NOT need to be 100)")]
    public List<OreSpawnEntry> spawnTable = new List<OreSpawnEntry>()
    {
        new OreSpawnEntry(){ type = OreType.Coal,    weight = 50 },
        new OreSpawnEntry(){ type = OreType.Bronze,  weight = 25 },
        new OreSpawnEntry(){ type = OreType.Iron,    weight = 15 },
        new OreSpawnEntry(){ type = OreType.Gold,    weight = 8  },
        new OreSpawnEntry(){ type = OreType.Diamond, weight = 2  },
    };

    [Header("Ore Mesh Rendering")]
    public Mesh oreMesh;
    public Material coalMat;
    public Material bronzeMat;
    public Material ironMat;
    public Material goldMat;
    public Material diamondMat;

    private Dictionary<OreType, Material> oreMats;

    [Header("Debug Visualization")]
    public bool showOreGizmos = false;
    public bool debugSpawnEverywhere = false; // ignore terrain and spawn anywhere

    // ------------------------------------------------------------
    //  Unity Events
    // ------------------------------------------------------------
    private void Awake()
    {
        mc = GetComponentInParent<MarchingCubes>();
        if (mc == null)
        {
            Debug.LogError("[Ores] Missing parent MarchingCubes!");
            enabled = false;
            return;
        }

        BuildDictionary();
        AllocateGrid();

        // create holder for ore visuals
        oreVisualRoot = new GameObject("OreVisuals").transform;
        oreVisualRoot.SetParent(transform, false);
    }

    private void Start()
    {
        mc.OnEditSphere += HandleCarveEvent;
        GenerateRandomOres();
        
        // Initial exposure check across the entire world after spawning
        // This is only run once at Start.
        ManageOreExposure(
            new Vector3Int(0, 0, 0), 
            new Vector3Int(mc.Width, mc.Height, mc.Width)
        );
    }

    // Removed Update() method and the constant exposure check!

    private void OnDestroy()
    {
        if (mc != null)
            mc.OnEditSphere -= HandleCarveEvent;
    }

    // ------------------------------------------------------------
    //  Ore Metadata
    // ------------------------------------------------------------
    private void BuildDictionary()
    {
        oreDict = new Dictionary<OreType, OreInfo>()
        {
            { OreType.Coal,    new OreInfo{ color = Color.black,            radius = 2.0f, bonus = 1 }},
            { OreType.Bronze,  new OreInfo{ color = new Color(1f,0.5f,0f),  radius = 2.3f, bonus = 2 }},
            { OreType.Iron,    new OreInfo{ color = Color.white,            radius = 2.6f, bonus = 3 }},
            { OreType.Gold,    new OreInfo{ color = Color.yellow,           radius = 3.0f, bonus = 4 }},
            { OreType.Diamond, new OreInfo{ color = new Color(0.3f,0.7f,1f),radius = 3.5f, bonus = 5 }},
        };

        oreMats = new Dictionary<OreType, Material>()
        {
            { OreType.Coal, coalMat },
            { OreType.Bronze, bronzeMat },
            { OreType.Iron, ironMat },
            { OreType.Gold, goldMat },
            { OreType.Diamond, diamondMat },
        };

        // Cache the maximum possible reveal radius for optimization
        maxRevealRadius = 0;
        foreach (var info in oreDict.Values)
        {
            if (info.radius + revealDistance > maxRevealRadius)
            {
                maxRevealRadius = info.radius + revealDistance;
            }
        }
    }

    private void AllocateGrid()
    {
        oreGrid = new OreType[
            mc.Width + 1,
            mc.Height + 1,
            mc.Width + 1
        ];
    }

    // ------------------------------------------------------------
    //  Weighted Random Selection
    // ------------------------------------------------------------
    private OreType PickWeightedOre()
    {
        float total = 0f;
        foreach (var e in spawnTable)
            total += e.weight;

        float r = Random.Range(0, total);
        float sum = 0;

        foreach (var e in spawnTable)
        {
            sum += e.weight;
            if (r <= sum)
                return e.type;
        }

        return OreType.Coal;
    }

    // ------------------------------------------------------------
    //  Ore Placement
    // ------------------------------------------------------------
    private void GenerateRandomOres()
    {
        int placed = 0;
        int tries = 0;
        int maxTries = oreCount * 20;

        int w = mc.Width;
        int h = mc.Height;

        while (placed < oreCount && tries++ < maxTries)
        {
            int x = Random.Range(0, w + 1);
            int y = Random.Range(0, h + 1);
            int z = Random.Range(0, w + 1);

            if (oreGrid[x, y, z] != OreType.None)
                continue;

            if (!debugSpawnEverywhere)
            {
                if (mc.GetFieldValue(x, y, z) <= mc.IsoLevel)
                    continue;
            }

            OreType t = PickWeightedOre();
            oreGrid[x, y, z] = t;

            placed++;
        }

        Debug.Log($"[Ores] Placed {placed} ores (tries={tries})");
    }

    // ------------------------------------------------------------
    //  Ore Visuals
    // ------------------------------------------------------------
    private void SpawnOreVisual(Vector3Int voxel, OreType type)
    {
        if (type == OreType.None) return;
        if (!oreMats.ContainsKey(type)) return;

        Vector3 worldPos = mc.transform.TransformPoint(
            new Vector3(voxel.x * mc.Resolution, voxel.y * mc.Resolution, voxel.z * mc.Resolution)
        );

        GameObject go = new GameObject($"{type}_Ore_{voxel}");
        go.transform.SetParent(oreVisualRoot, true);
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * (mc.Resolution * 0.6f);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = oreMesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = oreMats[type];

        oreVisuals[voxel] = go;
    }

    private void RemoveOreVisual(Vector3Int voxel)
    {
        if (oreVisuals.TryGetValue(voxel, out var go))
        {
            Destroy(go);
            oreVisuals.Remove(voxel);
        }
    }

    // ------------------------------------------------------------
    //  Optimized Exposure Management
    // ------------------------------------------------------------

    // NEW: Accepts a limited region to check for exposure changes.
    private void ManageOreExposure(Vector3Int minVoxel, Vector3Int maxVoxel)
    {
        // Add a margin equal to the maximum reveal distance to the search box
        int margin = Mathf.CeilToInt(maxRevealRadius / mc.Resolution);
        
        int xMin = Mathf.Max(0, minVoxel.x - margin);
        int yMin = Mathf.Max(0, minVoxel.y - margin);
        int zMin = Mathf.Max(0, minVoxel.z - margin);
        
        int xMax = Mathf.Min(mc.Width, maxVoxel.x + margin);
        int yMax = Mathf.Min(mc.Height, maxVoxel.y + margin);
        int zMax = Mathf.Min(mc.Width, maxVoxel.z + margin);

        for (int x = xMin; x <= xMax; x++)
            for (int y = yMin; y <= yMax; y++)
                for (int z = zMin; z <= zMax; z++)
                {
                    Vector3Int pos = new Vector3Int(x, y, z);
                    OreType t = oreGrid[x, y, z];

                    if (t == OreType.None) continue;

                    // Ore is exposed if any non-solid voxel is within this range
                    float maxDistance = oreDict[t].radius + revealDistance;

                    if (IsOreExposed(pos, maxDistance))
                    {
                        if (!oreVisuals.ContainsKey(pos))
                        {
                            SpawnOreVisual(pos, t);
                        }
                    }
                    else
                    {
                        if (oreVisuals.ContainsKey(pos))
                        {
                            RemoveOreVisual(pos);
                        }
                    }
                }
    }
    
    private bool IsOreExposed(Vector3Int pos, float maxDist)
    {
        float rSq = maxDist * maxDist;
        int searchBoxSize = Mathf.CeilToInt(maxDist / mc.Resolution) + 1;

        int w = mc.Width;
        int h = mc.Height;

        for (int x = Mathf.Max(0, pos.x - searchBoxSize); x <= Mathf.Min(w, pos.x + searchBoxSize); x++)
            for (int y = Mathf.Max(0, pos.y - searchBoxSize); y <= Mathf.Min(h, pos.y + searchBoxSize); y++)
                for (int z = Mathf.Max(0, pos.z - searchBoxSize); z <= Mathf.Min(w, pos.z + searchBoxSize); z++)
                {
                    float dx = (x - pos.x) * mc.Resolution;
                    float dy = (y - pos.y) * mc.Resolution;
                    float dz = (z - pos.z) * mc.Resolution;

                    if (dx*dx + dy*dy + dz*dz > rSq) continue;
                    
                    if (mc.GetFieldValue(x, y, z) <= mc.IsoLevel)
                    {
                        return true;
                    }
                }
        
        return false;
    }

    // ------------------------------------------------------------
    //  Carve Handling
    // ------------------------------------------------------------
    private void HandleCarveEvent(
        Vector3 worldPos, float radius,
        Vector3Int min, Vector3Int max, bool isCarve)
    {
        OreType nearest;
        Vector3Int oreVoxel;

        if (TryFindOreNear(worldPos, radius, out nearest, out oreVoxel))
        {
            mc.SetWireframeHighlight(oreDict[nearest].color);

            if (isCarve && CheckOreCollected(oreVoxel))
            {
                Debug.Log($"[Ores] Collected {nearest} at {oreVoxel} (Bonus: {oreDict[nearest].bonus})!");

                oreGrid[oreVoxel.x, oreVoxel.y, oreVoxel.z] = OreType.None;
                RemoveOreVisual(oreVoxel);
                
                mc.ClearWireframeHighlight();
            }
        }
        else
        {
            mc.ClearWireframeHighlight();
        }

        // OPTIMIZATION: Only check the modified region for exposure changes.
        ManageOreExposure(min, max);
    }

    // ------------------------------------------------------------
    //  Ore Searching (for highlighting)
    // ------------------------------------------------------------
    private bool TryFindOreNear(Vector3 worldPos, float radius,
                                out OreType type, out Vector3Int voxel)
    {
        type = OreType.None;
        voxel = default;

        Vector3 local = mc.transform.InverseTransformPoint(worldPos);
        Vector3 v = local / mc.Resolution;

        int r = Mathf.CeilToInt(radius / mc.Resolution);

        int w = mc.Width;
        int h = mc.Height;

        for (int x = Mathf.Max(0, (int)v.x - r); x <= Mathf.Min(w, (int)v.x + r); x++)
            for (int y = Mathf.Max(0, (int)v.y - r); y <= Mathf.Min(h, (int)v.y + r); y++)
                for (int z = Mathf.Max(0, (int)v.z - r); z <= Mathf.Min(w, (int)v.z + r); z++)
                {
                    OreType t = oreGrid[x, y, z];
                    if (t == OreType.None) continue;

                    float dx = x - v.x;
                    float dy = y - v.y;
                    float dz = z - v.z;

                    if (dx*dx + dy*dy + dz*dz <= r*r)
                    {
                        type = t;
                        voxel = new Vector3Int(x, y, z);
                        return true;
                    }
                }

        return false;
    }

    // ------------------------------------------------------------
    //  Collection Logic
    // ------------------------------------------------------------
    private bool CheckOreCollected(Vector3Int pos)
    {
        float r = collectCheckRadius;
        float rSq = r * r;
        int searchBoxSize = Mathf.CeilToInt(r) + 1;

        int w = mc.Width;
        int h = mc.Height;

        for (int x = Mathf.Max(0, pos.x - searchBoxSize); x <= Mathf.Min(w, pos.x + searchBoxSize); x++)
            for (int y = Mathf.Max(0, pos.y - searchBoxSize); y <= Mathf.Min(h, pos.y + searchBoxSize); y++)
                for (int z = Mathf.Max(0, pos.z - searchBoxSize); z <= Mathf.Min(w, pos.z + searchBoxSize); z++)
                {
                    float dx = x - pos.x;
                    float dy = y - pos.y;
                    float dz = z - pos.z;

                    if (dx*dx + dy*dy + dz*dz > rSq) continue;

                    if (mc.GetFieldValue(x, y, z) > mc.IsoLevel)
                        return false;
                }

        return true;
    }

    // ------------------------------------------------------------
    //  Debug Gizmos
    // ------------------------------------------------------------
    private void OnDrawGizmos()
    {
        if (!showOreGizmos || oreGrid == null || mc == null || oreDict == null)
            return;

        float s = mc.Resolution * 0.6f;
        int drawn = 0;
        int w = mc.Width;
        int h = mc.Height;

        for (int x = 0; x <= w; x++)
            for (int y = 0; y <= h; y++)
                for (int z = 0; z <= w; z++)
                {
                    OreType t = oreGrid[x, y, z];
                    if (t == OreType.None) continue;

                    Gizmos.color = oreDict[t].color;

                    Vector3 pos = mc.transform.TransformPoint(
                        new Vector3(x * mc.Resolution, y * mc.Resolution, z * mc.Resolution)
                    );

                    Gizmos.DrawSphere(pos, s);

                    drawn++;
                    if (drawn >= 500) return;
                }
    }
}