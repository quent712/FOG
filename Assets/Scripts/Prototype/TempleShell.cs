using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleShell : MonoBehaviour
{
    [SerializeField, Min(0)] private float speed = 2.6f;
    [SerializeField, Min(0)] private float freezeDuration = 2.5f;
    [SerializeField] private Vector2[] track = { Vector2.zero, new Vector2(5, 0), new Vector2(5, 4.6f), new Vector2(0, 4.6f) };
    private float frozenUntil = -1;
    public bool Frozen => Time.time < frozenUntil;
    public void Freeze() => frozenUntil = Time.time + freezeDuration;
    public void Move(Vector2 home)
    {
        if (Frozen || track == null || track.Length < 2) return;
        float total = 0;
        for (int i = 0; i < track.Length; i++) total += Vector2.Distance(track[i], track[(i + 1) % track.Length]);
        if (total <= 0) return;
        float distance = Mathf.Repeat(Time.time * speed, total);
        for (int i = 0; i < track.Length; i++)
        {
            Vector2 from = track[i], to = track[(i + 1) % track.Length];
            float length = Vector2.Distance(from, to);
            if (length <= 0) continue;
            if (distance >= length) { distance -= length; continue; }
            Vector2 tangent = (to - from).normalized;
            transform.SetPositionAndRotation(home + from + tangent * distance, Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, tangent)));
            return;
        }
    }
}
