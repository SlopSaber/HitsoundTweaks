#if LEGATO_EARLY_SCENE_SETUP
using HarmonyLib;
using HitsoundTweaks.Configuration;
using IPA.Utilities;
using Legato.Gameplay;
using SiraUtil.Affinity;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine;
using Zenject;

namespace HitsoundTweaks.HarmonyPatches;

internal sealed class EarlyCutSounds : IAffinity
{
    private const float UnpitchedLeadTime = 0.185f;
    private const double ScheduleWindow = 0.05;
    private readonly PluginConfig config;
    private readonly AudioTimeSyncController songClock;
    private readonly ConditionalWeakTable<NoteCutSoundEffect, CutSound> sounds = new();

    private EarlyCutSounds(PluginConfig config, [Inject(Optional = true)] AudioTimeSyncController songClock)
    {
        this.config = config;
        this.songClock = songClock;
    }

    [AffinityPrefix, AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private void Prepare(NoteCutSoundEffect __instance, AudioSource ____audioSource, NoteData noteData,
        double noteDSPTime, ref float aheadTime, float missedTimeOffset, Saber saber)
    {
        float pitch = Random.Range(config.RandomPitchMin, config.RandomPitchMax);
        pitch = float.IsNaN(pitch) || float.IsInfinity(pitch) ? 1f : Mathf.Max(0.01f, pitch);
        float spatialLatency = config.EnableSpatialization ? aheadTime - UnpitchedLeadTime : 0f;
        aheadTime = UnpitchedLeadTime / pitch + spatialLatency;
        ____audioSource.pitch = pitch;
        ____audioSource.spatialize = config.EnableSpatialization;
        __instance.transform.position = config.StaticSoundPos || !config.EnableSpatialization
            ? Vector3.zero : saber.saberBladeTopPos;

        CutSound sound = sounds.GetValue(__instance, _ => new CutSound());
        sound.NoteTime = noteData.time;
        sound.NativeDspTime = noteDSPTime;
        sound.LeadTime = aheadTime;
        sound.MissOffset = Mathf.Max(0f, missedTimeOffset);
        sound.Scheduled = false;
        sound.BadCut = false;
    }

    [AffinityPrefix, AffinityPatch(typeof(NoteCutSoundEffect), "LateUpdate")]
    private bool UpdateSound(NoteCutSoundEffect __instance, AudioSource ____audioSource, Saber ____saber,
        bool ____noteWasCut)
    {
        if (!sounds.TryGetValue(__instance, out CutSound sound) || sound.BadCut)
            return true;

        if (!____noteWasCut && !config.StaticSoundPos && ____audioSource.spatialize)
            __instance.transform.position = ____saber.saberBladeTopPos;

        bool useSongClock = songClock != null && Time.captureFramerate == 0;
        if (useSongClock && !SongAudioAccess.IsPlaying(songClock))
            return true;

        double dspTime = AudioSettings.dspTime;
        double noteTime = useSongClock ? sound.NoteTime + SongAudioAccess.DspTimeOffset(songClock) : sound.NativeDspTime;
        double relativeTime = dspTime - noteTime;
        if (!sound.Scheduled)
        {
            if (relativeTime > sound.MissOffset || ____audioSource.clip == null)
            {
                __instance.InvokeMethod<object, NoteCutSoundEffect>("StopPlayingAndFinish");
                return false;
            }

            double startTime = noteTime - sound.LeadTime;
            if (startTime - dspTime <= ScheduleWindow)
            {
                ____audioSource.timeSamples = 0;
                if (startTime <= dspTime)
                    ____audioSource.Play();
                else
                    ____audioSource.PlayScheduled(startTime);
                sound.Scheduled = true;
            }
        }

        int priority = relativeTime >= 0
            ? Mathf.Clamp(32 + Mathf.RoundToInt((float)relativeTime * 384f), 32, 127)
            : Mathf.Clamp(32 + Mathf.RoundToInt((float)-relativeTime * 192f), 32, 128);
        if (____audioSource.priority != priority)
            ____audioSource.priority = priority;
        return true;
    }

    [AffinityPrefix, AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.NoteWasCut))]
    private void PrepareCut(NoteCutSoundEffect __instance, NoteController noteController, NoteCutInfo noteCutInfo,
        NoteData ____noteData, bool ____handleWrongSaberTypeAsGood, AudioSource ____audioSource)
    {
        if (____noteData.id != noteController.noteData.id || !sounds.TryGetValue(__instance, out CutSound sound))
            return;

        sound.BadCut = ____handleWrongSaberTypeAsGood
            ? !noteCutInfo.allExceptSaberTypeIsOK || noteCutInfo.saberTypeOK
            : !noteCutInfo.allIsOK;
        if (sound.BadCut)
        {
            ____audioSource.pitch = 1f;
            ____audioSource.spatialize = true;
        }
        if (sound.BadCut || (!config.StaticSoundPos && ____audioSource.spatialize))
            __instance.transform.position = noteCutInfo.cutPoint;
    }

    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    [AffinityPatch(typeof(NoteCutSoundEffect), "LateUpdate")]
    private IEnumerable<CodeInstruction> RewriteNativeSoundCalls(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo evaluate = AccessTools.Method(typeof(AnimationCurve), nameof(AnimationCurve.Evaluate), new[] { typeof(float) });
        MethodInfo position = AccessTools.PropertySetter(typeof(Transform), nameof(Transform.position));
        MethodInfo schedule = AccessTools.Method(typeof(AudioSource), nameof(AudioSource.PlayScheduled), new[] { typeof(double) });
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(evaluate))
                ReplaceCall(instruction, nameof(EvaluateVolume));
            else if (instruction.Calls(position))
                ReplaceCall(instruction, nameof(KeepModPosition));
            else if (instruction.Calls(schedule))
                ReplaceCall(instruction, nameof(DeferPlayback));
            yield return instruction;
        }
    }

    private static void ReplaceCall(CodeInstruction instruction, string method)
    {
        instruction.opcode = OpCodes.Call;
        instruction.operand = AccessTools.Method(typeof(EarlyCutSounds), method);
    }

    private static float EvaluateVolume(AnimationCurve curve, float speed) =>
        Plugin.EarlyConfig.IgnoreSaberSpeed ? 1f : curve.Evaluate(speed);

    // Init and LateUpdate leave playback timing and position to the affinity prefixes.
    private static void KeepModPosition(Transform _, Vector3 __) { }
    private static void DeferPlayback(AudioSource _, double __) { }

    private sealed class CutSound
    {
        internal float NoteTime;
        internal double NativeDspTime;
        internal float LeadTime;
        internal float MissOffset;
        internal bool Scheduled;
        internal bool BadCut;
    }
}
#endif
