using System.Numerics;
using Dalamud.Game.NativeWrapper;

namespace AutoGearRetainer.Gear;

/// <summary>The game's retainer gear window ("View retainer attributes and gear").</summary>
public static class RetainerWindow
{
    public const string AddonName = "RetainerCharacter";

    public static AtkUnitBasePtr Addon => Plugin.GameGui.GetAddonByName(AddonName);

    public static bool IsOpen
    {
        get
        {
            var a = Addon;
            return !a.IsNull && a.IsVisible;
        }
    }

    /// <summary>Top-left corner and scaled size of the window on screen.</summary>
    public static bool TryGetBounds(out Vector2 position, out Vector2 size)
    {
        var a = Addon;
        if (a.IsNull || !a.IsVisible)
        {
            position = size = Vector2.Zero;
            return false;
        }
        position = a.Position;
        size = a.ScaledSize;
        return true;
    }
}
