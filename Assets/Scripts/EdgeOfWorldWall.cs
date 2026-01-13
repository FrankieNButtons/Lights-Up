using UnityEngine;

/// <summary>
/// Builds a looping hazard wall around the MarchingCubes bounds.
/// Apply this to the MarchingCubes object.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MarchingCubes))]
public class EdgeOfWorldWall : MonoBehaviour
{
    [Header("Wall Size")]
    [SerializeField] private float wallOffset = 0.5f;
    [SerializeField] private float wallHeightPadding = 2f;
    [SerializeField] private float cornerOverlap = 1f;

    [Header("Stripes")]
    [SerializeField] private Color stripeColorA = Color.black;
    [SerializeField] private Color stripeColorB = new Color(1f, 0.9f, 0.1f, 1f);
    [SerializeField, Range(2, 64)] private int stripesPerTexture = 2;
    [SerializeField, Range(32, 512)] private int textureSize = 1024;
    [SerializeField] private Vector2 uvTiling = new Vector2(2f, 1f);
    [SerializeField] private Vector2 scrollDirection = new Vector2(0.75f, 0.4f);
    [SerializeField] private float scrollSpeed = 0.2f;

    [Header("Rendering")]
    [SerializeField] private Material wallMaterial;
    [SerializeField] private bool addCollider = true;

    private MarchingCubes _mc;
    private GameObject[] _walls;
    private MeshRenderer[] _renderers;
    private Material _runtimeMaterial;
    private Texture2D _runtimeTexture;

    private int _lastWidth;
    private int _lastHeight;
    private float _lastResolution;

    private static readonly string[] WallNames = { "EdgeWall_North", "EdgeWall_South", "EdgeWall_East", "EdgeWall_West" };

    private void OnEnable()
    {
        _mc = GetComponent<MarchingCubes>();
        BuildWalls();
        UpdateScroll(true);
    }

    private void OnDisable()
    {
        if (_runtimeMaterial != null)
        {
            DestroyImmediate(_runtimeMaterial);
            _runtimeMaterial = null;
        }
        if (_runtimeTexture != null)
        {
            DestroyImmediate(_runtimeTexture);
            _runtimeTexture = null;
        }
    }

    private void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        BuildWalls();
        UpdateScroll(true);
    }

    private void Update()
    {
        if (_mc == null) _mc = GetComponent<MarchingCubes>();
        if (NeedsRebuild())
        {
            BuildWalls();
        }
        UpdateScroll(false);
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
        EnsureMaterial();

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
            if (_walls[i] != null) continue;
            var go = new GameObject(WallNames[i]);
            go.transform.SetParent(transform, false);
            go.hideFlags = HideFlags.DontSave;

            go.AddComponent<MeshFilter>();
            _renderers[i] = go.AddComponent<MeshRenderer>();
            if (addCollider)
            {
                go.AddComponent<MeshCollider>();
            }
            _walls[i] = go;
        }
    }

    private void EnsureMaterial()
    {
        if (wallMaterial != null)
        {
            AssignMaterial(wallMaterial);
            return;
        }

        if (_runtimeMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            _runtimeMaterial = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
            _runtimeMaterial.name = "EdgeWall_RuntimeMat";
            _runtimeMaterial.hideFlags = HideFlags.DontSave;
        }

        if (_runtimeTexture == null || _runtimeTexture.width != textureSize)
        {
            _runtimeTexture = BuildStripeTexture();
        }

        AssignMaterial(_runtimeMaterial);
        ApplyTexture(_runtimeMaterial, _runtimeTexture);
    }

    private void AssignMaterial(Material mat)
    {
        if (_renderers == null) return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].sharedMaterial = mat;
            }
        }
    }

    private void ApplyTexture(Material mat, Texture2D tex)
    {
        if (mat == null || tex == null) return;
        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", tex);
        else if (mat.HasProperty("_MainTex"))
            mat.SetTexture("_MainTex", tex);
    }

    private Texture2D BuildStripeTexture()
    {
        var tex = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.name = "EdgeWall_Stripes";
        tex.hideFlags = HideFlags.DontSave;

        int period = Mathf.Max(1, textureSize / Mathf.Max(1, stripesPerTexture));

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                int band = ((x + y) / period) % 2;
                tex.SetPixel(x, y, band == 0 ? stripeColorA : stripeColorB);
            }
        }
        tex.Apply();
        return tex;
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

        var mesh = new Mesh
        {
            name = "EdgeWallMesh"
        };
        mesh.SetVertices(new[] { p0, p1, p2, p3 });
        // Double-sided so visible from inside and outside.
        mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1, 1, 2, 0, 1, 3, 2 }, 0);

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

        if (addCollider)
        {
            var mc = wall.GetComponent<MeshCollider>();
            if (mc != null) mc.sharedMesh = mesh;
        }
    }

    private void UpdateScroll(bool force)
    {
        Material mat = wallMaterial != null ? wallMaterial : _runtimeMaterial;
        if (mat == null) return;

        float t = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        Vector2 offset = scrollDirection.normalized * (t * scrollSpeed);

        if (mat.HasProperty("_BaseMap"))
            mat.SetTextureOffset("_BaseMap", offset);
        else if (mat.HasProperty("_MainTex"))
            mat.SetTextureOffset("_MainTex", offset);
    }
}
