using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;

public static class DeepForestIntegration
{
    private const string TemplePath = "Assets/Scenes/Autumn Temple.unity";
    private const string ForestPath = "Assets/Scenes/deep forest.unity";
    private const float ForestScale = .42f;
    private const float EntryX = 127.6f;
    private const float EntryHeight = 7;

    [MenuItem("Build/Insert Deep Forest before the Runner")]
    public static void Integrate()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var templeScene = EditorSceneManager.OpenScene(TemplePath);
        var temple = templeScene.GetRootGameObjects().Select(root => root.GetComponent<AutumnTemple>())
            .First(component => component != null);
        if (temple.transform.Find("Deep Forest") != null)
            throw new System.InvalidOperationException("Deep Forest is already in the Temple scene.");

        var portal = temple.GetComponentsInChildren<TempleProp>(true)
            .Single(marker => marker.kind == AutumnTemple.Kind.Runner);
        var approach = temple.GetComponentsInChildren<SpriteShapeController>(true)
            .Single(shape => shape.name == "Portal approach");
        var profile = approach.spriteShape;
        var material = approach.spriteShapeRenderer.sharedMaterial;
        var forestScene = EditorSceneManager.OpenScene(ForestPath, OpenSceneMode.Additive);
        var roots = forestScene.GetRootGameObjects();
        var ground = roots.SelectMany(root => root.GetComponentsInChildren<Tilemap>())
            .Single(tilemap => tilemap.name == "Ground");
        var samples = GetGroundSurface(ground);

        SceneManager.SetActiveScene(templeScene);
        var forest = new GameObject("Deep Forest").transform;
        forest.SetParent(temple.transform, false);
        var imported = new GameObject("Imported scenery").transform;
        imported.SetParent(forest, false);

        foreach (var root in roots)
        {
            SceneManager.MoveGameObjectToScene(root, templeScene);
            root.transform.SetParent(imported, false);
        }

        // A slope-limited trail connects the original tile terrain without editing its cells.
        var route = MakeTrail(samples);
        imported.localScale = Vector3.one * ForestScale;
        imported.localPosition = new Vector3(EntryX - samples[0].x * ForestScale,
            EntryHeight - route[0].y, 0);

        float lift = EntryHeight - route[0].y;
        for (int i = 0; i < route.Count; i++)
            route[i] += new Vector2(EntryX, lift);
        route.Insert(0, new Vector2(EntryX - 1.1f, EntryHeight));
        Vector2 exit = route[route.Count - 1] + Vector2.right * 2.8f;
        route.Add(exit);
        AddTrail(forest, "Forest trail", route, profile, material);

        var checkpoint = new GameObject("Forest checkpoint").AddComponent<TempleProp>();
        checkpoint.transform.SetParent(forest, false);
        checkpoint.transform.position = new Vector2(EntryX - .35f, EntryHeight + .66f);
        checkpoint.kind = AutumnTemple.Kind.ForestCheckpoint;
        checkpoint.size = new Vector2(1.3f, 2);
        TempleProp.EnsureProgressComponent(checkpoint.gameObject, checkpoint.kind);

        portal.transform.position = exit + new Vector2(-.65f, .9f);
        EditorSceneManager.CloseScene(forestScene, true);
        EditorSceneManager.MarkSceneDirty(templeScene);
        if (!EditorSceneManager.SaveScene(templeScene))
            throw new System.InvalidOperationException("Could not save the combined Temple scene.");
        Debug.Log($"Deep Forest inserted from x={EntryX:F1} to x={exit.x:F1}.");
    }

    private static List<Vector2> GetGroundSurface(Tilemap ground)
    {
        var bounds = ground.cellBounds;
        var samples = new List<Vector2>();
        for (int x = bounds.xMin; x < bounds.xMax; x++)
        {
            for (int y = bounds.yMax - 1; y >= bounds.yMin; y--)
            {
                if (!ground.HasTile(new Vector3Int(x, y, 0))) continue;
                samples.Add(ground.CellToWorld(new Vector3Int(x, y + 1, 0)));
                break;
            }
        }
        if (samples.Count < 2)
            throw new System.InvalidOperationException("Deep Forest ground has no usable tile surface.");
        return samples;
    }

    private static List<Vector2> MakeTrail(IReadOnlyList<Vector2> surface)
    {
        const float maxSlope = .82f;
        var route = new List<Vector2>(surface.Count);
        for (int i = 0; i < surface.Count; i++)
        {
            float x = surface[i].x;
            float y = surface[i].y;
            for (int j = 0; j < surface.Count; j++)
                y = Mathf.Max(y, surface[j].y - Mathf.Abs(surface[j].x - x) * maxSlope);

            var sample = new Vector2((x - surface[0].x) * ForestScale, y * ForestScale);
            if (route.Count >= 2)
            {
                Vector2 previous = route[route.Count - 1] - route[route.Count - 2];
                Vector2 next = sample - route[route.Count - 1];
                if (Mathf.Abs(previous.normalized.y - next.normalized.y) < .005f)
                    route.RemoveAt(route.Count - 1);
            }
            route.Add(sample);
        }
        return route;
    }

    private static void AddTrail(Transform parent, string name, List<Vector2> path, SpriteShape profile, Material material)
    {
        var root = new GameObject(name);
        root.SetActive(false);
        root.layer = 3;
        root.transform.SetParent(parent, false);
        root.transform.position = path[0];
        var controller = root.AddComponent<SpriteShapeController>();
        controller.spriteShape = profile;
        controller.fillPixelsPerUnit = 16;
        controller.autoUpdateCollider = false;
        controller.spline.Clear();

        var points = path.Select(point => point - path[0]).ToArray();
        for (int i = 0; i < points.Length; i++)
            controller.spline.InsertPointAt(i, points[i]);
        for (int i = points.Length - 1; i >= 0; i--)
            controller.spline.InsertPointAt(controller.spline.GetPointCount(), points[i] - Vector2.up * .74f);
        controller.spline.isOpenEnded = false;
        controller.spriteShapeRenderer.sharedMaterials = new[] { material, material };
        controller.spriteShapeRenderer.sortingOrder = 1;
        root.AddComponent<EdgeCollider2D>().points = points;
        root.SetActive(true);
        controller.RefreshSpriteShape();
    }
}
