using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleMist : TempleDispersible
{
    protected override Color Tint => new Color(.6f, .58f, .66f);
}
