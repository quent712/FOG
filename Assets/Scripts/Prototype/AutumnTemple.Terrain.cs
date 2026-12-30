using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;

public sealed partial class AutumnTemple
{
    public static void CreateTempleTerrain(Transform parent, SpriteShape autumn, SpriteShape winter, Material material,
        TextAsset midi)
    {
        Transform terrain = new GameObject("Terrain • Sprite Shape").transform;
        terrain.SetParent(parent, false);

        AddTerrainShape(terrain, "Entrance", new Vector2(17, -1), new Vector2(50, 2), autumn, material, false);
        AddTerrainShape(terrain, "West wall", new Vector2(-8, 3), new Vector2(1.3f, 10), autumn, material, false);
        AddTerrainShape(terrain, "Lower temple", new Vector2(70, -1), new Vector2(50, 2), autumn, material, false);
        AddTerrainShape(terrain, "Sneeze balcony", new Vector2(19, 3.9f), new Vector2(4, .45f), autumn, material, false);
        AddTerrainShape(terrain, "Sanctuary step", new Vector2(48, 1.1f), new Vector2(3.2f, .55f), autumn, material, false);
        AddTerrainShape(terrain, "Sanctuary stairs", new Vector2(52.4f, 1.65f), new Vector2(3.2f, .52f), autumn, material, false);
        AddTerrainShape(terrain, "Sanctuary landing", new Vector2(55.45f, 2.12f), new Vector2(3, .52f), autumn, material, false);
        AddTerrainShape(terrain, "Upper sanctuary", new Vector2(59, 2.45f), new Vector2(4.5f, .5f), autumn, material, false);
        AddTerrainShape(terrain, "Shell left wall", new Vector2(64.3f, 3.4f), new Vector2(.42f, 3.9f), autumn, material, false);
        AddTerrainShape(terrain, "Shell right wall", new Vector2(70.7f, 3.4f), new Vector2(.42f, 3.9f), autumn, material, false);
        AddTerrainShape(terrain, "Shell ceiling", new Vector2(67.5f, 5.6f), new Vector2(6.8f, .45f), autumn, material, false);
        AddTerrainShape(terrain, "Portal approach", new Vector2(112, 6), new Vector2(33, 2), winter, material, true);
        AddTerrainShape(terrain, HollowWallName, new Vector2(95.75f, 3.5f), new Vector2(1.2f, 7), winter, material, true);

        var chart = RunnerMidi.Read(midi.bytes);
        float segmentStart = RunnerStart + 1.5f;
        foreach (var cue in RunnerCues(chart, RunnerNotes(chart)))
        {
            if (cue.Kind != Kind.Gap) continue;
            float left = cue.Center - cue.Width * .5f;
            AddRunnerFloor(terrain, segmentStart, left, winter, material);
            segmentStart = cue.Center + cue.Width * .5f;
        }
        AddRunnerFloor(terrain, segmentStart, RunnerEnd(chart), winter, material);
    }

    private static void AddRunnerFloor(Transform parent, float left, float right, SpriteShape profile, Material material)
    {
        AddTerrainShape(parent, "Rhythm floor", new Vector2((left + right) * .5f, 6.25f),
            new Vector2(right - left, 1.5f), profile, material, true);
    }

    private static float RunnerEnd(RunnerMidi chart) => RunnerStart + RunnerSpeed * chart.Duration + 8;

    private static List<float> RunnerNotes(RunnerMidi chart)
    {
        var notes = new List<float>(chart.Notes);
        // The outro repeats the same source passage as the FMOD stream export.
        foreach (float note in chart.Notes)
        {
            float replay = RunnerReplayStart + note - RunnerReplaySource;
            if (note >= RunnerReplaySource && replay > notes[notes.Count - 1] + .02f && replay < chart.Duration)
                notes.Add(replay);
        }
        return notes;
    }

    private static IEnumerable<(Kind Kind, float Center, float Width)> RunnerCues(RunnerMidi chart, List<float> notes)
    {
        float previousCue = float.NegativeInfinity;
        bool previousDuck = false;
        int obstacles = 0;
        foreach (float note in notes)
        {
            int pattern = obstacles % 8;
            bool duck = pattern == 2 || pattern == 4 || pattern == 5 || pattern == 7;
            float spacing = previousDuck ? (duck ? .46f : .65f) : .86f;
            if (note < 1 || note - previousCue < spacing || note > chart.Duration - 1) continue;

            float impact = RunnerStart + note * RunnerSpeed;
            if (duck)
            {
                float width = pattern == 5 ? 2 : 1.32f;
                yield return (Kind.LowGate, impact + width * .5f + .33f, width);
            }
            else if (pattern == 3 || pattern == 6)
            {
                const float gap = 2.65f;
                yield return (Kind.Gap, impact + gap * .5f, gap);
            }
            else yield return (Kind.Root, impact + .43f + .29f, .86f);

            previousCue = note;
            previousDuck = duck;
            obstacles++;
        }
    }

    private static void AddTerrainShape(Transform parent, string objectName, Vector2 center, Vector2 size,
        SpriteShape profile, Material material, bool winter)
    {
        var terrain = new GameObject(objectName);
        terrain.SetActive(false);
        terrain.layer = 3;
        terrain.transform.SetParent(parent, false);
        terrain.transform.localPosition = center;

        // Shrink the tiles on thin pieces so the top and bottom trims have room.
        float scale = Mathf.Min(1, Mathf.Min(size.x, size.y) * .68f);
        terrain.transform.localScale = Vector3.one * scale;
        Vector2 half = size / (2 * scale);
        var corners = new[]
        {
            new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y),
            new Vector2(half.x, half.y), new Vector2(half.x, -half.y)
        };

        var controller = terrain.AddComponent<SpriteShapeController>();
        controller.spriteShape = profile;
        controller.fillPixelsPerUnit = winter ? 16 : 22;
        controller.autoUpdateCollider = true;
        controller.spline.Clear();
        for (int i = 0; i < corners.Length; i++)
            controller.spline.InsertPointAt(i, corners[i]);
        controller.spline.isOpenEnded = false;
        for (int i = 0; i < corners.Length; i++)
            controller.spline.SetCorner(i, true);

        var renderer = controller.spriteShapeRenderer;
        renderer.sharedMaterials = new[] { material, material };
        renderer.sortingOrder = 1;
        if (winter) renderer.color = new Color(.8f, .9f, 1f);

        // Seed the scene collider until the Sprite Shape generates its spline outline.
        terrain.AddComponent<PolygonCollider2D>().SetPath(0, corners);
        terrain.SetActive(true);
        controller.RefreshSpriteShape();
    }
}
