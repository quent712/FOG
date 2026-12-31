using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleWinter : MonoBehaviour
{
    [SerializeField] private Vector2 respawnPosition = new Vector2(83, 1);
    public Vector2 RespawnPosition => respawnPosition;

    public bool TryCollect(bool touching)
    {
        if (!touching) return false;
        gameObject.SetActive(false);
        return true;
    }
}
