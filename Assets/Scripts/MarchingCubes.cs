using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering; // Required for ShadowCastingMode

/// Marching Cubes terrain with efficient local editing.
/// Keeps old terrain intact — only updates cubes touched by edit sphere.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class MarchingCubes : MonoBehaviour
{
    public enum Mode { Volumetric3D, Terrain }

    [Header("Mode")]
    [SerializeField] private Mode mode = Mode.Terrain;

    [Header("Grid Settings")]
    [SerializeField] private int width = 150;
    [SerializeField] private int height = 150;
    [SerializeField] private float resolution = 1.5f;
    public float Resolution => resolution;
    public int Width => width;
    public int Height => height;

    [Header("Surface Settings")]
    [SerializeField, Range(0f, 1f)] private float isoLevel = 0.5f;
    public float IsoLevel => isoLevel;

    [Header("Volumetric (3D Noise)")]
    [SerializeField] private float volNoiseScale = 0.15f;

    [Header("Terrain (2D fBM Height SDF)")]
    [SerializeField] private float terrainNoiseScale = 0.75f;
    [SerializeField] private int octaves = 4;
    [SerializeField] private float lacunarity = 2f;
    [SerializeField] private float gain = 0.5f;
    [SerializeField] private float verticalScale = 2.5f;
    [SerializeField] private float surfaceThickness = 1f;
    [SerializeField] private Vector2 noiseOffset = Vector2.zero;

    [Header("Rendering")]
    [SerializeField] private bool showWireframe = false;
    [SerializeField] private Color wireColor = Color.cyan;
    [SerializeField] private float uvScale = 0.1f;
    [SerializeField] private Material surfaceMaterial;

    [Header("Debug")]
    [SerializeField] private bool visualizeNoise = false;

    [Header("Ore / Mining Integration")]
    [SerializeField] private bool enableOreIntegration = true;

    // Field data
    private float[,,] _field;

    private const string TerrainSnapshotFileName = "LightsUp_TerrainSnapshot.bin";
    private const string TerrainSnapshotDateKey = "LightsUp_TerrainSnapshotDate";
    private const int TerrainSnapshotVersion = 1;
    private string _snapshotDate;

    /// <summary>
    /// Optional read-only access for external systems (ores, etc.).
    /// </summary>
    public MeshCollider GetMeshCollider()
    {
        return _mc;
    }
    public float GetFieldValue(int x, int y, int z) => _field[x, y, z];

    // Cached cell meshes
    private struct CellMesh
    {
        public List<Vector3> verts;
        public List<Vector2> uvs;
        public List<int> tris;
        public bool dirty;
        public void Clear()
        {
            verts ??= new();
            uvs ??= new();
            tris ??= new();
            verts.Clear();
            uvs.Clear();
            tris.Clear();
        }
    }
    private CellMesh[] _cellMeshes;

    // Working mesh buffers
    private readonly List<Vector3> _verts = new();
    private readonly List<int> _tris = new();
    private readonly List<Vector2> _uvs = new();

    private MeshFilter _mf;
    private MeshCollider _mc;
    private MeshRenderer _mr;
    private Material _wireMat;

    // Wireframe override for ore highlighting
    private bool _hasWireframeOverride = false;
    private Color _wireframeOverrideColor;

    /// <summary>
    /// External systems (like GenerateOres) can subscribe to know
    /// when a carve/fill sphere modified a region.
    /// args: (worldPos, radius, minVoxel, maxVoxel, isCarve)
    /// </summary>
    public event System.Action<Vector3, float, Vector3Int, Vector3Int, bool> OnEditSphere;

    private static readonly int[,] EdgeToCorner = new int[12, 2] {
        {0,1},{1,2},{3,2},{0,3},
        {4,5},{5,6},{7,6},{4,7},
        {0,4},{1,5},{2,6},{3,7}
    };

    private void OnEnable()
    {
        _mf = GetComponent<MeshFilter>();
        _mc = GetComponent<MeshCollider>();
        _mr = GetComponent<MeshRenderer>();

        // FIX 1: Force TwoSided shadows so the cave roof blocks sunlight
        _mr.shadowCastingMode = ShadowCastingMode.On;
        _mr.receiveShadows = true;

        EnsureWireMat();
        if (!Application.isPlaying)
        {
            RebuildAll();
            return;
        }

        _snapshotDate = DateTime.Now.ToString("yyyy-MM-dd");
        if (!TryLoadSnapshot())
            RebuildAll();
        else
            EnsureMaterial();
    }

    private void OnValidate()
    {
        if (width < 1) width = 1;
        if (height < 1) height = 1;
        if (resolution <= 0f) resolution = 0.001f;
        if (!Application.isPlaying && isActiveAndEnabled)
            RebuildAll();
    }

    private void OnApplicationQuit()
    {
        SaveSnapshot();
    }

    [ContextMenu("Rebuild Now")]
    public void RebuildAll()
    {
        Allocate();
        BuildField();
        MarchAllCells();
        BuildMesh();
        EnsureMaterial();
    }

    private string GetSnapshotPath()
    {
        return Path.Combine(Application.persistentDataPath, TerrainSnapshotFileName);
    }

    private bool TryLoadSnapshot()
    {
        string path = GetSnapshotPath();
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        string savedDate = PlayerPrefs.GetString(TerrainSnapshotDateKey, string.Empty);

        if (!File.Exists(path))
        {
            if (!string.IsNullOrEmpty(savedDate))
                PlayerPrefs.DeleteKey(TerrainSnapshotDateKey);
            return false;
        }

        if (savedDate != today)
        {
            ClearSnapshot(path);
            return false;
        }

        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream);
            int version = reader.ReadInt32();
            if (version != TerrainSnapshotVersion)
            {
                ClearSnapshot(path);
                return false;
            }

            int savedWidth = reader.ReadInt32();
            int savedHeight = reader.ReadInt32();
            float savedResolution = reader.ReadSingle();
            if (savedWidth != width || savedHeight != height || Mathf.Abs(savedResolution - resolution) > 0.0001f)
                return false;

            Allocate();
            for (int x = 0; x <= width; x++)
                for (int y = 0; y <= height; y++)
                    for (int z = 0; z <= width; z++)
                        _field[x, y, z] = reader.ReadSingle();

            MarchAllCells();
            BuildMesh();
            _snapshotDate = savedDate;
            return true;
        }
        catch
        {
            ClearSnapshot(path);
            return false;
        }
    }

    private void SaveSnapshot()
    {
        if (!Application.isPlaying || _field == null)
            return;

        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (!string.IsNullOrEmpty(_snapshotDate) && today != _snapshotDate)
        {
            ClearSnapshot(GetSnapshotPath());
            return;
        }

        string path = GetSnapshotPath();
        try
        {
            using var stream = File.Open(path, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new BinaryWriter(stream);
            writer.Write(TerrainSnapshotVersion);
            writer.Write(width);
            writer.Write(height);
            writer.Write(resolution);

            for (int x = 0; x <= width; x++)
                for (int y = 0; y <= height; y++)
                    for (int z = 0; z <= width; z++)
                        writer.Write(_field[x, y, z]);

            if (string.IsNullOrEmpty(_snapshotDate))
                _snapshotDate = today;
            PlayerPrefs.SetString(TerrainSnapshotDateKey, _snapshotDate);
            PlayerPrefs.Save();
        }
        catch
        {
            // Ignore write errors to avoid blocking quit.
        }
    }

    private void ClearSnapshot(string path)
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
        PlayerPrefs.DeleteKey(TerrainSnapshotDateKey);
    }

    private void Allocate()
    {
        _field = new float[width + 1, height + 1, width + 1];
        _cellMeshes = new CellMesh[width * height * width];
    }

    private int CellIndex(int x, int y, int z) => (y * width + x) * width + z;

    private void BuildField()
    {
        for (int x = 0; x <= width; x++)
            for (int y = 0; y <= height; y++)
                for (int z = 0; z <= width; z++)
                {
                    float v;
                    if (mode == Mode.Volumetric3D)
                    {
                        v = PerlinNoise3D(
                            (x / (float)width) * volNoiseScale,
                            (y / (float)height) * volNoiseScale,
                            (z / (float)width) * volNoiseScale
                        );
                    }
                    else
                    {
                        float nx = (x / (float)width) * terrainNoiseScale + noiseOffset.x;
                        float nz = (z / (float)width) * terrainNoiseScale + noiseOffset.y;
                        float h = FBM2D(nx, nz, octaves, lacunarity, gain) - 0.5f;
                        float targetY = (0.5f + h * verticalScale) * height;
                        float sdf = (y - targetY);
                        v = Mathf.InverseLerp(-surfaceThickness, surfaceThickness, sdf);
                    }
                    _field[x, y, z] = v;
                }
    }

    // ---- Marching logic ----
    private void MarchAllCells()
    {
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                for (int z = 0; z < width; z++)
                    MarchSingleCell(x, y, z, true);
    }

    private void MarchSingleCell(int x, int y, int z, bool force)
    {
        int id = CellIndex(x, y, z);
        ref CellMesh cell = ref _cellMeshes[id];
        if (!force && !cell.dirty) return;

        cell.Clear();
        float[] cube = new float[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3Int c = new Vector3Int(x, y, z) + MarchingTable.Corners[i];
            cube[i] = _field[c.x, c.y, c.z];
        }

        int config = 0;
        for (int i = 0; i < 8; i++)
            if (cube[i] > isoLevel) config |= 1 << i;
        if (config == 0 || config == 255)
        {
            cell.dirty = false;
            return;
        }

        Vector3 origin = new(x, y, z);
        for (int i = 0; MarchingTable.Triangles[config, i] != -1; i += 3)
        {
            int eA = MarchingTable.Triangles[config, i];
            int eB = MarchingTable.Triangles[config, i + 1];
            int eC = MarchingTable.Triangles[config, i + 2];

            Vector3 vA = Interp(origin, eA, cube);
            Vector3 vB = Interp(origin, eB, cube);
            Vector3 vC = Interp(origin, eC, cube);

            int baseIdx = cell.verts.Count;
            cell.verts.Add(vA * resolution);
            cell.verts.Add(vB * resolution);
            cell.verts.Add(vC * resolution);
            cell.uvs.Add(new Vector2(vA.x, vA.z) * uvScale);
            cell.uvs.Add(new Vector2(vB.x, vB.z) * uvScale);
            cell.uvs.Add(new Vector2(vC.x, vC.z) * uvScale);
            cell.tris.Add(baseIdx);
            cell.tris.Add(baseIdx + 1);
            cell.tris.Add(baseIdx + 2);
        }
        cell.dirty = false;
    }

    private Vector3 Interp(Vector3 origin, int edgeIndex, float[] cube)
    {
        Vector3 p1 = origin + MarchingTable.Edges[edgeIndex, 0];
        Vector3 p2 = origin + MarchingTable.Edges[edgeIndex, 1];
        int c1 = EdgeToCorner[edgeIndex, 0];
        int c2 = EdgeToCorner[edgeIndex, 1];
        float v1 = cube[c1];
        float v2 = cube[c2];
        float t = (v2 - v1) != 0f ? (isoLevel - v1) / (v2 - v1) : 0.5f;
        return p1 + Mathf.Clamp01(t) * (p2 - p1);
    }

    // ---- Combine cached cell meshes into one with Vertex Welding ----
    // FIX 2: This function is the key to stopping "light leaks".
    // It merges duplicate vertices so the mesh is solid (watertight).
    private void BuildMesh()
    {
        _verts.Clear();
        _tris.Clear();
        _uvs.Clear();

        // Temporary buffers to collect raw data
        List<Vector3> rawVerts = new List<Vector3>();
        List<Vector2> rawUVs = new List<Vector2>();
        List<int> rawTris = new List<int>();

        // 1. Gather all raw data from dirty/clean cells
        foreach (var cell in _cellMeshes)
        {
            if (cell.verts == null || cell.verts.Count == 0) continue;

            int baseIndex = rawVerts.Count;
            rawVerts.AddRange(cell.verts);
            rawUVs.AddRange(cell.uvs);

            for (int i = 0; i < cell.tris.Count; i++)
            {
                rawTris.Add(baseIndex + cell.tris[i]);
            }
        }

        // 2. Weld Vertices
        // We use a dictionary to find duplicate positions and share indices.
        // This ensures Triangle A and Triangle B share the *same* vertex, closing the gap.
        Dictionary<Vector3, int> vertMap = new Dictionary<Vector3, int>();

        for (int i = 0; i < rawVerts.Count; i++)
        {
            Vector3 v = rawVerts[i];
            if (!vertMap.TryGetValue(v, out int sharedIndex))
            {
                // First time seeing this vertex, add it to final mesh
                sharedIndex = _verts.Count;
                vertMap[v] = sharedIndex;
                _verts.Add(v);
                _uvs.Add(rawUVs[i]);
            }
            // Remap triangle to point to the shared index
        }

        // 3. Rebuild triangles using the welded indices
        for (int i = 0; i < rawTris.Count; i++)
        {
            _tris.Add(vertMap[rawVerts[rawTris[i]]]);
        }

        // 4. Create and assign mesh
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(_verts);
        mesh.SetTriangles(_tris, 0);
        mesh.SetUVs(0, _uvs);
        
        // Welding vertices allows RecalculateNormals to produce Smooth Normals
        // which looks better for organic caves and further hides seams.
        mesh.RecalculateNormals(); 
        mesh.RecalculateBounds();

        if (_mf == null) _mf = GetComponent<MeshFilter>();
        _mf.sharedMesh = mesh;

        if (_mc == null) _mc = GetComponent<MeshCollider>();
        _mc.sharedMesh = null;
        _mc.sharedMesh = mesh;
    }

    private void EnsureMaterial()
    {
        if (_mr == null) _mr = GetComponent<MeshRenderer>();
        if (surfaceMaterial != null)
        {
            _mr.sharedMaterial = surfaceMaterial;
            return;
        }
        if (_mr.sharedMaterial == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            _mr.sharedMaterial = new Material(lit) { color = Color.white };
        }
    }

    // ---- Editing API ----

    // Added these back so your DestroyCube script works
    public void CarveSphere(Vector3 worldPos, float radius, float intensity = 1f)
    {
        if (_field == null) return;
        EditSphere(worldPos, radius, Mathf.Abs(intensity), out var min, out var max);

        if (enableOreIntegration && OnEditSphere != null)
        {
            OnEditSphere(worldPos, radius, min, max, true);
        }

        RemeshDirtyRegion(min, max);
    }

    public void FillSphere(Vector3 worldPos, float radius, float intensity = 1f)
    {
        if (_field == null) return;
        EditSphere(worldPos, radius, -Mathf.Abs(intensity), out var min, out var max);

        if (enableOreIntegration && OnEditSphere != null)
        {
            OnEditSphere(worldPos, radius, min, max, false);
        }

        RemeshDirtyRegion(min, max);
    }

    // Batch carve without remeshing each step. Caller should call RemeshRegion once.
    public void CarveSphereBatch(Vector3 worldPos, float radius, float intensity, ref Vector3Int min, ref Vector3Int max)
    {
        if (_field == null) return;
        EditSphere(worldPos, radius, Mathf.Abs(intensity), out var localMin, out var localMax);
        ExpandBounds(ref min, ref max, localMin, localMax);
    }

    public void RemeshRegion(Vector3Int min, Vector3Int max)
    {
        RemeshDirtyRegion(min, max);
    }

    private void EditSphere(Vector3 worldPos, float radius, float delta, out Vector3Int minV, out Vector3Int maxV)
    {
        Vector3 local = transform.InverseTransformPoint(worldPos);
        float invRes = 1f / Mathf.Max(0.0001f, resolution);
        Vector3 centerV = local * invRes;
        float rVox = radius * invRes;
        float r2 = rVox * rVox;

        int minX = Mathf.Max(0, Mathf.FloorToInt(centerV.x - rVox));
        int maxX = Mathf.Min(width, Mathf.CeilToInt(centerV.x + rVox));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerV.y - rVox));
        int maxY = Mathf.Min(height, Mathf.CeilToInt(centerV.y + rVox));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(centerV.z - rVox));
        int maxZ = Mathf.Min(width, Mathf.CeilToInt(centerV.z + rVox));

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    float dx = x - centerV.x;
                    float dy = y - centerV.y;
                    float dz = z - centerV.z;
                    float d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 > r2) continue;
                    float t = 1f - Mathf.Sqrt(d2) / rVox;
                    _field[x, y, z] = Mathf.Clamp01(_field[x, y, z] + delta * t);
                }

        minV = new Vector3Int(Mathf.Max(minX - 1, 0), Mathf.Max(minY - 1, 0), Mathf.Max(minZ - 1, 0));
        maxV = new Vector3Int(Mathf.Min(maxX + 1, width), Mathf.Min(maxY + 1, height), Mathf.Min(maxZ + 1, width));
    }

    private void ExpandBounds(ref Vector3Int min, ref Vector3Int max, Vector3Int localMin, Vector3Int localMax)
    {
        min = new Vector3Int(
            Mathf.Min(min.x, localMin.x),
            Mathf.Min(min.y, localMin.y),
            Mathf.Min(min.z, localMin.z)
        );
        max = new Vector3Int(
            Mathf.Max(max.x, localMax.x),
            Mathf.Max(max.y, localMax.y),
            Mathf.Max(max.z, localMax.z)
        );
    }

    private void RemeshDirtyRegion(Vector3Int min, Vector3Int max)
    {
        int minX = Mathf.Max(0, min.x);
        int minY = Mathf.Max(0, min.y);
        int minZ = Mathf.Max(0, min.z);
        int maxX = Mathf.Min(width - 1, max.x);
        int maxY = Mathf.Min(height - 1, max.y);
        int maxZ = Mathf.Min(width - 1, max.z);

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    int id = CellIndex(x, y, z);
                    _cellMeshes[id].dirty = true;
                    MarchSingleCell(x, y, z, true);
                }
        BuildMesh();
    }

    // ---- Utilities ----
    private float PerlinNoise3D(float x, float y, float z)
    {
        float xy = Mathf.PerlinNoise(x, y);
        float xz = Mathf.PerlinNoise(x, z);
        float yz = Mathf.PerlinNoise(y, z);
        float yx = Mathf.PerlinNoise(y, x);
        float zx = Mathf.PerlinNoise(z, x);
        float zy = Mathf.PerlinNoise(z, y);
        return (xy + xz + yz + yx + zx + zy) / 6f;
    }

    private float FBM2D(float x, float y, int octs, float lac, float g)
    {
        float amp = 0.5f, freq = 1f, sum = 0f, norm = 0f;
        for (int i = 0; i < octs; i++)
        {
            float p = Mathf.PerlinNoise(x * freq, y * freq) * 2f - 1f;
            sum += p * amp;
            norm += amp;
            amp *= g;
            freq *= lac;
        }
        return sum / (norm + 1e-6f) * 0.5f + 0.5f;
    }

    private void EnsureWireMat()
    {
        if (_wireMat != null) return;
        var shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null) return;
        _wireMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _wireMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _wireMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _wireMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        _wireMat.SetInt("_ZWrite", 0);
    }

    /// <summary>
    /// Allow external systems (ore reveal etc.) to tint the wireframe.
    /// Call ClearWireframeHighlight() to restore default color.
    /// </summary>
    public void SetWireframeHighlight(Color color)
    {
        _wireframeOverrideColor = color;
        _hasWireframeOverride = true;
    }

    public void ClearWireframeHighlight()
    {
        _hasWireframeOverride = false;
    }

    private void OnRenderObject()
    {
        if (!showWireframe || _wireMat == null || _verts.Count == 0) return;
        _wireMat.SetPass(0);
        GL.PushMatrix();
        GL.MultMatrix(transform.localToWorldMatrix);
        GL.Begin(GL.LINES);

        Color finalColor = _hasWireframeOverride ? _wireframeOverrideColor : wireColor;
        GL.Color(finalColor);

        for (int i = 0; i < _tris.Count; i += 3)
        {
            Vector3 a = _verts[_tris[i]];
            Vector3 b = _verts[_tris[i + 1]];
            Vector3 c = _verts[_tris[i + 2]];
            GL.Vertex(a); GL.Vertex(b);
            GL.Vertex(b); GL.Vertex(c);
            GL.Vertex(c); GL.Vertex(a);
        }
        GL.End();
        GL.PopMatrix();
    }

    private void OnDrawGizmosSelected()
    {
        if (!visualizeNoise || _field == null) return;
        for (int x = 0; x <= width; x++)
            for (int y = 0; y <= height; y++)
                for (int z = 0; z <= width; z++)
                {
                    float v = _field[x, y, z];
                    Gizmos.color = new Color(v, v, v, 1f);
                    Gizmos.DrawSphere(new Vector3(x * resolution, y * resolution, z * resolution), 0.2f * resolution);
                }
    }
}
