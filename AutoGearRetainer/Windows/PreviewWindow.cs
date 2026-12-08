using System.Numerics;
using AutoGearRetainer.Gear;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace AutoGearRetainer.Windows;

/// <summary>The "Recommended Gear" dialog: what will change, then Equip / Cancel.</summary>
public sealed class PreviewWindow : Window
{
    private readonly Plugin plugin;
    private GearPlan? plan;

    public PreviewWindow(Plugin plugin)
        : base("Recommended Gear (Retainer)###AutoGearRetainerPreview", ImGuiWindowFlags.NoCollapse)
    {
        this.plugin = plugin;
        Size = new Vector2(560, 380);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Refresh()
    {
        try
        {
            plan = plugin.Planner.BuildPlan();
        }
        catch (System.Exception e)
        {
            Plugin.Log.Error(e, "Failed to build gear plan");
            plan = GearPlan.Fail($"Something went wrong working out gear: {e.Message}");
        }
    }

    public override void Draw()
    {
        if (plan == null) Refresh();
        var p = plan!;

        if (p.Error != null)
        {
            ImGui.TextColored(ImGuiColors.DalamudOrange, p.Error);
            if (ImGui.Button("Try again")) Refresh();
            return;
        }

        ImGui.Text($"{p.RetainerName}  ·  {p.ClassJobName} Lv{p.Level}");
        ImGui.SameLine();
        var up = p.NewAverageItemLevel > p.CurrentAverageItemLevel;
        ImGui.TextColored(up ? ImGuiColors.HealerGreen : ImGuiColors.DalamudGrey,
            up ? $"Item level {p.CurrentAverageItemLevel} → {p.NewAverageItemLevel}" : $"Item level {p.CurrentAverageItemLevel}");

        ImGui.Separator();

        if (p.OnVenture && p.Changes.Count > 0)
            ImGui.TextColored(ImGuiColors.DalamudOrange, RetainerState.VentureMessage);

        if (p.Changes.Count == 0)
        {
            ImGui.TextWrapped("No upgrades found. This retainer is already wearing the best gear you have spare for it.");
        }
        else
        {
            using var table = ImRaii.Table("changes", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY,
                new Vector2(0, -ImGui.GetFrameHeightWithSpacing() * (p.Notes.Count > 0 ? 3.5f : 1.5f)));
            if (table)
            {
                ImGui.TableSetupColumn("Slot", ImGuiTableColumnFlags.WidthFixed, 80 * ImGuiHelpers.GlobalScale);
                ImGui.TableSetupColumn("Current");
                ImGui.TableSetupColumn("Recommended");
                ImGui.TableHeadersRow();
                foreach (var c in p.Changes)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.Text(RetainerSlot.Name(c.RetainerSlot));
                    ImGui.TableNextColumn();
                    DrawItem(c.Current, ImGuiColors.DalamudGrey);
                    ImGui.TableNextColumn();
                    DrawItem(c.New, ImGuiColors.HealerGreen);
                }
            }
        }

        foreach (var note in p.Notes)
            ImGui.TextColored(ImGuiColors.DalamudYellow, note);

        var running = plugin.Equipper.IsRunning;
        var windowOpen = RetainerWindow.IsOpen;
        using (ImRaii.Disabled(running || p.Changes.Count == 0 || !windowOpen || p.OnVenture))
        {
            if (ImGui.Button("Equip"))
            {
                plugin.Equipper.Start(p, plugin.Configuration.MoveDelayMs);
            }
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            if (p.OnVenture)
                ImGui.SetTooltip("This retainer is on a venture, so the game won't allow gear changes.");
            else if (!windowOpen)
                ImGui.SetTooltip("Open the retainer's gear window first (\"View retainer attributes and gear\").");
        }

        ImGui.SameLine();
        if (running)
        {
            if (ImGui.Button("Stop")) plugin.Equipper.Abort("stopped by you");
        }
        else if (ImGui.Button("Refresh"))
        {
            Refresh();
        }

        ImGui.SameLine();
        if (ImGui.Button("Settings")) plugin.ConfigWindow.Toggle();

        if (!string.IsNullOrEmpty(plugin.Equipper.Status))
        {
            ImGui.SameLine();
            ImGui.TextDisabled(plugin.Equipper.Status);
        }

        // Once a run finishes, show the new state.
        if (!running && justRan) Refresh();
        justRan = running;
    }

    private bool justRan;

    private static void DrawItem(GearItem? item, Vector4 colour)
    {
        if (item == null)
        {
            ImGui.TextDisabled("(empty)");
            return;
        }
        var size = new Vector2(ImGui.GetTextLineHeight());
        var icon = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(item.Icon, item.IsHq)).GetWrapOrEmpty();
        ImGui.Image(icon.Handle, size);
        ImGui.SameLine();
        ImGui.TextColored(colour, $"i{item.ItemLevel}");
        ImGui.SameLine();
        ImGui.Text(item.DisplayName);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"From: {item.Container} slot {item.Slot}" + (item.MateriaCount > 0 ? $"\nMateria: {item.MateriaCount}" : ""));
    }
}
