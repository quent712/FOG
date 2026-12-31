using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleDoor : MonoBehaviour
{
    [SerializeField, Min(1)] private int requiredFragments = 3;

    public bool TryOpen(int fragments)
    {
        if (!gameObject.activeSelf || fragments < requiredFragments) return false;
        gameObject.SetActive(false);
        return true;
    }
}
