using UnityEngine;

/// <summary>
/// Builds a barrier around the MarchingCubes.
/// SAFE MODE: If shader is missing in build, wall becomes invisible (Physics only).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MarchingCubes))]
public class EdgeOfWorldWall : MonoBehaviour
{
    [Header("Wall Dimensions")]
    [SerializeField] private float wallOffset = 0.5f;
    [SerializeField] private float wallHeightPadding = 10f; // Made taller to be safe
    [SerializeField] private float cornerOverlap = 1f;

    [Header("Visuals")]
    [Tooltip("Drag a Transparent URP Material here if you want to see the wall. Leave empty for invisible physics wall.")]
    [SerializeField] private Material wallMaterial;
    
    [Tooltip("If true, the wall is invisible but stops the player.")]
    [SerializeField] private bool invisibleWall = false;

    [Header("UV Settings (Only if Material assigned)")]
    [SerializeField] private Vector2 uvTiling = new Vector2(0.1f, 0.1f); // Wide stripes default

    private MarchingCubes _mc;
    private GameObject[] _walls;
    private MeshRenderer[] _renderers;
    private Material _runtimeMaterial;

    private int _lastWidth;
    private int _lastHeight;
    private float _lastResolution;

    private static readonly string[] WallNames = { "EdgeWall_North", "EdgeWall_South", "EdgeWall_East", "EdgeWall_West" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureEdgeWallsRuntime()
    {
#if UNITY_2023_1_OR_NEWER
        var marchingCubes = Object.FindObjectsByType<MarchingCubes>(FindObjectsSortMode.None);
#else
        var marchingCubes = Object.FindObjectsOfType<MarchingCubes>();
#endif
        if (marchingCubes == null) return;

        for (int i = 0; i < marchingCubes.Length; i++)
        {
            if (marchingCubes[i] == null) continue;
            if (marchingCubes[i].GetComponent<EdgeOfWorldWall>() == null)
                marchingCubes[i].gameObject.AddComponent<EdgeOfWorldWall>();
        }
    }

    private void OnEnable()
    {
        _mc = GetComponent<MarchingCubes>();
        BuildWalls();
    }

    private void OnDisable()
    {
        if (_runtimeMaterial != null)
        {
            if (Application.isPlaying) Destroy(_runtimeMaterial);
            else DestroyImmediate(_runtimeMaterial);
            _runtimeMaterial = null;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        BuildWalls();
    }
#endif

    private void Update()
    {
        if (_mc == null) _mc = GetComponent<MarchingCubes>();
        if (NeedsRebuild())
        {
            BuildWalls();
        }
    }

    private bool NeedsRebuild()
    {
        if (_mc == null) return false;
        return _lastWidth != _mc.Width || _lastHeight != _mc.Height || !Mathf.Approximately(_lastResolution, _mc.Resolution);
    }

    private void BuildWalls()
    {
        if (_mc == null) return;

        _lastWidth = _mc.Width;
        _lastHeight = _mc.Height;
        _lastResolution = _mc.Resolution;

        EnsureWalls();
        UpdateMaterialState();

        float sizeX = _mc.Width * _mc.Resolution;
        float sizeZ = _mc.Width * _mc.Resolution;
        float height = _mc.Height * _mc.Resolution + wallHeightPadding;

        float halfX = sizeX * 0.5f;
        float halfZ = sizeZ * 0.5f;
        float halfH = height * 0.5f;

        float widthX = sizeX + cornerOverlap * 2f;
        float widthZ = sizeZ + cornerOverlap * 2f;

        ConfigureWall(0, new Vector3(halfX, halfH, sizeZ + wallOffset), widthX, height, Vector3.back);
        ConfigureWall(1, new Vector3(halfX, halfH, -wallOffset), widthX, height, Vector3.forward);
        ConfigureWall(2, new Vector3(sizeX + wallOffset, halfH, halfZ), widthZ, height, Vector3.left);
        ConfigureWall(3, new Vector3(-wallOffset, halfH, halfZ), widthZ, height, Vector3.right);
    }

    private void EnsureWalls()
    {
        if (_walls == null || _walls.Length != 4)
        {
            _walls = new GameObject[4];
            _renderers = new MeshRenderer[4];
        }

        for (int i = 0; i < 4; i++)
        {
            if (_walls[i] == null)
            {
                var existing = transform.Find(WallNames[i]);
                if (existing != null)
                {
                    _walls[i] = existing.gameObject;
                    _renderers[i] = existing.GetComponent<MeshRenderer>();
                }
            }

            if (_walls[i] != null) continue;

            var go = new GameObject(WallNames[i]);
            go.transform.SetParent(transform, false);
            
            // Allow saving in build, hide in editor hierarchy to keep clean
            go.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;

            go.AddComponent<MeshFilter>();
            _renderers[i] = go.AddComponent<MeshRenderer>();
            go.AddComponent<MeshCollider>(); // Physics Collider
            
            _walls[i] = go;
        }
    }

    private void UpdateMaterialState()
    {
        // 1. If Invisible is checked, disable renderers
        if (invisibleWall)
        {
            SetRenderersEnabled(false);
            return;
        }

        // 2. If user provided a material, use it
        if (wallMaterial != null)
        {
            SetRenderersEnabled(true);
            AssignMaterial(wallMaterial);
            return;
        }

        // 3. Fallback: Try to generate a simple colored material
        // If the shader is missing in build, we catch it and hide the wall.
        if (_runtimeMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            
            if (shader != null)
            {
                _runtimeMaterial = new Material(shader);
                _runtimeMaterial.color = new Color(0, 1, 1, 0.3f); // Cyan transparent
                
                // URP Transparency Setup via Code
                _runtimeMaterial.SetFloat("_Surface", 1); // Transparent
                _runtimeMaterial.SetFloat("_Blend", 0);
                _runtimeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _runtimeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _runtimeMaterial.SetInt("_ZWrite", 0);
                _runtimeMaterial.renderQueue = 3000;
            }
        }

        // If we have a runtime material, show it. If not (shader missing), hide it.
        if (_runtimeMaterial != null)
        {
            SetRenderersEnabled(true);
            AssignMaterial(_runtimeMaterial);
        }
        else
        {
            // Shader missing in build -> Make invisible wall (Collider still works)
            SetRenderersEnabled(false);
        }
    }

    private void SetRenderersEnabled(bool state)
    {
        if (_renderers == null) return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null) _renderers[i].enabled = state;
        }
    }

