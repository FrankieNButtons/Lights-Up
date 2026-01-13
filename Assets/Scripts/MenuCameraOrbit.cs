using UnityEngine;

[RequireComponent(typeof(Camera))]
public class MenuCameraOrbit : MonoBehaviour
{
    public Transform target;
    public bool autoFit = true;
    [Min(0.1f)] public float orbitDuration = 15f;
    public float distance = 90f;
    public float height = 60f;
    public Vector3 targetOffset = Vector3.zero;
    public bool useUnscaledTime = true;

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 center = target.position + targetOffset;
        if (autoFit && TryGetTargetBounds(out var bounds))
        {
            center = bounds.center + targetOffset;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            distance = Mathf.Max(10f, radius * 1.6f);
            height = Mathf.Max(10f, radius * 0.8f + bounds.extents.y);
        }

        float t = useUnscaledTime ? Time.unscaledTime : Time.time;
        float angle = (t / orbitDuration) * 360f;
        Vector3 orbit = Quaternion.Euler(0f, angle, 0f) * new Vector3(distance, height, 0f);
        transform.position = center + orbit;
        transform.LookAt(center, Vector3.up);
    }

    private bool TryGetTargetBounds(out Bounds bounds)
    {
        var renderer = target.GetComponentInChildren<Renderer>();
        if (renderer != null)
        {
            bounds = renderer.bounds;
            return true;
        }

        bounds = new Bounds(target.position, Vector3.one);
        return false;
    }
}
