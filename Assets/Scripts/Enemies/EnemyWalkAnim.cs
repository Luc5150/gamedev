using System.Collections.Generic;
using UnityEngine;

public class EnemyWalkAnim : MonoBehaviour
{
    private class Joint
    {
        public Transform Bone;
        public Quaternion Rest;
        public float Side;
    }

    private Joint legL;
    private Joint legR;
    private Joint kneeL;
    private Joint kneeR;
    private Joint armL;
    private Joint armR;
    private Joint elbowL;
    private Joint elbowR;
    private Joint torso;
    private Vector3 torsoRestPosition;
    private readonly List<Joint> spiderLegs = new List<Joint>();
    private Vector3 lastPosition;
    private float speed;
    private float phase;
    private float stride = 1.6f;
    private float legSwing = 32f;
    private float armSwing = 24f;
    private float bob = 0.06f;
    private float sway;

    private void Awake()
    {
        legL = Grab("LegPivotL", -1f);
        legR = Grab("LegPivotR", 1f);
        kneeL = Grab("KneePivotL", -1f);
        kneeR = Grab("KneePivotR", 1f);
        armL = Grab("ArmPivotL", -1f);
        armR = Grab("ArmPivotR", 1f);
        elbowL = Grab("ElbowPivotL", -1f);
        elbowR = Grab("ElbowPivotR", 1f);
        torso = Grab("Torso", 0f);
        if (torso != null)
        {
            torsoRestPosition = torso.Bone.localPosition;
        }

        if (GetComponent<BruteEnemy>() != null)
        {
            stride = 2.6f;
            legSwing = 26f;
            armSwing = 18f;
            bob = 0.14f;
            sway = 7f;
        }
        else if (GetComponent<StalkerEnemy>() != null)
        {
            stride = 2.2f;
            legSwing = 30f;
            armSwing = 14f;
            bob = 0.05f;
        }

        if (GetComponent<SpiderEnemy>() != null)
        {
            Transform body = transform.Find("Body");
            if (body != null)
            {
                foreach (Transform child in body)
                {
                    if (child.name == "Leg")
                    {
                        spiderLegs.Add(new Joint { Bone = child, Rest = child.localRotation, Side = child.localPosition.x < 0f ? -1f : 1f });
                    }
                }
            }

            stride = 1.1f;
        }

        lastPosition = transform.position;
    }

    private Joint Grab(string name, float side)
    {
        Transform bone = FindDeep(transform, name);
        return bone == null ? null : new Joint { Bone = bone, Rest = bone.localRotation, Side = side };
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
            {
                return child;
            }

            Transform found = FindDeep(child, name);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private void LateUpdate()
    {
        float deltaTime = Mathf.Max(0.0001f, Time.deltaTime);
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0f;
        float measured = Mathf.Min(moved.magnitude / deltaTime, 30f);
        speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-10f * deltaTime));
        float weight = Mathf.Clamp01(speed / 2f);
        phase += speed / stride * Mathf.PI * deltaTime;
        float s = Mathf.Sin(phase);
        float c = Mathf.Cos(phase);

        Swing(legL, -s * legSwing * weight);
        Swing(legR, s * legSwing * weight);
        Swing(kneeL, Mathf.Max(0f, Mathf.Sin(phase + 1.2f)) * legSwing * 1.3f * weight);
        Swing(kneeR, Mathf.Max(0f, -Mathf.Sin(phase + 1.2f)) * legSwing * 1.3f * weight);
        Swing(armL, s * armSwing * weight);
        Swing(armR, -s * armSwing * weight);
        Swing(elbowL, -armSwing * 0.5f * weight - 6f);
        Swing(elbowR, -armSwing * 0.5f * weight - 6f);

        if (torso != null)
        {
            torso.Bone.localPosition = torsoRestPosition + new Vector3(sway * 0.012f * s * weight, Mathf.Abs(c) * bob * weight, 0f);
            torso.Bone.localRotation = torso.Rest * Quaternion.Euler(0f, s * 4f * weight, -s * sway * weight);
        }

        for (int i = 0; i < spiderLegs.Count; i++)
        {
            Joint leg = spiderLegs[i];
            float offset = (i % 2 == 0 ? 0f : Mathf.PI) + (leg.Side < 0f ? 0f : Mathf.PI);
            float step = Mathf.Sin(phase * 2f + offset);
            float lift = Mathf.Max(0f, Mathf.Cos(phase * 2f + offset));
            leg.Bone.localRotation = Quaternion.Euler(0f, step * 28f * weight, leg.Side * lift * 18f * weight) * leg.Rest;
        }
    }

    private static void Swing(Joint joint, float angle)
    {
        if (joint != null)
        {
            joint.Bone.localRotation = joint.Rest * Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