    private void AssignMaterial(Material mat)
    {
        if (_renderers == null) return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null) _renderers[i].sharedMaterial = mat;
        }
    }

    private void ConfigureWall(int index, Vector3 localCenter, float width, float height, Vector3 facing)
    {
        var wall = _walls[index];
        if (wall == null) return;

        wall.transform.localPosition = localCenter;
        wall.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);

        float halfW = width * 0.5f;
        float halfH = height * 0.5f;

        Vector3 p0 = new Vector3(-halfW, -halfH, 0f);
        Vector3 p1 = new Vector3(halfW, -halfH, 0f);
        Vector3 p2 = new Vector3(-halfW, halfH, 0f);
        Vector3 p3 = new Vector3(halfW, halfH, 0f);

        var mesh = new Mesh { name = "EdgeWallMesh" };
        mesh.SetVertices(new[] { p0, p1, p2, p3 });
        mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1, 1, 2, 0, 1, 3, 2 }, 0);

        // Calculate UVs based on world size and Tiling setting
        float uScale = Mathf.Max(0.0001f, uvTiling.x) * width;
        float vScale = Mathf.Max(0.0001f, uvTiling.y) * height;

        mesh.SetUVs(0, new[]
        {
            new Vector2(0f, 0f),
            new Vector2(uScale, 0f),
            new Vector2(0f, vScale),
            new Vector2(uScale, vScale)
        });
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var mf = wall.GetComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        var mc = wall.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = mesh;
    }
}