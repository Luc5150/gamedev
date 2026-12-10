using UnityEngine;

public static class SpawnSpots
{
    public const int MaxPlayers = 6;
    private const int PerRow = 3;
    private const float Spacing = 2f;

    public static Vector3 Offset(int index)
    {
        index = Mathf.Max(0, index);
        int column = index % PerRow;
        int row = index / PerRow;
        return new Vector3((column - 1) * Spacing, 0f, row * Spacing);
    }
}
