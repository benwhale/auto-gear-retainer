using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace AutoGearRetainer;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Never give away anything that is saved in one of your gearsets.</summary>
    public bool ProtectGearsetItems { get; set; } = true;

    /// <summary>Also look in the Armoury Chest (otherwise only the four inventory bags).</summary>
    public bool UseArmouryChest { get; set; } = true;

    /// <summary>Don't hand over gear that has materia melded into it.</summary>
    public bool SkipItemsWithMateria { get; set; } = false;

    /// <summary>For Miner/Botanist/Fisher retainers, break item level ties using Gathering + Perception.</summary>
    public bool GathererStatTiebreak { get; set; } = true;

    /// <summary>Item ids you never want handed to a retainer (glamour pieces, sentimental gear...).</summary>
    public HashSet<uint> ExcludedItemIds { get; set; } = new();

    /// <summary>Show the button on the retainer gear window.</summary>
    public bool ShowButton { get; set; } = true;

    /// <summary>Delay between individual item moves, in milliseconds.</summary>
    public int MoveDelayMs { get; set; } = 300;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
