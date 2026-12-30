using System;
using System.IO;
using FMODUnity;
using UnityEngine;

internal sealed class AutumnTempleMusic : IDisposable
{
    private const string TempleEvent = "event:/Musique/Platformer";
    private FMOD.Studio.EventInstance temple;
    private FMOD.Sound runner;
    private FMOD.Channel runnerChannel;

    public void StartTemple()
    {
        Stop();
        try
        {
            var studio = RuntimeManager.StudioSystem;
            var result = studio.getEvent(TempleEvent, out var description);
            if (result == FMOD.RESULT.OK) result = description.createInstance(out temple);
            if (result == FMOD.RESULT.OK)
            {
                studio.setParameterByName("Mort", 0);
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

    public void SetFragments(int fragments)
    {
        if (temple.isValid())
            temple.setParameterByName("Clefs", fragments);
    }

    public void StartRunner()
    {
        Stop();
        try
        {
            var core = RuntimeManager.CoreSystem;
            string path = Path.Combine(Application.streamingAssetsPath, "FOG", "Winter Runner.ogg");
            var result = core.createStream(path, FMOD.MODE._2D | FMOD.MODE.LOOP_OFF, out runner);
            if (result == FMOD.RESULT.OK)
                result = core.playSound(runner, default, true, out runnerChannel);
            if (result == FMOD.RESULT.OK)
            {
                runnerChannel.setVolume(.53f);
                result = runnerChannel.setPaused(false);
            }
            if (result != FMOD.RESULT.OK)
            {
                Stop();
                Debug.LogWarning("Runner FMOD stream could not start: " + result);
            }
        }
        catch (Exception exception)
        {
            Stop();
            Debug.LogWarning("Runner FMOD audio could not initialize: " + exception.Message);
        }
    }

    public float RunnerPosition(float fallback)
    {
        if (runnerChannel.hasHandle() &&
            runnerChannel.getPosition(out uint milliseconds, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK)
            return milliseconds * .001f;

        return fallback;
    }

    public void Dispose() => Stop();

    private void Stop()
    {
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
