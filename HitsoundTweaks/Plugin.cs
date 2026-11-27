using HitsoundTweaks.Configuration;
using HitsoundTweaks.Installers;
using IPA;
using IPA.Config;
using IPA.Config.Stores;
using SiraUtil.Zenject;
using System.Reflection;
using IPALogger = IPA.Logging.Logger;

namespace HitsoundTweaks;

[Plugin(RuntimeOptions.SingleStartInit), NoEnableDisable]
public class Plugin
{
    internal static IPALogger Log { get; private set; }
    internal static Assembly ExecutingAssembly { get; } = Assembly.GetExecutingAssembly();
#if LEGATO_EARLY_SCENE_SETUP
    internal static PluginConfig EarlyConfig { get; private set; }
#endif

    [Init]
    /// <summary>
    /// Called when the plugin is first loaded by IPA (either when the game starts or when the plugin is enabled if it starts disabled).
    /// [Init] methods that use a Constructor or called before regular methods like InitWithConfig.
    /// Only use [Init] with one Constructor.
    /// </summary>
    public void Init(IPALogger logger, Config config, Zenjector zenjector)
    {
        Log = logger;
        var pluginConfig = config.Generated<PluginConfig>();

#if LEGATO_EARLY_SCENE_SETUP
        EarlyConfig = pluginConfig;
        zenjector.Install<PlayerInstaller>(Location.GameCore);
#endif
        zenjector.Install<AppInstaller>(Location.App, pluginConfig);
        zenjector.Install<Installers.MenuInstaller>(Location.Menu);
    }
}
