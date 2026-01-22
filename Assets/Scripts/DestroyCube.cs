using System.Collections.Generic;
using UnityEngine;
using System.Collections;
using TMPro;

[DisallowMultipleComponent]
public class DestroyCube : MonoBehaviour
{
    public enum PickaxeTier
    {
        Wood,
        Stone,
        Iron,
        Gold,
        Diamond
    }

    [System.Serializable]
    public class PickaxeConfig
    {
        public string name;
        public PickaxeTier tier;
        [Tooltip("Seconds per break.")]
        public float breakSeconds = 1f;
        public float radius = 2f;
        public List<GenerateOres.OreType> canMine = new();
    }

    [Header("Raycast")]
    public Camera cam;
    public LayerMask terrainMask;
    public float maxDistance = 10f;
    public float rayStartOffset = 0.2f;

    [Header("Brush")]
    public float radius = 1.5f;
    [Range(0f, 1f)] public float intensity = 0.6f;
    [Range(0f, 1f)] public float falloff = 0.25f;

    [Header("Keys & Timing")]
    public KeyCode carveKey = KeyCode.Mouse0;
    public KeyCode fillKey = KeyCode.Mouse1;
    [Tooltip("Seconds between edits when holding the button.")]
    public float editInterval = 1.0f;

    [Header("Pickaxe")]
    public PickaxeTier currentPickaxe = PickaxeTier.Wood;
    public List<PickaxeConfig> pickaxeConfigs = new List<PickaxeConfig>()
    {
        new PickaxeConfig { name = "Wood Pick", tier = PickaxeTier.Wood, breakSeconds = 5f, radius = 0.5f, canMine = new() { GenerateOres.OreType.Coal } },
        new PickaxeConfig { name = "Stone Pick", tier = PickaxeTier.Stone, breakSeconds = 4f, radius = 1f, canMine = new() { GenerateOres.OreType.Coal, GenerateOres.OreType.Bronze, GenerateOres.OreType.Iron } },
        new PickaxeConfig { name = "Iron Pick", tier = PickaxeTier.Iron, breakSeconds = 3f, radius = 3f, canMine = new() { GenerateOres.OreType.Coal, GenerateOres.OreType.Bronze, GenerateOres.OreType.Iron, GenerateOres.OreType.Gold, GenerateOres.OreType.Diamond } },
        new PickaxeConfig { name = "Gold Pick", tier = PickaxeTier.Gold, breakSeconds = 2f, radius = 2f, canMine = new() { GenerateOres.OreType.Coal, GenerateOres.OreType.Iron } },
        new PickaxeConfig { name = "Diamond Pick", tier = PickaxeTier.Diamond, breakSeconds = 1f, radius = 3.5f, canMine = new() { GenerateOres.OreType.Coal, GenerateOres.OreType.Bronze, GenerateOres.OreType.Iron, GenerateOres.OreType.Gold, GenerateOres.OreType.Diamond } }
    };

    [Header("Ore Integration")]
    public GenerateOres oreSystem;
    public bool blockIfOreTooHard = true;
    public bool colorWireByOre = true;
    public Color cannotMineFlashColor = Color.red;
    public string cannotBreakText = "Unable to break";
    public Color cannotBreakTextColor = Color.red;
    public float cannotBreakTextDuration = 1.0f;
    public float cannotBreakTextFloat = 0.8f;
    public float cannotBreakTextSize = 0.35f;
    public float cannotBreakTextCooldown = 0.35f;
    public Vector3 cannotBreakTextOffset = new Vector3(0f, 0.5f, 0f);

    [Header("Debug")]
    public bool drawDebugRay = false;
    public Color wireColor = Color.white;

    [Header("Audio")]
    public AudioSource miningSource;
    public AudioClip miningClip;
    public float miningInterval = 1f;

    static readonly int PID_BrushPosRadius = Shader.PropertyToID("_BrushPosRadius");
    static readonly int PID_BrushFalloff = Shader.PropertyToID("_BrushFalloff");

