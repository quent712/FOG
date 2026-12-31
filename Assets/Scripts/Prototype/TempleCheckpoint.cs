using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleCheckpoint : MonoBehaviour
{
    [SerializeField] private Vector2 respawnOffset;
    public Vector2 RespawnPosition => (Vector2)transform.position + respawnOffset;

    public bool TryActivate(bool touching)
    {
        if (!touching) return false;
        gameObject.SetActive(false);
        return true;
    }
}
