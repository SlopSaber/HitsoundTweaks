using BeatSaberMarkupLanguage.Settings;
using Legato.Presentation;
using HitsoundTweaks.Configuration;
using System;
using Zenject;

namespace HitsoundTweaks.UI;

public class SettingsMenuManager : IInitializable, IDisposable
{
    private readonly BSMLSettings bsmlSettings;
    private readonly PluginConfig config;

    private const string SettingsMenuName = "HitsoundTweaks";
    private const string ResourcePath = "HitsoundTweaks.UI.ModSettingsView.bsml";

#if LEGATO_EARLY_SCENE_SETUP
    private SettingsMenuManager(PluginConfig config)
    {
        bsmlSettings = BSMLSettings.Instance;
        this.config = config;
    }
#else
    private SettingsMenuManager(BSMLSettings bsmlSettings, PluginConfig config)
    {
        this.bsmlSettings = bsmlSettings;
        this.config = config;
    }
#endif

    public void Initialize()
    {
        BsmlSettingsMenu.Add(bsmlSettings, SettingsMenuName, ResourcePath, config);
    }

    public void Dispose()
    {
        BsmlSettingsMenu.Remove(bsmlSettings, config);
    }
}
