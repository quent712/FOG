using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class AutumnTemple
{
    private static readonly Color Amber = new Color(.98f, .61f, .29f);
    private static readonly Color Ice = new Color(.59f, .89f, 1f);
    private static readonly Color Dust = new Color(.6f, .58f, .66f);
    private static readonly Color Ink = new Color(.097f, .085f, .13f);
    private static readonly Color Stone = new Color(.23f, .20f, .28f);
    private const string HollowWallName = "Mur creux";
    private Sprite square;
    private Sprite round;
    private Sprite diamond;
    private Sprite triangle;
    private Transform farLayer;
    private Transform nearLayer;
    private ParticleSystem motes;
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle captionStyle;
    private Texture2D panel;
    private Texture2D[] seasonIcons;
    private Transform runnerFog;
    private readonly System.Collections.Generic.List<SpriteRenderer> runnerLanterns =
        new System.Collections.Generic.List<SpriteRenderer>();
    private SpriteRenderer activeRunnerLantern;
    private GUIStyle iconBindingStyle;
    private readonly Dictionary<Sprite, float> spriteFootY = new Dictionary<Sprite, float>();

    private void UpdateHeroArt(bool crouching, bool grounded, float horizontal)
    {
        Sprite frame = hero;
        if (crouching && crouchFrame != null) frame = crouchFrame;
        else if (!grounded && jumpFrame != null) frame = jumpFrame;
        else if (runFrames.Length > 0 && (running || Mathf.Abs(horizontal) > .15f))
            frame = runFrames[Mathf.FloorToInt(Time.time * 14) % runFrames.Length];
        if (frame == null) frame = diamond;
        playerArt.sprite = frame;

        // The imported frame pivots leave different transparent margins below the feet.
        var graphic = playerArt.transform;
        Vector3 position = graphic.localPosition;
        float colliderBottom = capsule.offset.y - capsule.size.y * .5f;
        position.y = colliderBottom - SpriteFootY(frame) * graphic.localScale.y;
        graphic.localPosition = position;
    }

    private float SpriteFootY(Sprite frame)
    {
        if (spriteFootY.TryGetValue(frame, out float bottom)) return bottom;

        if (frame.texture.isReadable && !frame.packed && TryGetOpaqueBottom(frame, out bottom))
        {
            spriteFootY.Add(frame, bottom);
            return bottom;
        }

        var outline = new List<Vector2>();
        bottom = float.PositiveInfinity;
        for (int i = 0; i < frame.GetPhysicsShapeCount(); i++)
        {
            frame.GetPhysicsShape(i, outline);
            foreach (Vector2 point in outline) bottom = Mathf.Min(bottom, point.y);
        }
        if (float.IsPositiveInfinity(bottom))
        {
            foreach (Vector2 vertex in frame.vertices) bottom = Mathf.Min(bottom, vertex.y);
            if (float.IsPositiveInfinity(bottom)) bottom = frame.bounds.min.y;
        }
        spriteFootY.Add(frame, bottom);
        return bottom;
    }

    private static bool TryGetOpaqueBottom(Sprite frame, out float bottom)
    {
        Texture2D texture = frame.texture;
        Color32[] pixels = texture.GetPixels32();
        Rect rect = frame.rect;
        int left = Mathf.RoundToInt(rect.xMin);
        int right = Mathf.RoundToInt(rect.xMax);
        int start = Mathf.RoundToInt(rect.yMin);
        int end = Mathf.RoundToInt(rect.yMax);
        for (int y = start; y < end; y++)
        {
            int row = y * texture.width;
            for (int x = left; x < right; x++)
            {
                if (pixels[row + x].a < 128) continue;
                bottom = (y - start - frame.pivot.y) / frame.pixelsPerUnit;
                return true;
            }
        }
        bottom = 0;
        return false;
    }

    private void BuildTemple()
    {
        square = Shape("Rectangle", (x, y) => true);
        round = Shape("Circle", (x, y) => x * x + y * y <= 1);
        diamond = Shape("Diamond", (x, y) => Mathf.Abs(x) + Mathf.Abs(y) <= 1);
        triangle = Shape("Triangle", (x, y) => Mathf.Abs(x) <= (1 - y) * .5f);

        // Reuse the authored scene camera, even if it is not tagged yet.
        foreach (var candidate in Resources.FindObjectsOfTypeAll<Camera>())
        {
            if (candidate.gameObject.scene != gameObject.scene ||
                !candidate.gameObject.activeInHierarchy) continue;
            if (candidate.name == "Main Cam") { view = candidate; break; }
            if (candidate.CompareTag("MainCamera")) view = candidate;
        }
        if (view == null)
        {
            Debug.LogWarning("FOG: Main Cam not found; using fallback camera.", this);
            view = new GameObject("Temple camera").AddComponent<Camera>();
        }
        view.enabled = true;
        view.orthographic = true;
        view.orthographicSize = 5.3f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Ink;
        view.tag = "MainCamera";
        view.transform.rotation = Quaternion.identity;

        // The existing temple follow code owns the camera transform and lens.
        // Keep Cinemachine on the scene object, but avoid competing updates.
        foreach (var behaviour in view.GetComponents<MonoBehaviour>())
            if (behaviour != null && behaviour.GetType().Name == "CinemachineBrain")
                behaviour.enabled = false;

        var listener = view.GetComponent<AudioListener>();
        if (listener == null) listener = view.gameObject.AddComponent<AudioListener>();
        listener.enabled = true;
        var studioListener = view.GetComponent<FMODUnity.StudioListener>();
        if (studioListener == null) studioListener = view.gameObject.AddComponent<FMODUnity.StudioListener>();
        studioListener.enabled = true;

        // The authored background was 805 units ahead of a perspective camera.
        // Keep it attached and behind the gameplay after switching to 2D follow.
        var background = view.transform.Find("background");
        if (background != null)
        {
            var local = background.localPosition;
            local.z = 15f;
            background.localPosition = local;
            var renderer = background.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.sortingOrder = -100;
        }
        Debug.Log($"FOG: using camera {view.name}", view);

        var body = scenePlayer;
        player = body.GetComponent<Rigidbody2D>();
        player.gravityScale = 4;
        player.drag = 0;
        player.freezeRotation = true;
        player.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        player.interpolation = RigidbodyInterpolation2D.Interpolate;
        capsule = body.GetComponent<CapsuleCollider2D>();
        standingCapsuleSize = capsule.size;
        standingCapsuleOffset = capsule.offset;
        capsule.sharedMaterial = new PhysicsMaterial2D("FOG movement") { friction = 0 };
        playerArt = body.transform.Find("Graphics").GetComponent<SpriteRenderer>();
        playerArt.sortingOrder = 12;
        UpdateHeroArt(false, true, 0);

        RestorePosition(checkpoint);

        var particles = new GameObject("Season particles");
        motes = particles.AddComponent<ParticleSystem>();
        var main = motes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = .09f;
        var emission = motes.emission;
        emission.enabled = false;
        var shape = motes.shape;
        shape.enabled = false;
        var particlesRenderer = motes.GetComponent<ParticleSystemRenderer>();
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            var material = new Material(shader);
            material.mainTexture = round.texture;
            particlesRenderer.material = material;
        }
        main.maxParticles = 4096;
        particlesRenderer.sortingOrder = 20;
        motes.Play();


        var markers = Resources.FindObjectsOfTypeAll<TempleProp>();

        foreach (var marker in markers)
        {
            if (marker == null) continue;
            if (marker.gameObject.scene != gameObject.scene) continue;
            if (!marker.gameObject.activeInHierarchy) continue;
            bool authoredRunnerObstacle = runnerScene && runnerLayout != null && marker.transform.IsChildOf(runnerLayout);
            Vector3 position = authoredRunnerObstacle
                ? RunnerObstaclePosition(marker.kind, marker.transform.position.x, marker.runnerHeightOffset, marker.size)
                : marker.transform.position;
            if (marker.kind == Kind.Gap)
            {
                if (authoredRunnerObstacle) marker.transform.position = position;
                continue;
            }

            AddProp(
                marker.kind,
                position,
                marker.size,
                marker.bit,
                marker.transform.eulerAngles.z,
                marker.gameObject
            );

            Debug.Log($"FOG: Registered {marker.name}", marker);
        }
        Debug.Log($"FOG: registered {props.Count} manual props before runner generation.", this);
        if (runnerScene)
        {
            BuildRunnerTerrain();
            BuildRunner();
        }
        BuildParallax();
    }

    private void BuildRunner()
    {
        // Visual positions use world coordinates, even if the Temple root is moved.
        var runnerVisuals = new GameObject("Runner cues").transform;
        runnerVisuals.SetParent(transform, true);
        float end = RunnerEnd(music.RunnerDuration, runnerOrigin.x);
        foreach (float note in runnerNotes)
        {
            if (!IsRhythmicSection(note))
            {
                runnerLanterns.Add(null);
                continue;
            }
            float impact = runnerOrigin.x + note * RunnerSpeed;
            runnerLanterns.Add(Visual(runnerVisuals, "MIDI lantern", new Vector2(impact, RunnerGroundY(impact) + 1.70f),
                new Vector2(.18f, .48f), Ice, diamond, 4));
        }

        foreach (var cue in RunnerLayoutCues())
        {
            if (cue.Kind == Kind.LowGate)
            {
                if (runnerLayout == null) AddRunnerObstacle(cue.Kind, cue.Center, cue.Width);
                var marker = Visual(runnerVisuals, "Duck cue", new Vector2(cue.Center - 1.9f, RunnerGroundY(cue.Center - 1.9f) + .24f),
                    new Vector2(.52f, .28f), Amber, triangle, 4);
                marker.transform.localRotation = Quaternion.Euler(0, 0, 180);
            }
            else
            {
                if (runnerLayout == null && cue.Kind == Kind.Root) AddRunnerObstacle(cue.Kind, cue.Center, cue.Width);
                Visual(runnerVisuals, "Jump cue", new Vector2(cue.Center - 1.9f, RunnerGroundY(cue.Center - 1.9f) + .18f),
                    new Vector2(.48f, .24f), Ice, triangle, 4);
            }
        }
        for (float x = runnerOrigin.x; x < end; x += 19.2f)
        {
            Visual(runnerVisuals, "Runner column", new Vector2(x, RunnerGroundY(x) - 2), new Vector2(.34f, 9.2f), new Color(.18f, .25f, .34f), square, -3);
        }
        if (!props.Exists(prop => prop.Kind == Kind.Exit))
            AddProp(Kind.Exit, new Vector2(end - 7, RunnerGroundY(end - 7) + 1.25f), new Vector2(1.7f, 2.4f));
        runnerFog = new GameObject("Charging FOG").transform;
        runnerFog.SetParent(transform);
        Visual(runnerFog, "Fog body", new Vector2(-4.4f, 0), new Vector2(8.8f, 24),
            new Color(.07f, .046f, .095f, .98f), square, 15);
        for (int i = 0; i < 7; i++)
            Visual(runnerFog, "Rolling fog", new Vector2(-.83f - .29f * (i % 3), -6 + 2 * i),
                new Vector2(1.65f + .5f * (i % 3), 4.1f),
                new Color(.15f, .09f, .21f, .91f), round, 15);
        runnerFog.gameObject.SetActive(false);
    }

    private void AddRunnerObstacle(Kind kind, float x, float width)
    {
        Vector2 size = RunnerObstacleSize(kind, width);
        AddProp(kind, RunnerObstaclePosition(kind, x, size: size), size);
    }

    private void AddProp(Kind kind, Vector2 center, Vector2 size, int bit = 0, float rotation = 0, GameObject existing = null)
    {
        var item = existing != null ? existing : new GameObject(kind.ToString());
        if (existing == null) item.transform.SetParent(transform);
        item.transform.SetPositionAndRotation(center, Quaternion.Euler(0, 0, rotation));
        var prop = new Prop { Kind = kind, Transform = item.transform, Home = center, Size = size, Bit = bit };
        prop.Progress = TempleProp.EnsureProgressComponent(item, kind);
        if (existing == null && prop.Progress != null)
        {
            var marker = item.GetComponent<TempleProp>();
            marker.kind = kind;
            marker.size = size;
            marker.bit = bit;
        }
        if (kind == Kind.Sneezer)
            prop.Sneezer = item.GetComponent<Sneezer>() ?? item.AddComponent<Sneezer>();
        if (kind == Kind.Bounce)
            prop.Bounce = item.GetComponent<TempleBounce>() ?? item.AddComponent<TempleBounce>();
        if (kind == Kind.Root)
            prop.Root = item.GetComponent<TempleRoot>() ?? item.AddComponent<TempleRoot>();
        if (kind == Kind.Shell)
            prop.Shell = item.GetComponent<TempleShell>() ?? item.AddComponent<TempleShell>();
        props.Add(prop);
        bool hasBakedVisuals = existing != null && existing.GetComponent<TempleProp>().bakedVisuals
            && existing.GetComponentInChildren<Renderer>(true) != null;
        if (!hasBakedVisuals) BuildPropVisuals(prop);
        // Gameplay initialization is independent of the visual source.
        if (kind == Kind.Sneezer || kind == Kind.Bounce || kind == Kind.Door) Solid(prop);
        if (kind == Kind.FogMan) prop.Dispersible = item.GetComponent<TempleFogMan>() ?? item.AddComponent<TempleFogMan>();
        if (kind == Kind.Mist) prop.Dispersible = item.GetComponent<TempleMist>() ?? item.AddComponent<TempleMist>();
        if (kind == Kind.Leaves) prop.Dispersible = item.GetComponent<TempleLeaves>() ?? item.AddComponent<TempleLeaves>();
    }

    private void BuildPropVisuals(Prop prop)
    {
        var kind = prop.Kind;
        var size = prop.Size;
        var t = prop.Transform;
        var orange = new Color(.73f, .27f, .16f);
        var mist = new Color(.54f, .56f, .66f, .74f);
        var danger = new Color(.86f, .26f, .35f);
        switch (kind)
        {
            case Kind.Sneezer:
                Visual(t, "Mushroom", Vector2.zero, size, orange, round, 4);
                Visual(t, "Nose", new Vector2(.18f, .08f), new Vector2(.48f, .3f), Amber, round, 5);
                Eyes(t, size.x, Ink);
                break;
            case Kind.Root:
                for (int i = 0; i < 5; i++)
                    Visual(t, "Thorn", new Vector2((i - 2) * size.x / 5, -.02f), new Vector2(size.x / 3.3f, size.y), danger, triangle, 4);
                break;
            case Kind.LowGate:
                Visual(t, "Overhead beam", Vector2.zero, size, new Color(.26f, .14f, .22f), square, 4);
                Visual(t, "Warning edge", new Vector2(0, -size.y * .5f + .06f),
                    new Vector2(size.x, .12f), Amber, square, 5);
                for (int i = -1; i <= 1; i++)
                {
                    var tooth = Visual(t, "Amber chevron", new Vector2(i * size.x * .27f, -size.y * .5f + .23f),
                        new Vector2(.21f, .2f), Amber, triangle, 6);
                    tooth.transform.localRotation = Quaternion.Euler(0, 0, 180);
                }
                break;
            case Kind.Shell:
                Visual(t, "Shell", Vector2.zero, size, danger, round, 5);
                Visual(t, "Spines", Vector2.up * .32f, new Vector2(.75f, .35f), Amber, triangle, 6);
                Eyes(t, size.x, Ink);
                break;
            case Kind.FogMan:
                BuildFogMan(prop, mist, danger);
                break;
            case Kind.Bounce:
                Visual(t, "Spring", Vector2.zero, size, Amber, square, 5);
                Visual(t, "Launch direction", Vector2.up * .37f, new Vector2(.35f, .32f), Amber, triangle, 5);
                break;
            case Kind.Mist:
            case Kind.Leaves:
                for (int i = 0; i < 5; i++)
                    Visual(t, "Veil", new Vector2((i - 2) * size.x / 7, Mathf.Sin(i * 2) * size.y * .14f),
                        new Vector2(size.x * .55f, size.y * .76f), kind == Kind.Mist ? mist : orange,
                        kind == Kind.Leaves && leaves != null ? leaves : round, 10);

                break;
            case Kind.Fragment:
            case Kind.Winter:
                Color glow = kind == Kind.Winter ? Ice : Amber;
                Visual(t, "Glow", Vector2.zero, size * 1.65f, new Color(glow.r, glow.g, glow.b, .15f), round, 5);
                Visual(t, "Gem", Vector2.zero, size, glow, diamond, 7);
                Visual(t, "Glint", Vector2.up * .13f, size * .5f, Color.white, diamond, 8);
                break;
            case Kind.Door:
                Visual(t, "Frame", Vector2.zero, size, Amber, square, 3);
                Visual(t, "Door", Vector2.zero, new Vector2(size.x * .78f, size.y * .96f), Stone, square, 4);
                for (int i = -1; i <= 1; i++)
                    Visual(t, "Key socket", new Vector2(0, 1 + .6f * i), new Vector2(.32f, .4f), Ink, diamond, 5);
                break;
            case Kind.Runner:
            case Kind.Exit:
                Visual(t, "Portal", Vector2.zero, size, new Color(.5f, .8f, 1, .32f), round, 5);
                Visual(t, "Portal core", Vector2.zero, size * .65f, Ice, diamond, 6);
                break;
        }
    }

