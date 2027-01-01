using System;
using System.IO;
using FMODUnity;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class AutumnTempleMusic : IDisposable
{
    private const string TempleEvent = "event:/Musique/Platformer";
    private StudioEventEmitter sceneTemple;
    private FMOD.Studio.EventInstance temple;
    private FMOD.Sound runner;
    private FMOD.Channel runnerChannel;
    private float runnerOutputDelay;
    private float runnerPosition;
    private double runnerEndsAt;
    private double pausedAt;
    private bool runnerChannelStarted;
    public float RunnerDuration { get; private set; }

    public void StartTemple(Scene scene)
    {
        Stop();
        try
        {
            var studio = RuntimeManager.StudioSystem;
            var result = studio.getEvent(TempleEvent, out var description);
            if (result == FMOD.RESULT.OK)
            {
                studio.setParameterByName("Mort", 0);
                sceneTemple = FindSceneEmitter(scene, description);
                if (sceneTemple != null)
                {
                    sceneTemple.StopEvent = EmitterGameEvent.ObjectDestroy;
                    sceneTemple.AllowFadeout = false;
                    return;
                }
                result = description.createInstance(out temple);
            }
            if (result == FMOD.RESULT.OK)
            {
                SetFragments(0);
                temple.setVolume(.55f);
                result = temple.start();
            }
            if (result != FMOD.RESULT.OK)
            {
                Stop();
                Debug.LogWarning("Temple FMOD event could not start: " + result);
            }
        }
        catch (Exception exception)
        {
            Stop();
            Debug.LogWarning("Temple FMOD audio could not initialize: " + exception.Message);
        }
    }

    private static StudioEventEmitter FindSceneEmitter(Scene scene, FMOD.Studio.EventDescription description)
    {
        if (description.getID(out var guid) != FMOD.RESULT.OK) return null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (var emitter in root.GetComponentsInChildren<StudioEventEmitter>())
            {
                if (emitter.isActiveAndEnabled && emitter.EventReference.Guid == guid &&
                    (emitter.PlayEvent == EmitterGameEvent.ObjectStart ||
                     emitter.PlayEvent == EmitterGameEvent.ObjectEnable || emitter.IsPlaying()))
                    return emitter;
            }
        }
        return null;
    }

    public void SetFragments(int fragments)
    {
        if (temple.isValid())
            temple.setParameterByName("Clefs", fragments);
    }

    public void PrepareRunner(float fallbackDuration)
    {
        Stop();
        RunnerDuration = fallbackDuration;
        try
        {
            var core = RuntimeManager.CoreSystem;
            runnerOutputDelay = 0;
            if (core.getDSPBufferSize(out uint blockLength, out int blockCount) == FMOD.RESULT.OK &&
                core.getSoftwareFormat(out int sampleRate, out _, out _) == FMOD.RESULT.OK && sampleRate > 0)
            {
                // Approximate the queued output between the mix cursor and the speakers.
                runnerOutputDelay = Mathf.Clamp(blockLength * (blockCount - 1) * .5f / sampleRate, 0, .08f);
            }

            string path = Path.Combine(Application.streamingAssetsPath, AutumnTemple.RunnerTrackPath);
            var result = core.createStream(path, FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, out runner);
            if (result != FMOD.RESULT.OK)
                Debug.LogWarning("Runner FMOD stream could not open: " + result);
            else if (runner.getLength(out uint milliseconds, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK && milliseconds > 0)
                RunnerDuration = milliseconds * .001f;
        }
        catch (Exception exception)
        {
            Stop();
            Debug.LogWarning("Runner FMOD audio could not initialize: " + exception.Message);
        }
    }

    public void StartRunner(float startTime)
    {
        if (runnerChannel.hasHandle()) runnerChannel.stop();
        runnerChannel.clearHandle();
        runnerChannelStarted = false;
        runnerPosition = startTime;
        runnerEndsAt = double.PositiveInfinity;
        if (!runner.hasHandle()) return;

        var result = RuntimeManager.CoreSystem.playSound(runner, default, true, out runnerChannel);
        if (result == FMOD.RESULT.OK)
        {
            runnerChannel.setVolume(.53f);
            if (startTime > 0) result = runnerChannel.setPosition((uint)(startTime * 1000), FMOD.TIMEUNIT.MS);
            if (result == FMOD.RESULT.OK) result = runnerChannel.setPaused(false);
        }
        runnerChannelStarted = result == FMOD.RESULT.OK;
        if (!runnerChannelStarted)
            Debug.LogWarning("Runner FMOD stream could not start: " + result);
    }

    public float RunnerPosition(float fallback, out bool ended)
    {
        if (!runnerChannelStarted)
        {
            ended = fallback >= RunnerDuration;
            return Mathf.Min(fallback, RunnerDuration);
        }

        double now = Time.realtimeSinceStartupAsDouble;
        var state = runnerChannel.isPlaying(out bool playing);
        if (state == FMOD.RESULT.ERR_INVALID_HANDLE || state == FMOD.RESULT.ERR_CHANNEL_STOLEN ||
            (state == FMOD.RESULT.OK && !playing))
        {
            if (double.IsPositiveInfinity(runnerEndsAt))
                runnerEndsAt = now + runnerOutputDelay;
        }
        else if (runnerChannel.getPosition(out uint milliseconds, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK)
        {
            runnerPosition = Mathf.Clamp(milliseconds * .001f - runnerOutputDelay, runnerPosition, RunnerDuration);
        }

        ended = now >= runnerEndsAt;
        return ended ? RunnerDuration : runnerPosition;
    }

    public void SetPaused(bool paused)
    {
        if (sceneTemple != null && sceneTemple.EventInstance.isValid())
            sceneTemple.EventInstance.setPaused(paused);
        if (temple.isValid()) temple.setPaused(paused);
        if (runnerChannelStarted) runnerChannel.setPaused(paused);

        double now = Time.realtimeSinceStartupAsDouble;
        if (paused) pausedAt = now;
        else if (!double.IsPositiveInfinity(runnerEndsAt)) runnerEndsAt += now - pausedAt;
    }

    public void Dispose() => Stop();

    private void Stop()
    {
        if (sceneTemple != null) sceneTemple.Stop();
        sceneTemple = null;
        if (temple.isValid())
        {
            temple.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            temple.release();
        }
        temple.clearHandle();

        if (runnerChannel.hasHandle()) runnerChannel.stop();
        runnerChannel.clearHandle();

        if (runner.hasHandle()) runner.release();
        runner.clearHandle();
    }
}
