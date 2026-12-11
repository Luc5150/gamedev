using UnityEngine;

public class AmbientMood : MonoBehaviour
{
    private static readonly string[] Creepy = { "growl", "chitter", "drip", "breath", "crack" };

    private static AmbientMood instance;
    private AudioSource drone;
    private float creepTimer = 30f;

    public static void Ensure()
    {
        if (instance == null)
        {
            instance = new GameObject("AmbientMood").AddComponent<AmbientMood>();
        }
    }

    private void Start()
    {
        drone = gameObject.AddComponent<AudioSource>();
        drone.clip = SynthSounds.Get("drone");
        drone.loop = true;
        drone.spatialBlend = 0f;
        drone.volume = 0f;
        drone.pitch = 0.55f;
        drone.Play();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        bool inRun = RunDirector.Instance != null && RunDirector.Instance.RunInProgress;
        PlayerNetwork local = PlayerNetwork.Local;
        float nearest = 999f;
        if (local != null)
        {
            foreach (PlayerMotor other in PlayerMotor.All)
            {
                if (other != null && other.gameObject != local.gameObject && !other.IsGhost)
                {
                    nearest = Mathf.Min(nearest, Vector3.Distance(other.transform.position, local.transform.position));
                }
            }
        }

        bool alone = nearest > 18f;
        bool deep = local != null && FacilityGenerator.Instance != null && FacilityGenerator.Instance.Layout != null && FacilityGenerator.Instance.Layout.IsDeep(local.transform.position);
        float wanted = !inRun ? 0f : alone ? 0.05f : 0.11f;
        if (drone != null)
        {
            drone.volume = Mathf.MoveTowards(drone.volume, wanted, Time.deltaTime * 0.05f);
        }

        if (!inRun || local == null)
        {
            return;
        }

        creepTimer -= Time.deltaTime * (alone ? 1.6f : 1f) * (deep ? 1.4f : 1f);
        if (creepTimer <= 0f)
        {
            creepTimer = Random.Range(25f, 55f);
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(14f, 22f);
            Vector3 at = local.transform.position + new Vector3(offset.x, Random.Range(0f, 4f), offset.y);
            SynthSounds.PlayAt(Creepy[Random.Range(0, Creepy.Length)], at, alone ? 0.55f : 0.3f, Random.Range(0.6f, 0.9f), 40f);
        }
    }
}
