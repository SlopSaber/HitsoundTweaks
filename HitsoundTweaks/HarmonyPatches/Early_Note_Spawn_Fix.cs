using SiraUtil.Affinity;
using System.Collections.Generic;
using Zenject;

namespace HitsoundTweaks.HarmonyPatches;

/*
 * When notes are spawned immediately upon map load, the ATSC has not started yet and as a result the dspTimeOffset will be wrong
 * This means hitsounds will be scheduled to a time in the past, effectively skipping them
 * To solve this, check if ATSC state is Playing before creating hitsounds, and if not, queue them for later processing
 */
internal class Early_Note_Spawn_Fix : IAffinity, ILateTickable
{
    private readonly List<NoteController> initQueue = new();
    private AudioTimeSyncController audio;
    private NoteCutSoundEffectManager manager;

    [AffinityPrefix]
    [AffinityPatch(typeof(NoteCutSoundEffectManager), nameof(NoteCutSoundEffectManager.HandleNoteWasSpawned))]
    private bool NoteSpawnPrefix(NoteController noteController, AudioTimeSyncController ____audioTimeSyncController, NoteCutSoundEffectManager __instance)
    {
        if (!ReferenceEquals(manager, __instance)) initQueue.Clear();
        manager = __instance;
        audio = ____audioTimeSyncController;
        if (____audioTimeSyncController == null)
        {
            return true;
        }

        if (____audioTimeSyncController.state != NativeAudioState.Playing)
        {
            initQueue.Add(noteController);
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
        if (Legato.Gameplay.SongAudioAccess.IsPlaying(audio) && initQueue.Count > 0)
        {
            foreach (NoteController item in initQueue)
                if (item != null) manager.HandleNoteWasSpawned(item);
            initQueue.Clear();
        }
    }
}
