using System;
using Dalamud.Configuration;

namespace ChatLock;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>Whether outgoing chat messages are currently being blocked.</summary>
    public bool Enabled { get; set; } = false;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
