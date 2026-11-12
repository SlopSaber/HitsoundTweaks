using System;
using HitsoundTweaks.Configuration;
using UnityEngine;
using Zenject;

namespace HitsoundTweaks;

public class AudioSettingsVoicesManager : IInitializable
{
    private const int MaxConfiguredVoices = 256;
    [Inject] private readonly PluginConfig config = new();

    public int CurrentNumVirtualVoices { get; private set; } = AudioSettings.GetConfiguration().numVirtualVoices;

    public void Initialize()
    {
        var currentConfig = AudioSettings.GetConfiguration();
        CurrentNumVirtualVoices = currentConfig.numVirtualVoices;
        if (config.KeepGameVoiceLimits)
        {
            Plugin.Log.Info($"Keeping current audio voice limits: virtual={currentConfig.numVirtualVoices}, real={currentConfig.numRealVoices}");
            return;
        }

        var virtualVoices = config.VirtualVoices;
        var realVoices = config.RealVoices;
        if (virtualVoices < 1 || virtualVoices > MaxConfiguredVoices || realVoices < 1 ||
            realVoices > MaxConfiguredVoices || realVoices > virtualVoices)
        {
            Plugin.Log.Warn($"Invalid requested audio voice limits: virtual={virtualVoices}, real={realVoices}. " +
                $"Use 1-{MaxConfiguredVoices} with real no greater than virtual. Keeping current virtual={currentConfig.numVirtualVoices}, real={currentConfig.numRealVoices}.");
            return;
        }

        if (currentConfig.numVirtualVoices != virtualVoices || currentConfig.numRealVoices != realVoices)
        {
            try
            {
                if (!AudioSettings.Reset(currentConfig with
                {
                    numVirtualVoices = virtualVoices,
                    numRealVoices = realVoices
                }))
                    Plugin.Log.Warn($"Audio reconfiguration reported failure (requested virtual={virtualVoices}, real={realVoices}).");
            }
            catch (Exception exception)
            {
                Plugin.Log.Error($"Could not configure audio voice limits: {exception}");
            }
        }

        var actualConfig = AudioSettings.GetConfiguration();
        CurrentNumVirtualVoices = actualConfig.numVirtualVoices;
        Plugin.Log.Info($"Current audio voice limits: virtual={actualConfig.numVirtualVoices}, real={actualConfig.numRealVoices}");
        if (actualConfig.numVirtualVoices != virtualVoices || actualConfig.numRealVoices != realVoices)
        {
            Plugin.Log.Warn($"Audio voice limits differ from the requested virtual={virtualVoices}, real={realVoices}.");
        }
    }
}