#if UNITY_EDITOR
    public void BakePropVisuals(TempleProp marker, Sprite[] shapes, Sprite leafSprite)
    {
        square = shapes[0]; round = shapes[1]; diamond = shapes[2]; triangle = shapes[3];
        leaves = leafSprite;
        BuildPropVisuals(new Prop { Kind = marker.kind, Transform = marker.transform, Size = marker.size, Bit = marker.bit });
    }
#endif

    private void BuildFogMan(Prop prop, Color mist, Color danger)
    {
        var root = prop.Transform;
        Visual(root, "Head wisp", new Vector2(.02f, .62f), new Vector2(.55f, .53f), mist, round, 7);
        Visual(root, "Crown wisp", new Vector2(.17f, .78f), new Vector2(.36f, .34f), mist, round, 6);
        for (int side = -1; side <= 1; side += 2)
        {
            Visual(root, "Eye glow", new Vector2(side * .10f, .62f), new Vector2(.075f, .10f), danger, round, 8);
            Visual(root, "Shoulder wisp", new Vector2(side * .22f, .28f), new Vector2(.38f, .37f), mist, round, 6);
            Visual(root, "Arm wisp", new Vector2(side * .37f, .04f), new Vector2(.27f, .42f), mist, round, 5);
            Visual(root, "Leg wisp", new Vector2(side * .15f, -.47f), new Vector2(.31f, .65f), mist, round, 6);
            Visual(root, "Ankle wisp", new Vector2(side * .19f, -.7f), new Vector2(.29f, .32f), mist, round, 5);
        }
        Visual(root, "Torso wisp", new Vector2(.02f, .06f), new Vector2(.54f, .7f),
            new Color(.34f, .35f, .47f, .9f), round, 6);

    }


    private void EmitFogWisps(Vector2 origin, Vector2 direction, Color tint, int count)
    {
        for (int i = 0; i < count; i++)
        {
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = origin + Random.insideUnitCircle * .19f,
                velocity = direction * Random.Range(2.4f, 5.3f) + Vector2.up * Random.Range(.35f, 1.65f),
                startColor = Color.Lerp(tint, Color.white, Random.Range(0f, .3f)),
                startSize = Random.Range(.045f, .14f),
                startLifetime = Random.Range(.35f, .85f)
            }, 1);
        }
    }

    private static void Solid(Prop prop)
    {
        prop.Transform.gameObject.layer = 3;
        var box = prop.Transform.GetComponent<BoxCollider2D>();
        if (box == null) box = prop.Transform.gameObject.AddComponent<BoxCollider2D>();
        box.enabled = true;
        box.isTrigger = false;
        box.offset = Vector2.zero;
        box.size = prop.Size;
        Physics2D.IgnoreLayerCollision(7, 3, false);

    }

    private void Eyes(Transform t, float width, Color color)
    {
        for (int i = -1; i <= 1; i += 2)
            Visual(t, "Eye", new Vector2(i * .16f * width, .13f), new Vector2(.09f, .11f), color, round, 8);
    }

    private void BuildParallax()
    {
        farLayer = new GameObject("Far forest parallax").transform;
        nearLayer = new GameObject("Temple parallax").transform;
        for (int i = -3; i <= 4; i++)
        {
            float x = i * 6;
            Visual(farLayer, "Mountain", new Vector2(x, -.1f), new Vector2(10, 11),
                new Color(.16f, .14f, .23f), triangle, -14);
            Visual(farLayer, "Mist", new Vector2(x + 2, 1), new Vector2(11, 2.3f),
                new Color(.27f, .25f, .36f, .22f), round, -13);
            Visual(nearLayer, "Forest silhouette", new Vector2(x + 2, 1), new Vector2(7, 8),
                new Color(.29f, .22f, .32f), tree != null ? tree : triangle, -11);
            Visual(nearLayer, "Pillar", new Vector2(x - 1, .4f), new Vector2(.51f, 8.8f),
                new Color(.24f, .19f, .27f), square, -10);
            Visual(nearLayer, "Lantern", new Vector2(x - 1, 3.4f), new Vector2(.24f, .46f), Amber, diamond, -9);
        }
    }

    private void LateUpdate()
    {
        var p = player.transform.position;
        float cameraY = running ? p.y + .85f : Mathf.Max(2.1f, p.y + .85f);
        Vector3 target = new Vector3(running ? RunnerFront + 2.1f : p.x + 2.3f, cameraY, -10);
        view.transform.position = Vector3.Lerp(view.transform.position, target, 1 - Mathf.Exp(-8 * Time.deltaTime));
        var eye = view.transform.position;
        if (running)
        {
            if (!runnerFog.gameObject.activeSelf) runnerFog.gameObject.SetActive(true);
            runnerFog.position = new Vector3(RunnerFogEdge, eye.y, 0);
            if (activeRunnerLantern != null)
                activeRunnerLantern.color = Color.Lerp(Ice, Color.white, snowPulse);
        }
        DrawHeldPower(p);
        RepositionParallax(farLayer, eye, .16f);
        RepositionParallax(nearLayer, eye, .34f);
        var tint = winterUnlocked ? new Color(.11f, .21f, .30f) : new Color(.30f, .18f, .23f);
        view.backgroundColor = Color.Lerp(Ink, tint, (fragments + (winterUnlocked ? 1 : 0)) / 4f);
    }

    private LineRenderer powerRange;
    private Material powerRangeMaterial;
    private float nextPowerWisps;

    private void DrawHeldPower(Vector2 position)
    {
        bool held = !mainMenu && !complete && !loadingRunner && Action("PowerAction").IsPressed();
        if (!held)
        {
            if (powerRange != null) powerRange.enabled = false;
            nextPowerWisps = 0;
            return;
        }

        if (powerRange == null)
        {
            powerRange = new GameObject("Power range").AddComponent<LineRenderer>();
            powerRange.transform.SetParent(transform);
            powerRange.useWorldSpace = false;
            powerRange.loop = true;
            powerRange.widthMultiplier = .045f;
            powerRange.sortingOrder = 14;
            powerRangeMaterial = new Material(Shader.Find("Sprites/Default"));
            powerRange.sharedMaterial = powerRangeMaterial;
            SetPowerRangeOutline();
        }

        Vector2 aim = PowerAim();
        Color tint = winterSelected ? Ice : Amber;
        powerRange.transform.SetPositionAndRotation(position,
            Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, aim)));
        Color edge = new Color(tint.r, tint.g, tint.b, .58f);
        powerRange.startColor = powerRange.endColor = edge;
        powerRange.enabled = true;

        if (Time.time < nextPowerWisps) return;
        nextPowerWisps = Time.time + .04f;
        const int count = 4;
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Quaternion.Euler(0, 0, Random.Range(-38f, 38f)) * aim;
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = position + direction * .35f,
                velocity = direction * Random.Range(4.5f, 6.8f),
                startColor = Color.Lerp(tint, Color.white, Random.value * .45f),
                startSize = Random.Range(.06f, .20f),
                startLifetime = Random.Range(.30f, .52f)
            }, 1);
        }
    }

    private void SetPowerRangeOutline()
    {
        float edge = Mathf.Acos(PowerAimDot);
        const int segments = 20;
        var points = new Vector3[(segments + 1) * 2];
        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments;
            float front = Mathf.Lerp(-edge, edge, t);
            float rear = Mathf.Lerp(edge, 2 * Mathf.PI - edge, t);
            points[i] = new Vector2(Mathf.Cos(front), Mathf.Sin(front)) * PowerRange;
            points[i + segments + 1] = new Vector2(Mathf.Cos(rear), Mathf.Sin(rear)) * PowerNearRange;
        }
        powerRange.positionCount = points.Length;
        powerRange.SetPositions(points);
    }

    private static void RepositionParallax(Transform layer, Vector3 eye, float factor)
    {
        float offset = Mathf.Repeat(eye.x * factor, 24);
        layer.position = new Vector3(eye.x - offset, eye.y * (1 - factor) - 2.4f, 0);
    }

    private static Sprite Shape(string name, System.Func<float, float, bool> inside)
    {
        const int size = 48;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name };
        texture.wrapMode = TextureWrapMode.Clamp;
        var colors = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                colors[y * size + x] = inside((x + .5f) * 2 / size - 1, (y + .5f) * 2 / size - 1)
                    ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
        texture.SetPixels32(colors);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, size);
    }

    private static SpriteRenderer Visual(Transform parent, string name, Vector2 localPosition, Vector2 size,
        Color color, Sprite sprite, int order)
    {
        var visual = new GameObject(name).AddComponent<SpriteRenderer>();
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = localPosition;
        visual.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
        visual.sprite = sprite;
        visual.color = color;
        visual.sortingOrder = order;
        return visual;
    }

    private void Burst(Vector2 center, Color color, int count)
    {
        if (motes == null) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Random.insideUnitCircle;
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = center + direction * .22f,
                velocity = direction * Random.Range(1.1f, 4f) + Vector2.up * .5f,
                startColor = color,
                startSize = Random.Range(.045f, .15f),
                startLifetime = Random.Range(.32f, .72f)
            }, 1);
        }
    }

    private void OnGUI()
    {
        if (titleStyle == null) CreateHudStyles();
        Matrix4x4 oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) * .5f,
            (Screen.height - 540 * scale) * .5f), Quaternion.identity, new Vector3(scale, scale, 1));
        if (mainMenu)
        {
            DrawMainMenu();
            GUI.matrix = oldMatrix;
            return;
        }

        Box(new Rect(22, 21, 352, 75), new Color(.05f, .045f, .08f, .85f));
        GUI.Label(new Rect(37, 28, 320, 38), running ? "FOG" :
            (english ? "FOG  /  Autumn Temple" : "FOG  /  Temple de l’Automne"), titleStyle);
        if (!running) GUI.Label(new Rect(38, 67, 325, 22), $"◇ {fragments}/3", bodyStyle);

        if (running)
        {
            Box(new Rect(582, 22, 356, 72), new Color(.05f, .045f, .08f, .85f));
            GUI.Label(new Rect(599, 30, 300, 30), english ? "WINTER RUN" : "COURSE DE L’HIVER", bodyStyle);
            Box(new Rect(600, 68, 315, 4), Stone);
            Box(new Rect(600, 68, 315 * runnerTime / music.RunnerDuration, 4), Ice);
            Box(new Rect(902, 42, 8 + snowPulse * 12, 8 + snowPulse * 12), Ice);
        }
        if (messageUntil > Time.time && !complete)
        {
            Box(new Rect(174, 423, 612, 42), new Color(.05f, .045f, .08f, Mathf.Min(.88f, messageUntil - Time.time)));
            GUI.Label(new Rect(184, 423, 592, 42), english ? messageEnglish : message, captionStyle);
        }
        Box(new Rect(22, 485, 710, 34), new Color(.05f, .045f, .08f, .9f));
        bool pad = Gamepad.current != null;
        string controlsText = running
            ? pad
                ? (english ? "Stick  Run / reverse    Cross  Jump    L2  Duck    Square  Dash    Options  Restart" :
                    "Stick  Courir / reculer    Croix  Sauter    L2  Se baisser    Carré  Dash    Options  Recommencer")
                : (english ? "A/D  Run / reverse    Space  Jump    S  Duck    Shift  Dash    R  Restart" :
                    "A/D  Courir / reculer    Espace  Sauter    S  Se baisser    Maj  Dash    R  Recommencer")
            : pad
                ? (english ? "Stick  Move    Cross  Jump    Circle  Power    Square  Dash    Share  FR/EN" :
                    "Stick  Bouger    Croix  Sauter    Rond  Pouvoir    Carré  Dash    Create  FR/EN")
                : (english ? "WASD  Move    Space  Jump    E  Power    Shift  Dash    Tab  FR/EN" :
                    "WASD  Bouger    Espace  Sauter    E  Pouvoir    Maj  Dash    Tab  FR/EN");
        GUI.Label(new Rect(32, 485, 690, 34), controlsText, captionStyle);
        DrawSeasonMedallions(pad);
        if (complete)
        {
            Box(new Rect(218, 183, 524, 173), new Color(.05f, .045f, .08f, .95f));
            GUI.Label(new Rect(239, 211, 480, 40), english ? "The temple has its colors back." :
                "Le temple a retrouvé ses couleurs.", captionStyle);
            GUI.Label(new Rect(239, 267, 480, 45), english ? "Demo complete  •  R / Options for main menu" :
                "Démo terminée  •  R / Options pour revenir au menu", captionStyle);
        }
        GUI.matrix = oldMatrix;
    }

    private void DrawMainMenu()
    {
        Box(new Rect(0, 0, 960, 540), new Color(.05f, .045f, .08f, .72f));
        Box(new Rect(260, 121, 440, 298), new Color(.05f, .045f, .08f, .97f));
        GUI.Label(new Rect(293, 149, 374, 38), "FOG", titleStyle);
        DrawMenuChoice(0, english ? "Play Autumn Temple" : "Jouer au Temple de l’Automne");
        DrawMenuChoice(1, english ? "Play the musical runner" : "Jouer au runner musical");
        GUI.Label(new Rect(293, 357, 374, 38), Gamepad.current != null
            ? (english ? "D-pad  /  Cross" : "Croix directionnelle  /  Croix")
            : (english ? "↑ ↓  /  Enter" : "↑ ↓  /  Entrée"), captionStyle);
    }

    private void DrawMenuChoice(int index, string label)
    {
        var rect = new Rect(293, 216 + index * 64, 374, 50);
        Color accent = index == 0 ? Amber : Ice;
        Box(rect, menuSelection == index ? accent : Stone);
        Box(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), Ink);
        var previousColor = GUI.contentColor;
        GUI.contentColor = menuSelection == index ? accent : Color.white;
        if (GUI.Button(rect, label, captionStyle)) BeginGame(index == 1);
        GUI.contentColor = previousColor;
    }

    private void CreateHudStyles()
    {
        panel = new Texture2D(1, 1);
        panel.SetPixel(0, 0, Color.white);
        panel.Apply();
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = Color.white;
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        bodyStyle.normal.textColor = Amber;
        captionStyle = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter };
        captionStyle.normal.textColor = Color.white;
        iconBindingStyle = new GUIStyle(captionStyle) { fontSize = 11 };
        seasonIcons = new[]
        {
            Shape("Autumn pictogram", (x, y) => Mathf.Abs(x) + Mathf.Abs(y) * .75f < .67f ||
                (Mathf.Abs(x) < .07f && y > -.92f && y < -.35f)).texture,
            Shape("Winter pictogram", (x, y) => RadialIcon(x, y, 6, true)).texture,
            Shape("Spring pictogram", (x, y) => RadialIcon(x, y, 5, false)).texture,
            Shape("Summer pictogram", (x, y) =>
                x * x + y * y < .29f || RadialIcon(x, y, 8, true)).texture
        };
    }

    private static bool RadialIcon(float x, float y, int spokes, bool straight)
    {
        float radius = Mathf.Sqrt(x * x + y * y);
        float angle = Mathf.Atan2(y, x);
        if (!straight) return radius < .52f + .23f * Mathf.Cos(angle * spokes);
        return radius < .84f && Mathf.Abs(Mathf.Sin(angle * spokes * .5f)) * radius < .16f;
    }

    private void DrawSeasonMedallions(bool pad)
    {
        var old = GUI.color;
        for (int i = 0; i < seasonIcons.Length; i++)
        {
            bool selected = i == (winterSelected ? 1 : 0);
            bool unlocked = i == 0 || (i == 1 && winterUnlocked);
            Color ink = !unlocked ? new Color(.43f, .41f, .48f) : i == 0 ? Amber : Ice;
            float diameter = selected ? 48 : 36;
            float x = 764 + i * 48;
            float y = selected ? 472 : 481;
            GUI.color = ink;
            GUI.DrawTexture(new Rect(x - diameter * .5f, y - diameter * .5f, diameter, diameter), round.texture);
            GUI.color = new Color(.095f, .075f, .14f, .98f);
            GUI.DrawTexture(new Rect(x - diameter * .5f + 2, y - diameter * .5f + 2, diameter - 4, diameter - 4), round.texture);
            GUI.color = ink;
            float glyph = diameter * .67f;
            GUI.DrawTexture(new Rect(x - glyph * .5f, y - glyph * .5f, glyph, glyph), seasonIcons[i]);
            GUI.color = Color.white;
            if (i < 2)
                GUI.Label(new Rect(x - 19, 501, 38, 16), i == 0 ? (pad ? "R1" : "F") : (pad ? "L1" : "Z"), iconBindingStyle);
        }
        GUI.color = old;
    }

    private void Box(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, panel);
        GUI.color = previous;
    }
}
