using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering; // Required for ShadowCastingMode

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
        // Optional: define specific light intensity per ore type
        public float lightIntensity; 
    }

    private MarchingCubes mc;
    private OreType[,,] oreGrid;
    private Dictionary<OreType, OreInfo> oreDict;

    private Transform oreRoot;
    private Dictionary<Vector3Int, GameObject> oreVisuals = new();

    public int totalBonus = 0;

    // ------------------------------------------------------------------
    // Inspector
    // ------------------------------------------------------------------
    [Header("Collection Animation")]
    public Transform playerTransform;
    public Vector3 targetOffset = new Vector3(0, 0f, 0);

    [Header("Spawn Settings")]
    public int oreCount = 3000;
    public int minY = 5;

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
    public Mesh oreMesh;
    public bool disableRender = false;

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

        if (playerTransform == null)
        {
            if (Camera.main != null) playerTransform = Camera.main.transform;
            else
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p) playerTransform = p.transform;
            }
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
    }

    private void OnDestroy()
    {
        if (mc != null) mc.OnEditSphere -= HandleCarve;
    }

    // ------------------------------------------------------------------
    // Setup Dictionary
    // ------------------------------------------------------------------
    private void BuildDict()
    {
        // Define colors and Light Intensities
        oreDict = new Dictionary<OreType, OreInfo>()
        {
            {OreType.Coal,    new OreInfo{ color=Color.black,             bonus=1,  lightIntensity=0.5f }}, 
            {OreType.Bronze,  new OreInfo{ color=new Color(1f,0.5f,0f),   bonus=2,  lightIntensity=2.0f }},
            {OreType.Iron,    new OreInfo{ color=Color.white,             bonus=4,  lightIntensity=1.5f }},
            {OreType.Gold,    new OreInfo{ color=Color.yellow,            bonus=8,  lightIntensity=2.5f }},
            {OreType.Diamond, new OreInfo{ color=new Color(0.2f,0.9f,1f), bonus=15, lightIntensity=3.5f }},
        };
    }

    private void AllocateGrid()
    {
        oreGrid = new OreType[mc.Width + 1, mc.Height + 1, mc.Width + 1];
    }

    // ------------------------------------------------------------------
    // Generation
    // ------------------------------------------------------------------
    private OreType Pick()
    {
        float total = 0;
        foreach (var e in spawnTable) total += e.weight;
        float r = Random.Range(0, total);
        float s = 0;
        foreach (var e in spawnTable)
        {
            s += e.weight;
            if (r <= s) return e.type;
        }
        return OreType.Coal;
    }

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
            if (mc.GetFieldValue(x, y, z) >= mc.IsoLevel) continue; // Air

            oreGrid[x, y, z] = Pick();
            placed++;
        }
        Debug.Log($"[Ore] Spawned {placed} ores");
    }

    // ------------------------------------------------------------------
    // Neighbors & Viz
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
            if(mc.GetFieldValue(nx,ny,nz) >= mc.IsoLevel) return true;
        }
        return false;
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
    // SPAWN VISUAL + LIGHT + METALLIC SHADER
    // ------------------------------------------------------------------
    private GameObject SpawnVisual(Vector3Int pos, OreType type, Vector3 worldPos, bool addToDict = true)
    {
        if (disableRender || !oreMesh) return null;

        GameObject go = new GameObject($"{type}_{pos}");
        go.transform.SetParent(oreRoot, true);
        go.transform.position = worldPos;
        go.transform.localScale = Vector3.one * (mc.Resolution * 0.8f);

        // 1. Mesh Filter
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = oreMesh;

        // 2. Mesh Renderer (No Shadow Casting)
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off; 
        mr.receiveShadows = false; 

        // 3. Material: Metallic & Emission
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); 
        
        Color baseColor = oreDict[type].color;
        
        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Metallic", 1.0f);      // Fully metallic
        mat.SetFloat("_Smoothness", 0.9f);    // Shiny
        
        // Emission: Makes the object itself glow
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", baseColor * 2.0f); // 2x brightness

        mr.sharedMaterial = mat;

        // 4. ADD LIGHT COMPONENT (The "Spot Light" Effect)
        // We use Point Light because a sphere emits in 360 degrees.
        // It will light up the surrounding Marching Cubes walls.
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = baseColor;
        light.range = mc.Resolution * 4.0f; // Light up about 4 blocks radius
        light.intensity = oreDict[type].lightIntensity;
        light.shadows = LightShadows.None; // Keeping shadows off for performance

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
    // Mining & Animation
    // ------------------------------------------------------------------
    private void HandleCarve(Vector3 worldPos, float rad, Vector3Int min, Vector3Int max, bool isCarve)
    {
        // 1. Collect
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
                totalBonus += oreDict[t].bonus;
                TriggerCollectionAnimation(new Vector3Int(x,y,z), t);
            }
        }

        // 2. Reveal Neighbors
        UpdateExposure(min, max);
    }

    private void TriggerCollectionAnimation(Vector3Int gridPos, OreType type)
    {
        GameObject visualGO;
        if (oreVisuals.TryGetValue(gridPos, out visualGO))
        {
            oreVisuals.Remove(gridPos);
        }
        else
        {
            // Was hidden, spawn temporary visual for animation
            visualGO = SpawnVisual(gridPos, type, VoxelToWorld(gridPos.x, gridPos.y, gridPos.z), false);
        }

        if (visualGO != null)
        {
            StartCoroutine(Routine_FlyToPlayer(visualGO));
        }
    }

    private IEnumerator Routine_FlyToPlayer(GameObject go)
    {
        go.transform.SetParent(null); 

        // Light gets brighter when collected!
        Light l = go.GetComponent<Light>();
        if(l) l.intensity *= 1.5f;

        Vector3 startPos = go.transform.position;
        Vector3 peakPos = startPos + Vector3.up * 0.8f; 
        
        float timer = 0f;
        float popDuration = 0.15f;

        // Pop Up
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

        // Fly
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
            
            // Shrink
            if (dist < 2.0f)
                go.transform.localScale = Vector3.Lerp(go.transform.localScale, Vector3.one * 0.1f, Time.deltaTime * 10f);

            if (dist < 0.5f) break;
            yield return null;
        }

        if (go)
        {
            if (go.TryGetComponent<MeshRenderer>(out var mr)) Destroy(mr.sharedMaterial);
            Destroy(go);
            // Debug.Log($"[Ore] Bonus: {totalBonus}");
        }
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
            bool exposed = IsNeighborAir(x,y,z);

            if (exposed)
            {
                if (!oreVisuals.ContainsKey(pos))
                    SpawnVisual(pos, t, VoxelToWorld(x,y,z));
            }
            else
            {
                if (oreVisuals.ContainsKey(pos))
                    RemoveVisual(pos);
            }
        }
    }

    public int getTotalBonus()
    {
        return totalBonus;
    }
}