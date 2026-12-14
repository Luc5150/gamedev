using UnityEngine;

public class CollapsingWalkway : MonoBehaviour
{
    private const float CreakAfter = 0.3f;
    private const float FallAfter = 1.15f;

    private float length;
    private float halfWidth;
    private float weightTime;
    private bool creaked;
    private bool fallen;
    private float shake;

    public void Setup(float walkLength, float width)
    {
        length = walkLength;
        halfWidth = width * 0.5f;
    }

    private bool Loaded()
    {
        foreach (PlayerMotor player in PlayerMotor.All)
        {
            if (player == null)
            {
                continue;
            }

            Vector3 local = transform.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(local.x) < halfWidth + 0.3f && local.z > 0.6f && local.z < length + 0.3f && local.y > -0.6f && local.y < 2.6f)
            {
                return true;
            }
        }

        return false;
    }

    private void Update()
    {
        if (fallen)
        {
            return;
        }

        if (Loaded())
        {
            weightTime += Time.deltaTime;
        }
        else
        {
            weightTime = Mathf.Max(0f, weightTime - Time.deltaTime * 0.25f);
        }

        if (!creaked && weightTime > CreakAfter)
        {
            creaked = true;
            SynthSounds.PlayAt("creak", transform.position + transform.forward * length * 0.5f, 0.9f, 0.8f);
        }

        if (creaked)
        {
            shake += Time.deltaTime;
            foreach (Transform child in transform)
            {
                child.localPosition += new Vector3(0f, Mathf.Sin(shake * 60f + child.GetSiblingIndex()) * 0.004f, 0f);
            }
        }

        if (weightTime > FallAfter)
        {
            Fall();
        }
    }

    private void Fall()
    {
        fallen = true;
        Vector3 middle = transform.position + transform.forward * length * 0.5f;
        SynthSounds.PlayAt("crack", middle, 1f, 0.7f);
        SynthSounds.PlayAt("clatter", middle, 0.9f, 0.8f);
        foreach (Transform child in transform)
        {
            Rigidbody body = child.gameObject.AddComponent<Rigidbody>();
            body.mass = 4f;
            body.AddTorque(Random.insideUnitSphere * 3f, ForceMode.VelocityChange);
            body.AddForce(Vector3.down * Random.Range(0.5f, 2.5f), ForceMode.VelocityChange);
            Collider hit = child.GetComponent<Collider>();
            if (hit != null)
            {
                Destroy(hit, 0.6f);
            }
        }

        Destroy(gameObject, 7f);
    }
}
