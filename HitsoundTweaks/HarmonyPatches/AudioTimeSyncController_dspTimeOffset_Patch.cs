using SiraUtil.Affinity;
using System;
using UnityEngine;
#if LEGATO_EARLY_STANDARD_MAPS
using DoubleVariableSetter = DoubleSO;
#endif

namespace HitsoundTweaks.HarmonyPatches;

/*
 * For some reason, either the dspTime or the AudioSource time doesn't behave as it should, resulting in the _dspTimeOffset field oscillating between several discrete values
 * This causes hitsound timings to be irregular, which is audible to the player
 * To fix this, we patch out the _dspTimeOffset update, and reimplement it to follow a cumulative average of the target offset calculated each frame
 * The actual _dspTimeOffset value is set to whatever target offset we find that is closest to the average
 * Why? Because the target offset is always either exactly right, or off by a significant amount
 * The average tells us which of the encountered values should be considered the correct one
 * With this approach, sample-perfect timing is achieved reliably
 */
internal class AudioTimeSyncController_dspTimeOffset_Patch : IAffinity
{
    // reimplement _dspTimeOffset correction
    private bool firstCorrectionDone = false;
    private int averageCount = 1;
    private double averageOffset = 0.0;

    private double dspTimeOffset = 0;

#if LEGATO_EARLY_SCENE_SETUP
    [AffinityPatch(typeof(AudioTimeSyncController), "StartSong")]
    private void ResetClock()
    {
        firstCorrectionDone = false;
    }

    [AffinityPatch(typeof(AudioTimeSyncController), "Update")]
    private void Postfix(AudioSource ____audioSource, DoubleVariableSetter ____dspTimeOffset, bool ____audioStarted)
    {
        if (!____audioStarted || Time.captureFramerate != 0 || ____audioSource == null ||
            !____audioSource.isPlaying || ____audioSource.clip == null || ____dspTimeOffset == null)
            return;

        double target = AudioSettings.dspTime - ____audioSource.timeSamples / (double)____audioSource.clip.frequency;
#if LEGATO_EARLY_STANDARD_MAPS
        ____dspTimeOffset.value = CorrectOffset(target);
#else
        ____dspTimeOffset.SetValue(CorrectOffset(target));
#endif
    }
#else
    [AffinityPatch(typeof(AudioTimeSyncController), nameof(AudioTimeSyncController.Update))]
    private void Postfix(ref double ____dspTimeOffset, AudioSource ____audioSource, float ____timeScale, NativeAudioState ____state)
    {
        if (____state == NativeAudioState.Stopped)
        {
            firstCorrectionDone = false; // easiest way to reset this flag, Update is reliably called at least a few frames before playback starts
            dspTimeOffset = 0;
            return;
        }

        // Keep the original `dspTimeOffset` during recording
        if (Time.captureFramerate != 0 || ____audioSource == null || ____audioSource.clip == null || ____timeScale <= 0f) {
            return;
        }

        var audioTime = ____audioSource.timeSamples / (double)____audioSource.clip.frequency;
        var targetOffset = AudioSettings.dspTime - (audioTime / (double)____timeScale);
        ____dspTimeOffset = CorrectOffset(targetOffset);
    }
#endif

    private double CorrectOffset(double targetOffset)
    {
        const double maxDiscrepancy = 0.05;
        const double syncOffset = -0.0043;

        if (!firstCorrectionDone || Math.Abs(averageOffset - targetOffset) > maxDiscrepancy)
        {
            averageOffset = targetOffset;
            averageCount = 1;
            firstCorrectionDone = true;
            dspTimeOffset = targetOffset;
        }
        else
        {
            // lock in value after some time
            if (averageCount < 10000)
            {
                // update cumulative average
                averageOffset = (averageOffset * averageCount + targetOffset) / (averageCount + 1);
                averageCount++;

                // set dspTimeOffset to whatever targetOffset encountered that is closest to the average
                if (Math.Abs(targetOffset - (averageOffset + syncOffset)) < Math.Abs(dspTimeOffset - (averageOffset + syncOffset)))
                {
                    dspTimeOffset = targetOffset;
                }
            }
        }

        return dspTimeOffset;
    }
}
