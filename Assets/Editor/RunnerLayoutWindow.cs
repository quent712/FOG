using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = AutumnTemple.Kind;

public sealed class RunnerLayoutWindow : EditorWindow
{
    private const string PrefabFolder = "Assets/Prefabs/Runner";
    private const string ScenePath = "Assets/Scenes/Musical Runner.unity";
    private const float MarkerSelectionTolerance = .002f;
    private const float LegacyMarkerTolerance = .075f;
    private const float DropSelectionTolerance = .02f;

    private AutumnTemple runner;
    private List<float> markers;
    private float cursor;
    private float offset;
    private bool showMarkers = true;
    private bool editGrade;
    private int selectedGrade = -1;
    private int selectedDrop;
    private float dropDepth = 2;
    private FMOD.Sound auditionSound;
    private FMOD.Channel auditionChannel;
    private double auditionEnds;
    private float auditionPosition;
    private string auditionError;
    private Vector2 scroll;
    private GameObject obstacleSource;
    private int obstacleMode;
    private Vector2 customObstacleSize = new Vector2(.86f, .66f);
    private static readonly Kind[] ObstacleModes = { Kind.Root, Kind.LowGate, Kind.Gap };
    private static readonly string[] ObstacleModeLabels = { "Saut", "Accroupi", "Trou" };

    [MenuItem("Tools/FOG/Runner LD")]
    private static void Open() => GetWindow<RunnerLayoutWindow>("Runner LD");

