using HitsoundTweaks.Configuration;
using HitsoundTweaks.HarmonyPatches;
using Zenject;

namespace HitsoundTweaks.Installers;

public class AppInstaller : Installer
{
    private readonly PluginConfig config;

    private AppInstaller(PluginConfig config)
    {
        this.config = config;
    }

    public override void InstallBindings()
    {
        Container.BindInstance(config).AsSingle();

#if LEGATO_EARLY_SCENE_SETUP
        Container.Bind<IInitializable>().To<AudioSettingsVoicesManager>().AsSingle();
#else
        Container.BindInterfacesAndSelfTo<AudioSettingsVoicesManager>().AsSingle();

        Container.BindInterfacesTo<AudioTimeSyncController_dspTimeOffset_Patch>().AsSingle();
        Container.BindInterfacesTo<Hitsound_Reliability_Patches>().AsSingle();
#if !LEGATO_BEFORE_MULTIPLAYER
        Container.BindInterfacesTo<NoteCutSoundEffectManager_Proximity_Check_Patch>().AsSingle();
#endif
        Container.BindInterfacesTo<Early_Note_Spawn_Fix>().AsSingle();
        Container.Install<PlayerInstaller>();
#endif
    }
}
