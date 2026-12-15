using System.Collections.Generic;
using UnityEngine;

public enum CavernGimmickKind
{
    PlankPit,
    Collapse,
    Squeeze,
    CrateWall,
    RockPile
}

public struct CavernGimmick
{
    public CavernGimmickKind Kind;
    public int Chamber;
    public Vector3 Prize;
    public Vector3 PlankA;
    public Vector3 PlankB;
    public Vector3 Mouth;
    public Vector2 Facing;
    public float Radius;
    public float Depth;
}

public struct CavernTier
{
    public Vector3 Low;
    public Vector3 High;
    public Vector3 Spot;
    public bool Raised;
    public bool Ramp;
    public int Chamber;
}

public partial class CavernLayout
{
    private const float TierLift = 3.1f;

    public readonly List<CavernGimmick> Gimmicks = new List<CavernGimmick>();
    public readonly List<CavernTier> Tiers = new List<CavernTier>();
    private int gimmickTurn;

    private static readonly CavernGimmickKind[] GimmickCycle =
    {
        CavernGimmickKind.PlankPit, CavernGimmickKind.Squeeze, CavernGimmickKind.RockPile, CavernGimmickKind.Collapse, CavernGimmickKind.CrateWall
    };

    private void ShapeTiers(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        bool raisedFirst = random.Next(2) == 0;
        float firstAngle = Range(random, 0f, Mathf.PI * 2f);
        TryTier(chamber, random, raisedFirst, firstAngle, placed);
        float secondAngle = firstAngle + Mathf.PI * Range(random, 0.75f, 1.25f);
        TryTier(chamber, random, !raisedFirst || random.Next(3) == 0, secondAngle, placed);
    }

    private void TryTier(CavernChamber chamber, System.Random random, bool raised, float startAngle, List<Vector3> placed)
    {
        float span = Range(random, 75f, 125f) * Mathf.Deg2Rad;
        float inner = Range(random, 0.36f, 0.48f);
        float wobbleA = Range(random, 0f, Mathf.PI * 2f);
        float wobbleB = Range(random, 0f, Mathf.PI * 2f);
        float height = raised ? Range(random, TierLift, 3.8f) : -Range(random, TierLift, 3.6f);
        bool ramp = random.Next(100) < 60;
        float rampSpan = 34f * Mathf.Deg2Rad;
        Bounds(chamber, out int minX, out int maxX, out int minZ, out int maxZ);
        List<Vector2Int> band = new List<Vector2Int>();
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!Open[x, z] || reliefGuard[x, z] || reliefTouched[x, z])
                {
                    continue;
                }

                Vector2 point = VertexPoint(x, z);
                Vector2 offset = point - chamber.Center;
                float angle = Mathf.Atan2(offset.y, offset.x);
                float progress = Mathf.Repeat(angle - startAngle, Mathf.PI * 2f);
                if (progress > span)
                {
                    continue;
                }

                float edge = chamber.RadiusAtAngle(angle);
                float jagged = inner + 0.07f * Mathf.Sin(angle * 3f + wobbleA) + 0.05f * Mathf.Sin(angle * 7f + wobbleB);
                float fraction = offset.magnitude / edge;
                if (fraction < jagged || fraction > 1f)
                {
                    continue;
                }

                bool near = false;
                foreach (Vector3 other in placed)
                {
                    if ((new Vector2(other.x, other.y) - point).magnitude < other.z + 2f)
                    {
                        near = true;
                        break;
                    }
                }

