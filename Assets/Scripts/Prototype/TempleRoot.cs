using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TempleProp))]
public sealed class TempleRoot : MonoBehaviour
{
    [SerializeField] private bool hurtsPlayer = true;
    [SerializeField] private bool destroysEnemies = true;
    public bool HurtsPlayer => hurtsPlayer;
    public bool HitsEnemy(Vector2 enemyPosition, Vector2 enemySize, Vector2 rootSize)
    {
        if (!destroysEnemies) return false;
        Vector2 delta = (Vector2)transform.position - enemyPosition;
        return Mathf.Abs(delta.x) < (rootSize.x + enemySize.x) * .5f &&
               Mathf.Abs(delta.y) < (rootSize.y + enemySize.y) * .5f;
    }
}
