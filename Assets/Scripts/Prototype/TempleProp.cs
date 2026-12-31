using UnityEngine;

[DisallowMultipleComponent]
public sealed class TempleProp : MonoBehaviour
{
    public AutumnTemple.Kind kind;
    public Vector2 size = Vector2.one;
    public int bit;
    [HideInInspector] public float runnerHeightOffset;
    [HideInInspector] public float runnerMarkerTime;
    [HideInInspector] public bool bakedVisuals;

    public static MonoBehaviour EnsureProgressComponent(GameObject item, AutumnTemple.Kind kind)
    {
        System.Type type;
        switch (kind)
        {
            case AutumnTemple.Kind.Fragment: type = typeof(TempleFragment); break;
            case AutumnTemple.Kind.Door: type = typeof(TempleDoor); break;
            case AutumnTemple.Kind.Winter: type = typeof(TempleWinter); break;
            case AutumnTemple.Kind.ForestCheckpoint: type = typeof(TempleCheckpoint); break;
            case AutumnTemple.Kind.Runner: type = typeof(TempleRunner); break;
            case AutumnTemple.Kind.Exit: type = typeof(TempleExit); break;
            default: return null;
        }
        return (MonoBehaviour)(item.GetComponent(type) ?? item.AddComponent(type));
    }

    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying) return;
        Gizmos.color = kind == AutumnTemple.Kind.Fragment || kind == AutumnTemple.Kind.Winter
            ? Color.yellow : new Color(0.3f, 0.8f, 1f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0.1f));
        Gizmos.matrix = Matrix4x4.identity;
#if UNITY_EDITOR
        UnityEditor.Handles.Label(transform.position + Vector3.up * (size.y * .5f + .15f), kind.ToString());
#endif
    }
}
