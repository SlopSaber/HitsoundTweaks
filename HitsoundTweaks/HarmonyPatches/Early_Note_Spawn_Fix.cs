using SiraUtil.Affinity;
using System.Collections.Generic;
using Zenject;
#if LEGATO_BEFORE_MULTIPLAYER
using IPA.Utilities;
using SoundScheduleItem = BeatmapObjectData;
#else
using SoundScheduleItem = NoteController;
#endif

namespace HitsoundTweaks.HarmonyPatches;

/*
 * When notes are spawned immediately upon map load, the ATSC has not started yet and as a result the dspTimeOffset will be wrong
 * This means hitsounds will be scheduled to a time in the past, effectively skipping them
 * To solve this, check if ATSC state is Playing before creating hitsounds, and if not, queue them for later processing
 */
internal class Early_Note_Spawn_Fix : IAffinity, ILateTickable
{
    private readonly List<SoundScheduleItem> initQueue = new();
    private AudioTimeSyncController audio;
    private NoteCutSoundEffectManager manager;

    [AffinityPrefix]
#if LEGATO_BEFORE_MULTIPLAYER
    [AffinityPatch(typeof(NoteCutSoundEffectManager), Legato.Audio.HitsoundMethods.SpawnEffect)]
#else
    [AffinityPatch(typeof(NoteCutSoundEffectManager), nameof(NoteCutSoundEffectManager.HandleNoteWasSpawned))]
#endif
    private bool NoteSpawnPrefix(SoundScheduleItem __0, AudioTimeSyncController ____audioTimeSyncController, NoteCutSoundEffectManager __instance)
    {
        if (!ReferenceEquals(manager, __instance)) initQueue.Clear();
        manager = __instance;
        audio = ____audioTimeSyncController;
        if (____audioTimeSyncController == null)
        {
            return true;
        }

        if (!IsReady(____audioTimeSyncController))
        {
#if LEGATO_BEFORE_MULTIPLAYER
            if (__0 is NoteData { noteType: NoteType.NoteA or NoteType.NoteB }) initQueue.Add(__0);
#else
            initQueue.Add(__0);
#endif
            return false;
        }
        return true;
    }

    public void LateTick()
    {
        if (audio == null || manager == null)
        {
            initQueue.Clear();
            audio = null;
            manager = null;
            return;
        }
        if (IsReady(audio) && initQueue.Count > 0)
        {
            foreach (SoundScheduleItem item in initQueue)
            {
                if (item == null) continue;
#if LEGATO_BEFORE_MULTIPLAYER
                manager.InvokeMethod<object, NoteCutSoundEffectManager>(Legato.Audio.HitsoundMethods.SpawnEffect, item);
#else
                manager.HandleNoteWasSpawned(item);
#endif
            }
            initQueue.Clear();
        }
    }

    private static bool IsReady(AudioTimeSyncController audio)
    {
        if (!Legato.Gameplay.SongAudioAccess.IsPlaying(audio)) return false;
#if LEGATO_BEFORE_MULTIPLAYER
        return audio.audioSource != null && audio.audioSource.isPlaying;
#else
        return true;
#endif
    }
}
