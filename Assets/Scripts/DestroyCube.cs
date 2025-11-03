using UnityEngine;

[DisallowMultipleComponent]
public class DestroyCube : MonoBehaviour
{
    [Header("Raycast")]
    public Camera cam;
    public LayerMask terrainMask;
    public float maxDistance = 20f;
    public float rayStartOffset = 0.2f;

    [Header("Brush")]
    public float radius = 1.5f;
    [Range(0f, 1f)] public float intensity = 0.6f;
    [Range(0f, 1f)] public float falloff = 0.25f;

    [Header("Keys & Timing")]
    public KeyCode carveKey = KeyCode.Mouse0;
    public KeyCode fillKey  = KeyCode.Mouse1;
    [Tooltip("Time (seconds) between discrete edits when key is held down.")]
    public float editInterval = 0.3f;

    [Header("Debug")]
    public bool drawDebugRay = false;

    static readonly int PID_BrushPosRadius = Shader.PropertyToID("_BrushPosRadius");
    static readonly int PID_BrushFalloff   = Shader.PropertyToID("_BrushFalloff");

    MaterialPropertyBlock _mpb;
    Renderer _lastRenderer;

    float _timer = 0f;
    bool _holdingCarve = false;
    bool _holdingFill = false;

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
        bool fillPressed  = Input.GetKey(fillKey);
        bool carveDown = Input.GetKeyDown(carveKey);
        bool fillDown  = Input.GetKeyDown(fillKey);
        bool carveUp   = Input.GetKeyUp(carveKey);
        bool fillUp    = Input.GetKeyUp(fillKey);

        // Reset timer when keys released
        if (carveUp || fillUp) _timer = 0f;

        // Ray setup
        Vector3 origin = cam.transform.position + cam.transform.forward * rayStartOffset;
        Vector3 dir = cam.transform.forward;
        if (drawDebugRay)
            Debug.DrawRay(origin, dir * maxDistance, Color.cyan);

        if (!Physics.Raycast(origin, dir, out RaycastHit hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
        {
            ClearLastPreviewIfAny();
            return;
        }

        // Skip hitting self
        if (cam && hit.collider.transform.IsChildOf(cam.transform.root))
        {
            Vector3 secondOrigin = hit.point + dir * 0.05f;
            if (!Physics.Raycast(secondOrigin, dir, out hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
            {
                ClearLastPreviewIfAny();
                return;
            }
        }

        // --- Brush preview ---
        var rend = hit.collider.GetComponent<Renderer>();
        if (rend)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            rend.GetPropertyBlock(_mpb);
            _mpb.SetVector(PID_BrushPosRadius, new Vector4(hit.point.x, hit.point.y, hit.point.z, radius));
            _mpb.SetFloat(PID_BrushFalloff, falloff);
            rend.SetPropertyBlock(_mpb);
            _lastRenderer = rend;
        }

        var mc = hit.collider.GetComponentInParent<MarchingCubes>();
        if (!mc) return;

        // ---- Timing logic ----
        _timer += Time.deltaTime;

        // 🧱 Carve logic
        if (carveDown) // click starts timer immediately
        {
            _holdingCarve = true;
            _timer = 0f;
        }
        if (_holdingCarve && carvePressed)
        {
            if (_timer >= editInterval)
            {
                _timer = 0f;
                mc.CarveSphere(hit.point, radius, intensity);
            }
        }
        if (carveUp)
        {
            _holdingCarve = false;
            _timer = 0f;
        }

        // 🧩 Fill logic
        if (fillDown)
        {
            _holdingFill = true;
            _timer = 0f;
            if (!IsPlayerInsideFillSphere(hit.point, radius))
            {
                mc.FillSphere(hit.point, radius, intensity);
            }
        }
        else if (_holdingFill && fillPressed)
        {
            if (_timer >= editInterval)
            {
                _timer = 0f;
                if (!IsPlayerInsideFillSphere(hit.point, radius))
                {
                    mc.FillSphere(hit.point, radius, intensity);
                }
            }
        }
        if (fillUp)
        {
            _holdingFill = false;
            _timer = 0f;
        }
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

    void ClearLastPreviewIfAny()
    {
        if (_lastRenderer)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.Clear();
            _mpb.SetVector(PID_BrushPosRadius, new Vector4(0, 0, 0, -1));
            _lastRenderer.SetPropertyBlock(_mpb);
            _lastRenderer = null;
        }
    }
}
