using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleFogMan : TempleDispersible
{
    protected override Color Tint => new Color(.6f, .58f, .66f);
    [SerializeField] private bool hurtsPlayer = true;
    public bool HurtsPlayer => hurtsPlayer;
}
