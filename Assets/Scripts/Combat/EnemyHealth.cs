using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class EnemyHealth : NetworkBehaviour
{
    private static Material flashMaterial;

    [SerializeField] private int maxHealth = 10;
    [SerializeField] private float flashTime = 0.1f;
    [SerializeField] private float respawnDelay = 20f;
    [SerializeField] private int pointsForKill = 2;
    [SerializeField] private Renderer popColorSource;
    [SerializeField] private bool respawns = true;

    private readonly NetworkVariable<bool> alive = new NetworkVariable<bool>(true);
    private Renderer[] renderers;
    private Collider[] colliders;
    private Material[] originalMaterials;
    private float flashTimer;
    private int currentHealth;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private EnemyChaser chaser;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => !alive.Value;
    public Vector3 SpawnPosition => spawnPosition;
    public event System.Action Died;
    public event System.Action Hurt;

    public void ConfigureAsSplitChild(int health, int points)
    {
        maxHealth = health;
        currentHealth = health;
        pointsForKill = points;
        respawns = false;
    }

    private void Awake()
    {
        SoftShapes.Soften(transform);
        currentHealth = maxHealth;
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        chaser = GetComponent<EnemyChaser>();

        renderers = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();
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

    public override void OnNetworkSpawn()
    {
        alive.OnValueChanged += OnAliveChanged;
        SetPresent(alive.Value);
    }

    public override void OnNetworkDespawn()
    {
        alive.OnValueChanged -= OnAliveChanged;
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
        if (!IsServer || IsDead || amount <= 0)
        {
            return false;
        }

        currentHealth = Mathf.Max(0, currentHealth - amount);
        Hurt?.Invoke();

        if (currentHealth <= 0)
        {
            Die();
            return true;
        }

        FlashRpc();
        return false;
    }

    public void Revive()
    {
        if (!IsServer || !IsSpawned)
        {
            return;
        }

        currentHealth = maxHealth;
        if (chaser != null)
        {
            chaser.ResetAfterRespawn(spawnPosition, spawnRotation);
        }
        else
        {
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        }

        alive.Value = true;
    }

    private void Die()
    {
        if (MissionState.Instance != null)
        {
            MissionState.Instance.AddScore(pointsForKill);
        }

        if (chaser != null)
        {
            chaser.StopForDeath();
        }

        alive.Value = false;
        Died?.Invoke();
        if (!respawns)
        {
            StartCoroutine(DespawnSoon());
            return;
        }

        Debug.Log(name + " was destroyed. It will come back in about " + respawnDelay + " seconds.");
        EnemyRespawner.GetOrCreate().Schedule(this, respawnDelay);
    }

    private IEnumerator DespawnSoon()
    {
        yield return new WaitForSeconds(0.5f);
        if (IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void FlashRpc()
    {
        GameSounds.PlayRandomAt(GameSounds.EnemyHits, transform.position + Vector3.up, 0.8f, 0.9f, 1.1f);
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

    private void OnAliveChanged(bool previous, bool current)
    {
        if (previous && !current)
        {
            RestoreMaterials();
            Material popMaterial = popColorSource != null ? popColorSource.sharedMaterial : null;
            DeathPop.Spawn(transform.position + Vector3.up, popMaterial);
        }

        SetPresent(current);
    }

    private void SetPresent(bool present)
    {
        foreach (Renderer enemyRenderer in renderers)
        {
            enemyRenderer.enabled = present;
        }

        foreach (Collider enemyCollider in colliders)
        {
            enemyCollider.enabled = present;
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
