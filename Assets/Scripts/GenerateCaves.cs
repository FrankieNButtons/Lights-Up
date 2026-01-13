using System;
using UnityEngine;

public class GenerateCaves : MonoBehaviour
{
    [Header("Generation")]
    [Min(1)] public int seed = 12345;
    [Min(1)] public int caveCount = 1;
    [Min(1)] public int stepsPerCave = 420;
    [Tooltip("Step length in voxels (not world units).")]
    [Min(0.1f)] public float stepLength = 4f;
    [Tooltip("Radius range in voxels (not world units).")]
    public Vector2 radiusRange = new Vector2(2.5f, 6f);
    [Min(1)] public int minHeight = 10;
    [Min(1)] public int maxHeight = 120;
    [Range(-1f, 1f)] public float verticalBias = 0.2f;
    [Range(0f, 1f)] public float branchChance = 0.2f;
    [Min(0)] public int maxBranches = 6;
    [Min(0)] public int maxTotalCarves = 3500;
    public bool generateOnStart = true;

    [Header("Carve Settings")]
    [Range(0.1f, 2f)] public float intensity = 1f;

    [Header("Entrances")]
    [Min(0)] public int entranceCount = 3;
    [Min(1)] public int entranceSampleInterval = 6;
    [Min(1)] public int entranceStep = 1;
    [Min(0.5f)] public float entranceRadius = 4f;
    [Min(0f)] public float entranceSpawnOffset = 1.5f;

    private MarchingCubes mc;
    private int carveCount;
    private readonly System.Collections.Generic.List<Vector3> _carveCenters = new();
    private readonly System.Collections.Generic.List<Vector3> _entrancesWorld = new();

    public System.Action<System.Collections.Generic.IReadOnlyList<Vector3>> OnEntrancesGenerated;
    public System.Collections.Generic.IReadOnlyList<Vector3> EntranceWorldPositions => _entrancesWorld;

    private void Awake()
    {
        mc = GetComponentInParent<MarchingCubes>();
        if (!mc)
        {
            Debug.LogError("[Caves] Cannot find MarchingCubes parent!");
            enabled = false;
        }
    }

    private void Start()
    {
        if (Application.isPlaying && generateOnStart)
            Generate();
    }

    [ContextMenu("Generate Caves")]
    public void Generate()
    {
        if (!mc) return;
        var collider = mc.GetMeshCollider();
        if (collider == null || collider.sharedMesh == null)
            mc.RebuildAll();

        carveCount = 0;
        _carveCenters.Clear();
        _entrancesWorld.Clear();
        var rng = new System.Random(seed);
        bool hasBounds = false;
        Vector3Int min = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
        Vector3Int max = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);

        int minY = Mathf.Clamp(minHeight, 1, mc.Height - 2);
        int maxY = Mathf.Clamp(maxHeight, minY + 1, mc.Height - 2);

        for (int i = 0; i < caveCount; i++)
        {
            if (IsCarveLimitReached()) break;

            Vector3 start = PickStart(rng, minY, maxY);
            if (start == Vector3.zero) continue;

            CarvePath(rng, start, stepsPerCave, 0, ref min, ref max, ref hasBounds);
        }

        if (hasBounds)
        {
            CreateEntrances(rng, ref min, ref max, ref hasBounds);
            mc.RemeshRegion(min, max);
        }

