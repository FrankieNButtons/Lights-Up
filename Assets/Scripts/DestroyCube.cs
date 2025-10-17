using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Attach to the Player. Left-click to carve (destroy), right-click to fill.
/// It raycasts from the camera to the MarchingCubes mesh and edits the scalar field.
public class DestroyCube : MonoBehaviour
{
    [Header("Raycast")]
    public Camera cam;                         // assign your Main Camera
    public LayerMask terrainMask;              // include the Ground layer (your marching-cubes object)

    [Header("Edit Brush")]
    public float radius = 2.5f;                // world units
    [Tooltip("How strongly each click changes the field. 1 = strong, 0.2 = gentle")]
    public float intensity = 0.6f;             // [0..1], larger removes/adds faster
    [Tooltip("Hold to continuously edit each frame while the button is held.")]
    public bool continuous = true;

    [Header("Input")]
    public KeyCode carveKey = KeyCode.Mouse0;  // Left mouse = destroy
    public KeyCode fillKey  = KeyCode.Mouse1;  // Right mouse = add back

    void Reset()
    {
        if (cam == null && Camera.main != null) cam = Camera.main;
        if (terrainMask == 0) terrainMask = ~0; // everything; set in Inspector ideally
    }

    void Update()
    {
        if (cam == null) return;

        bool doCarve = Input.GetKeyDown(carveKey) || (continuous && Input.GetKey(carveKey));
        bool doFill  = Input.GetKeyDown(fillKey)  || (continuous && Input.GetKey(fillKey));

        if (!doCarve && !doFill) return;

        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 1000f, terrainMask, QueryTriggerInteraction.Ignore))
        {
            // Find the MarchingCubes that owns this collider
            var mc = hit.collider.GetComponentInParent<MarchingCubes>();
            if (mc == null) return;

            if (doCarve)
            {
                mc.CarveSphere(hit.point, radius, intensity);   // destroy/remove material
            }
            else if (doFill)
            {
                mc.FillSphere(hit.point, radius, intensity);     // add material back
            }
        }
    }
}
