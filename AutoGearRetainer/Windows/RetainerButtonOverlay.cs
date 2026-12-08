using System.Numerics;
using AutoGearRetainer.Gear;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace AutoGearRetainer.Windows;

/// <summary>
/// A square "Recommended Gear" icon button on the retainer gear window, in the same place as the
/// one on your own Character window: the top-right corner of the gear panel, which on the retainer
/// window is the empty space to the right of "VENTURE".
/// </summary>
public sealed class RetainerButtonOverlay : Window
{
    // Positions in the RetainerCharacter addon's own (unscaled) units, from the Addon Inspector:
    // the gear panel (node #108) starts at x=392, and its right column of slots ends at
    // 392 + 262 + 52 = 706. The "VENTURE" row (node #102) is at y=46 and 36 units tall,
    // the same size as the game's own square buttons.
    private const float ButtonSizeUnits = 36f;
    private const float ButtonRightUnits = 706f;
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
                pos.X + ((ButtonRightUnits - ButtonSizeUnits) * scale),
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
            var icon = running ? FontAwesomeIcon.Hourglass : FontAwesomeIcon.SyncAlt;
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
