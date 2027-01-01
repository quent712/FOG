using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed partial class AutumnTemple : MonoBehaviour
{
    [SerializeField] private GameObject scenePlayer;
    [SerializeField] private InputActionAsset controls;
    [SerializeField] private Sprite hero;
    [SerializeField] private Sprite[] runFrames;
    [SerializeField] private Sprite jumpFrame;
    [SerializeField] private Sprite crouchFrame;
    [SerializeField] private Sprite[] crouchTransitionFrames = new Sprite[0];
    [SerializeField] private Sprite leaves;
    [SerializeField] private AudioClip[] sounds;
    [SerializeField] private TempleSeasonEffects seasonEffectsPrefab;
    [SerializeField] private AudioClip autumnPowerSound;
    [SerializeField] private AudioClip winterPowerSound;
    [SerializeField] private AudioClip autumnDashSound;
    [SerializeField] private AudioClip winterDashSound;
    [SerializeField] private TextAsset runnerMidi;

    public enum Kind { Sneezer, Root, Shell, FogMan, Bounce, Mist, Leaves, Fragment, Door, Winter, Runner, LowGate, Gap, Exit, ForestCheckpoint }
    private sealed class Prop
    {
        public Kind Kind;
        public Transform Transform;
        public Vector2 Home;
        public Vector2 Size;
        public TempleRoot Root;
        public TempleShell Shell;
        public Sneezer Sneezer;
        public TempleBounce Bounce;
        public TempleDispersible Dispersible;
        public MonoBehaviour Progress;
        public int Bit;
        public bool Active => Transform.gameObject.activeSelf;
    }

    private const float RunnerSpeed = 8;
    private const float RunnerDashSpeed = 16;
    private const float RunnerDashDuration = .16f;
    private const float RunnerFogDistance = 6.5f;
    public const string RunnerSceneName = "Musical Runner";
    public const string RunnerTrackPath = "FOG/Fog_autorun.mp3";
    [SerializeField] private bool runnerScene;

    private const int GroundMask = 1 << 3;
    private readonly List<Prop> props = new List<Prop>();
    private InputActionMap actions;
    private Rigidbody2D player;
    private CapsuleCollider2D capsule;
    private SpriteRenderer playerArt;

    private Camera view;
    private readonly AutumnTempleMusic music = new AutumnTempleMusic();
    private const float PlayerSfxGain = .1f;
    private AudioSource effects;
    private AudioSource seasonalEffects;
    private Vector2 checkpoint = new Vector2(0, 1);
    private Vector2 dashDirection;
    private float dashTime;
    private float runnerTime;
    private Vector2 runnerOrigin;
    private Transform runnerTrack;
    private float runnerPreviewTime;
#if UNITY_EDITOR
    public const string RunnerPreviewKey = "FOG.RunnerPreviewTime";
#endif
    private bool mainMenu = true;
    private int menuSelection;
    private static bool restartTempleOnLoad;
    private bool paused;
    private int pauseSelection;
    private float playTimeScale;
    private float runnerStartTime;

    private float snowPulse;
    private readonly List<float> runnerNotes = new List<float>();
    private int nextNote;
    private int guidance;
    private float lastFootstep;
    private float lastWallScrape;
    private bool wasCrouching;
    private float messageUntil;
    private float airMoveLock;
    private float wallExitUntil;
    private int wallRunSide;
    private float groundGrace;
    private float jumpQueuedUntil;
    private float facing = 1;
    private int fragments;
    private bool winterUnlocked;
    private bool winterSelected;
    private bool running;
    private bool complete;
    private bool english;
    private bool wallRunning;
    private bool dashUsed;
    private bool loadingRunner;
    private bool respawnRequested;
    private string message;
    private string messageEnglish;
    private float messageDuration;
    private Vector2 standingCapsuleSize;
    private Vector2 standingCapsuleOffset;
    [SerializeField, Range(.1f, 1f)] private float crouchHeightRatio = .64f;
    private float RunnerFront => runnerOrigin.x + runnerTime * RunnerSpeed;
    private float RunnerFogEdge => RunnerFront - RunnerFogDistance;

    private void Awake()
    {
        if (scenePlayer == null)
        {
            Debug.LogError("Autumn Temple requires its scene Player.", this);
            enabled = false;
            return;
        }
        actions = Instantiate(controls).FindActionMap("Player", true);
        actions.Enable();
        if (runnerScene)
        {
            var runnerChart = RunnerMidi.Read(runnerMidi.bytes);
            music.PrepareRunner(runnerChart.Duration);
            runnerNotes.AddRange(RunnerNotes(runnerChart, music.RunnerDuration));
        }
        BuildTemple();
        effects = gameObject.AddComponent<AudioSource>();
        effects.volume = .7f;
        seasonalEffects = gameObject.AddComponent<AudioSource>();
        seasonalEffects.volume = .35f * PlayerSfxGain;
        mainMenu = !runnerScene;
        if (runnerScene)
        {
#if UNITY_EDITOR
            runnerPreviewTime = UnityEditor.SessionState.GetFloat(RunnerPreviewKey, 0);
            UnityEditor.SessionState.EraseFloat(RunnerPreviewKey);
#endif
            StartRunner();
        }
        else
        {
            music.StartTemple(gameObject.scene);
            if (restartTempleOnLoad)
            {
                restartTempleOnLoad = false;
                BeginGame(false);
            }
            else player.simulated = false;
        }
    }

    private void OnDestroy()
    {
        if (paused) Time.timeScale = playTimeScale;
        music.Dispose();
        if (actions == null) return;
        actions.Disable();
        Destroy(actions.asset);
    }

    private InputAction Action(string name) => actions.FindAction(name, true);

    private void Update()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        if (keyboard?.tabKey.wasPressedThisFrame == true || gamepad?.selectButton.wasPressedThisFrame == true)
            english = !english;
        if (mainMenu)
        {
            if (keyboard?.upArrowKey.wasPressedThisFrame == true || keyboard?.wKey.wasPressedThisFrame == true ||
                gamepad?.dpad.up.wasPressedThisFrame == true || gamepad?.leftStick.up.wasPressedThisFrame == true)
                menuSelection = 0;
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || keyboard?.sKey.wasPressedThisFrame == true ||
                gamepad?.dpad.down.wasPressedThisFrame == true || gamepad?.leftStick.down.wasPressedThisFrame == true)
                menuSelection = 1;
            if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true ||
                gamepad?.buttonSouth.wasPressedThisFrame == true)
                BeginGame(menuSelection == 1);
            return;
        }
        bool pausePressed = keyboard?.escapeKey.wasPressedThisFrame == true || gamepad?.startButton.wasPressedThisFrame == true;
        bool restartPressed = keyboard?.rKey.wasPressedThisFrame == true;
        if (complete)
        {
            if (pausePressed || restartPressed) SceneManager.LoadScene("Autumn Temple");
            return;
        }
        if (pausePressed || (paused && gamepad?.buttonEast.wasPressedThisFrame == true))
        {
            SetPaused(!paused);
            return;
        }
        if (paused)
        {
            if (keyboard?.upArrowKey.wasPressedThisFrame == true || keyboard?.wKey.wasPressedThisFrame == true ||
                gamepad?.dpad.up.wasPressedThisFrame == true || gamepad?.leftStick.up.wasPressedThisFrame == true)
                pauseSelection = (pauseSelection + 2) % 3;
            if (keyboard?.downArrowKey.wasPressedThisFrame == true || keyboard?.sKey.wasPressedThisFrame == true ||
                gamepad?.dpad.down.wasPressedThisFrame == true || gamepad?.leftStick.down.wasPressedThisFrame == true)
                pauseSelection = (pauseSelection + 1) % 3;
            if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true ||
                gamepad?.buttonSouth.wasPressedThisFrame == true)
                ChoosePauseOption(pauseSelection);
            return;
        }
        if (restartPressed)
        {
            Respawn();
            return;
        }

        if (Action("FallPower").WasPressedThisFrame()) SelectPower(false);
        if (!running && Action("WinterPower").WasPressedThisFrame())
        {
            if (winterUnlocked) SelectPower(true);
            else Say("L’Hiver se trouve derrière la porte.", "Winter is beyond the door.");
        }
        if (Action("PowerAction").WasPressedThisFrame())
        {
            PlaySeasonSound(seasonEffects != null ? seasonEffects.PowerSound(winterSelected) :
                winterSelected ? winterPowerSound : autumnPowerSound);
            ApplyPower();
        }
        if (Action("Jump").WasPressedThisFrame()) jumpQueuedUntil = Time.time + .12f;

        if (Action("Dash").WasReleasedThisFrame())
        {
            wallRunning = false;
            if (winterSelected && !running) dashTime = 0;
        }
        if (Action("Dash").WasPressedThisFrame()) StartDash();
    }

    private void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        if (paused)
        {
            playTimeScale = Time.timeScale;
            Time.timeScale = 0;
            pauseSelection = 0;
            effects.Pause();
            seasonalEffects.Pause();
        }
        else
        {
            Time.timeScale = playTimeScale;
            effects.UnPause();
            seasonalEffects.UnPause();
            if (!Action("Dash").IsPressed())
            {
                wallRunning = false;
                if (winterSelected && !running) dashTime = 0;
            }
        }
        music.SetPaused(paused);
    }

    private void ChoosePauseOption(int index)
    {
        SetPaused(false);
        if (index == 2) SceneManager.LoadScene("Autumn Temple");
        else if (index == 1)
        {
            if (running) StartRunner();
            else
            {
                restartTempleOnLoad = true;
                SceneManager.LoadScene("Autumn Temple");
            }
        }
    }

    private void StartDash()
    {
        if (!running && !winterSelected && TryDashFromSneezer()) return;
        if (dashUsed) return;
        dashUsed = true;
        Vector2 move = Action("Move").ReadValue<Vector2>();
        if (running)
        {
            dashTime = RunnerDashDuration;
            dashDirection = move.sqrMagnitude > .15f * .15f ? move.normalized : Vector2.right;
        }
        else
        {
            dashTime = winterSelected ? 5 : .16f;
            dashDirection = move.sqrMagnitude > .15f ? move.normalized : Vector2.right * facing;
        }
        Burst(player.position, winterSelected ? Ice : Amber, 12);
        PlaySeasonSound(winterSelected ? winterDashSound : seasonEffects != null ? seasonEffects.AutumnDashSound : autumnDashSound);
    }

    private void FixedUpdate()
    {
        if (mainMenu || complete || paused || loadingRunner) return;
        if (respawnRequested)
        {
            Respawn();
            return;
        }
        float dt = Time.fixedDeltaTime;
        if (running)
        {
            float fallback = (float)(Time.fixedTimeAsDouble - runnerStartTime);
            runnerTime = music.RunnerPosition(fallback, out bool musicEnded);
            if (musicEnded)
            {
                Finish();
                return;
            }
            while (nextNote < runnerNotes.Count && runnerTime >= runnerNotes[nextNote])
            {
                var lantern = runnerLanterns[nextNote++];
                if (lantern == null) continue;
                if (activeRunnerLantern != null) activeRunnerLantern.color = Ice;
                activeRunnerLantern = lantern;
                snowPulse = 1;
            }
        }
        snowPulse = Mathf.MoveTowards(snowPulse, 0, dt * 3);
        MovePlayer(dt, Action("Move").ReadValue<Vector2>());
        if (winterSelected && Action("PowerAction").IsPressed()) ApplyPower();
        UpdateProps();
        GuidePlayer();
        float fallLimit = running ? RunnerGroundY(player.position.x) - 5 : -9;
        if (player.position.y < fallLimit || (running && capsule.bounds.min.x <= RunnerFogEdge))
        {
            Respawn();
            return;
        }
    }

    // Probe the actual capsule shape, not just its center. Ignore floor-like faces.
    private RaycastHit2D FindWall(Vector2 direction)
    {
        Vector2 center = capsule.bounds.center;
        // Slightly shrink the cast to avoid zero-distance hits from the floor.
        Vector2 size = capsule.bounds.size;
        size = new Vector2(Mathf.Max(.01f, size.x - .06f), Mathf.Max(.01f, size.y - .06f));
        var hits = Physics2D.CapsuleCastAll(center, size, capsule.direction,
            0f, direction, .22f, GroundMask);
        RaycastHit2D best = default;
        foreach (var hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.distance <= 0f) continue;
            if (hit.normal.y > .72f || hit.normal.y < -.65f) continue;
            if (Vector2.Dot(hit.normal, direction) > -.15f) continue;
            if (!best || hit.distance < best.distance) best = hit;
        }
        return best;
    }

    private float CrouchedHeight(Vector2 size) =>
        Mathf.Min(size.y, Mathf.Max(size.x, size.y * crouchHeightRatio));

    private void SetCrouchCollider(bool crouching)
    {
        Vector2 size = standingCapsuleSize;
        if (crouching) size.y = CrouchedHeight(size);
        capsule.size = size;
        capsule.offset = standingCapsuleOffset + Vector2.down * (standingCapsuleSize.y - size.y) * .5f;
    }

    private void MovePlayer(float dt, Vector2 move)
    {
        Vector2 position = player.position;
        bool crouching = !wallRunning && (Action("Slide").IsPressed() ||
            (running && Gamepad.current?.leftTrigger.isPressed == true));
        if (crouching && !wasCrouching) Play(1, .7f, .18f);
        wasCrouching = crouching;
        crouchVisualProgress = Mathf.MoveTowards(crouchVisualProgress, crouching ? 1 : 0, dt / .13f);
        SetCrouchCollider(crouching);
        var bounds = capsule.bounds;
        var floor = Physics2D.Raycast(new Vector2(bounds.center.x, bounds.min.y + .08f), Vector2.down, .18f, GroundMask);
        var left = FindWall(Vector2.left);
        var right = FindWall(Vector2.right);
        bool grounded = floor && floor.normal.y > .45f;
        int wallSide = wallRunning && wallRunSide < 0 && left ? -1 : right ? 1 : left ? -1 : 0;
        RaycastHit2D wallHit = wallSide > 0 ? right : left;
        if (grounded)
        {
            groundGrace = Time.time + .1f;
            if (!Action("Dash").IsPressed()) dashUsed = false;
        }
        float directionX = dashTime > 0 && !winterSelected ? dashDirection.x : move.x;
        if (Mathf.Abs(directionX) > .15f) facing = Mathf.Sign(directionX);
        playerArt.flipX = facing < 0;
        playerArt.color = winterSelected ? Ice : Color.Lerp(Color.white, Amber, .26f + fragments * .11f);
        UpdateHeroArt(crouching, grounded, move.x);

        Vector2 velocity = player.velocity;
        player.gravityScale = 4;
        bool drivingIntoWall = wallSide != 0 && (move.x * wallSide > .15f || move.y > .25f);
        if (wallRunning && (dashTime <= 0 || wallSide == 0))
        {
            if (dashTime > 0 && velocity.y > 0)
            {
                wallExitUntil = Time.time + .32f;
                velocity.y = Mathf.Max(velocity.y, 5f);
            }
            wallRunning = false;
        }
        if (!running && winterSelected && dashTime > 0 && wallSide != 0 && Time.time >= wallExitUntil &&
            (drivingIntoWall || facing == wallSide))
        {
            wallRunSide = wallSide;
            wallRunning = true;
        }

        bool jumped = jumpQueuedUntil > Time.time && (groundGrace > Time.time || wallSide != 0);
        if (jumped)
        {
            jumpQueuedUntil = groundGrace = 0;
            if (!running) dashTime = 0;
            wallExitUntil = 0;
            wallRunning = false;
            velocity.y = 11;
            if (!grounded && wallSide != 0)
            {
                velocity.x = -wallSide * 7;
                airMoveLock = Time.time + .18f;
            }
            Play(0, 1.28f);
            Burst(position + Vector2.down * .55f, winterSelected ? Ice : Amber, 6);
        }

        if (wallRunning)
        {
            player.gravityScale = 0;
            Vector2 normal = wallHit.normal.normalized;
            Vector2 tangent = new Vector2(-normal.y, normal.x);
            if (tangent.y < 0f) tangent = -tangent;
            velocity = tangent * 8.5f - normal * 2f;
            float tilt = Vector2.SignedAngle(Vector2.up, tangent);
            playerArt.transform.localRotation = Quaternion.Euler(0, 0, tilt - wallSide * 18f);
        }
        else
        {
            float angle = dashTime > 0 && !winterSelected
                ? Vector2.SignedAngle(Vector2.right * facing, dashDirection) : 0;
            playerArt.transform.localRotation = Quaternion.Euler(0, 0, angle);
            if (dashTime > 0 && (running || !winterSelected))
            {
                player.gravityScale = 0;
                if (running)
                {
                    // Full directional dash, including in mid-air. Suspend gravity
                    // and runner speed/terrain corrections for the dash duration.
                    velocity = dashDirection * (RunnerDashSpeed * Mathf.Min(1f, dashTime / dt));
                }
                else
                {
                    velocity = dashDirection * 16;
                    if (dashTime <= dt) velocity.y = 0;
                }
            }
            else
            {
                if (running)
                {
                    velocity.x = RunnerHorizontalSpeed(move.x, dt);
                    if (grounded && !jumped && floor.collider.transform.parent == runnerTrack)
                    {
                        if (TryClimbRunnerStep(bounds, velocity.x, dt))
                            velocity.y = 0;
                        else if (Mathf.Abs(floor.normal.x) > .005f)
                        {
                            player.gravityScale = 0;
                            velocity.y = -floor.normal.x / floor.normal.y * velocity.x;
                        }
                    }
                }
                else if (Time.time < wallExitUntil) velocity.x = wallRunSide * 7f;
                else if (Time.time >= airMoveLock) velocity.x = move.x * (crouching ? 3.1f : 7f);
                if (!grounded && wallSide != 0 && drivingIntoWall)
                {
                    if (velocity.y < 0 && Time.time >= lastWallScrape)
                    {
                        lastWallScrape = Time.time + .32f;
                        Play(1, .55f, .42f);
                        Burst(position + Vector2.right * wallSide * .32f, Dust, 3);
                    }
                    velocity.y = Mathf.Max(velocity.y, -2.25f);
                }
            }
        }
        if (dashTime > 0) dashTime = Mathf.Max(0, dashTime - dt);
        if (grounded && Time.time > lastFootstep && Mathf.Abs(velocity.x) > 1)
        {
            lastFootstep = Time.time + (crouching ? .45f : .32f);
            Play(1, 1, .28f);
        }
        player.velocity = velocity;
    }

    private bool TryClimbRunnerStep(Bounds body, float horizontalSpeed, float dt)
    {
        if (Mathf.Abs(horizontalSpeed) < .01f) return false;

        const float maxStepHeight = .35f;
        const float skin = .025f;
        float direction = Mathf.Sign(horizontalSpeed);
        float leadingEdge = direction > 0 ? body.max.x : body.min.x;
        float reach = Mathf.Abs(horizontalSpeed) * dt + skin;

        foreach (var drop in runnerDrops)
        {
            float rise = -direction * drop.y;
            if (rise <= 0 || rise > maxStepHeight) continue;
            float ledge = RunnerMarkerX(drop.x);
            float distance = (ledge - leadingEdge) * direction;
            if (distance < -skin * 2 || distance > reach) continue;
            if (!TryRunnerFloor(ledge + direction * .08f, out float top)) continue;
            float lift = top - body.min.y;
            if (lift <= 0 || lift > maxStepHeight + skin) continue;

            player.position += Vector2.up * (lift + skin);
            return true;
        }

        return false;
    }

    private float RunnerHorizontalSpeed(float input, float dt)
    {
        if (Mathf.Abs(input) <= .15f) return 0;
        if (input < 0) return -RunnerSpeed * .75f;

        float distance = Mathf.Max(0, RunnerFront - player.position.x);
        float catchUp = Mathf.Min(4.5f, distance * 3);
        return Mathf.Min(RunnerSpeed + catchUp, distance / dt);
    }

    private void SelectPower(bool winter)
    {
        if (winterSelected == winter) return;
        winterSelected = winter;
        wallRunning = false;
        dashTime = 0;
        Burst(player.position, winter ? Ice : Amber, 22);
    }

    private const float PowerRange = 4;
    private const float PowerNearRange = 1;
    private const float PowerAimDot = .15f;

    private void ApplyPower()
    {
        Vector2 aim = PowerAim();
        foreach (var prop in props)
        {
            if (!prop.Active || !PowerReaches(prop, aim)) continue;
            if (winterSelected)
            {
                if (prop.Shell != null) prop.Shell.Freeze();
            }
            else if (prop.Sneezer != null && prop.Sneezer.TryCharge())
                Play(3);
        }
    }

    private Vector2 PowerAim()
    {
        Vector2 aim = Action("Aim").ReadValue<Vector2>();
        return aim.sqrMagnitude < .15f ? Vector2.right * facing : aim.normalized;
    }

    private bool PowerReaches(Prop prop, Vector2 aim)
    {
        Vector2 delta = (Vector2)prop.Transform.position - player.position;
        if (seasonEffects != null) return seasonEffects.Reaches(delta, aim, winterSelected);
        return delta.sqrMagnitude <= PowerRange * PowerRange &&
            (delta.sqrMagnitude <= PowerNearRange * PowerNearRange || Vector2.Dot(delta.normalized, aim) >= PowerAimDot);
    }

    private void DisperseProp(Prop prop)
    {
        if (winterSelected || !Action("PowerAction").IsPressed()) return;
        Vector2 aim = PowerAim();
        if (!PowerReaches(prop, aim)) return;

        prop.Dispersible.Disperse(aim, EmitFogWisps);
    }

    private void UpdateProps()
    {
        Vector2 position = player.position;
        foreach (var prop in props)
        {
            if (!prop.Active || Mathf.Abs(prop.Home.x - position.x) > 25) continue;
            if (prop.Progress != null)
            {
                UpdateProgress(prop);
                continue;
            }
            Vector2 center = prop.Transform.position;
            switch (prop.Kind)
            {
                case Kind.Sneezer:
                    CheckRootContact(prop);
                    if (!prop.Active || !prop.Sneezer.TickCharge()) break;
                    if (IsOnSneezer(prop)) LaunchFromSneezer(prop);
                    else
                    {
                        Burst(center, Amber, 30);
                        Play(3);
                    }
                    break;
                case Kind.Shell:
                    if (prop.Shell.Frozen) break;
                    prop.Shell.Move(prop.Home);
                    CheckRootContact(prop);
                    if (!prop.Active) break;
                    if (Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.Root:
                    if (prop.Root.HurtsPlayer && Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.LowGate:
                    if (OverlapsLowGate(capsule.bounds, center, prop.Size))
                    {
                        Respawn();
                        return;
                    }
                    break;
                case Kind.FogMan:
                    CheckRootContact(prop);
                    if (prop.Active) DisperseProp(prop);
                    if (prop.Active && ((TempleFogMan)prop.Dispersible).HurtsPlayer && Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.Mist:
                case Kind.Leaves:
                    DisperseProp(prop);
                    break;
                case Kind.Bounce:
                    if (prop.Bounce.TryBounce(player, running ? TouchingRunnerBumper(prop) : Touching(prop)))
                    {
                        airMoveLock = Time.time + prop.Bounce.AirLockDuration;
                        Burst(center, Amber, 14);
                        Play(0, 1.28f);
                    }
                    break;
            }
        }
    }

    private void UpdateProgress(Prop prop)
    {
        switch (prop.Progress)
        {
            case TempleFragment fragment:
                fragment.Bob(prop.Home, prop.Bit);
                if (fragment.TryCollect(Touching(prop))) Collect(prop.Transform.position);
                break;
            case TempleWinter winter when !running && winter.TryCollect(Touching(prop)):
                winterUnlocked = true;
                checkpoint = winter.RespawnPosition;
                SelectPower(true);
                Say("Hiver acquis  •  maintiens le dash pour grimper", "Winter acquired  •  hold dash to climb", 6);
                break;
            case TempleCheckpoint marker when marker.TryActivate(Touching(prop)):
                checkpoint = marker.RespawnPosition;
                Say("Forêt profonde", "Deep Forest", 3);
                break;
            case TempleRunner portal when portal.CanEnter(Touching(prop), winterUnlocked, running):
                LoadRunner();
                break;
        }
    }

    private bool TryDashFromSneezer()
    {
        foreach (var prop in props)
        {
            if (prop.Kind != Kind.Sneezer || !prop.Active || !IsOnSneezer(prop)) continue;
            LaunchFromSneezer(prop);
            return true;
        }
        return false;
    }

    private bool IsOnSneezer(Prop prop)
    {
        return prop.Sneezer.IsStandingOn(capsule, prop.Size);
    }

    private void LaunchFromSneezer(Prop prop)
    {
        dashTime = jumpQueuedUntil = groundGrace = 0;
        dashUsed = true;
        airMoveLock = Time.time + prop.Sneezer.AirLockDuration;
        prop.Sneezer.Launch(player, facing);
        Burst(prop.Transform.position, Amber, 30);
        PlaySeasonSound(seasonEffects != null ? seasonEffects.AutumnDashSound : autumnDashSound);
    }

    private void CheckRootContact(Prop enemy)
    {
        foreach (var root in props)
        {
            if (root.Kind != Kind.Root || !root.Active) continue;
            if (!root.Root.HitsEnemy(enemy.Transform.position, enemy.Size, root.Size)) continue;
            Burst(enemy.Transform.position, Dust, 18);
            enemy.Transform.gameObject.SetActive(false);
            return;
        }
    }

    private void GuidePlayer()
    {
        if (running) return;
        float x = player.position.x;
        if (x > 92 && guidance < 6 && winterUnlocked)
        {
            guidance = 6;
            Say("Face au mur creux, maintiens Carré ou Maj.", "Face the hollow wall and hold Square or Shift.", 5);
        }
        else if (x > 45 && guidance < 5)
        {
            guidance = 5;
            Say("Maintiens le pouvoir d’Automne pour dissiper le brouillard.", "Hold Autumn power to clear the mist.", 5);
        }
        else if (x > 35 && guidance < 4)
        {
            guidance = 4;
            Say("Atterris sur la plateforme inclinée.", "Land on the tilted spring platform.", 4);
        }
        else if (x > 27 && guidance < 3)
        {
            guidance = 3;
            Say("Vise l’Homme Brouillard et maintiens Rond ou E.", "Aim at the Fog Man and hold Circle or E.", 5);
        }
        else if (x > 10 && guidance < 2)
        {
            guidance = 2;
            Say("Monte sur la balle, puis fais un dash Automne.", "Jump onto the sneezer, then use an Autumn dash.", 5);
        }
        else if (x > 1 && guidance < 1)
        {
            guidance = 1;
            Say("Maintiens le pouvoir d’Automne pour disperser les feuilles.", "Hold Autumn power to scatter the leaves.", 4);
        }
    }

    private static bool OverlapsLowGate(Bounds body, Vector2 center, Vector2 size)
    {
        Vector2 half = size * .5f;
        return body.max.x > center.x - half.x && body.min.x < center.x + half.x &&
            body.max.y > center.y - half.y && body.min.y < center.y + half.y;
    }

    private bool TouchingRunnerBumper(Prop prop)
    {
        Bounds body = capsule.bounds;
        Vector2 center = prop.Transform.position;
        Vector2 half = prop.Size * .5f;
        const float ledgeTolerance = .12f;
        return body.max.x > center.x - half.x && body.min.x < center.x + half.x &&
            body.min.y >= center.y - half.y - ledgeTolerance &&
            body.min.y <= center.y + half.y + ledgeTolerance;
    }

    private bool Touching(Prop prop)
    {
        Vector2 delta = player.position - (Vector2)prop.Transform.position;
        return Mathf.Abs(delta.x) < prop.Size.x * .5f + .29f &&
            Mathf.Abs(delta.y) < prop.Size.y * .5f + .49f;
    }

    private void Collect(Vector2 position)
    {
        fragments++;
        Burst(position, Amber, 22);
        Play(2);
        music.SetFragments(fragments);
        bool opened = false;
        foreach (var prop in props)
            if (prop.Progress is TempleDoor door) opened |= door.TryOpen(fragments);
        if (opened)
        {
            checkpoint = new Vector2(74, 1);
            Play(3, .7f);
            Say("La clé est reformée. La porte s’ouvre.", "The key is whole. The door opens.", 4);
        }
    }

    private void BeginGame(bool skipTemple)
    {
        mainMenu = false;
        player.simulated = true;
        if (skipTemple) LoadRunner();
        else Say("TEMPLE DE L’AUTOMNE", "AUTUMN TEMPLE", 4);
    }

    private void LoadRunner()
    {
        if (loadingRunner) return;
        loadingRunner = true;
        SceneManager.LoadScene(RunnerSceneName);
    }

    private void StartRunner()
    {
        foreach (var prop in props)
            if (prop.Dispersible is TempleFogMan fogMan) fogMan.ResetDispersion();

        SetCrouchCollider(false);
        float x = RunnerMarkerX(runnerPreviewTime);
        float floor = runnerOrigin.y;
        while (!TryRunnerFloor(x, out floor) && x > runnerOrigin.x)
            x = Mathf.Max(runnerOrigin.x, x - .5f);
        float startTime = Mathf.Max(0, RunnerSecondsAt(x));
        float capsuleBottom = capsule.transform.TransformPoint(
            standingCapsuleOffset - Vector2.up * (standingCapsuleSize.y * .5f)).y;
        float footOffset = player.transform.position.y - capsuleBottom;
        RestorePosition(new Vector2(x, floor + footOffset + .02f));
        winterUnlocked = false;
        running = true;
        runnerStartTime = Time.fixedTime - startTime;
        runnerTime = startTime;
        nextNote = 0;
        while (nextNote < runnerNotes.Count && runnerNotes[nextNote] < startTime) nextNote++;
        if (activeRunnerLantern != null) activeRunnerLantern.color = Ice;
        activeRunnerLantern = null;
        snowPulse = 0;
        facing = 1;
        winterSelected = false;
        music.StartRunner(startTime);
        Say("Maintiens la direction pour distancer le FOG.", "Hold forward to outrun the FOG.", 5);
    }

    private bool TryRunnerFloor(float x, out float floor)
    {
        float expected = RunnerGroundY(x);
        foreach (var hit in Physics2D.RaycastAll(new Vector2(x, expected + 1), Vector2.down, 2, GroundMask))
        {
            if (hit.collider.transform.parent != runnerTrack) continue;
            floor = hit.point.y;
            return true;
        }
        floor = expected;
        return false;
    }

    internal void RequestRespawn()
    {
        if (!mainMenu && !complete && !paused && !loadingRunner)
            respawnRequested = true;
    }

    private void Respawn()
    {
        respawnRequested = false;
        Play(4);
        Burst(player.position, Dust, 24);
        if (running)
        {
            StartRunner();
            return;
        }
        RestorePosition(checkpoint);
        Say("Retour au dernier point de passage.", "Back to the last checkpoint.");
    }

    private void RestorePosition(Vector2 position)
    {
        SetCrouchCollider(false);
        wasCrouching = false;
        crouchVisualProgress = 0;
        player.position = position;
        player.velocity = Vector2.zero;
        player.gravityScale = 4;
        wallRunning = dashUsed = false;
        dashTime = jumpQueuedUntil = groundGrace = wallExitUntil = 0;
        view.transform.position = new Vector3(position.x + 3, position.y + 1, -10);
    }

    private void Finish()
    {
        complete = true;
        music.Dispose();
        player.velocity = Vector2.zero;
        player.simulated = false;
        var color = Color.Lerp(Amber, Ice, .5f);
        Burst(player.position, color, 70);
        Play(2);
    }

    private void PlaySeasonSound(AudioClip clip)
    {
        if (clip == null) return;
        seasonalEffects.Stop();
        seasonalEffects.clip = clip;
        seasonalEffects.Play();
    }

    private void Play(int index, float pitch = 1, float volume = 1)
    {
        if (index >= sounds.Length || sounds[index] == null) return;
        effects.pitch = pitch;
        // Slots 0 and 1 are jump and movement sounds in both scenes.
        if (index == 0) volume *= .5f;
        if (index == 1) volume *= .2f;
        if (index == 0 || index == 1 || index == 4) volume *= PlayerSfxGain;
        effects.PlayOneShot(sounds[index], volume);
    }

    private void Say(string french, string translation, float duration = 2.5f)
    {
        message = french;
        messageEnglish = translation;
        messageDuration = duration;
        messageUntil = Time.time + duration;
    }
}
