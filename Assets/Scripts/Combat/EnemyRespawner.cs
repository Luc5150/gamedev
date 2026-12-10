using System.Collections;
using UnityEngine;

public class EnemyRespawner : MonoBehaviour
{
    private static EnemyRespawner instance;

    [SerializeField] private float safeDistance = 10f;
    [SerializeField] private float retryDelay = 1f;

    public static EnemyRespawner GetOrCreate()
    {
        if (instance == null)
        {
            instance = new GameObject("EnemyRespawner").AddComponent<EnemyRespawner>();
        }

        return instance;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public void Schedule(EnemyHealth enemy, float delay)
    {
        StartCoroutine(RespawnLater(enemy, delay));
    }

    private IEnumerator RespawnLater(EnemyHealth enemy, float delay)
    {
        yield return new WaitForSeconds(delay);

        while (enemy != null && PlayerIsNear(enemy.SpawnPosition))
        {
            yield return new WaitForSeconds(retryDelay);
        }

        if (enemy != null && enemy.IsSpawned)
        {
            enemy.Revive();
        }
    }

    private bool PlayerIsNear(Vector3 position)
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if ((player.transform.position - position).sqrMagnitude < safeDistance * safeDistance)
            {
                return true;
            }
        }

        return false;
    }
}
