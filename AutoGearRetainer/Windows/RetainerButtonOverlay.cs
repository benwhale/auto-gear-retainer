using System;
using System.Numerics;
using AutoGearRetainer.Gear;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AutoGearRetainer.Windows;

/// <summary>
/// A small "Recommended Gear" button pinned to the bottom-right corner of the retainer gear
/// window, mirroring the button on your own Character window.
/// </summary>
public sealed class RetainerButtonOverlay : Window
{
    private readonly Plugin plugin;

    public RetainerButtonOverlay(Plugin plugin)
        : base("##AutoGearRetainerButton",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking)
    {
        this.plugin = plugin;
        IsOpen = true;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        ForceMainWindow = true;
    }

    public override bool DrawConditions() =>
        plugin.Configuration.ShowButton && RetainerWindow.IsOpen;

    public override void PreDraw()
    {
        if (RetainerWindow.TryGetBounds(out var pos, out var size))
        {
            // Inside the window, in the empty strip along its bottom edge (below the stats and
            // gear panels, which end ~45 units above the bottom), right-aligned like the game's
            // own Recommended Gear button. The window's own scale is used so it tracks UI size.
            var style = ImGui.GetStyle();
            var buttonSize = new Vector2(
                ImGui.CalcTextSize("Recommended Gear").X + (style.FramePadding.X * 2) + (style.WindowPadding.X * 2),
                ImGui.GetFrameHeight() + (style.WindowPadding.Y * 2));
            var scale = RetainerWindow.Scale;
            var x = pos.X + size.X - buttonSize.X - (16 * scale);
            var y = pos.Y + size.Y - buttonSize.Y - (10 * scale);

            // Never let it leave the screen.
            var display = ImGui.GetIO().DisplaySize;
            x = Math.Clamp(x, 0, Math.Max(0, display.X - buttonSize.X));
            y = Math.Clamp(y, 0, Math.Max(0, display.Y - buttonSize.Y));

            Position = new Vector2(x, y);
            PositionCondition = ImGuiCond.Always;
        }
    }

    public override void Draw()
    {
        var running = plugin.Equipper.IsRunning;
        using (Dalamud.Interface.Utility.Raii.ImRaii.Disabled(running))
        {
            if (ImGui.Button(running ? "Equipping..." : "Recommended Gear"))
                plugin.OpenPreview();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Pick the highest item level gear this retainer can wear from your inventory\nand Armoury Chest, skipping anything in your gearsets.");
    }
}
