using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

public static class AutumnTempleScene
{
    private const string ScenePath = "Assets/Scenes/Autumn Temple.unity";

    [MenuItem("Build/Author Autumn Temple Scene")]
    public static void Author()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var temple = new GameObject("Temple de l'Automne").AddComponent<AutumnTemple>();
        var settings = new SerializedObject(temple);
        var autumn = AssetDatabase.LoadAssetAtPath<SpriteShape>("Assets/archives/Sprites/Terrain/autumn-color.asset");
        var winter = AssetDatabase.LoadAssetAtPath<SpriteShape>("Assets/shapes/deep forest.asset");
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/interactives/Terrain (mur).prefab");
        var material = wall.GetComponent<SpriteShapeRenderer>().sharedMaterial;
        if (autumn == null || winter == null || material == null)
            throw new System.InvalidOperationException("The existing terrain profiles and material are required.");
        var midi = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Audio/Autumn Temple/FOG_autorun.bytes");
        AutumnTemple.CreateTempleTerrain(temple.transform, autumn, winter, material, midi);
        Place(temple.transform, AutumnTemple.Kind.Leaves, 6.0f, 0.82f, 3.2f, 1.75f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Fragment, 6.0f, 0.78f, 0.6f, 0.7f, 1, 0f);
        Place(temple.transform, AutumnTemple.Kind.Sneezer, 14.0f, 0.48f, 1.8f, 0.94f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Fragment, 18.0f, 4.65f, 0.65f, 0.8f, 2, 0f);
        Place(temple.transform, AutumnTemple.Kind.Root, 25.5f, 0.38f, 1.25f, 0.76f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.FogMan, 32.0f, 0.91f, 0.95f, 1.8f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Bounce, 40.6f, 0.1f, 2.35f, 0.34f, 0, -32.0f);
        Place(temple.transform, AutumnTemple.Kind.Root, 44.0f, -3.0f, 6.0f, 2.0f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Shell, 65.0f, 0.55f, 0.9f, 0.75f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Mist, 59.0f, 3.35f, 4.2f, 1.65f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Fragment, 59.0f, 3.35f, 0.65f, 0.8f, 4, 0f);
        Place(temple.transform, AutumnTemple.Kind.Door, 77.0f, 3.0f, 1.05f, 6.0f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Winter, 86.0f, 0.9f, 1.0f, 1.3f, 0, 0f);
        Place(temple.transform, AutumnTemple.Kind.Runner, 126.2f, 7.9f, 1.15f, 2.25f, 0, 0f);
        Reference<InputActionAsset>(settings, "controls", "Assets/Inputs/Player.inputactions");
        Reference<Sprite>(settings, "hero", "Assets/Animations/PP/PP neutre/pixel-Pose1-color.png");
        Reference<Sprite>(settings, "jumpFrame", "Assets/Animations/PP/PP jump/Jump.png");
        Reference<Sprite>(settings, "crouchFrame", "Assets/Animations/PP/PP slide/Slide1.png");
        var frames = settings.FindProperty("runFrames");
        frames.arraySize = 8;
        for (int i = 0; i < frames.arraySize; i++)
            frames.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(
                $"Assets/Animations/PP/PP run/pixel-Course{i + 1}.png");
        Reference<Sprite>(settings, "tree", "Assets/Images/Sprite/grand_arbre_dominant_magique_blue.png");
        Reference<Sprite>(settings, "leaves", "Assets/Images/Sprite/TAS_DE_FEUILLE.png");
        Reference<AudioClip>(settings, "autumnPowerSound", "Assets/Audio/Autumn Temple/Autumn Power.ogg");
        Reference<AudioClip>(settings, "winterPowerSound", "Assets/Audio/Autumn Temple/Winter Power.ogg");
        Reference<AudioClip>(settings, "autumnDashSound", "Assets/Audio/Autumn Temple/Autumn Dash.ogg");
        Reference<AudioClip>(settings, "winterDashSound", "Assets/Audio/Autumn Temple/Winter Dash.ogg");
        settings.FindProperty("runnerMidi").objectReferenceValue = midi;
        Clips(settings, "sounds",
            Clip("Pas_1", "Jump"), Clip("Pas_2", "Step"), Clip("Collectable_bruit", "Fragment"),
            Clip("Touche", "Interact"), Clip("SD_Die2", "Death"));
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new System.InvalidOperationException("Could not save Autumn Temple.");

        var others = EditorBuildSettings.scenes.Where(entry => entry.path != ScenePath)
            .Select(entry => new EditorBuildSettingsScene(entry.path, false));
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }.Concat(others).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Authored Autumn Temple and selected it as the startup scene.");
    }

    private static void Place(Transform parent, AutumnTemple.Kind kind, float x, float y, float w, float h, int bit, float rotation)
    {
        var marker = new GameObject(kind.ToString()).AddComponent<TempleProp>();
        marker.transform.SetParent(parent);
        marker.transform.SetPositionAndRotation(new Vector3(x, y, 0), Quaternion.Euler(0, 0, rotation));
        marker.kind = kind;
        marker.size = new Vector2(w, h);
        marker.bit = bit;
    }

    private static void Reference<T>(SerializedObject settings, string property, string path) where T : Object
    {
        settings.FindProperty(property).objectReferenceValue = AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static AudioClip Track(string name, string fallback)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Autumn Temple/" + name + ".ogg");
        return clip != null ? clip : AssetDatabase.LoadAssetAtPath<AudioClip>(fallback);
    }

    private static AudioClip Clip(string original, string name)
    {
        return Track(name, "Assets/archives/Audio/" + original + ".mp3");
    }

    private static void Clips(SerializedObject settings, string property, params AudioClip[] clips)
    {
        var array = settings.FindProperty(property);
        array.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
    }
}
