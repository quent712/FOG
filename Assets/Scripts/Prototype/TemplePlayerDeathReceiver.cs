using UnityEngine;

[DisallowMultipleComponent]
public sealed class TemplePlayerDeathReceiver : MonoBehaviour
{
    internal AutumnTemple Temple { get; set; }

    // Legacy hazards send this message to the player's collider GameObject.
    public void Dead()
    {
        if (Temple != null) Temple.RequestRespawn();
    }
}
