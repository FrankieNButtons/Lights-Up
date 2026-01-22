using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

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
    public class OreConfig
    {
        public string name;
        public OreType type;
        public Color color;
        public int bonus;
        [Tooltip("Base light brightness.")]
        public float baseIntensity = 1.0f;
        
        [Header("Generation Settings")]
        [Tooltip("The rarity weight. Higher = more common.")]
        public float spawnWeight = 50f;
        [Tooltip("Ores will not spawn ABOVE this Y level.")]
        public int maxSpawnHeight = 100;
        [Tooltip("Minimum blocks in a vein.")]
        public int minVeinSize = 2;
        [Tooltip("Maximum blocks in a vein.")]
        public int maxVeinSize = 6;
    }

    private MarchingCubes mc;
    private OreType[,,] oreGrid;
    private Dictionary<OreType, OreConfig> configDict; 

    private Transform oreRoot;
    private Dictionary<Vector3Int, GameObject> oreVisuals = new();
    private int[,] topSolidY;
    private string _oreSnapshotDate;

    private const string OreSnapshotFileName = "LightsUp_OreSnapshot.json";
    private const string OreSnapshotDateKey = "LightsUp_OreSnapshotDate";

    [Serializable]
    private class OreSnapshot
    {
        public List<OreEntry> ores = new List<OreEntry>();
    }

    [Serializable]
    private struct OreEntry
    {
        public int x;
        public int y;
        public int z;
        public int type;
    }

    // The total collected score
    private int totalBonus = 0;
    private int[] collectedCounts;

    // ------------------------------------------------------------------
    // Inspector
    // ------------------------------------------------------------------
    [Header("Global Settings")]
    [Tooltip("Target number of ore BLOCKS (not veins).")]
    public int totalOreTarget = 50000; 
    [Tooltip("Visual offset randomness to make ores look un-grid-like.")]
    public float visualRandomness = 0.25f; 

    [Header("Light Settings")]
    [Range(0f, 10f)] public float lightIntensityMult = 3.0f; 
    [Range(0f, 5f)] public float materialGlowMult = 2.0f;
    [Range(0.5f, 2.0f)] public float rangeMultiplier = 1.1f; 
    public bool enableShadows = false; 

    [Header("Collection Animation")]
    public Transform playerTransform;
    public Vector3 targetOffset = new Vector3(0, 0f, 0);

    [Header("Audio")]
    public AudioSource collectSource;
    public AudioClip collectClip;

    [Header("Ore Configuration (Minecraft Style)")]
    public List<OreConfig> oreConfigs = new List<OreConfig>()
    {
        new OreConfig(){ name="Coal",    type=OreType.Coal,    color=Color.black,             bonus=1,  spawnWeight=40, maxSpawnHeight=120, minVeinSize=4, maxVeinSize=12, baseIntensity=0.3f },
        new OreConfig(){ name="Iron",    type=OreType.Iron,    color=Color.white,             bonus=4,  spawnWeight=20,  maxSpawnHeight=80,  minVeinSize=3, maxVeinSize=8,  baseIntensity=1.0f },
        new OreConfig(){ name="Bronze",  type=OreType.Bronze,  color=new Color(1f,0.5f,0f),   bonus=2,  spawnWeight=25,  maxSpawnHeight=90,  minVeinSize=3, maxVeinSize=8,  baseIntensity=1.2f },
        new OreConfig(){ name="Gold",    type=OreType.Gold,    color=Color.yellow,            bonus=8,  spawnWeight=10,  maxSpawnHeight=40,  minVeinSize=2, maxVeinSize=5,  baseIntensity=1.8f },
        new OreConfig(){ name="Diamond", type=OreType.Diamond, color=new Color(0.2f,0.9f,1f), bonus=15, spawnWeight=5,   maxSpawnHeight=15,  minVeinSize=1, maxVeinSize=4,  baseIntensity=2.5f }
    };

    [Header("Cave Bias")]
    [Tooltip("Bias ore generation toward cave-adjacent voxels.")]
    public bool preferCaveAdjacency = false;
    [Range(0f, 1f)] public float caveAdjacencyRejectChance = 0.65f;
    [Min(1f)] public float caveVeinSizeMultiplier = 1.0f;
    [Tooltip("Prevent ores from spawning on the top surface (sky-exposed).")]
    public bool avoidSkyExposed = true;
    [Tooltip("Require this many solid neighbors to avoid floating ore.")]
    [Range(0, 6)] public int minSolidNeighborsForOre = 2;
    [Tooltip("Remove ores with too many air neighbors (prevents floating ore).")]
    [Range(0, 6)] public int maxAirNeighborsForOre = 4;

    [Header("Rendering")]
    public Mesh oreMesh;
    public bool disableRender = false;
    [Tooltip("Scale multiplier for ore visuals (50 = 50x bigger).")]
    public float oreVisualScaleMultiplier = 50f;

    // ------------------------------------------------------------------
    // Initialization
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

        if (playerTransform == null && Camera.main != null)
            playerTransform = Camera.main.transform;

        if (collectSource == null)
            collectSource = gameObject.AddComponent<AudioSource>();
        collectSource.playOnAwake = false;
        collectSource.spatialBlend = 0f;
        collectSource.volume = 1f;

        BuildDict();
        AllocateGrid();
        InitCollectedCounts();

        oreRoot = new GameObject("OreVisuals").transform;
        oreRoot.SetParent(transform, false);
    }

    private void Start()
    {
        mc.OnEditSphere += HandleCarve;
        BuildTopSolidMap();
        _oreSnapshotDate = DateTime.Now.ToString("yyyy-MM-dd");
        bool loadedSnapshot = TryLoadOreSnapshot(out int preplacedCount);
        GenerateVeins(preplacedCount);

        if (!loadedSnapshot)
        {
            // Initial exposure check (only shows ores already visible in caves)
            UpdateExposure(new Vector3Int(0, 0, 0), new Vector3Int(mc.Width, mc.Height, mc.Width));
        }
    }

    private void OnDestroy()
    {
        if (mc != null) mc.OnEditSphere -= HandleCarve;
    }

    private void OnApplicationQuit()
    {
        SaveOreSnapshot();
    }

    private void BuildDict()
    {
        configDict = new Dictionary<OreType, OreConfig>();
        foreach (var c in oreConfigs)
            configDict[c.type] = c;
    }

    private void AllocateGrid()
    {
        oreGrid = new OreType[mc.Width + 1, mc.Height + 1, mc.Width + 1];
    }

    private string GetSnapshotPath()
    {
        return Path.Combine(Application.persistentDataPath, OreSnapshotFileName);
    }

    private bool TryLoadOreSnapshot(out int preplacedCount)
    {
        preplacedCount = 0;
        string path = GetSnapshotPath();
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        string savedDate = PlayerPrefs.GetString(OreSnapshotDateKey, string.Empty);

        if (!File.Exists(path))
        {
            if (!string.IsNullOrEmpty(savedDate))
                PlayerPrefs.DeleteKey(OreSnapshotDateKey);
            return false;
        }

        if (savedDate != today)
        {
            ClearOreSnapshot(path);
            return false;
        }

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrEmpty(json))
                return false;

            var snapshot = JsonUtility.FromJson<OreSnapshot>(json);
            if (snapshot == null || snapshot.ores == null)
                return false;

            foreach (var entry in snapshot.ores)
            {
                if (entry.x < 0 || entry.y < 0 || entry.z < 0)
                    continue;
                if (entry.x > mc.Width || entry.y > mc.Height || entry.z > mc.Width)
                    continue;

                var type = (OreType)entry.type;
                if (type == OreType.None)
                    continue;

                if (oreGrid[entry.x, entry.y, entry.z] != OreType.None)
                    continue;

                oreGrid[entry.x, entry.y, entry.z] = type;
                preplacedCount++;
                SpawnVisual(new Vector3Int(entry.x, entry.y, entry.z), type, VoxelToWorld(entry.x, entry.y, entry.z));
            }

            _oreSnapshotDate = savedDate;
            return true;
        }
        catch
        {
            ClearOreSnapshot(path);
            return false;
        }
    }

    private void SaveOreSnapshot()
    {
        if (!Application.isPlaying || oreGrid == null)
            return;

        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (!string.IsNullOrEmpty(_oreSnapshotDate) && today != _oreSnapshotDate)
        {
            ClearOreSnapshot(GetSnapshotPath());
            return;
        }

        var snapshot = new OreSnapshot();
        foreach (var kvp in oreVisuals)
        {
            var pos = kvp.Key;
            if (pos.x < 0 || pos.y < 0 || pos.z < 0)
                continue;
            if (pos.x > mc.Width || pos.y > mc.Height || pos.z > mc.Width)
                continue;

            OreType type = oreGrid[pos.x, pos.y, pos.z];
            if (type == OreType.None)
                continue;

            snapshot.ores.Add(new OreEntry
            {
                x = pos.x,
                y = pos.y,
                z = pos.z,
                type = (int)type
            });
        }

        try
        {
            string json = JsonUtility.ToJson(snapshot);
            File.WriteAllText(GetSnapshotPath(), json);
            if (string.IsNullOrEmpty(_oreSnapshotDate))
                _oreSnapshotDate = today;
            PlayerPrefs.SetString(OreSnapshotDateKey, _oreSnapshotDate);
            PlayerPrefs.Save();
        }
        catch
        {
            // Ignore write errors.
        }
    }

    private void ClearOreSnapshot(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
        PlayerPrefs.DeleteKey(OreSnapshotDateKey);
    }

    private void BuildTopSolidMap()
    {
        topSolidY = new int[mc.Width + 1, mc.Width + 1];
        for (int x = 0; x <= mc.Width; x++)
        {
            for (int z = 0; z <= mc.Width; z++)
            {
                int top = -1;
                for (int y = mc.Height; y >= 0; y--)
                {
                    if (mc.GetFieldValue(x, y, z) < mc.IsoLevel)
                    {
                        top = y;
                        break;
                    }
                }
                topSolidY[x, z] = top;
            }
        }
    }

    // ------------------------------------------------------------------
    // TRIGGER: Reveal All (Debug)
    // ------------------------------------------------------------------
    [ContextMenu("Debug: Reveal ALL Ores")]
    public void DebugRevealAll()
    {
        Debug.LogWarning("[Ore] Revealing ALL ores. If you have > 50,000 ores, this might freeze Unity for a moment!");
        
        // Loop through the entire grid
        for (int x = 0; x < mc.Width; x++)
        {
            for (int y = 0; y < mc.Height; y++)
            {
                for (int z = 0; z < mc.Width; z++)
                {
                    OreType t = oreGrid[x, y, z];
                    if (t != OreType.None)
                    {
                        Vector3Int pos = new Vector3Int(x, y, z);
                        // Force spawn even if not exposed to air
                        if (!oreVisuals.ContainsKey(pos))
                        {
                            SpawnVisual(pos, t, VoxelToWorld(x, y, z));
                        }
                    }
                }
            }
        }
        Debug.Log("[Ore] All ores revealed.");
    }

    // ------------------------------------------------------------------
    // MINECRAFT-STYLE VEIN GENERATION
    // ------------------------------------------------------------------
    private void GenerateVeins(int preplacedCount)
    {
        int totalPlaced = Mathf.Clamp(preplacedCount, 0, totalOreTarget);
        int safetyBreaker = 0;
        int maxAttempts = totalOreTarget * 20; 

        Debug.Log($"[Ore] Starting generation of {totalOreTarget} ores...");

        while (totalPlaced < totalOreTarget && safetyBreaker < maxAttempts)
        {
            safetyBreaker++;

            // 1. Pick a random start point
            int x = Random.Range(2, mc.Width - 2);
            int y = Random.Range(2, mc.Height - 2);
            int z = Random.Range(2, mc.Width - 2);

            // 2. Must be solid ground
            // Note: In most Marching Cubes, Value < IsoLevel means "Ground/Solid".
            // Adjust this if your implementation is reversed.
            if (mc.GetFieldValue(x, y, z) >= mc.IsoLevel) continue; // Air
            if (oreGrid[x, y, z] != OreType.None) continue; // Already occupied
            if (avoidSkyExposed && IsSkyExposed(x, y, z)) continue;

            if (minSolidNeighborsForOre > 0 && CountSolidNeighbors(x, y, z) < minSolidNeighborsForOre) continue;

            bool nearCave = IsNeighborAir(x, y, z) && !IsSkyExposed(x, y, z);
            if (preferCaveAdjacency && !nearCave && Random.value < caveAdjacencyRejectChance) continue;

            // 3. Determine Ore Type based on Depth
            OreConfig chosenConfig = PickOreForHeight(y);
            if (chosenConfig == null) continue;

            // 4. Generate Vein Walker
            totalPlaced += GrowVein(x, y, z, chosenConfig, nearCave);
        }

        Debug.Log($"[Ore] Generation Complete. Placed {totalPlaced} ore blocks in {safetyBreaker} attempts.");
    }

    private OreConfig PickOreForHeight(int y)
    {
        float totalWeight = 0;
        List<OreConfig> candidates = new List<OreConfig>();

        foreach (var c in oreConfigs)
        {
            // Hard Limit: Ore cannot spawn above its max height
            if (y > c.maxSpawnHeight) continue;

            // Depth Bias logic:
            // Ores are more common the deeper they are relative to their MaxHeight.
            float depthRatio = 1.0f - ((float)y / c.maxSpawnHeight); 
            // Clamp to ensure positive weight
            depthRatio = Mathf.Clamp01(depthRatio);
            
            float adjustedWeight = c.spawnWeight * (1.0f + depthRatio); 

            candidates.Add(c);
            totalWeight += adjustedWeight;
        }

        if (candidates.Count == 0) return null;

        float r = Random.Range(0, totalWeight);
        float s = 0;

        foreach (var c in candidates)
        {
            float depthRatio = 1.0f - ((float)y / c.maxSpawnHeight);
            depthRatio = Mathf.Clamp01(depthRatio);
            float w = c.spawnWeight * (1.0f + depthRatio);
            
            s += w;
            if (r <= s) return c;
        }
        return candidates[0];
    }

    private int GrowVein(int startX, int startY, int startZ, OreConfig config, bool startNearCave)
    {
        int placedCount = 0;
        int targetSize = Random.Range(config.minVeinSize, config.maxVeinSize + 1);
        if (preferCaveAdjacency && startNearCave)
            targetSize = Mathf.RoundToInt(targetSize * caveVeinSizeMultiplier);
        
        // Walker position
        int cx = startX, cy = startY, cz = startZ;

        for (int i = 0; i < targetSize; i++)
        {
            // Boundary Check
            if (cx < 0 || cy < 0 || cz < 0 || cx >= mc.Width || cy >= mc.Height || cz >= mc.Width) break;

            // Place Ore if spot is valid
            // Check: Must be solid ground ( < IsoLevel ) and Empty in OreGrid
            if (mc.GetFieldValue(cx, cy, cz) < mc.IsoLevel &&
                oreGrid[cx, cy, cz] == OreType.None &&
                (!avoidSkyExposed || !IsSkyExposed(cx, cy, cz)) &&
                (minSolidNeighborsForOre <= 0 || CountSolidNeighbors(cx, cy, cz) >= minSolidNeighborsForOre) &&
                (maxAirNeighborsForOre >= 6 || CountAirNeighbors(cx, cy, cz) <= maxAirNeighborsForOre))
            {
                oreGrid[cx, cy, cz] = config.type;
                placedCount++;
            }

            // Move Walker Randomly (3D Random Walk)
            int dir = Random.Range(0, 6);
            switch(dir)
            {
                case 0: cx++; break;
                case 1: cx--; break;
                case 2: cy++; break;
                case 3: cy--; break;
                case 4: cz++; break;
                case 5: cz--; break;
            }
        }
        return placedCount;
    }

    // ------------------------------------------------------------------
    // Visuals & Exposure Logic
    // ------------------------------------------------------------------
    private bool IsNeighborAir(int x, int y, int z)
    {
        if (x+1 < mc.Width  && mc.GetFieldValue(x+1, y, z) >= mc.IsoLevel) return true;
        if (x-1 >= 0        && mc.GetFieldValue(x-1, y, z) >= mc.IsoLevel) return true;
        if (y+1 < mc.Height && mc.GetFieldValue(x, y+1, z) >= mc.IsoLevel) return true;
        if (y-1 >= 0        && mc.GetFieldValue(x, y-1, z) >= mc.IsoLevel) return true;
        if (z+1 < mc.Width  && mc.GetFieldValue(x, y, z+1) >= mc.IsoLevel) return true;
        if (z-1 >= 0        && mc.GetFieldValue(x, y, z-1) >= mc.IsoLevel) return true;
        return false;
    }

    private bool IsSkyExposed(int x, int y, int z)
    {
        if (!avoidSkyExposed) return false;
        if (topSolidY == null) return false;
        int top = topSolidY[x, z];
        if (top < 0) return true;
        return y >= top;
    }

    private int CountSolidNeighbors(int x, int y, int z)
    {
        int count = 0;
        if (x + 1 <= mc.Width  && mc.GetFieldValue(x + 1, y, z) < mc.IsoLevel) count++;
        if (x - 1 >= 0         && mc.GetFieldValue(x - 1, y, z) < mc.IsoLevel) count++;
        if (y + 1 <= mc.Height && mc.GetFieldValue(x, y + 1, z) < mc.IsoLevel) count++;
        if (y - 1 >= 0         && mc.GetFieldValue(x, y - 1, z) < mc.IsoLevel) count++;
        if (z + 1 <= mc.Width  && mc.GetFieldValue(x, y, z + 1) < mc.IsoLevel) count++;
        if (z - 1 >= 0         && mc.GetFieldValue(x, y, z - 1) < mc.IsoLevel) count++;
        return count;
    }

    private int CountAirNeighbors(int x, int y, int z)
    {
        int count = 0;
        if (x + 1 <= mc.Width  && mc.GetFieldValue(x + 1, y, z) >= mc.IsoLevel) count++;
        if (x - 1 >= 0         && mc.GetFieldValue(x - 1, y, z) >= mc.IsoLevel) count++;
        if (y + 1 <= mc.Height && mc.GetFieldValue(x, y + 1, z) >= mc.IsoLevel) count++;
        if (y - 1 >= 0         && mc.GetFieldValue(x, y - 1, z) >= mc.IsoLevel) count++;
        if (z + 1 <= mc.Width  && mc.GetFieldValue(x, y, z + 1) >= mc.IsoLevel) count++;
        if (z - 1 >= 0         && mc.GetFieldValue(x, y, z - 1) >= mc.IsoLevel) count++;
        return count;
    }

    private Vector3 VoxelToWorld(int x, int y, int z)
    {
        return mc.transform.TransformPoint(new Vector3(
            x * mc.Resolution,
            y * mc.Resolution,
            z * mc.Resolution
        ));
    }

    private GameObject SpawnVisual(Vector3Int pos, OreType type, Vector3 worldPos, bool addToDict = true)
    {
        if (disableRender || !oreMesh) return null;
        if (!configDict.ContainsKey(type)) return null;

        OreConfig conf = configDict[type];

        GameObject go = new GameObject($"{type}_{pos}");
        go.transform.SetParent(oreRoot, true);

        // --- UN-INTEGER POSITIONING ---
        // 1. Seed random with position so the jitter is consistent (deterministic)
        Random.InitState(pos.GetHashCode()); 
        
        // 2. Add jitter
        Vector3 jitter = Random.insideUnitSphere * (mc.Resolution * visualRandomness);
        go.transform.position = worldPos + jitter;

        // 3. Random Rotation
        go.transform.rotation = Random.rotation;

        // 4. Random Scale
        float scaleVar = Random.Range(0.7f, 0.95f);
        go.transform.localScale = Vector3.one * (mc.Resolution * scaleVar * oreVisualScaleMultiplier);

        // Reset Random to time-based for other things
        Random.InitState((int)System.DateTime.Now.Ticks); 
        // ------------------------------

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = oreMesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off; 
        mr.receiveShadows = false; 

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); 
        mat.SetColor("_BaseColor", conf.color);
        mat.SetFloat("_Metallic", 1.0f);      
        mat.SetFloat("_Smoothness", 0.9f);    
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", conf.color * materialGlowMult);
        mr.sharedMaterial = mat;

        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = conf.color;
        light.range = mc.Resolution * rangeMultiplier; 
        light.shadows = enableShadows ? LightShadows.Hard : LightShadows.None;
        light.intensity = conf.baseIntensity * lightIntensityMult;

        if (addToDict) oreVisuals[pos] = go;
        return go;
    }

    private void RemoveVisual(Vector3Int pos)
    {
        if (oreVisuals.TryGetValue(pos, out var go))
        {
            if (go)
            {
                if(go.TryGetComponent<MeshRenderer>(out var mr)) Destroy(mr.sharedMaterial);
                Destroy(go);
            }
            oreVisuals.Remove(pos);
        }
    }

    // ------------------------------------------------------------------
    // Runtime Logic
    // ------------------------------------------------------------------
    private void HandleCarve(Vector3 worldPos, float rad, Vector3Int min, Vector3Int max, bool isCarve)
    {
        // 1. Collect Ores
        for (int x = min.x; x <= max.x; x++)
        for (int y = min.y; y <= max.y; y++)
        for (int z = min.z; z <= max.z; z++)
        {
            if (x<0||y<0||z<0||x>mc.Width||y>mc.Height||z>mc.Width) continue;

            OreType t = oreGrid[x,y,z];
            if (t == OreType.None) continue;

            if (mc.GetFieldValue(x,y,z) >= mc.IsoLevel)
            {
                oreGrid[x,y,z] = OreType.None;
                int bonus = configDict.ContainsKey(t) ? configDict[t].bonus : 1;
                totalBonus += bonus;
                IncrementCollectedCount(t);
                TriggerCollectionAnimation(new Vector3Int(x,y,z), t);
            }
        }

        // 2. Reveal Neighbors
        UpdateExposure(min, max);
    }

    private void UpdateExposure(Vector3Int min, Vector3Int max)
    {
        int w = mc.Width;
        int h = mc.Height;
        int x1 = Mathf.Max(0, min.x - 2); int y1 = Mathf.Max(0, min.y - 2); int z1 = Mathf.Max(0, min.z - 2);
        int x2 = Mathf.Min(w, max.x + 2); int y2 = Mathf.Min(h, max.y + 2); int z2 = Mathf.Min(w, max.z + 2);

        for (int x = x1; x <= x2; x++)
        for (int y = y1; y <= y2; y++)
        for (int z = z1; z <= z2; z++)
        {
            OreType t = oreGrid[x, y, z];
            if (t == OreType.None) continue; 

            Vector3Int pos = new(x, y, z);
            int airNeighbors = CountAirNeighbors(x, y, z);
            int solidNeighbors = 6 - airNeighbors;
            bool unsupported = (minSolidNeighborsForOre > 0 && solidNeighbors < minSolidNeighborsForOre) ||
                               (maxAirNeighborsForOre < 6 && airNeighbors > maxAirNeighborsForOre);

            bool hasVisual = oreVisuals.ContainsKey(pos);
            bool exposed = IsNeighborAir(x,y,z);

            if (unsupported)
            {
                oreGrid[x, y, z] = OreType.None;
                if (hasVisual) RemoveVisual(pos);
                continue;
            }

            if (exposed && !hasVisual)
            {
                SpawnVisual(pos, t, VoxelToWorld(x,y,z));
            }
            else if (!exposed && hasVisual)
            {
                RemoveVisual(pos);
            }
        }
    }

    // ------------------------------------------------------------------
    // Animation
    // ------------------------------------------------------------------
    private void TriggerCollectionAnimation(Vector3Int gridPos, OreType type)
    {
        PlayCollectAudio();

        GameObject visualGO;
        if (oreVisuals.TryGetValue(gridPos, out visualGO))
        {
            oreVisuals.Remove(gridPos);
        }
        else
        {
            visualGO = SpawnVisual(gridPos, type, VoxelToWorld(gridPos.x, gridPos.y, gridPos.z), false);
        }

        if (visualGO != null) StartCoroutine(Routine_FlyToPlayer(visualGO));
    }

    private void PlayCollectAudio()
    {
        if (collectSource == null || collectClip == null) return;
        collectSource.PlayOneShot(collectClip);
    }

    private IEnumerator Routine_FlyToPlayer(GameObject go)
    {
        go.transform.SetParent(null); 
        Light l = go.GetComponent<Light>();
        if(l) 
        {
            l.shadows = LightShadows.None;
            l.range = 0.5f; 
            l.intensity = 5.0f; // Flash
        }

        Vector3 startPos = go.transform.position;
        Vector3 peakPos = startPos + Vector3.up * 0.8f; 
        
        float timer = 0f;
        float popDuration = 0.15f;

        while (timer < popDuration)
        {
            if (go == null) yield break;
            timer += Time.deltaTime;
            float t = timer / popDuration;
            t = Mathf.Sin(t * Mathf.PI * 0.5f);
            go.transform.position = Vector3.Lerp(startPos, peakPos, t);
            yield return null;
        }

        if (playerTransform == null) { Destroy(go, 0.2f); yield break; }

        Vector3 currentVelocity = Vector3.zero;
        float smoothTime = 0.3f; 
        float maxSpeed = 30f;    
        float safetyTimer = 2.0f;

        while (safetyTimer > 0)
        {
            if (go == null) yield break;
            safetyTimer -= Time.deltaTime;

            Vector3 targetPos = playerTransform.position + targetOffset;
            float dist = Vector3.Distance(go.transform.position, targetPos);

            go.transform.position = Vector3.SmoothDamp(go.transform.position, targetPos, ref currentVelocity, smoothTime, maxSpeed);
            
            if (dist < 2.0f)
                go.transform.localScale = Vector3.Lerp(go.transform.localScale, Vector3.one * 0.1f, Time.deltaTime * 10f);

            if (dist < 0.5f) break;
            yield return null;
        }

        if (go)
        {
            if (go.TryGetComponent<MeshRenderer>(out var mr)) Destroy(mr.sharedMaterial);
            Destroy(go);
        }
    }

    // ------------------------------------------------------------------
    // Public Accessor
    // ------------------------------------------------------------------
    public int getTotalBonus()
    {
        return totalBonus;
    }

    public int GetCollectedCount(OreType type)
    {
        if (collectedCounts == null)
            InitCollectedCounts();

        int index = (int)type;
        if (index <= 0 || index >= collectedCounts.Length)
            return 0;

        return collectedCounts[index];
    }

    public void ResetCollectedCounts()
    {
        InitCollectedCounts();
    }

    private void InitCollectedCounts()
    {
        int count = System.Enum.GetValues(typeof(OreType)).Length;
        if (collectedCounts == null || collectedCounts.Length != count)
            collectedCounts = new int[count];

        for (int i = 0; i < collectedCounts.Length; i++)
            collectedCounts[i] = 0;
    }

    private void IncrementCollectedCount(OreType type)
    {
        if (collectedCounts == null)
            InitCollectedCounts();

        int index = (int)type;
        if (index <= 0 || index >= collectedCounts.Length)
            return;

        collectedCounts[index] += 1;
    }

    // ------------------------------------------------------------------
    // Query Helpers (for pickaxe checks / UI)
    // ------------------------------------------------------------------
    public bool TryGetHighestValueOreInSphere(Vector3 worldPos, float radius, out OreType type)
    {
        type = OreType.None;
        if (mc == null || oreGrid == null) return false;

        int bestBonus = int.MinValue;
        bool found = false;
        OreType bestType = OreType.None;

        ForEachOreInSphere(worldPos, radius, (t) =>
        {
            int bonus = configDict.TryGetValue(t, out var conf) ? conf.bonus : 0;
            if (bonus > bestBonus)
            {
                bestBonus = bonus;
                bestType = t;
            }
            found = true;
        });

        if (found) type = bestType;
        return found;
    }

    public bool HasOreInSphere(Vector3 worldPos, float radius, System.Func<OreType, bool> predicate)
    {
        if (predicate == null || mc == null || oreGrid == null) return false;

        Vector3 local = mc.transform.InverseTransformPoint(worldPos);
        float invRes = 1f / Mathf.Max(0.0001f, mc.Resolution);
        Vector3 centerV = local * invRes;
        float rVox = radius * invRes;
        float r2 = rVox * rVox;

        int minX = Mathf.Max(0, Mathf.FloorToInt(centerV.x - rVox));
        int maxX = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.x + rVox));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerV.y - rVox));
        int maxY = Mathf.Min(mc.Height, Mathf.CeilToInt(centerV.y + rVox));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(centerV.z - rVox));
        int maxZ = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.z + rVox));

        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            float dx = x - centerV.x;
            float dy = y - centerV.y;
            float dz = z - centerV.z;
            if (dx * dx + dy * dy + dz * dz > r2) continue;

            OreType t = oreGrid[x, y, z];
            if (t == OreType.None) continue;
            if (predicate(t)) return true;
        }

        return false;
    }

    public bool TryGetOreInSphere(Vector3 worldPos, float radius, System.Func<OreType, bool> predicate, out OreType type)
    {
        type = OreType.None;
        if (predicate == null || mc == null || oreGrid == null) return false;

        Vector3 local = mc.transform.InverseTransformPoint(worldPos);
        float invRes = 1f / Mathf.Max(0.0001f, mc.Resolution);
        Vector3 centerV = local * invRes;
        float rVox = radius * invRes;
        float r2 = rVox * rVox;

        int minX = Mathf.Max(0, Mathf.FloorToInt(centerV.x - rVox));
        int maxX = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.x + rVox));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerV.y - rVox));
        int maxY = Mathf.Min(mc.Height, Mathf.CeilToInt(centerV.y + rVox));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(centerV.z - rVox));
        int maxZ = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.z + rVox));

        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            float dx = x - centerV.x;
            float dy = y - centerV.y;
            float dz = z - centerV.z;
            if (dx * dx + dy * dy + dz * dz > r2) continue;

            OreType t = oreGrid[x, y, z];
            if (t == OreType.None) continue;
            if (predicate(t))
            {
                type = t;
                return true;
            }
        }

        return false;
    }

    public bool TryGetOreColor(OreType type, out Color color)
    {
        if (configDict != null && configDict.TryGetValue(type, out var conf))
        {
            color = conf.color;
            return true;
        }
        color = Color.white;
        return false;
    }

    private void ForEachOreInSphere(Vector3 worldPos, float radius, System.Action<OreType> onOre)
    {
        if (onOre == null) return;

        Vector3 local = mc.transform.InverseTransformPoint(worldPos);
        float invRes = 1f / Mathf.Max(0.0001f, mc.Resolution);
        Vector3 centerV = local * invRes;
        float rVox = radius * invRes;
        float r2 = rVox * rVox;

        int minX = Mathf.Max(0, Mathf.FloorToInt(centerV.x - rVox));
        int maxX = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.x + rVox));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerV.y - rVox));
        int maxY = Mathf.Min(mc.Height, Mathf.CeilToInt(centerV.y + rVox));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(centerV.z - rVox));
        int maxZ = Mathf.Min(mc.Width, Mathf.CeilToInt(centerV.z + rVox));

        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            float dx = x - centerV.x;
            float dy = y - centerV.y;
            float dz = z - centerV.z;
            if (dx * dx + dy * dy + dz * dz > r2) continue;

            OreType t = oreGrid[x, y, z];
            if (t == OreType.None) continue;
            onOre(t);
        }
    }
}
