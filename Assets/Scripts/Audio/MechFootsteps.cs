using UnityEngine;

public class MechFootsteps : MonoBehaviour
{
    private const float StrideLength = 1.7f;
    private const float MinSpeed = 0.8f;
    private const float GroundReach = 0.45f;
    private const float Volume = 0.45f;

    private PlayerMotor motor;
    private Transform ground;
    private Vector3 lastLocal;
    private float travelled;

    private readonly RaycastHit[] hits = new RaycastHit[8];

    private Transform FindGround(Vector3 feet)
    {
        int count = Physics.RaycastNonAlloc(feet + Vector3.up * 0.3f, Vector3.down, hits, 0.3f + GroundReach, ~0, QueryTriggerInteraction.Ignore);
        Transform best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Transform candidate = hits[i].collider.transform;
            if (candidate.IsChildOf(transform) || hits[i].distance >= bestDistance)
            {
                continue;
            }

            bestDistance = hits[i].distance;
            best = candidate;
        }

        return best;
    }

    private void Awake()
    {
        motor = GetComponent<PlayerMotor>();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || motor == null || motor.IsGhost || motor.IsDown || motor.IsKnockedDown || motor.IsClimbing || motor.IsBeingPulled)
        {
            ground = null;
            return;
        }

        Vector3 feet = transform.position;
        Transform current = FindGround(feet);
        if (current == null)
        {
            ground = null;
            return;
        }

        Vector3 local = current.InverseTransformPoint(feet);
        if (current != ground)
        {
            ground = current;
            lastLocal = local;
            return;
        }

        Vector3 moved = current.TransformVector(local - lastLocal);
        lastLocal = local;
        moved.y = 0f;
        float distance = moved.magnitude;
        if (distance / deltaTime < MinSpeed || distance > 2f)
        {
            return;
        }

        travelled += distance;
        if (travelled >= StrideLength)
        {
            travelled = 0f;
            MechAnimator pose = GetComponent<MechAnimator>();
            bool quiet = pose != null ? pose.Crouched : motor.IsCrouching;
            GameSounds.PlayRandomAt(GameSounds.Footsteps, feet, quiet ? Volume * 0.35f : Volume, 0.55f, 0.7f);
            if (Net.IsServer)
            {
                Stealth.MakeNoise(feet, quiet ? 1.5f : distance / deltaTime > 8.5f ? 12f : 4.5f);
            }
        }
    }
}
