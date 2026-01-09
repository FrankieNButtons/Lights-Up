using UnityEngine;

/// <summary>
/// Teleports the player to a random cave entrance on play.
/// </summary>
public class CaveEntranceSpawner : MonoBehaviour
{
    public GenerateCaves caves;
    public Transform playerRoot;
    public float extraHeight = 0.5f;
    public bool randomYaw = true;
    public Vector2 yawRange = new Vector2(0f, 360f);

    private CharacterController _cc;

    private void Awake()
    {
        if (playerRoot == null) playerRoot = transform;
        if (caves == null) caves = FindFirstObjectByType<GenerateCaves>();
        _cc = playerRoot.GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        if (caves != null)
            caves.OnEntrancesGenerated += HandleEntrances;
    }

    private void OnDisable()
    {
        if (caves != null)
            caves.OnEntrancesGenerated -= HandleEntrances;
    }

    private void Start()
    {
        TrySpawnImmediate();
    }

    private void HandleEntrances(System.Collections.Generic.IReadOnlyList<Vector3> entrances)
    {
        SpawnFromEntrances(entrances);
    }

    private void TrySpawnImmediate()
    {
        if (caves == null) return;
        var entrances = caves.EntranceWorldPositions;
        if (entrances != null && entrances.Count > 0)
            SpawnFromEntrances(entrances);
    }

    private void SpawnFromEntrances(System.Collections.Generic.IReadOnlyList<Vector3> entrances)
    {
        if (entrances == null || entrances.Count == 0) return;

        int idx = Random.Range(0, entrances.Count);
        Vector3 pos = entrances[idx];
        pos.y += extraHeight;

        if (_cc != null) _cc.enabled = false;
        playerRoot.position = pos;
        if (randomYaw)
        {
            Vector3 euler = playerRoot.eulerAngles;
            euler.y = Random.Range(yawRange.x, yawRange.y);
            playerRoot.eulerAngles = euler;
        }
        if (_cc != null) _cc.enabled = true;
    }
}
