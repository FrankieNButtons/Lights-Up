using UnityEngine;

/// Attach to the Player (or Main Camera).
/// Left click = destroy, Right click = build.
/// Also previews the exact surface area that will be affected by the next edit.
[DisallowMultipleComponent]
public class DestroyCube : MonoBehaviour
{
    [Header("Raycast")]
    public Camera cam;                    // assign Main Camera
    public LayerMask terrainMask;         // include your MarchingCubes layer (e.g., Ground)
    [Tooltip("Maximum distance for the raycast (how far player can edit).")]
    public float maxDistance = 15f;        // 👈 new param

    [Header("Brush")]
    public float radius = 1.5f;           // world units
    [Range(0f, 1f)] public float intensity = 0.6f; // strength per frame
    [Range(0f, 1f)] public float falloff = 0.25f;  // visual softness only
    public bool continuous = true;

    [Header("Keys")]
    public KeyCode carveKey = KeyCode.Mouse0;
    public KeyCode fillKey  = KeyCode.Mouse1;

    // Property IDs (match shader)
    static readonly int PID_BrushPosRadius = Shader.PropertyToID("_BrushPosRadius");
    static readonly int PID_BrushFalloff   = Shader.PropertyToID("_BrushFalloff");

    MaterialPropertyBlock _mpb;
    Renderer _lastRenderer;

    void Reset()
    {
        if (!cam && Camera.main) cam = Camera.main;
        if (terrainMask.value == 0) terrainMask = ~0;
    }

    void LateUpdate()
    {
        if (!cam) return;

        bool doCarve = Input.GetKeyDown(carveKey) || (continuous && Input.GetKey(carveKey));
        bool doFill  = Input.GetKeyDown(fillKey)  || (continuous && Input.GetKey(fillKey));

        // 👇 use maxDistance instead of fixed 1000f
        if (Physics.Raycast(cam.transform.position, cam.transform.forward,
                            out RaycastHit hit, maxDistance, terrainMask, QueryTriggerInteraction.Ignore))
        {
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

            if (doCarve || doFill)
            {
                var mc = hit.collider.GetComponentInParent<MarchingCubes>();
                if (mc != null)
                {
                    if (doCarve) mc.CarveSphere(hit.point, radius, intensity);
                    else         mc.FillSphere(hit.point, radius, intensity);
                }
            }
        }
        else
        {
            if (_lastRenderer) ClearPreview(_lastRenderer);
            _lastRenderer = null;
        }
    }

    void ClearPreview(Renderer rend)
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _mpb.Clear();
        _mpb.SetVector(PID_BrushPosRadius, new Vector4(0, 0, 0, -1));
        rend.SetPropertyBlock(_mpb);
    }
}