        if (OnEntrancesGenerated != null)
            OnEntrancesGenerated(_entrancesWorld);
    }

    private void CreateEntrances(System.Random rng, ref Vector3Int min, ref Vector3Int max, ref bool hasBounds)
    {
        if (entranceCount <= 0 || _carveCenters.Count == 0) return;

        int tries = entranceCount * 4;
        int made = 0;
        var used = new System.Collections.Generic.HashSet<int>();

        while (made < entranceCount && tries-- > 0)
        {
            int idx = rng.Next(0, _carveCenters.Count);
            if (!used.Add(idx)) continue;

            Vector3 start = _carveCenters[idx];
            int x = Mathf.Clamp(Mathf.RoundToInt(start.x), 1, mc.Width - 2);
            int z = Mathf.Clamp(Mathf.RoundToInt(start.z), 1, mc.Width - 2);
            int yStart = Mathf.Clamp(Mathf.RoundToInt(start.y), 1, mc.Height - 2);

            for (int y = yStart; y <= mc.Height - 2; y += entranceStep)
            {
                if (IsCarveLimitReached()) break;
                Vector3 world = mc.transform.TransformPoint(new Vector3(x, y, z) * mc.Resolution);
                mc.CarveSphereBatch(world, entranceRadius * mc.Resolution, intensity, ref min, ref max);
                carveCount++;
            }

            int firstSolid = FindFirstSolidY(x, z);
            int spawnY = firstSolid >= 0 ? Mathf.Min(firstSolid + 1, mc.Height - 2) : mc.Height - 2;
            Vector3 spawnVox = new Vector3(x, spawnY, z);
            Vector3 spawnWorld = mc.transform.TransformPoint(spawnVox * mc.Resolution);
            spawnWorld.y += entranceSpawnOffset;
            _entrancesWorld.Add(spawnWorld);

            made++;
        }

        if (!hasBounds && made > 0)
        {
            hasBounds = true;
            min = new Vector3Int(0, 0, 0);
            max = new Vector3Int(mc.Width, mc.Height, mc.Width);
        }
    }

    private int FindFirstSolidY(int x, int z)
    {
        for (int y = mc.Height; y >= 0; y--)
        {
            if (mc.GetFieldValue(x, y, z) < mc.IsoLevel)
                return y;
        }
        return -1;
    }

    private Vector3 PickStart(System.Random rng, int minY, int maxY)
    {
        const int attempts = 20;
        for (int i = 0; i < attempts; i++)
        {
            int x = rng.Next(2, mc.Width - 2);
            int y = rng.Next(minY, maxY + 1);
            int z = rng.Next(2, mc.Width - 2);

            if (mc.GetFieldValue(x, y, z) < mc.IsoLevel)
                return new Vector3(x, y, z);
        }
        return Vector3.zero;
    }

    private void CarvePath(System.Random rng, Vector3 startVoxels, int steps, int depth, ref Vector3Int min, ref Vector3Int max, ref bool hasBounds)
    {
        Vector3 pos = startVoxels;
        Vector3 dir = RandomUnit(rng);

        for (int s = 0; s < steps; s++)
        {
            if (IsCarveLimitReached()) break;

            float r01 = (float)rng.NextDouble();
            float radius = Mathf.Lerp(radiusRange.x, radiusRange.y, r01);

            Vector3 world = mc.transform.TransformPoint(pos * mc.Resolution);
            if (!hasBounds)
            {
                min = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
                max = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
                hasBounds = true;
            }
            mc.CarveSphereBatch(world, radius * mc.Resolution, intensity, ref min, ref max);
            carveCount++;
            if (entranceSampleInterval > 0 && carveCount % entranceSampleInterval == 0)
                _carveCenters.Add(pos);

            dir = Vector3.Lerp(dir, RandomUnit(rng), 0.35f);
            dir.y += verticalBias * 0.35f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
            dir.Normalize();

            pos += dir * stepLength;
            pos.x = Mathf.Clamp(pos.x, 1, mc.Width - 2);
            pos.y = Mathf.Clamp(pos.y, 1, mc.Height - 2);
            pos.z = Mathf.Clamp(pos.z, 1, mc.Width - 2);

            if (depth < maxBranches && rng.NextDouble() < branchChance)
            {
                Vector3 branchStart = pos + Vector3.Cross(dir, RandomUnit(rng)).normalized * stepLength * 2f;
                CarvePath(rng, branchStart, Mathf.Max(10, steps / 2), depth + 1, ref min, ref max, ref hasBounds);
            }
        }
    }

    private bool IsCarveLimitReached()
    {
        return maxTotalCarves > 0 && carveCount >= maxTotalCarves;
    }

    private static Vector3 RandomUnit(System.Random rng)
    {
        float u = (float)rng.NextDouble() * 2f - 1f;
        float t = (float)rng.NextDouble() * Mathf.PI * 2f;
        float s = Mathf.Sqrt(1f - u * u);
        return new Vector3(s * Mathf.Cos(t), u, s * Mathf.Sin(t));
    }
}
