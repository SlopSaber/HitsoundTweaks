using HarmonyLib;
using SiraUtil.Affinity;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace HitsoundTweaks.HarmonyPatches;

/*
 * This makes 2 changes to make hitsounds play more reliably
 * 1. Scheduling playback silently fails when there are no virtual voices available. To alleviate this, we schedule playback just ahead of time instead of at note spawn.
 * 2. AudioSource priorities are not managed very smoothly, which gives Unity little time to sort things out, leading to hitsounds cutting out, not playing, etc.
 *    This reworks priority assignment to smoothly scale priorities based on time relative to the note it's meant for, which greatly improves reliability
 */
internal class Hitsound_Reliability_Patches : IAffinity
{
#if LEGATO_BEFORE_MULTIPLAYER
    [AffinityPrefix]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private void ResetPlayback(ref bool ____isPlaying)
    {
        ____isPlaying = false;
    }

    [AffinityPostfix]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.ResumePlaying))]
    private void MarkResumed(ref bool ____isPlaying)
    {
        ____isPlaying = true;
    }
#endif

    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private IEnumerable<CodeInstruction> InitTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);

        // disable hitsound schedule on init
        for (int i = 0; i < code.Count - 4; i++)
        {
            if (code[i + 4].opcode == OpCodes.Callvirt && (MethodInfo)code[i + 4].operand == AccessTools.Method(typeof(AudioSource), nameof(AudioSource.PlayScheduled)))
            {
                // don't want to deal with fixing branches, so just replace it with NOPs
                for (int j = 0; j < 5; j++)
                {
                    code[i + j].opcode = OpCodes.Nop;
                }
                break;
            }
        }

        return code;
    }

    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffect), Legato.Audio.HitsoundMethods.EffectLateUpdate)]
    private IEnumerable<CodeInstruction> LateUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);

        // disable setting audio source priority
        for (int i = 0; i < code.Count - 3; i++)
        {
            if (code[i + 3].opcode == OpCodes.Callvirt && (MethodInfo)code[i + 3].operand == AccessTools.PropertySetter(typeof(AudioSource), nameof(AudioSource.priority)))
            {
                // don't want to deal with fixing branches, so just replace it with NOPs
                for (int j = 0; j < 4; j++)
                {
                    code[i + j].opcode = OpCodes.Nop;
                }
                break;
            }
        }

        return code;
    }

    [AffinityPrefix]
    [AffinityPatch(typeof(NoteCutSoundEffect), Legato.Audio.HitsoundMethods.EffectLateUpdate)]
    // try scheduling playback just ahead of time
    private void Prefix(AudioSource ____audioSource, double ____startDSPTime, ref bool ____isPlaying
#if LEGATO_BEFORE_MULTIPLAYER
        , bool ____paused, double ____endDSPtime
#endif
    )
    {
        const double scheduleAheadTime = 0.05;
        var dspTime = AudioSettings.dspTime;
#if LEGATO_BEFORE_MULTIPLAYER
        if (____paused || ____audioSource == null || dspTime >= ____endDSPtime)
            return;
#endif
        if (!____isPlaying && ____startDSPTime - dspTime < scheduleAheadTime)
        {
            // this is extremely hacky, absolutely terrible, and I shouldn't be doing this
            // but I have to keep track of state somewhere, and this seems to be unused
            // I'm sorry
            ____isPlaying = true;

            if (!____audioSource.isPlaying)
            {
                ____audioSource.timeSamples = 0;
#if LEGATO_BEFORE_MULTIPLAYER
                if (____startDSPTime <= dspTime)
                    ____audioSource.Play();
                else
                    ____audioSource.PlayScheduled(____startDSPTime);
#else
                ____audioSource.PlayScheduled(____startDSPTime);
#endif
            }
        }
    }

    [AffinityPatch(typeof(NoteCutSoundEffect), Legato.Audio.HitsoundMethods.EffectLateUpdate)]
    private void Postfix(bool ____noteWasCut, AudioSource ____audioSource, bool ____goodCut, double ____startDSPTime, float ____aheadTime
#if LEGATO_BEFORE_MULTIPLAYER
        , NoteCutSoundEffect __instance, bool ____paused
#endif
    )
    {
#if LEGATO_BEFORE_MULTIPLAYER
        if (____paused || ____audioSource == null || !__instance.isActiveAndEnabled)
            return;
#endif
        // set priority based on time relative to note time
        var dspTime = AudioSettings.dspTime;
        var noteTime = ____startDSPTime + ____aheadTime;
        if (!(____noteWasCut && !____goodCut)) // note hasn't been bad cut
        {
            int priority;
            if (dspTime - noteTime > 0)
            {
                const float priorityFalloff = 384;
                priority = Mathf.Clamp(32 + Mathf.RoundToInt((float)(dspTime - noteTime) * priorityFalloff), 32, 127);
            }
            else
            {
                const float priorityRampup = 192;
                priority = Mathf.Clamp(32 + Mathf.RoundToInt((float)(noteTime - dspTime) * priorityRampup), 32, 128);
            }

            if (____audioSource.priority != priority)
                ____audioSource.priority = priority;
        }
    }
}
