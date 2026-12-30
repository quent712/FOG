using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed partial class AutumnTemple : MonoBehaviour
{
    [SerializeField] private InputActionAsset controls;
    [SerializeField] private Sprite hero;
    [SerializeField] private Sprite[] runFrames;
    [SerializeField] private Sprite jumpFrame;
    [SerializeField] private Sprite crouchFrame;
    [SerializeField] private Sprite tree;
    [SerializeField] private Sprite leaves;
    [SerializeField] private AudioClip[] sounds;
    [SerializeField] private AudioClip autumnPowerSound;
    [SerializeField] private AudioClip winterPowerSound;
    [SerializeField] private AudioClip autumnDashSound;
    [SerializeField] private AudioClip winterDashSound;
    [SerializeField] private TextAsset runnerMidi;

    public enum Kind { Sneezer, Root, Shell, FogMan, Bounce, Mist, Leaves, Fragment, Door, Winter, Runner, LowGate, Gap, Exit }
    private sealed class Prop
    {
        public Kind Kind;
        public Transform Transform;
        public Vector2 Home;
        public Vector2 Size;
        public float SneezeAt = -1;
        public float FogExposure;
        public float NextFogEmission;
        public SpriteRenderer[] FogParts;
        public Color[] FogColors;
        public int Bit;
        public bool Active => Transform.gameObject.activeSelf;
    }

    private const float RunnerSpeed = 8;
    private const float RunnerFogDistance = 6.5f;
    private const float RunnerStart = 126;
    private const float RunnerReplayStart = 126;
    private const float RunnerReplaySource = 4.8f;
    private const int GroundMask = 1 << 3;
    private readonly List<Prop> props = new List<Prop>();
    private InputActionMap actions;
    private Rigidbody2D player;
    private CapsuleCollider2D capsule;
    private SpriteRenderer playerArt;

    private Camera view;
    private readonly AutumnTempleMusic music = new AutumnTempleMusic();
    private AudioSource effects;
    private AudioSource seasonalEffects;
    private Vector2 checkpoint = new Vector2(0, 1);
    private Vector2 dashDirection;
    private float dashTime;
    private float runnerTime;
    private float runnerStartTime;

    private float snowPulse;
    private RunnerMidi runnerChart;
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
    private float bounceReady;
    private float facing = 1;
    private int fragments;
    private bool winterUnlocked;
    private bool winterSelected;
    private bool running;
    private bool complete;
    private bool english;
    private bool wallRunning;
    private bool dashUsed;
    private bool restoreRunner;
    private string message;
    private string messageEnglish;
    private float messageDuration;
    private const float PlayerHeight = 1.25f;
    private const float DisperseSeconds = 1.15f;
    private float RunnerFront => RunnerStart + runnerTime * RunnerSpeed;
    private float RunnerFogEdge => RunnerFront - RunnerFogDistance;

    private void Awake()
    {
        actions = Instantiate(controls).FindActionMap("Player", true);
        actions.Enable();
        runnerChart = RunnerMidi.Read(runnerMidi.bytes);
        runnerNotes.AddRange(RunnerNotes(runnerChart));
        BuildTemple();
        effects = gameObject.AddComponent<AudioSource>();
        effects.volume = .7f;
        seasonalEffects = gameObject.AddComponent<AudioSource>();
        seasonalEffects.volume = .7f;
        music.StartTemple();
        Say("TEMPLE DE L’AUTOMNE", "AUTUMN TEMPLE", 4);
    }

    private void OnDestroy()
    {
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
        if (keyboard?.rKey.wasPressedThisFrame == true || gamepad?.startButton.wasPressedThisFrame == true)
        {
            if (complete) SceneManager.LoadScene(gameObject.scene.buildIndex);
            else Respawn();
            return;
        }
        if (complete) return;

        if (Action("FallPower").WasPressedThisFrame()) SelectPower(false);
        if (Action("WinterPower").WasPressedThisFrame())
        {
            if (winterUnlocked) SelectPower(true);
            else Say("L’Hiver se trouve derrière la porte.", "Winter is beyond the door.");
        }
        if (Action("PowerAction").WasPressedThisFrame()) UsePower();
        if (Action("Jump").WasPressedThisFrame()) jumpQueuedUntil = Time.time + .12f;

        if (Action("Dash").WasReleasedThisFrame())
        {
            wallRunning = false;
            if (winterSelected) dashTime = 0;
        }
        if (Action("Dash").WasPressedThisFrame()) StartDash();
    }

    private void StartDash()
    {
        if (!winterSelected && TryDashFromSneezer()) return;
        if (dashUsed) return;
        dashUsed = true;
        dashTime = winterSelected ? 5 : .16f;
        Vector2 move = Action("Move").ReadValue<Vector2>();
        dashDirection = move.sqrMagnitude > .15f ? move.normalized : Vector2.right * facing;
        Burst(player.position, winterSelected ? Ice : Amber, 12);
        PlaySeasonSound(winterSelected ? winterDashSound : autumnDashSound);
    }

    private void FixedUpdate()
    {
        if (complete) return;
        float dt = Time.fixedDeltaTime;
        if (running)
        {
            float fallback = (float)(Time.fixedTimeAsDouble - runnerStartTime);
            float playbackTime = music.RunnerPosition(fallback);
            // FMOD positions are sampled in blocks. Correct gently between samples.
            runnerTime = Mathf.Min(runnerChart.Duration,
                Mathf.MoveTowards(runnerTime + dt, playbackTime, dt * .4f));
            while (nextNote < runnerNotes.Count && playbackTime >= runnerNotes[nextNote])
            {
                if (activeRunnerLantern != null) activeRunnerLantern.color = Ice;
                activeRunnerLantern = runnerLanterns[nextNote];
                nextNote++;
                snowPulse = 1;
            }
        }
        snowPulse = Mathf.MoveTowards(snowPulse, 0, dt * 3);
        MovePlayer(dt);
        UpdateProps();
        GuidePlayer();
        if (player.position.y < -9 || (running && player.position.x - capsule.size.x * .5f <= RunnerFogEdge))
        {
            Respawn();
            return;
        }
        if (running && runnerTime >= runnerChart.Duration && player.position.x >= RunnerFront - .25f) Finish();
    }

    // Probe the actual capsule shape, not just its center. Ignore floor-like faces.
    private RaycastHit2D FindWall(Vector2 direction)
    {
        Vector2 center = player.position + capsule.offset;
        // Slightly shrink the cast to avoid zero-distance hits from the floor.
        Vector2 size = capsule.size - Vector2.one * .06f;
        var hits = Physics2D.CapsuleCastAll(center, size, CapsuleDirection2D.Vertical,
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

    private void MovePlayer(float dt)
    {
        Vector2 position = player.position;
        Vector2 move = Action("Move").ReadValue<Vector2>();
        bool crouching = !wallRunning && (Action("Slide").IsPressed() ||
            (running && Gamepad.current?.leftTrigger.isPressed == true));
        if (crouching && !wasCrouching) Play(1, .7f, .18f);
        wasCrouching = crouching;
        capsule.size = new Vector2(.66f, crouching ? .8f : PlayerHeight);
        capsule.offset = Vector2.down * (PlayerHeight - capsule.size.y) * .5f;
        var floor = Physics2D.Raycast(position + Vector2.down * .36f, Vector2.down, .35f, GroundMask);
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
        if (Mathf.Abs(move.x) > .15f) facing = Mathf.Sign(move.x);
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
        if (winterSelected && dashTime > 0 && wallSide != 0 && Time.time >= wallExitUntil &&
            (drivingIntoWall || facing == wallSide))
        {
            wallRunSide = wallSide;
            wallRunning = true;
        }

        if (jumpQueuedUntil > Time.time && (groundGrace > Time.time || wallSide != 0))
        {
            jumpQueuedUntil = groundGrace = 0;
            dashTime = 0;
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
            playerArt.transform.localRotation = Quaternion.identity;
            if (dashTime > 0 && !winterSelected && !running)
            {
                player.gravityScale = 0;
                velocity = dashDirection * 16;
                if (dashTime <= dt) velocity.y = 0;
            }
            else
            {
                if (running) velocity.x = RunnerHorizontalSpeed(move.x, dt);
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
        PlaySeasonSound(winter ? winterPowerSound : autumnPowerSound);
    }

    private void UsePower()
    {
        Vector2 aim = PowerAim();
        Color color = winterSelected ? Ice : Amber;
        Burst((Vector2)player.position + aim * 1.35f, color, 24);
        PlaySeasonSound(winterSelected ? winterPowerSound : autumnPowerSound);
        foreach (var prop in props)
        {
            if (!prop.Active) continue;
            if (!PowerReaches(prop, aim)) continue;
            if (winterSelected)
            {
                if (prop.Kind == Kind.Shell) prop.SneezeAt = Time.time + 2.5f;
                continue;
            }
            if (prop.Kind == Kind.Sneezer && prop.SneezeAt < 0)
            {
                prop.SneezeAt = Time.time + .95f;
                Play(3);
            }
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
        return delta.sqrMagnitude <= 16 &&
            (delta.sqrMagnitude <= 1 || Vector2.Dot(delta.normalized, aim) >= .15f);
    }

    private void DisperseProp(Prop prop)
    {
        if (winterSelected || !Action("PowerAction").IsPressed()) return;
        Vector2 aim = PowerAim();
        if (!PowerReaches(prop, aim)) return;

        if (prop.FogParts == null || prop.FogParts.Length == 0) CacheDissolveParts(prop);
        var tint = prop.Kind == Kind.Leaves ? Amber : Dust;
        prop.FogExposure = Mathf.Min(DisperseSeconds, prop.FogExposure + Time.fixedDeltaTime);
        float erosion = prop.FogExposure / DisperseSeconds * prop.FogParts.Length;
        for (int i = 0; i < prop.FogParts.Length; i++)
        {
            Color color = prop.FogColors[i];
            color.a *= 1 - Mathf.Clamp01(erosion - i);
            prop.FogParts[i].color = color;
        }

        if (Time.time >= prop.NextFogEmission)
        {
            prop.NextFogEmission = Time.time + .045f;
            Vector3 origin = prop.FogParts.Length > 0
                ? prop.FogParts[Mathf.Min((int)erosion, prop.FogParts.Length - 1)].transform.position
                : prop.Transform.position;
            EmitFogWisps(origin, aim, tint, 6);
        }

        if (prop.FogExposure < DisperseSeconds) return;
        EmitFogWisps(prop.Transform.position + Vector3.down * .6f, aim, tint, 12);
        prop.Transform.gameObject.SetActive(false);
    }

    private void UpdateProps()
    {
        Vector2 position = player.position;
        foreach (var prop in props)
        {
            if (!prop.Active || Mathf.Abs(prop.Home.x - position.x) > 25) continue;
            Vector2 center = prop.Transform.position;
            switch (prop.Kind)
            {
                case Kind.Sneezer:
                    CheckRootContact(prop);
                    if (!prop.Active || prop.SneezeAt < 0) break;
                    prop.Transform.localScale = Vector3.one * (1 + Mathf.Sin(Time.time * 36) * .045f);
                    if (Time.time < prop.SneezeAt) break;
                    prop.SneezeAt = -1;
                    prop.Transform.localScale = Vector3.one;
                    if (IsOnSneezer(prop)) LaunchFromSneezer(prop);
                    else
                    {
                        Burst(center, Amber, 30);
                        Play(3);
                    }
                    break;
                case Kind.Shell:
                    if (prop.SneezeAt > Time.time) break;
                    MoveShell(prop);
                    CheckRootContact(prop);
                    if (!prop.Active) break;
                    if (Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.Root:
                    if (Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.LowGate:
                    float head = position.y + capsule.offset.y + capsule.size.y * .5f;
                    if (Mathf.Abs(center.x - position.x) < (prop.Size.x + capsule.size.x) * .5f &&
                        head > center.y - prop.Size.y * .5f)
                    {
                        Respawn();
                        return;
                    }
                    break;
                case Kind.FogMan:
                    CheckRootContact(prop);
                    if (prop.Active) DisperseProp(prop);
                    if (prop.Active && Touching(prop)) { Respawn(); return; }
                    break;
                case Kind.Mist:
                case Kind.Leaves:
                    DisperseProp(prop);
                    break;
                case Kind.Bounce:
                    if (Time.time >= bounceReady && player.velocity.y <= 1 && Touching(prop) && position.y > center.y)
                    {
                        bounceReady = Time.time + .25f;
                        player.velocity = (Vector2)prop.Transform.up * 17f;
                        airMoveLock = Time.time + .55f;
                        Burst(center, Amber, 14);
                        Play(0, 1.28f);
                    }
                    break;
                case Kind.Fragment:
                    prop.Transform.position = prop.Home + Vector2.up * (.15f * Mathf.Sin(Time.time * 3 + prop.Bit));
                    if (Touching(prop)) Collect(prop);
                    break;
                case Kind.Winter:
                    if (Touching(prop))
                    {
                        prop.Transform.gameObject.SetActive(false);
                        winterUnlocked = true;
                        checkpoint = new Vector2(83, 1);
                        SelectPower(true);
                        Say("Hiver acquis  •  maintiens le dash pour grimper", "Winter acquired  •  hold dash to climb", 6);
                    }
                    break;
                case Kind.Runner:
                    if (!running && winterUnlocked && Touching(prop)) StartRunner();
                    break;
                case Kind.Exit:
                    if (running && runnerTime >= runnerChart.Duration - .05f && Touching(prop)) Finish();
                    break;
            }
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
        Vector2 offset = player.position - (Vector2)prop.Transform.position;
        float feet = offset.y - PlayerHeight * .5f;
        return Mathf.Abs(offset.x) <= prop.Size.x * .5f + .2f &&
            feet >= prop.Size.y * .5f - .22f && feet <= prop.Size.y * .5f + .24f;
    }

    private void LaunchFromSneezer(Prop prop)
    {
        prop.SneezeAt = -1;
        prop.Transform.localScale = Vector3.one;
        dashTime = jumpQueuedUntil = groundGrace = 0;
        dashUsed = true;
        airMoveLock = Time.time + .16f;
        player.velocity = new Vector2(facing * 4, 20);
        Burst(prop.Transform.position, Amber, 30);
        PlaySeasonSound(autumnDashSound);
    }

    private void CheckRootContact(Prop enemy)
    {
        foreach (var root in props)
        {
            if (root.Kind != Kind.Root || !root.Active) continue;
            var delta = root.Transform.position - enemy.Transform.position;
            if (Mathf.Abs(delta.x) >= (root.Size.x + enemy.Size.x) * .5f ||
                Mathf.Abs(delta.y) >= (root.Size.y + enemy.Size.y) * .5f) continue;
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

    private bool Touching(Prop prop)
    {
        Vector2 delta = player.position - (Vector2)prop.Transform.position;
        return Mathf.Abs(delta.x) < prop.Size.x * .5f + .29f &&
            Mathf.Abs(delta.y) < prop.Size.y * .5f + .49f;
    }

    private void Collect(Prop prop)
    {
        prop.Transform.gameObject.SetActive(false);
        fragments++;
        Burst(prop.Transform.position, Amber, 22);
        Play(2);
        music.SetFragments(fragments);
        if (fragments == 3)
        {
            foreach (var door in props)
                if (door.Kind == Kind.Door) door.Transform.gameObject.SetActive(false);
            checkpoint = new Vector2(74, 1);
            Play(3, .7f);
            Say("La clé est reformée. La porte s’ouvre.", "The key is whole. The door opens.", 4);
        }
    }

    private void StartRunner()
    {
        RestorePosition(new Vector2(RunnerStart, 7.7f));
        running = true;
        restoreRunner = true;
        runnerStartTime = Time.fixedTime;
        runnerTime = 0;
        nextNote = 0;
        if (activeRunnerLantern != null) activeRunnerLantern.color = Ice;
        activeRunnerLantern = null;
        snowPulse = 0;
        facing = 1;
        SelectPower(true);
        music.StartRunner();
        Say("Maintiens la direction pour distancer le FOG.", "Hold forward to outrun the FOG.", 5);
    }

    private void Respawn()
    {
        Play(4);
        Burst(player.position, Dust, 24);
        if (restoreRunner)
        {
            StartRunner();
            return;
        }
        RestorePosition(checkpoint);
        Say("Retour au dernier point de passage.", "Back to the last checkpoint.");
    }

    private void RestorePosition(Vector2 position)
    {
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
