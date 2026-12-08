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
            // Just below the window's bottom-right corner, so we never cover game UI.
            var buttonWidth = ImGui.CalcTextSize("Recommended Gear").X + (ImGui.GetStyle().FramePadding.X * 2) + (ImGui.GetStyle().WindowPadding.X * 2);
            Position = new Vector2(pos.X + size.X - buttonWidth, pos.Y + size.Y);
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
