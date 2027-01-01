using UnityEngine;
using System;

public abstract class TempleDispersible : MonoBehaviour
{
    [SerializeField, Min(.01f)] private float disperseDuration = 1.15f;
    [SerializeField, Min(.001f)] private float emissionInterval = .045f;
    [SerializeField, Min(0)] private int wispCount = 6;
    [SerializeField, Min(0)] private int finalWispCount = 12;
    protected abstract Color Tint { get; }
    private float exposure, nextEmission;
    private SpriteRenderer[] parts;
    private Color[] colors;

    public void ResetDispersion()
    {
        exposure = 0;
        nextEmission = 0;
        if (parts != null)
        {
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].color = colors[i];
        }
        gameObject.SetActive(true);
    }

    public void Disperse(Vector2 aim, Action<Vector2, Vector2, Color, int> emit)
    {
        if (!gameObject.activeSelf) return;
        if (parts == null || parts.Length == 0)
        {
            parts = GetComponentsInChildren<SpriteRenderer>(true);
            Array.Sort(parts, (a, b) => b.transform.localPosition.y.CompareTo(a.transform.localPosition.y));
            colors = Array.ConvertAll(parts, part => part.color);
        }
        float duration = Mathf.Max(.01f, disperseDuration);
        exposure = Mathf.Min(duration, exposure + Time.fixedDeltaTime);
        float erosion = exposure / duration * parts.Length;
        for (int i = 0; i < parts.Length; i++)
        {
            Color color = colors[i];
            color.a *= 1 - Mathf.Clamp01(erosion - i);
            parts[i].color = color;
        }
        if (Time.time >= nextEmission)
        {
            nextEmission = Time.time + emissionInterval;
            Vector2 origin = parts.Length > 0 ? parts[Mathf.Min((int)erosion, parts.Length - 1)].transform.position : transform.position;
            emit?.Invoke(origin, aim, Tint, wispCount);
        }
        if (exposure < duration) return;
        emit?.Invoke(transform.position + Vector3.down * .6f, aim, Tint, finalWispCount);
        gameObject.SetActive(false);
    }
}
