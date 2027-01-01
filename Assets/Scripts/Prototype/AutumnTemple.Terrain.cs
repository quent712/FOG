using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.U2D;

public sealed partial class AutumnTemple
{
    public static void CreateTempleTerrain(Transform parent, SpriteShape autumn, SpriteShape winter, Material material)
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

    }

    [SerializeField] private SpriteShape runnerFloorProfile;
    [SerializeField] private Material runnerFloorMaterial;

    [SerializeField] private Transform runnerLayout;
    [SerializeField, Min(1)] private float runnerAuthoringDuration = 134.608f;

    [SerializeField, HideInInspector] private Vector2[] runnerGrade = new Vector2[0];

    // X is playback time in seconds. Y is height above the scene's runner origin.
    public IReadOnlyList<Vector2> RunnerGrade => runnerGrade;

    // X is the time of the ledge. Y is the distance down to the next floor.
    [SerializeField, HideInInspector] private Vector2[] runnerDrops = new Vector2[0];
    public IReadOnlyList<Vector2> RunnerDrops => runnerDrops;

    public float RunnerDropDepthAt(float worldX, bool beforeLedge = false)
    {
        float depth = 0;
        foreach (var drop in runnerDrops)
        {
            float ledge = RunnerMarkerX(drop.x);
            if (worldX > ledge || (!beforeLedge && worldX == ledge)) depth += drop.y;
        }
        return depth;
    }

    public float RunnerGroundY(float worldX, bool beforeLedge = false)
    {
        float baseline = transform.position.y - RunnerDropDepthAt(worldX, beforeLedge);
        float time = RunnerSecondsAt(worldX);
        float previousTime = 0;
        float previousHeight = 0;
        foreach (var point in runnerGrade)
        {
            if (time <= point.x)
                return baseline + Mathf.Lerp(previousHeight, point.y,
                    Mathf.InverseLerp(previousTime, point.x, time));
            previousTime = point.x;
            previousHeight = point.y;
        }
        return baseline + previousHeight;
    }

    public Vector3 RunnerObstaclePosition(Kind kind, float x, float heightOffset = 0, Vector2 size = default)
    {
        float height = (kind == Kind.Root || kind == Kind.Bounce) && size.y > 0 ? size.y * .5f : RunnerObstacleHeight(kind);
        float y = RunnerGroundY(x) + height + heightOffset;
        if (kind == Kind.LowGate && scenePlayer != null && scenePlayer.TryGetComponent(out CapsuleCollider2D playerCapsule))
        {
            if (size.y <= 0) size = RunnerObstacleSize(kind, 1.2f);
            Vector2 capsuleSize = standingCapsuleSize == Vector2.zero ? playerCapsule.size : standingCapsuleSize;
            Vector3 scale = playerCapsule.transform.lossyScale;
            float reach = (size.x + capsuleSize.x * Mathf.Abs(scale.x)) * .5f;
            float left = x - reach;
            float right = x + reach;
            float floor = Mathf.Max(RunnerGroundY(left), RunnerGroundY(right));
            foreach (var point in runnerGrade)
            {
                float pointX = RunnerMarkerX(point.x);
                if (pointX > left && pointX < right)
                    floor = Mathf.Max(floor, RunnerGroundY(pointX, beforeLedge: true));
            }
            foreach (var drop in runnerDrops)
            {
                float ledge = RunnerMarkerX(drop.x);
                if (ledge > left && ledge <= right)
                    floor = Mathf.Max(floor, RunnerGroundY(ledge, beforeLedge: true));
            }
            // Reserve enough height across the whole beam, including the uphill side.
            const float crouchClearance = .15f;
            float minimumY = floor + CrouchedHeight(capsuleSize) * Mathf.Abs(scale.y) + crouchClearance + size.y * .5f;
            y = Mathf.Max(y, minimumY);
        }
        return new Vector3(x, y, transform.position.z);
    }

    public List<Vector3> RunnerFloorOutline(float left, float right)
    {
        var outline = new List<Vector3> { RunnerObstaclePosition(Kind.Gap, left) };
        foreach (var point in runnerGrade)
        {
            float x = RunnerMarkerX(point.x);
            if (x > left + .02f && x < right - .02f)
                outline.Add(new Vector3(x, RunnerGroundY(x), transform.position.z));
        }
        outline.Add(new Vector3(right, RunnerGroundY(right, beforeLedge: true), transform.position.z));
        return outline;
    }

    public bool IsRunnerScene => runnerScene;
    public Transform RunnerLayout => runnerLayout;
    public float RunnerAuthoringDuration => runnerAuthoringDuration;
    [SerializeField, HideInInspector] private float[] runnerManualMarkers = new float[0];
    public IReadOnlyList<float> RunnerManualMarkers => runnerManualMarkers;
    public float RunnerMarkerX(float seconds) => transform.position.x + seconds * RunnerSpeed;
    public float RunnerSecondsAt(float x) => (x - transform.position.x) / RunnerSpeed;

    public List<float> ReadRunnerMarkers() =>
        RunnerNotes(RunnerMidi.Read(runnerMidi.bytes), runnerAuthoringDuration);

    public IEnumerable<(Kind Kind, float Center, float Width)> DefaultRunnerLayout() =>
        RunnerCues(runnerAuthoringDuration, ReadRunnerMarkers(), transform.position.x);

    public static Vector2 RunnerObstacleSize(Kind kind, float width) =>
        new Vector2(width, kind == Kind.LowGate ? 2.8f : kind == Kind.Root ? .66f : kind == Kind.Bounce ? .34f : .15f);

    public static float RunnerObstacleHeight(Kind kind) =>
        kind == Kind.LowGate ? 2.37f : kind == Kind.Root ? .33f : 0;

    public static float RunnerContactMargin(Kind kind) =>
        kind == Kind.LowGate || kind == Kind.Bounce ? .33f : kind == Kind.Root ? .29f : 0;

    private IEnumerable<(Kind Kind, float Center, float Width)> RunnerLayoutCues()
    {
        if (runnerLayout == null)
        {
            foreach (var cue in RunnerCues(music.RunnerDuration, runnerNotes, runnerOrigin.x))
                yield return cue;
            yield break;
        }

        foreach (var marker in runnerLayout.GetComponentsInChildren<TempleProp>())
        {
            if (marker.kind == Kind.Gap || marker.kind == Kind.Root || marker.kind == Kind.LowGate)
                yield return (marker.kind, marker.transform.position.x, Mathf.Max(.12f, marker.size.x));
        }
    }

    public IEnumerable<(float Left, float Right)> RunnerFloorSpans(float duration, bool authoring)
    {
        var ledges = runnerDrops.Where(drop => drop.y != 0).Select(drop => RunnerMarkerX(drop.x)).OrderBy(x => x).ToArray();
        foreach (var span in RunnerFloorSpansWithoutDrops(duration, authoring))
        {
            float left = span.Left;
            foreach (float ledge in ledges)
            {
                if (ledge <= left || ledge >= span.Right) continue;
                if (ledge - left >= .05f) yield return (left, ledge);
                left = ledge;
            }
            if (span.Right - left >= .05f) yield return (left, span.Right);
        }
    }

    private IEnumerable<(float Left, float Right)> RunnerFloorSpansWithoutDrops(float duration, bool authoring)
    {
        var cues = authoring && runnerLayout == null ? DefaultRunnerLayout() : RunnerLayoutCues();
        float start = transform.position.x;
        float end = RunnerEnd(duration, start);
        float segmentStart = start - 5;
        foreach (var gap in cues.Where(cue => cue.Kind == Kind.Gap).OrderBy(cue => cue.Center - cue.Width * .5f))
        {
            float left = Mathf.Max(gap.Center - gap.Width * .5f, start + 2);
            float right = Mathf.Min(gap.Center + gap.Width * .5f, end - 2);
            if (right <= left || right <= segmentStart) continue;
            if (left - segmentStart >= .5f) yield return (segmentStart, left);
            segmentStart = right;
        }
        yield return (segmentStart, end);
    }

    private void BuildRunnerTerrain()
    {
        runnerOrigin = transform.position;
        runnerTrack = new GameObject("Musical runner terrain").transform;
        runnerTrack.SetParent(transform, true);

        foreach (var span in RunnerFloorSpans(music.RunnerDuration, false))
            AddRunnerFloor(span.Left, span.Right);
        Physics2D.SyncTransforms();
    }

    private void AddRunnerFloor(float left, float right)
    {
        var outline = RunnerFloorOutline(left, right);
        var center = RunnerObstaclePosition(Kind.Gap, (left + right) * .5f);
        var vertices = new Vector2[outline.Count * 2];
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 point = outline[i] - center;
            vertices[i] = point;
            vertices[vertices.Length - 1 - i] = point - Vector2.up * 1.5f;
        }
        AddTerrainPolygon(runnerTrack, "Rhythm floor", center, 1, vertices, runnerFloorProfile, runnerFloorMaterial, true);
    }

    private static float RunnerEnd(float duration, float start) => start + RunnerSpeed * duration + 8;

    // The attacks in Fog_autorun.mp3 peak about 30 ms after the MIDI notes.
    private const float TrackAttackOffset = .030f;

    private static List<float> RunnerNotes(RunnerMidi chart, float duration)
    {
        var notes = new List<float>();
        foreach (float note in chart.Notes)
        {
            float attack = note + TrackAttackOffset;
            if (attack < duration) notes.Add(attack);
        }
        return notes;
    }

    private static IEnumerable<(Kind Kind, float Center, float Width)> RunnerCues(float duration, List<float> notes, float start)
    {
        for (int i = 0; i < notes.Count; i++)
        {
            float note = notes[i];
            if (!IsRhythmicSection(note)) continue;
            float before = i == 0 ? note : note - notes[i - 1];
            float after = i == notes.Count - 1 ? duration - note : notes[i + 1] - note;
            float room = Mathf.Min(before, after);
            float impact = start + note * RunnerSpeed;
            int pattern = i % 8;
            bool duck = room < .82f || pattern == 2 || pattern == 5 || pattern == 7;
            if (duck)
            {
                float width = Mathf.Clamp(room * RunnerSpeed - .48f, .52f, 1.7f);
                yield return (Kind.LowGate, impact + width * .5f + .33f, width);
            }
            else if (room >= 1.05f && (pattern == 3 || pattern == 6))
            {
                const float gap = 2.65f;
                yield return (Kind.Gap, impact + gap * .5f, gap);
            }
            else yield return (Kind.Root, impact + .43f + .29f, .86f);
        }
    }

    // Keep the quieter opening of Fog_autorun.mp3 clear of obstacles.
    private static bool IsRhythmicSection(float seconds) => seconds >= 19.2f;

    private static void AddTerrainShape(Transform parent, string objectName, Vector2 center, Vector2 size,
        SpriteShape profile, Material material, bool winter)
    {
        // Shrink the tiles on thin pieces so the top and bottom trims have room.
        float scale = Mathf.Min(1, Mathf.Min(size.x, size.y) * .68f);
        Vector2 half = size / (2 * scale);
        var corners = new[]
        {
            new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y),
            new Vector2(half.x, half.y), new Vector2(half.x, -half.y)
        };
        AddTerrainPolygon(parent, objectName, center, scale, corners, profile, material, winter);
    }

    private static void AddTerrainPolygon(Transform parent, string objectName, Vector2 center, float scale,
        Vector2[] corners, SpriteShape profile, Material material, bool winter)
    {
        var terrain = new GameObject(objectName);
        terrain.SetActive(false);
        terrain.layer = 3;
        terrain.transform.SetParent(parent, false);
        terrain.transform.localPosition = center;
        terrain.transform.localScale = Vector3.one * scale;

        var controller = terrain.AddComponent<SpriteShapeController>();
        controller.spriteShape = profile;
        // AddComponent in Play Mode does not run the editor's Reset defaults.
        controller.splineDetail = (int)QualityDetail.High;
        controller.colliderDetail = (int)QualityDetail.High;
        controller.stretchTiling = 1;
        controller.fillPixelsPerUnit = winter ? 16 : 22;
        controller.autoUpdateCollider = true;
        controller.spline.Clear();
        for (int i = 0; i < corners.Length; i++) controller.spline.InsertPointAt(i, corners[i]);
        controller.spline.isOpenEnded = false;

        var renderer = controller.spriteShapeRenderer;
        renderer.sharedMaterials = new[] { material, material };
        renderer.sortingOrder = 1;
        if (winter) renderer.color = new Color(.8f, .9f, 1f);

        // Seed the scene collider until the Sprite Shape generates its spline outline.
        terrain.AddComponent<PolygonCollider2D>().SetPath(0, corners);
        if (objectName != "Rhythm floor" || corners.Length == 4 && Mathf.Approximately(corners[0].y, corners[1].y))
            RoundTerrainSpline(controller, objectName == "Rhythm floor" || objectName == HollowWallName);
        terrain.SetActive(true);
        controller.RefreshSpriteShape();
        if (Application.isPlaying)
        {
            // Prepare the mesh and collider before the player is placed on the runner floor.
            controller.BakeMesh().Complete();
            controller.BakeCollider();
        }
    }

    public static void RoundTerrainSpline(SpriteShapeController controller, bool preciseTop)
    {
        var spline = controller.spline;
        int count = spline.GetPointCount();
        if (count < 3 || spline.isOpenEnded) return;
        var corners = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            if (spline.GetTangentMode(i) != ShapeTangentMode.Linear) return;
            corners[i] = spline.GetPosition(i);
        }

        float scale = Mathf.Min(Mathf.Abs(controller.transform.lossyScale.x), Mathf.Abs(controller.transform.lossyScale.y));
        if (scale < .001f) return;
        float midHeight = 0;
        foreach (var corner in corners) midHeight += corner.y / count;
        spline.Clear();
        for (int i = 0; i < count; i++)
        {
            Vector3 corner = corners[i];
            Vector3 previous = corners[(i + count - 1) % count] - corner;
            Vector3 next = corners[(i + 1) % count] - corner;
            float radius = corner.y > midHeight ? (preciseTop ? .12f : .38f) : .55f;
            radius = Mathf.Min(radius / scale, Mathf.Min(previous.magnitude, next.magnitude) * .32f);
            Vector3 enter = previous.normalized * radius;
            Vector3 leave = next.normalized * radius;
            spline.InsertPointAt(2 * i, corner + enter);
            spline.InsertPointAt(2 * i + 1, corner + leave);
            spline.SetTangentMode(2 * i, ShapeTangentMode.Broken);
            spline.SetTangentMode(2 * i + 1, ShapeTangentMode.Broken);
            spline.SetRightTangent(2 * i, enter * -.55f);
            spline.SetLeftTangent(2 * i + 1, leave * -.55f);
        }
        spline.isOpenEnded = false;
        controller.RefreshSpriteShape();
    }
}
