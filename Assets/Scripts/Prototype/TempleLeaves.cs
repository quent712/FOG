using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleLeaves : TempleDispersible
{
    protected override Color Tint => new Color(.98f, .61f, .29f);
}
