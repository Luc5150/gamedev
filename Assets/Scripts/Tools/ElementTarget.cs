using UnityEngine;

public abstract class ElementTarget : MonoBehaviour
{
    public int Index { get; set; }

    public abstract void ServerApply(Element element, float deltaTime);

    public abstract void ApplyState(int state);

    public virtual bool Contains(Vector3 point)
    {
        return false;
    }

    protected void Report(int state)
    {
        ElementalPuzzles.ReportState(Index, state);
    }
}
