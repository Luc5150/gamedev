using UnityEngine;

public interface IEnemyGoal
{
    bool TryGetGoal(out Vector3 goal, out float speed);
}