                if (!near)
                {
                    band.Add(new Vector2Int(x, z));
                }
            }
        }

        if (band.Count < 24)
        {
            return;
        }

        Vector2 extreme = Vector2.zero;
        int extremeCount = 0;
        foreach (Vector2Int cell in band)
        {
            Vector2 point = VertexPoint(cell.x, cell.y);
            Vector2 offset = point - chamber.Center;
            float progress = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) - startAngle, Mathf.PI * 2f);
            float lift = ramp && progress < rampSpan ? height * Mathf.SmoothStep(0f, 1f, progress / rampSpan) : height;
            Floor[cell.x, cell.y] = chamber.Floor + lift;
            Ceiling[cell.x, cell.y] = Mathf.Max(Ceiling[cell.x, cell.y], Floor[cell.x, cell.y] + 3.8f);
            reliefTouched[cell.x, cell.y] = true;
            if (Mathf.Abs(lift - height) < 0.01f && progress > span * 0.45f)
            {
                extreme += point;
                extremeCount++;
            }
        }

        if (extremeCount == 0)
        {
            return;
        }

        extreme /= extremeCount;
        float midAngle = startAngle + span * (ramp ? 0.68f : 0.5f);
        Vector2 direction = new Vector2(Mathf.Cos(midAngle), Mathf.Sin(midAngle));
        float rim = chamber.RadiusAtAngle(midAngle);
        Vector2 outside = chamber.Center + direction * (rim * inner - 1.3f);
        Vector2 inside = chamber.Center + direction * (rim * inner + 1.4f);
        Vector3 baseSpot = new Vector3(outside.x, chamber.Floor, outside.y);
        Vector3 tierSpot = new Vector3(inside.x, chamber.Floor + height, inside.y);

        Tiers.Add(new CavernTier
        {
            Low = raised ? baseSpot : tierSpot,
            High = raised ? tierSpot : baseSpot,
            Spot = new Vector3(extreme.x, chamber.Floor + height, extreme.y),
            Raised = raised,
            Ramp = ramp,
            Chamber = chamber.Id
        });
        placed.Add(new Vector3(inside.x, inside.y, 1.2f));
    }

    private void ShapeMounds(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        int clusters = 2 + random.Next(2);
        for (int c = 0; c < clusters; c++)
        {
            if (!PickReliefSpot(chamber, random, 0.2f, 0.8f, 2f, 1.5f, placed, out Vector2 anchor))
            {
                continue;
            }

            int members = 2 + random.Next(3);
            for (int m = 0; m < members; m++)
            {
                float radius = Range(random, 1.8f, 3f);
                Vector2 spot = anchor + new Vector2(Range(random, -3.5f, 3.5f), Range(random, -3.5f, 3.5f));
                if (!Inside(chamber, spot, radius + 0.5f))
                {
                    continue;
                }

                float height = Mathf.Min(Range(random, 0.5f, 1.1f), radius * 0.38f);
                List<Vector2Int> cells = new List<Vector2Int>();
                ForCells(spot, radius, (x, z, distance) =>
                {
                    cells.Add(new Vector2Int(x, z));
                    return true;
                }, out bool blocked, chamber);
                if (blocked)
                {
                    continue;
                }

                foreach (Vector2Int cell in cells)
                {
                    float distance = (VertexPoint(cell.x, cell.y) - spot).magnitude;
                    Floor[cell.x, cell.y] += height * 0.5f * (1f + Mathf.Cos(Mathf.PI * distance / radius));
                    Ceiling[cell.x, cell.y] = Mathf.Max(Ceiling[cell.x, cell.y], Floor[cell.x, cell.y] + 3.2f);
                }
            }

            placed.Add(new Vector3(anchor.x, anchor.y, 3.5f));
        }
    }

    private void ShapeGimmick(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        for (int attempt = 0; attempt < GimmickCycle.Length; attempt++)
        {
            CavernGimmickKind kind = GimmickCycle[(gimmickTurn + attempt) % GimmickCycle.Length];
            bool made;
            switch (kind)
            {
                case CavernGimmickKind.PlankPit:
                    made = TryDeepPit(chamber, random, placed, false);
                    break;
                case CavernGimmickKind.Collapse:
                    made = TryDeepPit(chamber, random, placed, true);
                    break;
                case CavernGimmickKind.Squeeze:
                    made = TrySqueeze(chamber, random, placed, false);
                    break;
                case CavernGimmickKind.CrateWall:
                    made = TrySqueeze(chamber, random, placed, true);
                    break;
                default:
                    made = TryRockPile(chamber, random, placed);
                    break;
            }

            if (made)
            {
                gimmickTurn += attempt + 1;
                return;
            }
        }
    }

    private bool TryDeepPit(CavernChamber chamber, System.Random random, List<Vector3> placed, bool island)
    {
        float radius = Range(random, 3.3f, 4.4f);
        if (!PickPitSpot(chamber, random, radius, placed, out Vector2 spot))
        {
            return false;
        }

        float depth = Range(random, 4.4f, 5.4f);
        float islandRadius = 1.7f;
        Vector2 plankA = Vector2.zero;
        Vector2 plankB = Vector2.zero;
        bool found = false;
        float start = Range(random, 0f, Mathf.PI * 2f);
        for (int turn = 0; turn < 8 && !found; turn++)
        {
            float angle = start + turn * Mathf.PI * 0.25f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            plankA = spot + direction * (radius + 1f);
            plankB = island ? spot + direction * (islandRadius * 0.4f) : spot - direction * (radius + 1f);
            found = Inside(chamber, plankA, 1f) && (island || Inside(chamber, plankB, 1f));
        }

        if (!found)
        {
            return false;
        }

        PitCells(spot, radius, (x, z, distance) =>
        {
            bool top = island && distance < islandRadius;
            Floor[x, z] = top ? chamber.Floor : chamber.Floor - depth;
            reliefTouched[x, z] = true;
        });
        placed.Add(new Vector3(spot.x, spot.y, radius + 1f));
        Vector2 prize = island ? spot : spot + new Vector2(Range(random, -1.5f, 1.5f), Range(random, -1.5f, 1.5f));
        Gimmicks.Add(new CavernGimmick
        {
            Kind = island ? CavernGimmickKind.Collapse : CavernGimmickKind.PlankPit,
            Chamber = chamber.Id,
            Prize = new Vector3(prize.x, island ? chamber.Floor : chamber.Floor - depth, prize.y),
            PlankA = new Vector3(plankA.x, chamber.Floor, plankA.y),
            PlankB = new Vector3(plankB.x, chamber.Floor, plankB.y),
            Mouth = new Vector3(spot.x, chamber.Floor, spot.y),
            Facing = (plankB - plankA).normalized,
            Radius = radius,
            Depth = depth
        });
        return true;
    }

    private bool PitCellFree(CavernChamber chamber, int x, int z)
    {
        Vector2 point = VertexPoint(x, z);
        if (!Open[x, z] || reliefTouched[x, z] || !Inside(chamber, point, 0f))
        {
            return false;
        }

        if (!reliefGuard[x, z])
        {
            return true;
        }

        return (point - chamber.Center).magnitude > 2.8f && !GuardedPoint(chamber, point, false);
    }

    private delegate void PitVisit(int x, int z, float distance);

    private bool PitCells(Vector2 spot, float radius, PitVisit visit, CavernChamber chamber = null)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt((spot.x - radius) / Step));
        int maxX = Mathf.Min(Columns - 1, Mathf.CeilToInt((spot.x + radius) / Step));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((spot.y - radius) / Step));
        int maxZ = Mathf.Min(Rows - 1, Mathf.CeilToInt((spot.y + radius) / Step));
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                float distance = (VertexPoint(x, z) - spot).magnitude;
                if (distance > radius)
                {
                    continue;
                }

                if (chamber != null && !PitCellFree(chamber, x, z))
                {
                    return false;
                }

                visit?.Invoke(x, z, distance);
            }
        }

        return true;
    }

    private bool PickPitSpot(CavernChamber chamber, System.Random random, float radius, List<Vector3> placed, out Vector2 spot)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float angle = Range(random, 0f, Mathf.PI * 2f);
            float limit = chamber.RadiusAtAngle(angle);
            float distance = Range(random, 0.3f, 0.65f) * limit;
            spot = chamber.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (distance + radius > limit - 1.2f || distance - radius < 2.8f)
            {
                continue;
            }

            bool clash = false;
            foreach (Vector3 other in placed)
            {
                if ((new Vector2(other.x, other.y) - spot).magnitude < other.z + radius + 2f)
                {
                    clash = true;
                    break;
                }
            }

            if (!clash && PitCells(spot, radius + 0.6f, null, chamber))
            {
                return true;
            }
        }

        spot = Vector2.zero;
        return false;
    }

    private bool TrySqueeze(CavernChamber chamber, System.Random random, List<Vector3> placed, bool blocked)
    {
        float pocket = Range(random, 3.2f, 4.1f);
        const float wall = 1.7f;
        const float gap = 1.6f;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            float angle = Range(random, 0f, Mathf.PI * 2f);
            float rim = chamber.RadiusAtAngle(angle);
            Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 spot = chamber.Center + outward * (rim - pocket - 0.2f);
            if ((spot - chamber.Center).magnitude < rim * 0.4f)
            {
                continue;
            }

            bool clash = false;
            foreach (Vector3 other in placed)
            {
                if ((new Vector2(other.x, other.y) - spot).magnitude < other.z + pocket + wall + 1f)
                {
                    clash = true;
                    break;
                }
            }

            if (clash)
            {
                continue;
            }

            float reach = pocket + wall;
            int minX = Mathf.Max(1, Mathf.FloorToInt((spot.x - reach) / Step));
            int maxX = Mathf.Min(Columns - 2, Mathf.CeilToInt((spot.x + reach) / Step));
            int minZ = Mathf.Max(1, Mathf.FloorToInt((spot.y - reach) / Step));
            int maxZ = Mathf.Min(Rows - 2, Mathf.CeilToInt((spot.y + reach) / Step));
            List<Vector2Int> wallCells = new List<Vector2Int>();
            bool bad = false;
            for (int x = minX; x <= maxX && !bad; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector2 point = VertexPoint(x, z);
                    float distance = (point - spot).magnitude;
                    if (distance > reach || !Open[x, z])
                    {
                        continue;
                    }

                    bool inside = Inside(chamber, point, 0f);
                    if (reliefTouched[x, z] || (inside ? reliefGuard[x, z] : GuardedPoint(chamber, point)))
                    {
                        bad = true;
                        break;
                    }

                    if (distance < pocket)
                    {
                        continue;
                    }

                    Vector2 offset = point - spot;
                    float side = Mathf.Abs(offset.x * outward.y - offset.y * outward.x);
                    if (Vector2.Dot(offset, outward) < 0f && side < gap)
                    {
                        continue;
                    }

                    wallCells.Add(new Vector2Int(x, z));
                }
            }

            if (bad || wallCells.Count < 8)
            {
                continue;
            }

            foreach (Vector2Int cell in wallCells)
            {
                Open[cell.x, cell.y] = false;
                reliefTouched[cell.x, cell.y] = true;
            }

            ForCells(spot, pocket, (x, z, distance) =>
            {
                reliefTouched[x, z] = true;
                return true;
            }, out _, chamber);
            placed.Add(new Vector3(spot.x, spot.y, reach));
            Vector2 mouth = spot - outward * (pocket + wall * 0.5f);
            Gimmicks.Add(new CavernGimmick
            {
                Kind = blocked ? CavernGimmickKind.CrateWall : CavernGimmickKind.Squeeze,
                Chamber = chamber.Id,
                Prize = new Vector3(spot.x, chamber.Floor, spot.y),
                Mouth = new Vector3(mouth.x, chamber.Floor, mouth.y),
                Facing = -outward,
                Radius = pocket,
                Depth = 0f
            });
            return true;
        }

        return false;
    }

    private bool TryRockPile(CavernChamber chamber, System.Random random, List<Vector3> placed)
    {
        if (!PickReliefSpot(chamber, random, 0.35f, 0.7f, 2.4f, 2.6f, placed, out Vector2 spot))
        {
            return false;
        }

        ForCells(spot, 2.4f, (x, z, distance) =>
        {
            reliefTouched[x, z] = true;
            return true;
        }, out _, chamber);
        placed.Add(new Vector3(spot.x, spot.y, 2.6f));
        Vector2 facing = (chamber.Center - spot).normalized;
        Gimmicks.Add(new CavernGimmick
        {
            Kind = CavernGimmickKind.RockPile,
            Chamber = chamber.Id,
            Prize = new Vector3(spot.x, chamber.Floor, spot.y),
            Mouth = new Vector3(spot.x, chamber.Floor, spot.y),
            Facing = facing.sqrMagnitude > 0.01f ? facing : Vector2.up,
            Radius = 2.4f,
            Depth = 0f
        });
        return true;
    }
}
