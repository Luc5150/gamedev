using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class RivetFlight : MonoBehaviour
{
    public const float Speed = 24f;
    private const float MaxDistance = 80f;
    private const float CastRadius = 0.45f;

    private enum PinKind
    {
        Nothing,
        Wall,
        Friend,
        Enemy
    }

    private class Flight
    {
        public PlayerCarry Carry;
        public Vector3 End;
        public Vector3 Direction;
        public PinKind Kind;
        public NetworkObject Target;
        public float TimeLeft;
    }

    private const float EnemyPinSeconds = 10f;

    private class EnemyFlight
    {
        public EnemyChaser Chaser;
        public Vector3 End;
        public float TravelLeft;
        public float PinLeft;
    }

    private static RivetFlight instance;
    private readonly List<Flight> flights = new List<Flight>();
    private readonly List<EnemyFlight> enemyFlights = new List<EnemyFlight>();

    public static bool IsPinned(EnemyChaser chaser)
    {
        if (instance == null)
        {
            return false;
        }

        foreach (EnemyFlight flight in instance.enemyFlights)
        {
            if (flight.Chaser == chaser)
            {
                return true;
            }
        }

        return false;
    }

    public static void LaunchEnemy(EnemyChaser chaser, Vector3 direction, Transform gun)
    {
        if (!Net.IsServer || chaser == null || chaser.Scripted)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("RivetFlights").AddComponent<RivetFlight>();
        }

        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        flat = flat.sqrMagnitude > 0.01f ? flat.normalized : -chaser.transform.forward;
        Vector3 start = chaser.transform.position;
        Vector3 middle = start + Vector3.up * 1f;
        float travel = MaxDistance;
        foreach (RaycastHit hit in Physics.SphereCastAll(middle, 0.5f, flat, MaxDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform.IsChildOf(chaser.transform) || (gun != null && hitTransform.IsChildOf(gun)) || hit.distance <= 0f)
            {
                continue;
            }

            if (hit.collider.GetComponentInParent<PlayerMotor>() != null || hit.collider.GetComponentInParent<EnemyHealth>() != null || hit.collider.attachedRigidbody != null && !hit.collider.attachedRigidbody.isKinematic)
            {
                continue;
            }

            travel = Mathf.Min(travel, Mathf.Max(0f, hit.distance + 0.5f - 1.1f));
        }

        if (travel >= MaxDistance)
        {
            travel = 12f;
        }

        chaser.BeginScripted();
        instance.enemyFlights.Add(new EnemyFlight
        {
            Chaser = chaser,
            End = start + flat * travel,
            TravelLeft = travel / Speed + 0.5f,
            PinLeft = EnemyPinSeconds
        });

        if (HazardNet.Instance != null)
        {
            HazardNet.Instance.ServerSound("thud", middle, 0.9f, 0.8f, 30f);
        }
    }

    public static void Launch(PlayerCarry carry, Vector3 direction, Transform gun)
    {
        if (!Net.IsServer || carry == null || carry.IsTethered)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("RivetFlights").AddComponent<RivetFlight>();
        }

        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        flat = flat.sqrMagnitude > 0.01f ? flat.normalized : carry.transform.forward;
        Vector3 start = carry.transform.position;
        Vector3 chest = start + Vector3.up * 1.2f;
        RaycastHit? nearest = null;
        foreach (RaycastHit hit in Physics.SphereCastAll(chest, CastRadius, flat, MaxDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform.IsChildOf(carry.transform) || (gun != null && hitTransform.IsChildOf(gun)) || hit.distance <= 0f)
            {
                continue;
            }

            if (nearest == null || hit.distance < nearest.Value.distance)
            {
                nearest = hit;
            }
        }

        Flight flight = new Flight { Carry = carry, Direction = flat, Kind = PinKind.Nothing };
        float travel = MaxDistance;
        if (nearest != null)
        {
            Collider struck = nearest.Value.collider;
            PlayerCarry friend = struck.GetComponentInParent<PlayerCarry>();
            EnemyHealth enemy = struck.GetComponentInParent<EnemyHealth>();
            float stop = 0.55f;
            if (friend != null && friend != carry)
            {
                flight.Kind = PinKind.Friend;
                flight.Target = friend.NetworkObject;
                stop = 1.1f;
            }
            else if (enemy != null && enemy.GetComponent<NetworkObject>() != null)
            {
                flight.Kind = PinKind.Enemy;
                flight.Target = enemy.GetComponent<NetworkObject>();
                stop = 1.3f;
            }
            else
            {
                flight.Kind = PinKind.Wall;
            }

            travel = Mathf.Max(0f, nearest.Value.distance + CastRadius - stop);
        }

        flight.End = start + flat * travel;
        flight.TimeLeft = travel / Speed + 0.5f;
        carry.ServerTetherPoint(flight.End, PlayerCarry.TetherRivetFlight);
        instance.flights.Add(flight);
    }

    private void Update()
    {
        for (int i = enemyFlights.Count - 1; i >= 0; i--)
        {
            EnemyFlight flight = enemyFlights[i];
            EnemyHealth health = flight.Chaser != null ? flight.Chaser.GetComponent<EnemyHealth>() : null;
            if (flight.Chaser == null || health == null || health.IsDead)
            {
                enemyFlights.RemoveAt(i);
                continue;
            }

            Transform enemy = flight.Chaser.transform;
            if (flight.TravelLeft > 0f && Vector3.Distance(enemy.position, flight.End) > 0.05f)
            {
                flight.TravelLeft -= Time.deltaTime;
                enemy.position = Vector3.MoveTowards(enemy.position, flight.End, Speed * Time.deltaTime);
                if (flight.TravelLeft <= 0f || Vector3.Distance(enemy.position, flight.End) <= 0.05f)
                {
                    flight.TravelLeft = 0f;
                    if (HazardNet.Instance != null)
                    {
                        HazardNet.Instance.ServerSound("thud", enemy.position + Vector3.up, 1f, 0.5f, 30f);
                    }
                }

                continue;
            }

            flight.TravelLeft = 0f;
            flight.PinLeft -= Time.deltaTime;
            if (flight.PinLeft <= 0f)
            {
                enemyFlights.RemoveAt(i);
                flight.Chaser.EndScripted();
            }
        }

        for (int i = flights.Count - 1; i >= 0; i--)
        {
            Flight flight = flights[i];
            if (flight.Carry == null || flight.Carry.TetherKind != PlayerCarry.TetherRivetFlight)
            {
                flights.RemoveAt(i);
                continue;
            }

            flight.TimeLeft -= Time.deltaTime;
            if (flight.TimeLeft > 0f && Vector3.Distance(flight.Carry.transform.position, flight.End) > 0.4f)
            {
                continue;
            }

            flights.RemoveAt(i);
            Finish(flight);
        }
    }

    private static void Finish(Flight flight)
    {
        PlayerCarry carry = flight.Carry;
        Vector3 at = flight.End + Vector3.up * 1.2f;
        bool targetAlive = flight.Target != null && flight.Target.IsSpawned;
        switch (flight.Kind)
        {
            case PinKind.Wall:
                carry.ServerTetherPoint(flight.End, PlayerCarry.TetherRivetWall);
                break;
            case PinKind.Friend:
                PlayerCarry friend = targetAlive ? flight.Target.GetComponent<PlayerCarry>() : null;
                if (friend == null || friend.IsTethered)
                {
                    carry.ServerTetherPoint(flight.End, PlayerCarry.TetherRivetWall);
                    break;
                }

                Vector3 local = friend.transform.InverseTransformDirection(-flight.Direction * 1.1f);
                carry.ServerTether(friend.NetworkObject, new Vector3(local.x, 0f, local.z), PlayerCarry.TetherRivetFriend);
                break;
            case PinKind.Enemy:
                if (!targetAlive)
                {
                    carry.ServerRelease(flight.Direction * 3f, true);
                    break;
                }

                Vector3 enemyLocal = flight.Target.transform.InverseTransformDirection(-flight.Direction * 1.3f);
                carry.ServerTether(flight.Target, new Vector3(enemyLocal.x, 0f, enemyLocal.z), PlayerCarry.TetherRivetEnemy);
                break;
            default:
                carry.ServerRelease(flight.Direction * 4f, true);
                break;
        }

        if (HazardNet.Instance != null)
        {
            HazardNet.Instance.ServerSound("thud", at, 1f, 0.6f, 30f);
        }
    }
}
