using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleExit : MonoBehaviour
{
    [SerializeField, Min(0)] private float finishTolerance = .05f;

    public bool CanFinish(bool touching, bool running, float secondsRemaining)
    {
        return touching && running && secondsRemaining <= finishTolerance;
    }
}