    MaterialPropertyBlock _mpb;
    Renderer _lastRenderer;
    Color _runtimeWireColor;
    PickaxeConfig _activePick;
    float _lastCannotBreakTime = -999f;

    float _fillTimer = 0f;
    float _carveProgress = 0f;
    float _carveCycleDuration = 1f;
    bool _carveCycleActive = false;
    bool _carveBlocked = false;
    bool _holdingCarve = false;
    bool _holdingFill = false;
    bool _hasTarget = false;
    float _miningTimer = 0f;

    // --- Sticky region lock ---
    bool _regionLocked = false;
    Vector3 _lockPoint;
    MarchingCubes _lockMC;
    RaycastHit _lockHit; // store hit data for frozen highlight

    // highlight mesh
    List<Vector3[]> _highlightTris = new();
    Material _lineMat;
    MeshCollider _cachedCollider;
    Mesh _cachedMesh;
    Vector3[] _cachedVerts;
    int[] _cachedTris;

    List<Vector3[]> _flashTris = new();
    Color _flashColor = Color.red;
    bool _isFlashing = false;

    void Reset()
    {
        if (!cam && Camera.main) cam = Camera.main;
        if (terrainMask.value == 0)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            terrainMask = groundLayer >= 0 ? 1 << groundLayer : ~0;
        }
    }

    void Awake()
    {
        EnsurePickaxeConfigs();
        ApplyPickaxeConfig();
        _runtimeWireColor = wireColor;

        if (miningSource == null)
            miningSource = gameObject.AddComponent<AudioSource>();
        miningSource.playOnAwake = false;
        miningSource.spatialBlend = 0f;
        miningSource.volume = 1f;
    }

    void OnValidate()
    {
        EnsurePickaxeConfigs();
        ApplyPickaxeConfig();
    }

    void LateUpdate()
    {
        if (!cam) return;

        bool carvePressed = Input.GetKey(carveKey);
        bool fillPressed = Input.GetKey(fillKey);
        bool carveDown = Input.GetKeyDown(carveKey);
        bool fillDown = Input.GetKeyDown(fillKey);
        bool carveUp = Input.GetKeyUp(carveKey);
        bool fillUp = Input.GetKeyUp(fillKey);

        if (carveUp)
        {
            _holdingCarve = false;
            _carveBlocked = false;
            ResetCarveCycle();
            _regionLocked = false;
            _lockMC = null;
        }

        if (fillUp)
        {
            _holdingFill = false;
            _fillTimer = 0f;
        }

        Vector3 origin = cam.transform.position + cam.transform.forward * rayStartOffset;
        Vector3 dir = cam.transform.forward;
        if (drawDebugRay) Debug.DrawRay(origin, dir * maxDistance, Color.cyan);

        // --- Raycast ---
        if (!Physics.Raycast(origin, dir, out RaycastHit hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
        {
            ClearPreview();
            _hasTarget = false;
            _carveBlocked = false;
            ResetCarveCycle();
            return;
        }

        if (cam && hit.collider.transform.IsChildOf(cam.transform.root))
        {
            Vector3 secondOrigin = hit.point + dir * 0.05f;
            if (!Physics.Raycast(secondOrigin, dir, out hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
            {
                ClearPreview();
                _hasTarget = false;
                _carveBlocked = false;
                ResetCarveCycle();
                return;
            }
        }

        _hasTarget = true;
        var mc = hit.collider.GetComponentInParent<MarchingCubes>();
        if (!mc) return;
        if (oreSystem == null)
            oreSystem = mc.GetComponentInChildren<GenerateOres>();

        // =========================
        // 🔒 REGION LOCK LOGIC
        // =========================
        if (carveDown)
        {
            _holdingCarve = true;
            _carveBlocked = false;
            ResetCarveCycle();

            // lock the current edit region
            _regionLocked = true;
            _lockPoint = hit.point;
            _lockHit = hit;
            _lockMC = mc;

            if (!CanCarveAt(_lockPoint, out var blockedOre))
            {
                _carveBlocked = true;
                StartCoroutine(FlashFailedCarve(_lockHit));
                ShowCannotBreakText(_lockPoint, blockedOre);
            }
            else
            {
                StartCarveCycle(true);
            }
        }

        if (_regionLocked)
        {
            // maintain highlight at the locked region
            UpdateHighlightRegion(_lockHit);
        }
        else
        {
            // normal preview highlight follows ray
            UpdateHighlightRegion(hit);
        }

        // --- carve loop ---
        if (_holdingCarve && carvePressed)
        {
            if (_regionLocked)
            {
                // if ray moved far from locked region, unlock & reset
                if (Vector3.Distance(hit.point, _lockPoint) > radius * 1.3f)
                {
                    _regionLocked = false;
                    _lockMC = null;
                    _carveBlocked = false;
                    ResetCarveCycle();
                }
                else
                {
                    if (_carveBlocked)
                    {
                        if (CanCarveAt(_lockPoint, out var blockedOre))
                        {
                            _carveBlocked = false;
                            StartCarveCycle(true);
                        }
                        else if (Time.time - _lastCannotBreakTime >= cannotBreakTextCooldown)
                        {
                            StartCoroutine(FlashFailedCarve(_lockHit));
                            ShowCannotBreakText(_lockPoint, blockedOre);
                        }
                    }

                    if (!_carveBlocked)
                    {
                        AdvanceCarveCycle(Time.deltaTime);
                        if (_carveProgress >= 1f && _lockMC != null)
                        {
                            // 🔄 Refresh the hit and lock point before carving
                            if (Physics.Raycast(origin, dir, out RaycastHit newHit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
                            {
                                _lockHit = newHit;
                                _lockPoint = newHit.point;
                                _lockMC = newHit.collider.GetComponentInParent<MarchingCubes>();
                            }

                            if (CanCarveAt(_lockPoint, out var blockedOre))
                                _lockMC?.CarveSphere(_lockPoint, radius, intensity);
                            else
                            {
                                _carveBlocked = true;
                                ResetCarveCycle();
                                StartCoroutine(FlashFailedCarve(_lockHit));
                                ShowCannotBreakText(_lockPoint, blockedOre);
                            }

                            if (!_carveBlocked && carvePressed)
                                StartCarveCycle(true);
                        }
                    }
                }
            }
            else if (!_regionLocked)
            {
                // not locked yet → allow to rebind when user moves back in
                _regionLocked = true;
                _lockPoint = hit.point;
                _lockHit = hit;
                _lockMC = mc;
                _carveBlocked = false;

                if (!CanCarveAt(_lockPoint, out var blockedOre))
                {
                    _carveBlocked = true;
                    ResetCarveCycle();
                    StartCoroutine(FlashFailedCarve(_lockHit));
                    ShowCannotBreakText(_lockPoint, blockedOre);
                }
                else
                {
                    StartCarveCycle(true);
                }
            }
        }

        // --- fill logic (unchanged) ---
        if (fillDown)
        {
            _holdingFill = true;
            _fillTimer = 0f;
            if (!IsPlayerInsideFillSphere(hit.point, radius))
                mc.FillSphere(hit.point, radius, intensity);
            else
                StartCoroutine(FlashFailedFill(hit));
        }
        else if (_holdingFill && fillPressed && _hasTarget)
        {
            _fillTimer += Time.deltaTime;
            if (_fillTimer >= editInterval)
            {
                _fillTimer = 0f;
                if (!IsPlayerInsideFillSphere(hit.point, radius))
                    mc.FillSphere(hit.point, radius, intensity);
                else
                    StartCoroutine(FlashFailedFill(hit));
            }
        }

        UpdateMiningAudio(carvePressed);
    }

    private void UpdateMiningAudio(bool carvePressed)
    {
        if (miningClip == null || miningSource == null)
        {
            _miningTimer = 0f;
            return;
        }

        bool shouldPlay = carvePressed && _hasTarget;
        if (!shouldPlay)
        {
            _miningTimer = 0f;
            return;
        }

        _miningTimer += Time.deltaTime;
        if (_miningTimer >= miningInterval)
        {
            _miningTimer = 0f;
            miningSource.PlayOneShot(miningClip);
        }
    }

    // --- Region Highlighting ---
    void UpdateHighlightRegion(RaycastHit hit)
    {
        MeshCollider mc = hit.collider as MeshCollider;
        if (!mc || mc.sharedMesh == null)
        {
            _highlightTris.Clear();
            return;
        }

        if (_cachedMesh != mc.sharedMesh)
        {
            _cachedCollider = mc;
            _cachedMesh = mc.sharedMesh;
            _cachedVerts = _cachedMesh.vertices;
            _cachedTris = _cachedMesh.triangles;
        }

        _highlightTris.Clear();

        Vector3 centerLocal = mc.transform.InverseTransformPoint(hit.point);
        var marching = mc.GetComponentInParent<MarchingCubes>();
        if (!marching) return;

        float worldToLocal = 1f / mc.transform.lossyScale.x;
        float localRadius = radius * worldToLocal;
        float r2 = localRadius * localRadius;

        for (int i = 0; i < _cachedTris.Length; i += 3)
        {
            Vector3 a = _cachedVerts[_cachedTris[i]];
            Vector3 b = _cachedVerts[_cachedTris[i + 1]];
            Vector3 c = _cachedVerts[_cachedTris[i + 2]];

            float da = (a - centerLocal).sqrMagnitude;
            float db = (b - centerLocal).sqrMagnitude;
            float dc = (c - centerLocal).sqrMagnitude;

            if (da < r2 || db < r2 || dc < r2)
            {
                _highlightTris.Add(new Vector3[]
                {
                    mc.transform.TransformPoint(a),
                    mc.transform.TransformPoint(b),
                    mc.transform.TransformPoint(c)
                });
            }
        }

        UpdateWireColor(hit.point);
    }

    void OnRenderObject()
    {
        if (_highlightTris.Count == 0) return;
        EnsureLineMaterial();
        _lineMat.SetPass(0);

        int fillCount = Mathf.Clamp(Mathf.FloorToInt(_highlightTris.Count * _carveProgress), 0, _highlightTris.Count);
        if (fillCount > 0)
        {
            GL.PushMatrix();
            GL.Begin(GL.TRIANGLES);
            GL.Color(new Color(1f, 1f, 1f, 0.5f));
            for (int i = 0; i < fillCount; i++)
            {
                var tri = _highlightTris[i];
                GL.Vertex(tri[0]);
                GL.Vertex(tri[1]);
                GL.Vertex(tri[2]);
            }
            GL.End();
            GL.PopMatrix();
        }

        GL.PushMatrix();
        GL.Begin(GL.LINES);
        Color c = _runtimeWireColor;
        GL.Color(new Color(c.r, c.g, c.b, 0.95f));

        foreach (var tri in _highlightTris)
        {
            GL.Vertex(tri[0]); GL.Vertex(tri[1]);
            GL.Vertex(tri[1]); GL.Vertex(tri[2]);
            GL.Vertex(tri[2]); GL.Vertex(tri[0]);
        }

        GL.End();
        GL.PopMatrix();

        if (_isFlashing && _flashTris.Count > 0)
        {
            EnsureLineMaterial();
            _lineMat.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            GL.Color(_flashColor);
            foreach (var tri in _flashTris)
            {
                GL.Vertex(tri[0]); GL.Vertex(tri[1]);
                GL.Vertex(tri[1]); GL.Vertex(tri[2]);
                GL.Vertex(tri[2]); GL.Vertex(tri[0]);
            }
            GL.End();
            GL.PopMatrix();
        }
    }

    void EnsureLineMaterial()
    {
        if (_lineMat != null) return;
        var shader = Shader.Find("Hidden/Internal-Colored");
        _lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        _lineMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _lineMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _lineMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        _lineMat.SetInt("_ZWrite", 0);
        _lineMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
    }

    bool IsPlayerInsideFillSphere(Vector3 center, float radius)
    {
        var playerRoot = transform.root;
        var cc = playerRoot.GetComponent<CharacterController>();
        if (!cc) return false;
        Vector3 c = cc.bounds.center;
        float dist = Vector3.Distance(center, c);
        return dist < (radius + cc.radius * 0.8f);
    }

    void ClearPreview()
    {
        _highlightTris.Clear();
    }

    IEnumerator FlashFailedFill(RaycastHit hit)
    {
        _isFlashing = true;
        _flashTris.Clear();

        MeshCollider mc = hit.collider as MeshCollider;
        if (!mc || mc.sharedMesh == null)
        {
            _isFlashing = false;
            yield break;
        }

        Mesh mesh = mc.sharedMesh;
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        Vector3 centerLocal = mc.transform.InverseTransformPoint(hit.point);
        float worldToLocal = 1f / mc.transform.lossyScale.x;
        float localRadius = radius * worldToLocal;
        float r2 = localRadius * localRadius;

        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = verts[tris[i]];
            Vector3 b = verts[tris[i + 1]];
            Vector3 c = verts[tris[i + 2]];
            if ((a - centerLocal).sqrMagnitude < r2 ||
                (b - centerLocal).sqrMagnitude < r2 ||
                (c - centerLocal).sqrMagnitude < r2)
            {
                _flashTris.Add(new Vector3[]
                {
                    mc.transform.TransformPoint(a),
                    mc.transform.TransformPoint(b),
                    mc.transform.TransformPoint(c)
                });
            }
        }

        for (int i = 0; i < 2; i++)
        {
            _flashColor = Color.red;
            yield return new WaitForSeconds(0.15f);
            _flashColor = new Color(0, 0, 0, 0);
            yield return new WaitForSeconds(0.15f);
        }

        _flashTris.Clear();
        _isFlashing = false;
    }

    IEnumerator FlashFailedCarve(RaycastHit hit)
    {
        _isFlashing = true;
        _flashTris.Clear();

        MeshCollider mc = hit.collider as MeshCollider;
        if (!mc || mc.sharedMesh == null)
        {
            _isFlashing = false;
            yield break;
        }

        Mesh mesh = mc.sharedMesh;
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        Vector3 centerLocal = mc.transform.InverseTransformPoint(hit.point);
        float worldToLocal = 1f / mc.transform.lossyScale.x;
        float localRadius = radius * worldToLocal;
        float r2 = localRadius * localRadius;

        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = verts[tris[i]];
            Vector3 b = verts[tris[i + 1]];
            Vector3 c = verts[tris[i + 2]];
            if ((a - centerLocal).sqrMagnitude < r2 ||
                (b - centerLocal).sqrMagnitude < r2 ||
                (c - centerLocal).sqrMagnitude < r2)
            {
                _flashTris.Add(new Vector3[]
                {
                    mc.transform.TransformPoint(a),
                    mc.transform.TransformPoint(b),
                    mc.transform.TransformPoint(c)
                });
            }
        }

        for (int i = 0; i < 2; i++)
        {
            _flashColor = cannotMineFlashColor;
            yield return new WaitForSeconds(0.15f);
            _flashColor = new Color(0, 0, 0, 0);
            yield return new WaitForSeconds(0.15f);
        }

        _flashTris.Clear();
        _isFlashing = false;
    }

    private void ShowCannotBreakText(Vector3 worldPos, GenerateOres.OreType oreType)
    {
        if (Time.time - _lastCannotBreakTime < cannotBreakTextCooldown) return;
        _lastCannotBreakTime = Time.time;

        GameObject go = new GameObject("CannotBreakText");
        go.transform.position = worldPos + cannotBreakTextOffset;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = BuildCannotBreakText(oreType);
        tmp.color = cannotBreakTextColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 3f;
        tmp.sortingOrder = 100;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        go.transform.localScale = Vector3.one * cannotBreakTextSize;
        StartCoroutine(FloatAndFadeText(go.transform, tmp));
    }

    private IEnumerator FloatAndFadeText(Transform t, TextMeshPro tmp)
    {
        if (tmp == null) yield break;
        float timer = 0f;
        Vector3 start = t.position;
        Color c = tmp.color;

        while (timer < cannotBreakTextDuration)
        {
            if (t == null || tmp == null) yield break;
            timer += Time.deltaTime;
            float t01 = Mathf.Clamp01(timer / cannotBreakTextDuration);
            t.position = start + Vector3.up * (cannotBreakTextFloat * t01);
            c.a = Mathf.Lerp(1f, 0f, t01);
            tmp.color = c;
            if (cam) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);
            yield return null;
        }

        if (t) Destroy(t.gameObject);
    }

    private void EnsurePickaxeConfigs()
    {
        if (pickaxeConfigs == null || pickaxeConfigs.Count == 0)
            pickaxeConfigs = new List<PickaxeConfig>();
    }

    private void ApplyPickaxeConfig()
    {
        _activePick = GetPickaxeConfig(currentPickaxe);
        if (_activePick == null) return;
        radius = _activePick.radius;
        editInterval = _activePick.breakSeconds;
        _carveCycleDuration = Mathf.Max(0.01f, _activePick.breakSeconds + 1f);
    }

    private PickaxeConfig GetPickaxeConfig(PickaxeTier tier)
    {
        if (pickaxeConfigs == null) return null;
        for (int i = 0; i < pickaxeConfigs.Count; i++)
        {
            if (pickaxeConfigs[i] != null && pickaxeConfigs[i].tier == tier)
                return pickaxeConfigs[i];
        }
        return null;
    }

    private bool CanMineOre(GenerateOres.OreType oreType)
    {
        if (_activePick == null) return false;
        return _activePick.canMine != null && _activePick.canMine.Contains(oreType);
    }

    private bool CanCarveAt(Vector3 worldPos, out GenerateOres.OreType blockedOre)
    {
        blockedOre = GenerateOres.OreType.None;
        if (!blockIfOreTooHard || oreSystem == null) return true;
        if (oreSystem.TryGetOreInSphere(worldPos, radius, (t) => !CanMineOre(t), out blockedOre))
            return false;
        return true;
    }

    private void UpdateWireColor(Vector3 worldPos)
    {
        if (!colorWireByOre || oreSystem == null)
        {
            _runtimeWireColor = wireColor;
            return;
        }

        if (oreSystem.TryGetHighestValueOreInSphere(worldPos, radius, out var ore) &&
            oreSystem.TryGetOreColor(ore, out var color))
        {
            _runtimeWireColor = color;
            return;
        }

        _runtimeWireColor = wireColor;
    }

    private string BuildCannotBreakText(GenerateOres.OreType oreType)
    {
        if (oreType == GenerateOres.OreType.None) return cannotBreakText;

        PickaxeTier required = GetRequiredPickForOre(oreType);
        string oreName = oreType.ToString();
        string pickName = required.ToString();
        return $"{pickName} pick required to collect {oreName}";
    }

    private PickaxeTier GetRequiredPickForOre(GenerateOres.OreType oreType)
    {
        switch (oreType)
        {
            case GenerateOres.OreType.Coal:
                return PickaxeTier.Wood;
            case GenerateOres.OreType.Iron:
                return PickaxeTier.Stone;
            case GenerateOres.OreType.Bronze:
                return PickaxeTier.Stone;
            case GenerateOres.OreType.Gold:
            case GenerateOres.OreType.Diamond:
                return PickaxeTier.Iron;
            default:
                return PickaxeTier.Wood;
        }
    }

    private void StartCarveCycle(bool immediateFill)
    {
        _carveCycleActive = true;
        _carveProgress = 0f;
        if (immediateFill && _carveCycleDuration > 0f)
            _carveProgress = Mathf.Clamp01(1f / _carveCycleDuration);
    }

    private void ResetCarveCycle()
    {
        _carveCycleActive = false;
        _carveProgress = 0f;
    }

    private void AdvanceCarveCycle(float deltaTime)
    {
        if (!_carveCycleActive || _carveCycleDuration <= 0f)
            return;

        _carveProgress = Mathf.Clamp01(_carveProgress + (deltaTime / _carveCycleDuration));
    }

    public void SetPickaxeTier(PickaxeTier tier)
    {
        currentPickaxe = tier;
        ApplyPickaxeConfig();
    }
}
