using HitsoundTweaks.HarmonyPatches;
#if LEGATO_EARLY_SCENE_SETUP
using SiraUtil.Affinity;
#endif
using Zenject;

namespace HitsoundTweaks.Installers;

public class PlayerInstaller : Installer
{
    public override void InstallBindings()
    {
#if LEGATO_EARLY_SCENE_SETUP
        Container.Bind<IAffinity>().To<AudioTimeSyncController_dspTimeOffset_Patch>().AsSingle();
        Container.Bind<IAffinity>().To<EarlyCutSounds>().AsSingle();
#else
        Container.BindInterfacesTo<NoteCutSoundEffect_Misc_Patches>().AsSingle();
        Container.BindInterfacesTo<NoteCutSoundEffect_Random_Pitch_Patch>().AsSingle();
        Container.BindInterfacesTo<NoteCutSoundEffect_Transform_Position_Init_Patch>().AsSingle();
        Container.BindInterfacesTo<NoteCutSoundEffect_Transform_Position_NoteWasCut_Patch>().AsSingle();
        Container.BindInterfacesTo<NoteCutSoundEffect_Transform_Position_LateUpdate_Patch>().AsSingle();
#if !LEGATO_BEFORE_MULTIPLAYER
        Container.BindInterfacesTo<NoteCutSoundEffectManager_Chain_Element_Hitsound_Patch>().AsSingle();
#endif
        Container.BindInterfacesTo<NoteCutSoundEffectManager_Max_Active_SoundEffects_Patch>().AsSingle();
#if !LEGATO_BEFORE_MULTIPLAYER
        Container.BindInterfacesTo<NoteCutSoundEffect_Chain_Element_Volume_Multiplier_Patch>().AsSingle();
#endif
#endif
    }
}
