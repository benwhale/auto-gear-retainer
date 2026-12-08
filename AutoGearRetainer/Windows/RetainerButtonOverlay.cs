using System.Numerics;
using AutoGearRetainer.Gear;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace AutoGearRetainer.Windows;

/// <summary>
/// A square "Recommended Gear" icon button on the retainer gear window, in the same place as the
/// one on your own Character window: the top-left corner of the gear panel, which on the retainer
/// window is the space to the left of "VENTURE".
/// </summary>
public sealed class RetainerButtonOverlay : Window
{
    // Positions in the RetainerCharacter addon's own (unscaled) units, from the Addon Inspector:
    // the "VENTURE" row (node #102) starts at x=392, y=46 and holds a hidden 36x36 button
    // (node #103) at its left edge, the same size and spot as the Character window's
    // Recommended Gear button, so we sit exactly there.
    private const float ButtonSizeUnits = 36f;
    private const float ButtonLeftUnits = 392f;
    private const float ButtonTopUnits = 46f;

    private readonly Plugin plugin;
    private float buttonSizePx = 36f;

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
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);

        if (RetainerWindow.TryGetBounds(out var pos, out _))
        {
            var scale = RetainerWindow.Scale;
            buttonSizePx = ButtonSizeUnits * scale;
            Position = new Vector2(
                pos.X + (ButtonLeftUnits * scale),
                pos.Y + (ButtonTopUnits * scale));
            PositionCondition = ImGuiCond.Always;
        }
    }

    public override void PostDraw() => ImGui.PopStyleVar(2);

    public override void Draw()
    {
        var running = plugin.Equipper.IsRunning;
        var size = new Vector2(buttonSizePx);

        using (ImRaii.Disabled(running))
        using (ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, buttonSizePx * 0.2f))
        using (ImRaii.PushColor(ImGuiCol.Button, new Vector4(0.16f, 0.16f, 0.16f, 0.95f)))
        using (ImRaii.PushColor(ImGuiCol.ButtonHovered, new Vector4(0.30f, 0.30f, 0.30f, 1f)))
        using (ImRaii.PushColor(ImGuiCol.ButtonActive, new Vector4(0.40f, 0.40f, 0.40f, 1f)))
        using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
        {
            // Scale the glyph with the window so it fills the button like the game's icon does.
            ImGui.SetWindowFontScale(buttonSizePx / 36f * 1.1f);
            var icon = running ? FontAwesomeIcon.Hourglass : FontAwesomeIcon.Male;
            if (ImGui.Button(icon.ToIconString(), size))
                plugin.OpenPreview();
            ImGui.SetWindowFontScale(1f);
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(running
                ? "Equipping..."
                : "Recommended Gear\nPick the highest item level gear this retainer can wear from your\ninventory and Armoury Chest, skipping anything in your gearsets.");
    }
}
