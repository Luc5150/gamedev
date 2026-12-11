using UnityEngine;

public enum Element : byte
{
    None = 0,
    Cold = 1,
    Heat = 2,
    Shock = 3
}

public static class Elements
{
    public static readonly Element[] All = { Element.Cold, Element.Heat, Element.Shock };

    public static Color ColorOf(Element element)
    {
        switch (element)
        {
            case Element.Cold:
                return new Color(0.45f, 0.85f, 1f);
            case Element.Heat:
                return new Color(1f, 0.42f, 0.08f);
            case Element.Shock:
                return new Color(1f, 0.92f, 0.2f);
            default:
                return new Color(0.5f, 0.5f, 0.5f);
        }
    }

    public static string NameOf(Element element)
    {
        switch (element)
        {
            case Element.Cold:
                return "Cold";
            case Element.Heat:
                return "Heat";
            case Element.Shock:
                return "Shock";
            default:
                return "Empty";
        }
    }

    public static string JobOf(Element element)
    {
        switch (element)
        {
            case Element.Cold:
                return "Freezes water";
            case Element.Heat:
                return "Melts orange doors";
            case Element.Shock:
                return "Flips switches";
            default:
                return string.Empty;
        }
    }
}
