using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class Sneezer : MonoBehaviour
{
    [SerializeField] private float horizontalForce = 4f;
    [SerializeField] private float verticalForce = 40f;
    [SerializeField, Min(0)] private float chargeDuration = .95f;
    [SerializeField, Min(0)] private float airLockDuration = .16f;
    private float chargeEnd = -1f;
    private Vector3 restScale;
    public float AirLockDuration => airLockDuration;

    public bool TryCharge()
    {
        if (chargeEnd >= 0) return false;
        restScale = transform.localScale;
        chargeEnd = Time.time + chargeDuration;
        return true;
    }

    public bool TickCharge()
    {
        if (chargeEnd < 0) return false;
        if (Time.time >= chargeEnd) { CancelCharge(); return true; }
        transform.localScale = restScale * (1 + Mathf.Sin(Time.time * 36) * .045f);
        return false;
    }

    private void CancelCharge()
    {
        if (chargeEnd >= 0) transform.localScale = restScale;
        chargeEnd = -1;
    }
    private void OnDisable() => CancelCharge();

    public bool IsStandingOn(CapsuleCollider2D capsule, Vector2 size)
    {
        float feet = capsule.bounds.min.y - transform.position.y;
        return Mathf.Abs(capsule.bounds.center.x - transform.position.x) <= size.x * .5f + .2f &&
            feet >= size.y * .5f - .22f && feet <= size.y * .5f + .24f;
    }

    public void Launch(Rigidbody2D body, float facing)
    {
        CancelCharge();
        body.velocity = new Vector2(facing * horizontalForce, verticalForce);
    }
}