    private void OnEnable() => SceneView.duringSceneGui += DrawScene;
    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawScene;
        StopAudition();
    }

    private void RefreshRunner()
    {
        if (runner != null && runner.gameObject.scene == SceneManager.GetActiveScene()) return;
        var scene = SceneManager.GetActiveScene();
        runner = scene.IsValid()
            ? scene.GetRootGameObjects().Select(root => root.GetComponent<AutumnTemple>())
                .FirstOrDefault(candidate => candidate != null && candidate.IsRunnerScene)
            : null;
        markers = runner == null ? null : runner.ReadRunnerMarkers();
    }

    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("Quitte le Play Mode pour modifier le parcours.", MessageType.Info);
            return;
        }
        RefreshRunner();
        if (runner == null)
        {
            if (GUILayout.Button("Ouvrir Musical Runner") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
            return;
        }

        using (var view = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = view.scrollPosition;
            DrawLayoutControls();
        }
    }

    private void DrawLayoutControls()
    {
        EditorGUILayout.LabelField("Repère", FormatTime(cursor), EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        float time = EditorGUILayout.Slider("Temps (s)", cursor, 0, runner.RunnerAuthoringDuration);
        if (time != cursor) SelectCursor(time);
        showMarkers = EditorGUILayout.Toggle("Repères dans la scène", showMarkers);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Repère précédent")) StepMarker(-1);
            if (GUILayout.Button("Repère suivant")) StepMarker(1);
            if (GUILayout.Button("Cadrer")) FrameCursor();
        }

        DrawMarkerObstacles();
        EditorGUILayout.Space();
        DrawGradeControls();
        DrawDropControls();
        EditorGUILayout.Space();
        if (runner.RunnerLayout == null)
        {
            if (GUILayout.Button("Convertir le parcours généré en objets")) ConvertLayout(runner);
            if (GUILayout.Button("Partir d’un parcours vide")) EnsureLayout(runner);
        }

        using (new EditorGUI.DisabledScope(runner.RunnerLayout == null))
        {
            offset = EditorGUILayout.FloatField("Décalage (ms)", offset);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Saut")) AddAtCursor(Kind.Root, .86f);
                if (GUILayout.Button("Accroupi")) AddAtCursor(Kind.LowGate, 1.2f);
                if (GUILayout.Button("Trou")) AddAtCursor(Kind.Gap, 2.65f);
            }

            DrawCustomObstacle();

            var selected = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponent<TempleProp>() : null;
            if (selected != null && runner.RunnerLayout != null && selected.transform.IsChildOf(runner.RunnerLayout))
            {
                Vector2 size = EditorGUILayout.Vector2Field("Taille de l’obstacle", selected.size);
                size = new Vector2(Mathf.Max(.12f, size.x), Mathf.Max(.12f, size.y));
                if (size != selected.size)
                {
                    Undo.RecordObjects(new Object[] { selected, selected.transform }, "Redimensionner l’obstacle");
                    float x = selected.transform.position.x + (size.x - selected.size.x) * .5f;
                    selected.size = size;
                    selected.transform.position = runner.RunnerObstaclePosition(selected.kind, x, selected.runnerHeightOffset, size);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(selected);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(selected.transform);
                    EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
                    SceneView.RepaintAll();
                }
                if (selected.kind != Kind.Gap)
                {
                    float heightOffset = EditorGUILayout.FloatField("Hauteur au-dessus du sol", selected.runnerHeightOffset);
                    if (!Mathf.Approximately(heightOffset, selected.runnerHeightOffset))
                    {
                        Undo.RecordObjects(new Object[] { selected, selected.transform }, "Modifier la hauteur de l’obstacle");
                        selected.runnerHeightOffset = heightOffset;
                        selected.transform.position = runner.RunnerObstaclePosition(selected.kind, selected.transform.position.x, heightOffset, selected.size);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(selected);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(selected.transform);
                        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
                        SceneView.RepaintAll();
                    }
                }
                if (GUILayout.Button("Caler l’obstacle sélectionné"))
                {
                    Undo.RecordObjects(new Object[] { selected, selected.transform }, "Caler l’obstacle");
                    PlaceOnCursor(selected);
                    EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
                }
            }
        }

        EditorGUILayout.Space();
        if (GUILayout.Button(auditionChannel.hasHandle() ? "Arrêter l’écoute" : "Écouter autour du repère"))
        {
            if (auditionChannel.hasHandle()) StopAudition();
            else StartAudition();
        }
        if (!string.IsNullOrEmpty(auditionError))
            EditorGUILayout.HelpBox(auditionError, MessageType.Warning);

        if (GUILayout.Button("Tester depuis ici (3 s avant)"))
        {
            StopAudition();
            SessionState.SetFloat(AutumnTemple.RunnerPreviewKey, Mathf.Max(0, cursor - 3));
            EditorApplication.EnterPlaymode();
        }
    }

    private void DrawMarkerObstacles()
    {
        if (runner.RunnerLayout == null || !TryFindMarker(cursor, MarkerSelectionTolerance, out float time)) return;

        var obstacles = GetMarkerObstacles(time);
        EditorGUILayout.LabelField($"Obstacles du repère ({obstacles.Length})", EditorStyles.boldLabel);
        foreach (var obstacle in obstacles)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(obstacle.name, EditorStyles.miniButton))
                {
                    Selection.activeGameObject = obstacle.gameObject;
                    EditorGUIUtility.PingObject(obstacle);
                }
                if (GUILayout.Button("Retirer", GUILayout.Width(62)))
                {
                    RemoveMarkerObstacles(new[] { obstacle });
                    GUIUtility.ExitGUI();
                }
            }
        }

        if (obstacles.Length > 1 && GUILayout.Button("Retirer tous les obstacles du repère"))
        {
            RemoveMarkerObstacles(obstacles);
            GUIUtility.ExitGUI();
        }
    }

    private TempleProp[] GetMarkerObstacles(float time)
    {
        if (runner.RunnerLayout == null) return new TempleProp[0];
        return runner.RunnerLayout.GetComponentsInChildren<TempleProp>(true)
            .Where(item => item.kind == Kind.Root || item.kind == Kind.LowGate || item.kind == Kind.Gap)
            .Where(item => IsObstacleOnMarker(item, time)).ToArray();
    }

    private bool IsObstacleOnMarker(TempleProp item, float time)
    {
        if (item.runnerMarkerTime > 0) return Mathf.Abs(item.runnerMarkerTime - time) <= MarkerSelectionTolerance;

        // Older scenes only stored the obstacle position. Recover the beat from its contact edge.
        float contactX = item.transform.position.x - item.size.x * .5f - AutumnTemple.RunnerContactMargin(item.kind);
        return TryFindMarker(runner.RunnerSecondsAt(contactX), LegacyMarkerTolerance, out float nearest) &&
            Mathf.Abs(nearest - time) <= MarkerSelectionTolerance;
    }

    private bool TryFindMarker(float time, float tolerance, out float nearest)
    {
        nearest = 0;
        float distance = tolerance;
        foreach (float note in markers)
        {
            float candidate = Mathf.Abs(note - time);
            if (candidate > distance) continue;
            nearest = note;
            distance = candidate;
        }
        return nearest > 0;
    }

    private void RemoveMarkerObstacles(TempleProp[] obstacles)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Retirer les obstacles du repère");
        foreach (var obstacle in obstacles)
            Undo.DestroyObjectImmediate(obstacle.gameObject);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        SceneView.RepaintAll();
    }

    private void StartAudition()
    {
        auditionError = null;
        try
        {
            var system = FMODUnity.RuntimeManager.CoreSystem;
            var path = Path.Combine(Application.streamingAssetsPath, AutumnTemple.RunnerTrackPath);
            var result = system.createStream(path, FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, out auditionSound);
            if (result == FMOD.RESULT.OK)
                result = system.playSound(auditionSound, default, true, out auditionChannel);
            if (result == FMOD.RESULT.OK)
                result = auditionChannel.setPosition((uint)(Mathf.Max(0, cursor - 3) * 1000), FMOD.TIMEUNIT.MS);
            if (result == FMOD.RESULT.OK)
            {
                auditionChannel.setVolume(.53f);
                result = auditionChannel.setPaused(false);
            }
            if (result != FMOD.RESULT.OK)
            {
                auditionError = "Lecture FMOD indisponible : " + result;
                StopAudition();
                return;
            }
            auditionEnds = EditorApplication.timeSinceStartup + 7;
            EditorApplication.update += UpdateAudition;
        }
        catch (System.Exception exception)
        {
            auditionError = "Lecture FMOD indisponible : " + exception.Message;
            StopAudition();
        }
    }

    private void UpdateAudition()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup >= auditionEnds ||
            auditionChannel.getPosition(out uint milliseconds, FMOD.TIMEUNIT.MS) != FMOD.RESULT.OK)
        {
            StopAudition();
            return;
        }

        auditionPosition = milliseconds * .001f;
        FMODUnity.RuntimeManager.StudioSystem.update();
        SceneView.RepaintAll();
    }

    private void StopAudition()
    {
        EditorApplication.update -= UpdateAudition;
        if (auditionChannel.hasHandle()) auditionChannel.stop();
        auditionChannel.clearHandle();
        if (auditionSound.hasHandle()) auditionSound.release();
        auditionSound.clearHandle();
        SceneView.RepaintAll();
        Repaint();
    }

    private void DrawCustomObstacle()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Obstacle personnalisé", EditorStyles.boldLabel);
        obstacleSource = (GameObject)EditorGUILayout.ObjectField("GameObject ou prefab", obstacleSource, typeof(GameObject), true);
        int mode = EditorGUILayout.Popup("Comportement", obstacleMode, ObstacleModeLabels);
        if (mode != obstacleMode)
        {
            obstacleMode = mode;
            Kind kind = ObstacleModes[mode];
            customObstacleSize = AutumnTemple.RunnerObstacleSize(kind, kind == Kind.Gap ? 2.65f :
                kind == Kind.LowGate ? 1.2f : .86f);
        }
        customObstacleSize = EditorGUILayout.Vector2Field("Taille de la zone", customObstacleSize);
        using (new EditorGUI.DisabledScope(obstacleSource == null))
        {
            if (GUILayout.Button("Ajouter cet obstacle au repère"))
                AddCustomObstacle(obstacleSource, ObstacleModes[obstacleMode], customObstacleSize);
        }
    }

    private void AddCustomObstacle(GameObject source, Kind kind, Vector2 size)
    {
        var root = new GameObject(source.name);
        root.SetActive(false);
        root.transform.SetParent(runner.RunnerLayout, false);
        var marker = root.AddComponent<TempleProp>();
        marker.kind = kind;
        marker.size = new Vector2(Mathf.Max(.12f, size.x), Mathf.Max(.12f, size.y));

        var visual = Instantiate(source, root.transform, false);
        visual.name = source.name + " (visuel)";
        visual.transform.localPosition = Vector3.zero;
        visual.SetActive(true);

        // The copy supplies the art. The runner marker owns obstacles and collisions.
        foreach (var script in visual.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
            if (script != null && !(script is UnityEngine.U2D.SpriteShapeController))
                DestroyImmediate(script);
        foreach (var component in visual.GetComponentsInChildren<Component>(true).Reverse())
        {
            if (component is Collider2D || component is Collider || component is Joint2D || component is Joint ||
                component is Camera || component is AudioSource || component is AudioListener)
                DestroyImmediate(component);
        }
        foreach (var component in visual.GetComponentsInChildren<Component>(true).Reverse())
            if (component is Rigidbody2D || component is Rigidbody || component is ArticulationBody)
                DestroyImmediate(component);

        var renderers = visual.GetComponentsInChildren<Renderer>(true);
        marker.bakedVisuals = renderers.Length > 0;
        if (marker.bakedVisuals)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Vector3 center = root.transform.InverseTransformPoint(bounds.center);
            visual.transform.localPosition -= new Vector3(center.x, center.y, 0);
        }

        PlaceOnCursor(marker);
        root.SetActive(true);
        Undo.RegisterCreatedObjectUndo(root, "Ajouter un obstacle personnalisé");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        SceneView.RepaintAll();
    }

    private void AddAtCursor(Kind kind, float width)
    {
        var item = CreateMarker(runner.RunnerLayout, kind, width);
        PlaceOnCursor(item);
        Selection.activeGameObject = item.gameObject;
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
    }

    private void PlaceOnCursor(TempleProp item)
    {
        float x = runner.RunnerMarkerX(cursor + offset / 1000f) + item.size.x * .5f +
            AutumnTemple.RunnerContactMargin(item.kind);
        item.transform.position = runner.RunnerObstaclePosition(item.kind, x, item.runnerHeightOffset, item.size);
        item.runnerMarkerTime = TryFindMarker(cursor, MarkerSelectionTolerance, out float time) ? time : 0;
        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
    }

    private void StepMarker(int direction)
    {
        var candidates = direction > 0 ? markers : markers.AsEnumerable().Reverse();
        foreach (float time in candidates)
        {
            if ((time - cursor) * direction <= .001f) continue;
            SelectCursor(time);
            FrameCursor();
            break;
        }
        SceneView.RepaintAll();
    }

    private void FrameCursor()
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null) return;
        view.in2DMode = true;
        view.Frame(new Bounds(new Vector3(runner.RunnerMarkerX(cursor), runner.RunnerGroundY(runner.RunnerMarkerX(cursor)) + 1, 0),
            new Vector3(22, 7, .1f)), false);
    }

    private void DrawScene(SceneView view)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        RefreshRunner();
        if (runner == null) return;
        float z = runner.transform.position.z;
        Handles.color = new Color(.52f, .8f, .94f, .75f);
        foreach (var span in runner.RunnerFloorSpans(runner.RunnerAuthoringDuration, true))
            Handles.DrawAAPolyLine(3, runner.RunnerFloorOutline(span.Left, span.Right).ToArray());
        if (showMarkers) DrawMidiMarkers(view, z);
        if (editGrade)
        {
            DrawGradeHandles();
            DrawDropLedges();
        }
        DrawObstacleOutlines();
    }

    private void DrawMidiMarkers(SceneView view, float z)
    {
        foreach (float note in markers)
        {
            float x = runner.RunnerMarkerX(note);
            float y = runner.RunnerGroundY(x);
            Vector3 point = new Vector3(x, y + 3.9f, z);
            if (view.camera == null) continue;
            Vector3 viewport = view.camera.WorldToViewportPoint(point);
            if (viewport.z <= 0 || viewport.x < -.03f || viewport.x > 1.03f) continue;
            bool selected = Mathf.Abs(note - cursor) < .001f;
            Handles.color = selected ? Color.white : note < 19.2f
                ? new Color(.50f, .61f, .70f, .6f) : new Color(.42f, .82f, 1f, .8f);
            Handles.DrawLine(new Vector3(x, y, z), point);
            float size = HandleUtility.GetHandleSize(point) * .075f;
            if (Handles.Button(point, Quaternion.identity, size, size, Handles.DotHandleCap))
            {
                SelectCursor(note);
                Repaint();
                view.Repaint();
            }
        }
        Handles.color = Color.white;
        float cursorX = runner.RunnerMarkerX(cursor);
        var label = new Vector3(cursorX, runner.RunnerGroundY(cursorX) + 4.35f, z);
        Handles.Label(label, FormatTime(cursor));
        if (auditionChannel.hasHandle())
        {
            float x = runner.RunnerMarkerX(auditionPosition);
            float y = runner.RunnerGroundY(x);
            Handles.color = Color.yellow;
            Handles.DrawLine(new Vector3(x, y, z), new Vector3(x, y + 4.3f, z), 2);
        }
    }

    private void DrawObstacleOutlines()
    {
        if (runner.RunnerLayout == null) return;
        bool hasMarker = TryFindMarker(cursor, MarkerSelectionTolerance, out float time);
        foreach (var item in runner.RunnerLayout.GetComponentsInChildren<TempleProp>())
        {
            Vector3 center = runner.RunnerObstaclePosition(item.kind, item.transform.position.x, item.runnerHeightOffset, item.size);
            Handles.color = item.kind == Kind.Gap ? new Color(1f, .38f, .42f) :
                item.kind == Kind.LowGate ? new Color(1f, .61f, .28f) : new Color(.49f, .91f, .58f);
            if (hasMarker && IsObstacleOnMarker(item, time))
            {
                var half = new Vector3(item.size.x, item.size.y, 0) * .5f;
                Handles.DrawAAPolyLine(3, center - half, center + new Vector3(-half.x, half.y),
                    center + half, center + new Vector3(half.x, -half.y), center - half);
            }
            else Handles.DrawWireCube(center, new Vector3(item.size.x, item.size.y, .05f));
        }
    }

    private const float GradeSpacing = .25f;

    private void DrawGradeControls()
    {
        EditorGUI.BeginChangeCheck();
        editGrade = EditorGUILayout.ToggleLeft("Modifier le profil du sol", editGrade);
        if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
        if (!editGrade) return;

        if (GUILayout.Button("Ajouter un point de sol au curseur"))
        {
            var points = runner.RunnerGrade.ToList();
            float time = Mathf.Clamp(cursor, GradeSpacing, runner.RunnerAuthoringDuration);
            selectedGrade = points.FindIndex(point => Mathf.Abs(point.x - time) < GradeSpacing);
            if (selectedGrade < 0)
            {
                points.Add(new Vector2(time, runner.RunnerGroundY(runner.RunnerMarkerX(time)) + runner.RunnerDropDepthAt(runner.RunnerMarkerX(time)) - runner.transform.position.y));
                points.Sort((left, right) => left.x.CompareTo(right.x));
                selectedGrade = points.FindIndex(point => point.x == time);
                SetGrade(points, "Ajouter un point de sol");
            }
            SelectCursor(runner.RunnerGrade[selectedGrade].x);
            FrameCursor();
        }

        if (runner.RunnerGrade.Count == 0) return;
        var labels = runner.RunnerGrade.Select(point => FormatTime(point.x)).ToArray();
        selectedGrade = EditorGUILayout.Popup("Point de sol", Mathf.Clamp(selectedGrade, 0, labels.Length - 1), labels);
        Vector2 value = runner.RunnerGrade[selectedGrade];
        EditorGUI.BeginChangeCheck();
        float oldDepth = runner.RunnerDropDepthAt(runner.RunnerMarkerX(value.x));
        value.x = EditorGUILayout.FloatField("Temps du point (s)", value.x);
        float height = EditorGUILayout.FloatField("Hauteur du point", value.y - oldDepth);
        if (EditorGUI.EndChangeCheck())
        {
            value.y = height + runner.RunnerDropDepthAt(runner.RunnerMarkerX(value.x));
            MoveGradePoint(selectedGrade, value);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Cadrer le point"))
            {
                SelectCursor(runner.RunnerGrade[selectedGrade].x);
                FrameCursor();
            }
            if (GUILayout.Button("Supprimer le point"))
            {
                var points = runner.RunnerGrade.ToList();
                points.RemoveAt(selectedGrade);
                SetGrade(points, "Supprimer un point de sol");
            }
        }
    }

    private void DrawGradeHandles()
    {
        for (int i = 0; i < runner.RunnerGrade.Count; i++)
        {
            Vector2 point = runner.RunnerGrade[i];
            var position = runner.RunnerObstaclePosition(Kind.Gap, runner.RunnerMarkerX(point.x));
            Handles.color = i == selectedGrade ? Color.white : new Color(.46f, .94f, .65f);
            float size = HandleUtility.GetHandleSize(position) * .11f;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(position, Quaternion.identity, size, Vector3.zero, Handles.RectangleHandleCap);
            if (!EditorGUI.EndChangeCheck()) continue;

            selectedGrade = i;
            MoveGradePoint(i, new Vector2(runner.RunnerSecondsAt(moved.x),
                moved.y - runner.transform.position.y + runner.RunnerDropDepthAt(moved.x)));
            Repaint();
        }
    }

    private void MoveGradePoint(int index, Vector2 value)
    {
        var points = runner.RunnerGrade.ToList();
        float minimum = index == 0 ? GradeSpacing : points[index - 1].x + GradeSpacing;
        float maximum = index == points.Count - 1 ? runner.RunnerAuthoringDuration : points[index + 1].x - GradeSpacing;
        value.x = Mathf.Clamp(value.x, minimum, maximum);
        points[index] = value;
        SetGrade(points, "Déplacer un point de sol");
    }

    private void SetGrade(List<Vector2> points, string undoName) =>
        SetFloorProfile("runnerGrade", points, undoName);

    private void DrawDropControls()
    {
        if (!editGrade) return;
        dropDepth = EditorGUILayout.FloatField("Profondeur du décroché", dropDepth);
        EditorGUILayout.LabelField("Une valeur négative crée une marche montante.", EditorStyles.wordWrappedMiniLabel);
        if (GUILayout.Button("Ajouter un décroché au curseur"))
        {
            float time = Mathf.Clamp(cursor, .25f, runner.RunnerAuthoringDuration);
            var drops = runner.RunnerDrops.ToList();
            int existing = drops.FindIndex(drop => Mathf.Abs(drop.x - time) <= DropSelectionTolerance);
            if (existing >= 0) drops[existing] = new Vector2(drops[existing].x, dropDepth);
            else drops.Add(new Vector2(time, dropDepth));
            drops.Sort((left, right) => left.x.CompareTo(right.x));
            SetFloorProfile("runnerDrops", drops, "Ajouter un décroché");
            SelectCursor(time);
            FrameCursor();
        }

        if (runner.RunnerDrops.Count == 0) return;
        var labels = runner.RunnerDrops.Select(drop => FormatTime(drop.x)).ToArray();
        int previous = Mathf.Clamp(selectedDrop, 0, labels.Length - 1);
        selectedDrop = EditorGUILayout.Popup("Décroché", previous, labels);
        var selected = runner.RunnerDrops[selectedDrop];
        if (selectedDrop != previous) SelectCursor(selected.x);
        EditorGUI.BeginChangeCheck();
        float timeOfDrop = EditorGUILayout.FloatField("Temps du décroché (s)", selected.x);
        float depth = EditorGUILayout.FloatField("Hauteur de chute", selected.y);
        if (EditorGUI.EndChangeCheck())
        {
            var drops = runner.RunnerDrops.ToList();
            float minimum = selectedDrop == 0 ? .25f : drops[selectedDrop - 1].x + .02f;
            float maximum = selectedDrop == drops.Count - 1 ? runner.RunnerAuthoringDuration : drops[selectedDrop + 1].x - .02f;
            drops[selectedDrop] = new Vector2(Mathf.Clamp(timeOfDrop, minimum, maximum), depth);
            SetFloorProfile("runnerDrops", drops, "Modifier le décroché");
            if (Mathf.Abs(cursor - selected.x) <= DropSelectionTolerance)
                SelectCursor(drops[selectedDrop].x);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Cadrer le décroché"))
            {
                SelectCursor(selected.x);
                FrameCursor();
            }
            if (GUILayout.Button("Supprimer le décroché"))
            {
                var drops = runner.RunnerDrops.ToList();
                drops.RemoveAt(selectedDrop);
                SetFloorProfile("runnerDrops", drops, "Supprimer le décroché");
            }
        }
    }

    private void SelectCursor(float time)
    {
        cursor = time;
        float closest = DropSelectionTolerance;
        for (int i = 0; i < runner.RunnerDrops.Count; i++)
        {
            var drop = runner.RunnerDrops[i];
            float distance = Mathf.Abs(drop.x - time);
            if (distance > closest) continue;
            closest = distance;
            selectedDrop = i;
            dropDepth = drop.y;
        }
    }

    private void DrawDropLedges()
    {
        for (int i = 0; i < runner.RunnerDrops.Count; i++)
        {
            float x = runner.RunnerMarkerX(runner.RunnerDrops[i].x);
            var top = new Vector3(x, runner.RunnerGroundY(x, beforeLedge: true), runner.transform.position.z);
            var bottom = runner.RunnerObstaclePosition(Kind.Gap, x);
            Handles.color = i == selectedDrop ? Color.white : new Color(1f, .65f, .31f);
            Handles.DrawDottedLine(top, bottom, 4);
            Vector3 handle = (top + bottom) * .5f;
            float size = HandleUtility.GetHandleSize(handle) * .07f;
            if (Handles.Button(handle, Quaternion.identity, size, size, Handles.DotHandleCap))
            {
                SelectCursor(runner.RunnerDrops[i].x);
                Repaint();
                SceneView.RepaintAll();
            }
        }
    }

    private void SetFloorProfile(string property, List<Vector2> points, string undoName)
    {
        Undo.SetCurrentGroupName(undoName);
        var settings = new SerializedObject(runner);
        var grade = settings.FindProperty(property);
        grade.arraySize = points.Count;
        for (int i = 0; i < points.Count; i++)
            grade.GetArrayElementAtIndex(i).vector2Value = points[i];
        settings.ApplyModifiedProperties();

        if (runner.RunnerLayout != null)
        {
            foreach (var marker in runner.RunnerLayout.GetComponentsInChildren<TempleProp>(true))
            {
                Vector3 position = runner.RunnerObstaclePosition(marker.kind, marker.transform.position.x, marker.runnerHeightOffset, marker.size);
                if (marker.transform.position == position) continue;
                Undo.RecordObject(marker.transform, undoName);
                marker.transform.position = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(marker.transform);
            }
        }
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        SceneView.RepaintAll();
    }

    private static string FormatTime(float seconds) =>
        $"{(int)(seconds / 60):00}:{seconds % 60:00.000}";

    private static Transform EnsureLayout(AutumnTemple temple)
    {
        if (temple.RunnerLayout != null) return temple.RunnerLayout;
        var root = new GameObject("Obstacles du runner");
        Undo.RegisterCreatedObjectUndo(root, "Créer le parcours du runner");
        Undo.SetTransformParent(root.transform, temple.transform, "Rattacher le parcours au runner");
        root.transform.localPosition = Vector3.zero;
        var settings = new SerializedObject(temple);
        settings.FindProperty("runnerLayout").objectReferenceValue = root.transform;
        settings.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(temple.gameObject.scene);
        return root.transform;
    }

    public static void ConvertLayout(AutumnTemple temple)
    {
        if (temple.RunnerLayout != null) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Convertir le parcours du runner");
        var root = EnsureLayout(temple);
        foreach (var cue in temple.DefaultRunnerLayout())
        {
            var item = CreateMarker(root, cue.Kind, cue.Width);
            item.transform.position = temple.RunnerObstaclePosition(cue.Kind, cue.Center, size: item.size);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(temple.gameObject.scene);
    }

    private static TempleProp CreateMarker(Transform parent, Kind kind, float width)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{PrefabName(kind)}.prefab");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(instance, "Ajouter un obstacle");
        var marker = instance.GetComponent<TempleProp>();
        marker.size = AutumnTemple.RunnerObstacleSize(kind, width);
        PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
        return marker;
    }

    public static string PrefabName(Kind kind) =>
        kind == Kind.Gap ? "Trou" : kind == Kind.LowGate ? "Accroupi" : "Saut";
}

[CustomEditor(typeof(AutumnTemple))]
public sealed class RunnerLayoutInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var temple = (AutumnTemple)target;
        if (temple.IsRunnerScene && GUILayout.Button("Ouvrir Runner LD"))
            EditorWindow.GetWindow<RunnerLayoutWindow>("Runner LD");
        DrawDefaultInspector();
    }
}
