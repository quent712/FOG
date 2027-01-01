using UnityEngine;

public sealed class TempleSeasonEffects : MonoBehaviour
{
    [SerializeField] private Transform autumnAim;
    [SerializeField] private Transform winterAim;
    [SerializeField] private ParticleSystem autumnAction;
    [SerializeField] private ParticleSystem winterAction;
    [SerializeField] private ParticleSystem autumnAura;
    [SerializeField] private ParticleSystem winterAura;
    [SerializeField] private LineRenderer autumnRange;
    [SerializeField] private Transform winterRange;
    [SerializeField] private Vector2 autumnOffset;
    [SerializeField] private Vector2 autumnSize;
    [SerializeField] private float winterReach;
    [SerializeField] private AudioClip autumnSound;
    [SerializeField] private AudioClip winterSound;
    [SerializeField] private AudioClip autumnDashSound;
    [SerializeField] private Sprite autumnDashFrame;

    private const int WindTrailCount = 8;
    private const int WindTrailPoints = 7;
    private readonly LineRenderer[] windTrails = new LineRenderer[WindTrailCount];
    private float windTime;

    public AudioClip PowerSound(bool winter) => winter ? winterSound : autumnSound;
    public AudioClip AutumnDashSound => autumnDashSound;
    public Sprite AutumnDashFrame => autumnDashFrame;

    private void Awake()
    {
        if (autumnAction != null) autumnAction.gameObject.SetActive(false);
        CreateWindTrails();
        SetEmission(winterAction, false);
        SetEmission(autumnAura, false);
        SetEmission(winterAura, false);
        autumnRange.enabled = false;
        winterRange.gameObject.SetActive(false);
    }

    public void Show(Vector2 position, Vector2 aim, bool winter, bool held, bool active)
    {
        transform.position = position;
        float angle = Vector2.SignedAngle(Vector2.right, aim);
        autumnAim.rotation = Quaternion.Euler(0, 0, angle - 90);
        winterAim.rotation = Quaternion.Euler(0, 0, angle - 90);
        autumnRange.transform.rotation = Quaternion.Euler(0, 0, angle);
        winterRange.rotation = Quaternion.Euler(0, 0, angle - 90);
        SetEmission(autumnAura, active && !winter);
        SetEmission(winterAura, active && winter);
        DrawAutumnWind(held && !winter);
        SetEmission(winterAction, held && winter);
        if (winterRange.gameObject.activeSelf != (held && winter))
            winterRange.gameObject.SetActive(held && winter);
    }

    private void CreateWindTrails()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(.98f, .58f, .28f), 0),
                    new GradientColorKey(new Color(1f, .9f, .68f), 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.72f, .6f),
                    new GradientAlphaKey(0, 1) });

        for (int i = 0; i < windTrails.Length; i++)
        {
            var trail = new GameObject("Autumn wind trail").AddComponent<LineRenderer>();
            trail.transform.SetParent(autumnRange.transform, false);
            trail.useWorldSpace = false;
            trail.sharedMaterial = autumnRange.sharedMaterial;
            trail.sortingLayerID = autumnRange.sortingLayerID;
            trail.sortingOrder = autumnRange.sortingOrder + 1;
            trail.widthMultiplier = i % 3 == 0 ? .045f : .025f;
            trail.colorGradient = gradient;
            trail.positionCount = WindTrailPoints;
            trail.enabled = false;
            windTrails[i] = trail;
        }
    }

    private void DrawAutumnWind(bool visible)
    {
        windTime = visible ? windTime + Time.deltaTime : 0;
        Vector2 inset = Vector2.one * .025f;
        Vector2 min = autumnOffset - autumnSize * .5f + inset;
        Vector2 max = autumnOffset + autumnSize * .5f - inset;
        for (int i = 0; i < windTrails.Length; i++)
        {
            var trail = windTrails[i];
            trail.enabled = visible;
            if (!visible) continue;

            float phase = Mathf.Repeat(windTime * (1.1f + i % 3 * .15f) + i * .383f, 1);
            float length = autumnSize.x * (.18f + i % 3 * .075f);
            float head = Mathf.Lerp(min.x, max.x + length, phase);
            float lane = Mathf.Lerp(min.y, max.y, (i + .5f) / windTrails.Length);
            for (int j = 0; j < WindTrailPoints; j++)
            {
                float t = j / (WindTrailPoints - 1f);
                float x = Mathf.Clamp(head - length * (1 - t), min.x, max.x);
                float ripple = Mathf.Sin(phase * 9 + t * 5 + i) * autumnSize.y * .075f;
                trail.SetPosition(j, new Vector3(x, Mathf.Clamp(lane + ripple, min.y, max.y), 0));
            }
        }
    }

    public bool Reaches(Vector2 delta, Vector2 aim, bool winter)
    {
        float forward = Vector2.Dot(delta, aim);
        float side = Vector2.Dot(delta, Vector2.Perpendicular(aim));
        if (winter) return forward >= 0 && side >= 0 && forward + side <= winterReach;

        Vector2 local = new Vector2(forward, side) - autumnOffset;
        return Mathf.Abs(local.x) <= autumnSize.x * .5f && Mathf.Abs(local.y) <= autumnSize.y * .5f;
    }

    private static void SetEmission(ParticleSystem particles, bool enabled)
    {
        if (particles == null) return;
        var emission = particles.emission;
        if (emission.enabled != enabled) emission.enabled = enabled;
    }
}
