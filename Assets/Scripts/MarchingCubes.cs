using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Generates a marching-cubes mesh with UVs + collider.
/// Works in Edit & Play. Assign a material in the "Surface Material" slot.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public class MarchingCubes : MonoBehaviour
{
    public enum Mode { Volumetric3D, Terrain }

    [Header("Mode")]
    [SerializeField] private Mode mode = Mode.Terrain;

    [Header("Grid Settings")]
    [SerializeField] private int width = 30;   // X & Z cells
    [SerializeField] private int height = 30;  // Y cells (layers)
    [SerializeField] private float resolution = 1f; // voxel size

    [Header("Surface Settings")]
    [SerializeField, Range(0f, 1f)] private float isoLevel = 0.5f;

    [Header("Volumetric (3D Noise)")]
    [SerializeField] private float volNoiseScale = 0.25f;

    [Header("Terrain (2D fBM Height SDF)")]
    [SerializeField] private float terrainNoiseScale = 0.25f;
    [SerializeField] private int octaves = 4;
    [SerializeField] private float lacunarity = 2f;
    [SerializeField] private float gain = 0.5f;
    [SerializeField] private float verticalScale = 1f;
    [SerializeField] private float surfaceThickness = 1f;
    [SerializeField] private Vector2 noiseOffset = Vector2.zero;

    [Header("Rendering")]
    [SerializeField] private bool flatShading = false;
    [SerializeField] private bool showWireframe = false;
    [SerializeField] private Color wireColor = Color.cyan;
    [SerializeField] private float uvScale = 0.1f; // bigger = fewer repeats
    [Tooltip("Assign your terrain material here (URP/Lit or Standard).")]
    [SerializeField] private Material surfaceMaterial;

    [Header("Debug")]
    [SerializeField] private bool visualizeNoise = false;
    [SerializeField] private bool autoRebuildEverySecond = false;

    // Working buffers
    private readonly List<Vector3> _verts = new();
    private readonly List<int> _tris = new();
    private readonly List<Vector2> _uvs = new();
    private float[,,] _field;

    private MeshFilter _mf;
    private MeshCollider _mc;
    private MeshRenderer _mr;
    private Material _wireMat;

    // Corner indices per edge (matches our table)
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
        EnsureWireMat();
        RebuildAll();

        if (Application.isPlaying && autoRebuildEverySecond)
            StartCoroutine(AutoUpdateLoop());
    }

    private void OnValidate()
    {
        if (width < 1) width = 1;
        if (height < 1) height = 1;
        if (resolution <= 0f) resolution = 0.001f;

        if (!Application.isPlaying && isActiveAndEnabled)
            RebuildAll();
    }

    private IEnumerator AutoUpdateLoop()
    {
        while (true)
        {
            RebuildAll();
            yield return new WaitForSeconds(1f);
        }
    }

    [ContextMenu("Rebuild Now")]
    public void RebuildAll()
    {
        BuildField();
        MarchAllCubes();
        BuildMesh();
        EnsureMaterial();
    }

    private void BuildField()
    {
        _field = new float[width + 1, height + 1, width + 1];

        for (int x = 0; x <= width; x++)
        for (int y = 0; y <= height; y++)
        for (int z = 0; z <= width; z++)
        {
            float v;
            if (mode == Mode.Volumetric3D)
            {
                v = PerlinNoise3D(
                    (x / (float)width)  * volNoiseScale,
                    (y / (float)height) * volNoiseScale,
                    (z / (float)width)  * volNoiseScale
                );
            }
            else
            {
                float nx = (x / (float)width) * terrainNoiseScale + noiseOffset.x;
                float nz = (z / (float)width) * terrainNoiseScale + noiseOffset.y;
                float h  = FBM2D(nx, nz, octaves, lacunarity, gain) - 0.5f;
                float targetY = (0.5f + h * verticalScale) * height;
                float sdf = (y - targetY);
                v = Mathf.InverseLerp(-surfaceThickness, surfaceThickness, sdf);
            }
            _field[x, y, z] = v;
        }
    }

    private void MarchAllCubes()
    {
        _verts.Clear();
        _tris.Clear();
        _uvs.Clear();

        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        for (int z = 0; z < width; z++)
        {
            float[] cube = new float[8];
            for (int i = 0; i < 8; i++)
            {
                Vector3Int c = new Vector3Int(x, y, z) + MarchingTable.Corners[i];
                cube[i] = _field[c.x, c.y, c.z];
            }
            MarchCube(new Vector3(x, y, z) * resolution, cube);
        }
    }

    private void MarchCube(Vector3 cellOrigin, float[] cube)
    {
        int config = 0;
        for (int i = 0; i < 8; i++)
            if (cube[i] > isoLevel) config |= 1 << i;

        if (config == 0 || config == 255) return;

        for (int i = 0; MarchingTable.Triangles[config, i] != -1; i += 3)
        {
            int eA = MarchingTable.Triangles[config, i];
            int eB = MarchingTable.Triangles[config, i + 1];
            int eC = MarchingTable.Triangles[config, i + 2];

            Vector3 vA = Interp(cellOrigin, eA, cube);
            Vector3 vB = Interp(cellOrigin, eB, cube);
            Vector3 vC = Interp(cellOrigin, eC, cube);

            int baseIdx = _verts.Count;
            _verts.Add(vA); _verts.Add(vB); _verts.Add(vC);

            _uvs.Add(new Vector2(vA.x, vA.z) * uvScale);
            _uvs.Add(new Vector2(vB.x, vB.z) * uvScale);
            _uvs.Add(new Vector2(vC.x, vC.z) * uvScale);

            _tris.Add(baseIdx);
            _tris.Add(baseIdx + 1);
            _tris.Add(baseIdx + 2);
        }
    }

    private Vector3 Interp(Vector3 cellOrigin, int edgeIndex, float[] cube)
    {
        Vector3 p1 = cellOrigin + MarchingTable.Edges[edgeIndex, 0] * resolution;
        Vector3 p2 = cellOrigin + MarchingTable.Edges[edgeIndex, 1] * resolution;

        int c1 = EdgeToCorner[edgeIndex, 0];
        int c2 = EdgeToCorner[edgeIndex, 1];
        float v1 = cube[c1];
        float v2 = cube[c2];

        float t = (v2 - v1) != 0f ? (isoLevel - v1) / (v2 - v1) : 0.5f;
        t = Mathf.Clamp01(t);
        return p1 + t * (p2 - p1);
    }

    private void BuildMesh()
    {
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

        if (!flatShading)
        {
            mesh.SetVertices(_verts);
            mesh.SetTriangles(_tris, 0, true);
            mesh.SetUVs(0, _uvs);
            mesh.RecalculateNormals();
        }
        else
        {
            var flatVerts   = new List<Vector3>(_tris.Count);
            var flatNormals = new List<Vector3>(_tris.Count);
            var flatUVs     = new List<Vector2>(_tris.Count);
            var flatTris    = new List<int>(_tris.Count);

            for (int i = 0; i < _tris.Count; i += 3)
            {
                Vector3 a = _verts[_tris[i]];
                Vector3 b = _verts[_tris[i + 1]];
                Vector3 c = _verts[_tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;

                int bi = flatVerts.Count;
                flatVerts.Add(a); flatVerts.Add(b); flatVerts.Add(c);
                flatNormals.Add(n); flatNormals.Add(n); flatNormals.Add(n);
                flatUVs.Add(new Vector2(a.x, a.z) * uvScale);
                flatUVs.Add(new Vector2(b.x, b.z) * uvScale);
                flatUVs.Add(new Vector2(c.x, c.z) * uvScale);
                flatTris.Add(bi); flatTris.Add(bi + 1); flatTris.Add(bi + 2);
            }

            mesh.SetVertices(flatVerts);
            mesh.SetTriangles(flatTris, 0, true);
            mesh.SetNormals(flatNormals);
            mesh.SetUVs(0, flatUVs);
        }

        mesh.RecalculateBounds();

        if (_mf == null) _mf = GetComponent<MeshFilter>();
        _mf.sharedMesh = mesh;

        if (_mc == null) _mc = GetComponent<MeshCollider>();
        _mc.sharedMesh = null;        // force refresh
        _mc.sharedMesh = mesh;
        _mc.inflateMesh = false;
        _mc.convex = false;
        _mc.cookingOptions =
            MeshColliderCookingOptions.CookForFasterSimulation |
            MeshColliderCookingOptions.EnableMeshCleaning |
            MeshColliderCookingOptions.WeldColocatedVertices |
            MeshColliderCookingOptions.UseFastMidphase;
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

    // ---------- Public editing API (carve/fill spheres) ----------
    /// Remove material (lower field toward 0) inside a sphere.
    public void CarveSphere(Vector3 worldPos, float radius, float intensity = 1f)
    {
        if (_field == null) return;
        EditSphere(worldPos, radius, Mathf.Abs(intensity));
        MarchAllCubes();
        BuildMesh();
    }

    /// Add material (raise field toward 1) inside a sphere.
    public void FillSphere(Vector3 worldPos, float radius, float intensity = 1f)
    {
        if (_field == null) return;
        EditSphere(worldPos, radius, -Mathf.Abs(intensity));
        MarchAllCubes();
        BuildMesh();
    }

    private void EditSphere(Vector3 worldPos, float radius, float deltaSign)
    {
        Vector3 local = transform.InverseTransformPoint(worldPos);
        float invRes = 1f / Mathf.Max(0.0001f, resolution);
        Vector3 centerVox = local * invRes;
        float rVox = radius * invRes;
        float rVox2 = rVox * rVox;

        int minX = Mathf.Max(0, Mathf.FloorToInt(centerVox.x - rVox));
        int maxX = Mathf.Min(width,  Mathf.CeilToInt (centerVox.x + rVox));
        int minY = Mathf.Max(0, Mathf.FloorToInt(centerVox.y - rVox));
        int maxY = Mathf.Min(height, Mathf.CeilToInt (centerVox.y + rVox));
        int minZ = Mathf.Max(0, Mathf.FloorToInt(centerVox.z - rVox));
        int maxZ = Mathf.Min(width,  Mathf.CeilToInt (centerVox.z + rVox));

        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        for (int z = minZ; z <= maxZ; z++)
        {
            float dx = x - centerVox.x;
            float dy = y - centerVox.y;
            float dz = z - centerVox.z;
            float d2 = dx*dx + dy*dy + dz*dz;
            if (d2 > rVox2) continue;

            float t = 1f - Mathf.Sqrt(d2) / Mathf.Max(0.0001f, rVox); // 1 at center → 0 at edge
            _field[x, y, z] = Mathf.Clamp01(_field[x, y, z] + deltaSign * t);
        }
    }

    // ---------- Noise helpers ----------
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
            sum  += p * amp;
            norm += amp;
            amp  *= g;
            freq *= lac;
        }
        return sum / (norm + 1e-6f) * 0.5f + 0.5f;
    }

    // ---------- Wireframe ----------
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

    private void OnRenderObject()
    {
        if (!showWireframe || _wireMat == null || _verts.Count == 0) return;

        _wireMat.SetPass(0);
        GL.PushMatrix();
        GL.MultMatrix(transform.localToWorldMatrix);
        GL.Begin(GL.LINES);
        GL.Color(wireColor);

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

    // ---------- Gizmos ----------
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
