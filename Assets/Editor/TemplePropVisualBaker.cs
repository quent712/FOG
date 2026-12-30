using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.IO;

public static class TemplePropVisualBaker
{
    const string Folder = "Assets/Prefabs/Temple Props";
    [MenuItem("Tools/FOG/Bake Temple Prop Visuals")]
    public static void Bake()
    {
        var shapes = new Sprite[4];
        string[] names = { "Rectangle", "Circle", "Diamond", "Triangle" };
        for (int i = 0; i < 4; i++)
        {
            string path = Folder + "/Shape_" + names[i] + ".png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(48, 48, TextureFormat.RGBA32, false);
                for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++)
                {
                    float a = (x + .5f) / 24f - 1, b = (y + .5f) / 24f - 1;
                    bool inside = i == 0 || (i == 1 && a*a+b*b <= 1) || (i == 2 && Mathf.Abs(a)+Mathf.Abs(b)<=1) || (i == 3 && Mathf.Abs(a)<=(1-b)*.5f);
                    tex.SetPixel(x,y,inside ? Color.white : Color.clear);
                }
                tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 48; var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.mipmapEnabled = false; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport(); shapes[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        var leaf = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Sprite/TAS_DE_FEUILLE.png");
        var temp = new GameObject("Temporary visual baker");
        temp.hideFlags = HideFlags.HideAndDontSave;
        var temple = temp.AddComponent<AutumnTemple>();
        try
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[]{Folder}))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try { var marker = root.GetComponent<TempleProp>(); if (marker != null) { BakeOne(temple, marker, shapes, leaf); PrefabUtility.SaveAsPrefabAsset(root,path); } }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (var marker in Resources.FindObjectsOfTypeAll<TempleProp>().Where(m => m.gameObject.scene.IsValid() && m.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(m)).ToArray())
            {
                if (marker.bakedVisuals) continue;
                Undo.RegisterFullObjectHierarchyUndo(marker.gameObject,"Bake temple visuals");
                BakeOne(temple,marker,shapes,leaf);
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                EditorSceneManager.MarkSceneDirty(marker.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("FOG: visuals baked. Save your scene (Ctrl+S).");
        }
        finally { Object.DestroyImmediate(temp); }
    }
    static void BakeOne(AutumnTemple temple, TempleProp marker, Sprite[] shapes, Sprite leaf)
    {
        if (marker.bakedVisuals) return;
        temple.BakePropVisuals(marker,shapes,leaf);
        marker.bakedVisuals = true;
        EditorUtility.SetDirty(marker);
    }
}
