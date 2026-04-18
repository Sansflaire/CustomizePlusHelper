using Dalamud.Configuration;

namespace CustomizePlusHelper;

[System.Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // Future per-plugin config fields go here.
    // e.g. saved profile sets, automation rules, etc.
}
