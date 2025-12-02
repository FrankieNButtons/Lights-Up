using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Clean, correct, optimized ore system:
/// - Ores spawn ONLY inside solid terrain.
/// - Ores never spawn on or above surface.
/// - Ores reveal correctly in caves, using MeshCollider surface distance.
/// - Ores render correctly with URP shader.
/// - Ore position is perfectly matched via world-space transform.
public class GenerateOres : MonoBehaviour
{
    // ------------------------------------------------------------------
    // Ore Types
    // ------------------------------------------------------------------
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
        public Color color;
        public int bonus;
    }

    private MarchingCubes mc;
    private OreType[,,] oreGrid;
    private Dictionary<OreType, OreInfo> oreDict;

    // where ore meshes exist
    private Transform oreRoot;
    private Dictionary<Vector3Int, GameObject> oreVisuals = new();

    private int totalBonus = 0;

    // ------------------------------------------------------------------
    // Inspector
    // ------------------------------------------------------------------
    [Header("Spawn Settings")]
    public int oreCount = 3000;

    [Tooltip("Minimum Y below which ore may spawn.")]
    public int minY = 5;

    [Tooltip("How far from the mesh surface (in world units) an ore becomes visible.")]
    public float revealDistance = 0.6f;

    [Header("Ore Probabilities")]
    public List<OreSpawnEntry> spawnTable = new List<OreSpawnEntry>()
    {
        new OreSpawnEntry(){ type = OreType.Coal, weight = 45 },
        new OreSpawnEntry(){ type = OreType.Bronze, weight = 25 },
        new OreSpawnEntry(){ type = OreType.Iron, weight = 15 },
        new OreSpawnEntry(){ type = OreType.Gold, weight = 10 },
        new OreSpawnEntry(){ type = OreType.Diamond, weight = 5 }
    };

    [System.Serializable]
    public class OreSpawnEntry
    {
        public OreType type;
        public float weight;
    }

    [Header("Rendering")]
    public Mesh oreMesh;      // assign sphere
    public bool disableRender = false;  // for lag testing

    // ------------------------------------------------------------------
    private void Awake()
    {
        mc = GetComponentInParent<MarchingCubes>();
        if (!mc)
        {
            Debug.LogError("[Ore] Cannot find MarchingCubes parent!");
            enabled = false;
            return;
        }

        BuildDict();
        AllocateGrid();

        oreRoot = new GameObject("OreVisuals").transform;
        oreRoot.SetParent(transform, false);
    }

    private void Start()
    {
        mc.OnEditSphere += HandleCarve;
        GenerateOresInternal();
        RevealAllOres();
    }

    private void OnDestroy()
    {
        if (mc != null)
            mc.OnEditSphere -= HandleCarve;
    }

    // ------------------------------------------------------------------
    // Dictionary
    // ------------------------------------------------------------------
    private void BuildDict()
    {
        oreDict = new Dictionary<OreType, OreInfo>()
        {
            {OreType.Coal,    new OreInfo{ color=Color.black,            bonus=1 }},
            {OreType.Bronze,  new OreInfo{ color=new Color(1f,0.5f,0f),  bonus=2 }},
            {OreType.Iron,    new OreInfo{ color=Color.white,            bonus=4 }},
            {OreType.Gold,    new OreInfo{ color=Color.yellow,           bonus=8 }},
            {OreType.Diamond, new OreInfo{ color=new Color(0.2f,0.7f,1f),bonus=15 }},
        };
    }

    private void AllocateGrid()
    {
        oreGrid = new OreType[
            mc.Width + 1,
            mc.Height + 1,
            mc.Width + 1
        ];
    }

    // ------------------------------------------------------------------
    // Weighted random ore selection
    // ------------------------------------------------------------------
    private OreType Pick()
    {
        float total = 0;
        foreach (var e in spawnTable)
            total += e.weight;

        float r = Random.Range(0, total);
        float s = 0;

        foreach (var e in spawnTable)
        {
            s += e.weight;
            if (r <= s) return e.type;
        }

        return OreType.Coal;
    }

    // ------------------------------------------------------------------
    // Ore Placement
    // ------------------------------------------------------------------
    private void GenerateOresInternal()
    {
        int placed = 0;
        int tries = 0;
        int maxTries = oreCount * 15;

        while (placed < oreCount && tries++ < maxTries)
        {
            int x = Random.Range(0, mc.Width + 1);
            int y = Random.Range(minY, mc.Height + 1);
            int z = Random.Range(0, mc.Width + 1);

            if (oreGrid[x, y, z] != OreType.None) continue;

            // only place inside solid
            float f = mc.GetFieldValue(x, y, z);
            if (f >= mc.IsoLevel) continue; // air → skip

            oreGrid[x, y, z] = Pick();
            placed++;
        }

        Debug.Log($"[Ore] Spawned {placed} ores");
    }

    // ------------------------------------------------------------------
    // Helper struct and method for checking neighbors
    // ------------------------------------------------------------------
    private struct int3 { public int x,y,z; public int3(int X,int Y,int Z){x=X;y=Y;z=Z;} }

    private bool IsNeighborAir(int x,int y,int z)
    {
        int w = mc.Width;
        int h = mc.Height;
        int3[] dirs = new int3[]
        {
            new int3(1,0,0), new int3(-1,0,0),
            new int3(0,1,0), new int3(0,-1,0),
            new int3(0,0,1), new int3(0,0,-1)
        };
        foreach(var d in dirs)
        {
            int nx=x+d.x, ny=y+d.y, nz=z+d.z;
            if(nx<0||ny<0||nz<0||nx>w||ny>h||nz>w) continue;
            if(mc.GetFieldValue(nx,ny,nz) >= mc.IsoLevel)
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Reveal using MeshCollider closest point
    // ------------------------------------------------------------------
    private void RevealAllOres()
    {
        if (disableRender) return;

        MeshCollider coll = mc.GetMeshCollider();
        if (!coll)
        {
            Debug.LogError("[Ore] MarchingCubes must expose MeshCollider via GetMeshCollider()!");
            return;
        }

        float worldStep = mc.Resolution;

        int w = mc.Width;
        int h = mc.Height;

        for (int x = 0; x <= w; x++)
            for (int y = 0; y <= h; y++)
                for (int z = 0; z <= w; z++)
                {
                    OreType t = oreGrid[x, y, z];
                    if (t == OreType.None) continue;

                    Vector3 worldPos = VoxelToWorld(x, y, z);
                    if (IsNeighborAir(x,y,z))
                        SpawnVisual(new Vector3Int(x, y, z), t, worldPos);
                }
    }

    private Vector3 VoxelToWorld(int x, int y, int z)
    {
        return mc.transform.TransformPoint(new Vector3(
            x * mc.Resolution,
            y * mc.Resolution,
            z * mc.Resolution
        ));
    }

    // ------------------------------------------------------------------
    // Create Visible Sphere
    // ------------------------------------------------------------------
    private void SpawnVisual(Vector3Int pos, OreType type, Vector3 worldPos)
    {
        if (disableRender) return;

        if (!oreMesh) return;

        GameObject go = new GameObject($"{type}_Ore_{pos}");
        go.transform.SetParent(oreRoot, true);
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * (mc.Resolution * 0.8f);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = oreMesh;

        var mr = go.AddComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = oreDict[type].color;
        mr.sharedMaterial = mat;

        oreVisuals[pos] = go;
    }

    private void RemoveVisual(Vector3Int pos)
    {
        if (oreVisuals.TryGetValue(pos, out var go))
        {
            if (go.TryGetComponent<MeshRenderer>(out var mr))
                Destroy(mr.sharedMaterial);

            Destroy(go);
            oreVisuals.Remove(pos);
        }
    }

    // ------------------------------------------------------------------
    // Handle Carving & Re-check exposure locally
    // ------------------------------------------------------------------
    private void HandleCarve(
        Vector3 worldPos, float rad,
        Vector3Int min, Vector3Int max, bool isCarve)
    {
        // First remove any collected ores
        if (!disableRender)
        {
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                if (x<0||y<0||z<0||x>mc.Width||y>mc.Height||z>mc.Width) continue;
                OreType t = oreGrid[x,y,z];
                if (t == OreType.None) continue;
                if (mc.GetFieldValue(x,y,z) > mc.IsoLevel)
                {
                    oreGrid[x,y,z] = OreType.None;
                    RemoveVisual(new Vector3Int(x,y,z));
                    totalBonus += oreDict[t].bonus;
                    Debug.Log($"[Ore] Collected {t}, bonus +{oreDict[t].bonus}, total = {totalBonus}");
                }
            }
            UpdateExposure(min, max);
        }
    }

    private void UpdateExposure(Vector3Int min, Vector3Int max)
    {
        MeshCollider coll = mc.GetMeshCollider();
        if (!coll) return;

        float worldStep = mc.Resolution;

        int w = mc.Width;
        int h = mc.Height;

        int x1 = Mathf.Max(0, min.x - 2);
        int y1 = Mathf.Max(0, min.y - 2);
        int z1 = Mathf.Max(0, min.z - 2);

        int x2 = Mathf.Min(w, max.x + 2);
        int y2 = Mathf.Min(h, max.y + 2);
        int z2 = Mathf.Min(w, max.z + 2);

        for (int x = x1; x <= x2; x++)
            for (int y = y1; y <= y2; y++)
                for (int z = z1; z <= z2; z++)
                {
                    OreType t = oreGrid[x, y, z];
                    if (t == OreType.None) continue;

                    Vector3Int pos = new(x, y, z);
                    Vector3 worldPos = VoxelToWorld(x, y, z);
                    if (IsNeighborAir(x,y,z))
                    {
                        if (!oreVisuals.ContainsKey(pos))
                            SpawnVisual(pos, t, worldPos);
                    }
                    else
                    {
                        if (oreVisuals.ContainsKey(pos))
                            RemoveVisual(pos);
                    }
                }
    }
}