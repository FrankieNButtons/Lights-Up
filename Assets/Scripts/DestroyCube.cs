using System.Collections.Generic;
using UnityEngine;
using System.Collections;

[DisallowMultipleComponent]
public class DestroyCube : MonoBehaviour
{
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

    [Header("Debug")]
    public bool drawDebugRay = false;
    public Color wireColor = Color.white;

    static readonly int PID_BrushPosRadius = Shader.PropertyToID("_BrushPosRadius");
    static readonly int PID_BrushFalloff = Shader.PropertyToID("_BrushFalloff");

    MaterialPropertyBlock _mpb;
    Renderer _lastRenderer;

    float _timer = 0f;
    bool _holdingCarve = false;
    bool _holdingFill = false;
    bool _hasTarget = false;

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

    void LateUpdate()
    {
        if (!cam) return;

        bool carvePressed = Input.GetKey(carveKey);
        bool fillPressed = Input.GetKey(fillKey);
        bool carveDown = Input.GetKeyDown(carveKey);
        bool fillDown = Input.GetKeyDown(fillKey);
        bool carveUp = Input.GetKeyUp(carveKey);
        bool fillUp = Input.GetKeyUp(fillKey);

        if (carveUp || fillUp)
        {
            _timer = 0f;
            _hasTarget = false;
            _regionLocked = false;
            _lockMC = null;
        }

        Vector3 origin = cam.transform.position + cam.transform.forward * rayStartOffset;
        Vector3 dir = cam.transform.forward;
        if (drawDebugRay) Debug.DrawRay(origin, dir * maxDistance, Color.cyan);

        // --- Raycast ---
        if (!Physics.Raycast(origin, dir, out RaycastHit hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
        {
            ClearPreview();
            _hasTarget = false;
            return;
        }

        if (cam && hit.collider.transform.IsChildOf(cam.transform.root))
        {
            Vector3 secondOrigin = hit.point + dir * 0.05f;
            if (!Physics.Raycast(secondOrigin, dir, out hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
            {
                ClearPreview();
                _hasTarget = false;
                return;
            }
        }

        _hasTarget = true;
        var mc = hit.collider.GetComponentInParent<MarchingCubes>();
        if (!mc) return;

        // =========================
        // 🔒 REGION LOCK LOGIC
        // =========================
        if (carveDown)
        {
            _holdingCarve = true;
            _timer = 0f;

            // lock the current edit region
            _regionLocked = true;
            _lockPoint = hit.point;
            _lockHit = hit;
            _lockMC = mc;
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

        if (_hasTarget) _timer += Time.deltaTime;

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
                    _timer = 0f;
                }
                else if (_timer >= editInterval && _lockMC != null)
                {
                    _timer = 0f;

                    // 🔄 Refresh the hit and lock point before carving
                    if (Physics.Raycast(origin, dir, out RaycastHit newHit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
                    {
                        _lockHit = newHit;
                        _lockPoint = newHit.point;
                        _lockMC = newHit.collider.GetComponentInParent<MarchingCubes>();
                    }

                    _lockMC?.CarveSphere(_lockPoint, radius, intensity);
                }
            }
            else if (!_regionLocked)
            {
                // not locked yet → allow to rebind when user moves back in
                _regionLocked = true;
                _lockPoint = hit.point;
                _lockHit = hit;
                _lockMC = mc;
            }
        }

        if (carveUp)
        {
            _holdingCarve = false;
            _timer = 0f;
            _regionLocked = false;
            _lockMC = null;
        }

        // --- fill logic (unchanged) ---
        if (fillDown)
        {
            _holdingFill = true;
            _timer = 0f;
            if (!IsPlayerInsideFillSphere(hit.point, radius))
                mc.FillSphere(hit.point, radius, intensity);
            else
                StartCoroutine(FlashFailedFill(hit));
        }
        else if (_holdingFill && fillPressed && _hasTarget)
        {
            if (_timer >= editInterval)
            {
                _timer = 0f;
                if (!IsPlayerInsideFillSphere(hit.point, radius))
                    mc.FillSphere(hit.point, radius, intensity);
                else
                    StartCoroutine(FlashFailedFill(hit));
            }
        }
        if (fillUp)
        {
            _holdingFill = false;
            _timer = 0f;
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
    }

    void OnRenderObject()
    {
        if (_highlightTris.Count == 0) return;
        EnsureLineMaterial();
        _lineMat.SetPass(0);

        GL.PushMatrix();
        GL.Begin(GL.LINES);
        GL.Color(new Color(wireColor.r, wireColor.g, wireColor.b, 0.95f));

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
}
