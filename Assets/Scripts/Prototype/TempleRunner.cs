using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleRunner : MonoBehaviour
{
    [SerializeField] private bool requiresWinter = true;

    public bool CanEnter(bool touching, bool winterUnlocked, bool running)
    {
        return touching && !running && (!requiresWinter || winterUnlocked);
    }
}
