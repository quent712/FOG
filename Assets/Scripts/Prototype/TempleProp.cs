using UnityEngine;

[DisallowMultipleComponent]
public sealed class TempleProp : MonoBehaviour
{
    public AutumnTemple.Kind kind;
    public Vector2 size = Vector2.one;
    public int bit;
    [HideInInspector] public bool bakedVisuals;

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
