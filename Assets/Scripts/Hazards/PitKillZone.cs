using UnityEngine;

public class PitKillZone : MonoBehaviour
{
    private float halfSize;
    private float killBelow;
    private float enemyCheckTimer;

    public void Configure(float half, float killHeightBelowFloor)
    {
        halfSize = half;
        killBelow = killHeightBelowFloor;
    }

    private void Update()
    {
        if (!Net.IsServer)
        {
            return;
        }

        foreach (PlayerHealth player in PlayerHealth.All)
        {
            if (!player.IsDown && !player.IsGhost && IsInside(player.transform.position))
            {
                player.Kill();
            }
        }

        enemyCheckTimer -= Time.deltaTime;
        if (enemyCheckTimer > 0f)
        {
            return;
        }

        enemyCheckTimer = 0.5f;
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!enemy.IsDead && enemy.IsSpawned && IsInside(enemy.transform.position))
            {
                enemy.TakeDamage(9999);
            }
        }
    }

    private bool IsInside(Vector3 position)
    {
        Vector3 local = position - transform.position;
        return local.y < killBelow && Mathf.Abs(local.x) < halfSize && Mathf.Abs(local.z) < halfSize;
    }
}
