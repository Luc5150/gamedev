using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    private static Material flashMaterial;

    [SerializeField] private int maxHealth = 10;
    [SerializeField] private float flashTime = 0.1f;
    [SerializeField] private float respawnDelay = 20f;
    [SerializeField] private int pointsForKill = 2;
    [SerializeField] private Renderer popColorSource;

    private Renderer[] renderers;
    private Material[] originalMaterials;
    private float flashTimer;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private EnemyChaser chaser;

    public int MaxHealth => maxHealth;
    public int CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0;

    private void Awake()
    {
        CurrentHealth = maxHealth;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        chaser = GetComponent<EnemyChaser>();

        renderers = GetComponentsInChildren<Renderer>();
        originalMaterials = new Material[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalMaterials[i] = renderers[i].sharedMaterial;
        }

        if (popColorSource == null && renderers.Length > 0)
        {
            popColorSource = renderers[0];
        }

        if (flashMaterial == null && renderers.Length > 0)
        {
            flashMaterial = new Material(renderers[0].sharedMaterial);
            flashMaterial.name = "EnemyHitFlash";
            flashMaterial.color = Color.white;
        }
    }

    private void Update()
    {
        if (flashTimer <= 0f)
        {
            return;
        }

        flashTimer -= Time.deltaTime;
        if (flashTimer <= 0f)
        {
            RestoreMaterials();
        }
    }

    public bool TakeDamage(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return false;
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);

        if (IsDead)
        {
            Die();
            return true;
        }

        Flash();
        return false;
    }

    public void Revive()
    {
        CurrentHealth = maxHealth;
        RestoreMaterials();
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        gameObject.SetActive(true);

        if (chaser != null)
        {
            chaser.ResetAfterRespawn();
        }
    }

    public Vector3 SpawnPosition => spawnPosition;

    private void Die()
    {
        RestoreMaterials();
        Material popMaterial = popColorSource != null ? popColorSource.sharedMaterial : null;
        DeathPop.Spawn(transform.position + Vector3.up, popMaterial);
        if (MissionState.Instance != null)
        {
            MissionState.Instance.AddScore(pointsForKill);
        }

        Debug.Log(name + " was destroyed. It will come back in about " + respawnDelay + " seconds.");
        EnemyRespawner.GetOrCreate().Schedule(this, respawnDelay);
        gameObject.SetActive(false);
    }

    private void Flash()
    {
        if (flashMaterial == null)
        {
            return;
        }

        flashTimer = flashTime;
        foreach (Renderer enemyRenderer in renderers)
        {
            enemyRenderer.sharedMaterial = flashMaterial;
        }
    }

    private void RestoreMaterials()
    {
        flashTimer = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].sharedMaterial = originalMaterials[i];
        }
    }
}
