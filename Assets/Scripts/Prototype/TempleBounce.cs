using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleBounce : MonoBehaviour
{
    [SerializeField] private float force = 17f;
    [SerializeField, Min(0)] private float cooldown = .25f;
    [SerializeField, Min(0)] private float airLockDuration = .55f;
    private float readyAt;
    public float AirLockDuration => airLockDuration;
    public bool TryBounce(Rigidbody2D body, bool touching)
    {
        if (Time.time < readyAt || body.velocity.y > 1 || !touching || body.position.y <= transform.position.y) return false;
        readyAt = Time.time + cooldown;
        body.velocity = (Vector2)transform.up * force;
        return true;
    }
}
