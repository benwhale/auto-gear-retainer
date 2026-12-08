using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AutoGearRetainer.Gear;

/// <summary>Retainer equipment container slot indices (same layout as the player's EquippedItems).</summary>
public static class RetainerSlot
{
    public const int MainHand = 0;
    public const int OffHand = 1;
    public const int Head = 2;
    public const int Body = 3;
    public const int Hands = 4;
    public const int Waist = 5; // unused since 6.0
    public const int Legs = 6;
    public const int Feet = 7;
    public const int Ears = 8;
    public const int Neck = 9;
    public const int Wrists = 10;
    public const int RingRight = 11;
    public const int RingLeft = 12;
    public const int Count = 13;

    public static readonly int[] Planned =
        [MainHand, OffHand, Head, Body, Hands, Legs, Feet, Ears, Neck, Wrists, RingRight, RingLeft];

    public static string Name(int slot) => slot switch
    {
        MainHand => "Main Hand",
        OffHand => "Off Hand",
        Head => "Head",
        Body => "Body",
        Hands => "Hands",
        Waist => "Waist",
        Legs => "Legs",
        Feet => "Feet",
        Ears => "Earrings",
        Neck => "Necklace",
        Wrists => "Bracelets",
        RingRight => "Ring (R)",
        RingLeft => "Ring (L)",
        _ => $"Slot {slot}",
    };
}

/// <summary>One physical piece of gear, either in your bags/Armoury Chest or on the retainer.</summary>
public sealed class GearItem
{
    public required uint ItemId { get; init; }
    public required bool IsHq { get; init; }
    public required string Name { get; init; }
    public required ushort Icon { get; init; }
    public required uint ItemLevel { get; init; }
    public required bool IsUnique { get; init; }
    public required int MateriaCount { get; init; }
    public required int GatherStats { get; init; } // Gathering + Perception incl. HQ and materia
    public required InventoryType Container { get; init; }
    public required ushort Slot { get; init; }

    /// <summary>The retainer slot this item goes in (11 for rings; the planner picks 11 or 12).</summary>
    public required int TargetSlot { get; init; }

    /// <summary>True for two-handed main hands, which leave the off hand empty.</summary>
    public required bool BlocksOffHand { get; init; }

    public string DisplayName => IsHq ? $"{Name} " : Name;
}

public sealed class PlannedChange
{
    public required int RetainerSlot { get; init; }
    public GearItem? Current { get; init; }
    public required GearItem New { get; init; }
}

public static unsafe class RetainerState
{
    /// <summary>True while a venture is assigned: in progress, or done but the report not yet viewed.</summary>
    public static bool IsOnVenture(RetainerManager.Retainer* r) => r != null && r->VentureId != 0;

    public const string VentureMessage =
        "This retainer is on a venture. The game won't let you change their gear until it's over " +
        "(if it's finished, view the venture report first). Here's what would change:";
}

public sealed class GearPlan
{
    public ulong RetainerId { get; init; }
    public string RetainerName { get; init; } = "";
    public string ClassJobName { get; init; } = "";
    public byte ClassJob { get; init; }
    public byte Level { get; init; }

    /// <summary>
    /// The retainer has a venture assigned (in progress, or finished with a report waiting).
    /// The game won't let you change a retainer's gear until the venture is over.
    /// </summary>
    public bool OnVenture { get; init; }
    public uint CurrentAverageItemLevel { get; set; }
    public uint NewAverageItemLevel { get; set; }
    public List<PlannedChange> Changes { get; } = new();
    public List<string> Notes { get; } = new();
    public string? Error { get; init; }

    public static GearPlan Fail(string error) => new() { Error = error };
}
