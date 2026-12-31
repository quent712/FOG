using FMODUnity;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleFragment : MonoBehaviour
{
    [SerializeField, Min(0)] private float bobHeight = .15f;
    [SerializeField, Min(0)] private float bobSpeed = 3;

    public void Bob(Vector2 home, int phase)
    {
        transform.position = home + Vector2.up * (bobHeight * Mathf.Sin(Time.time * bobSpeed + phase));
    }

    public bool TryCollect(bool touching)
    {
        if (!touching) return false;
        if (TryGetComponent(out StudioParameterTrigger musicTrigger) && musicTrigger.isActiveAndEnabled)
            musicTrigger.TriggerParameters();
        gameObject.SetActive(false);
        return true;
    }
}
