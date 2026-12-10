using UnityEngine;

public class LocalPlayerSpawner : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject sceneCamera;
    [SerializeField] private int playerIndex;

    private void Start()
    {
        if (playerPrefab == null)
        {
            Debug.LogWarning("LocalPlayerSpawner has no player prefab.");
            return;
        }

        Vector3 position = Vector3.zero;
        Quaternion rotation = Quaternion.identity;

        SpawnPoint point = SpawnPoint.GetForPlayer(playerIndex);
        if (point != null)
        {
            position = point.transform.position;
            rotation = Quaternion.Euler(0f, point.transform.eulerAngles.y, 0f);
        }

        GameObject player = Instantiate(playerPrefab, position, rotation);
        player.name = "Player_" + (playerIndex + 1);

        if (sceneCamera != null)
        {
            sceneCamera.SetActive(false);
        }
    }
}
