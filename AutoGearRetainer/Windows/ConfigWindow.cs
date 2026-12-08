using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;

namespace AutoGearRetainer.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private string excludeInput = "";

    public ConfigWindow(Plugin plugin) : base("Auto Gear Retainer Settings###AutoGearRetainerConfig")
    {
        this.plugin = plugin;
        Size = new Vector2(420, 380);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var c = plugin.Configuration;
        var changed = false;

        var v = c.ShowButton;
        if (ImGui.Checkbox("Show the button on the retainer gear window", ref v)) { c.ShowButton = v; changed = true; }

        v = c.ProtectGearsetItems;
        if (ImGui.Checkbox("Never use items saved in my gearsets", ref v)) { c.ProtectGearsetItems = v; changed = true; }

        v = c.UseArmouryChest;
        if (ImGui.Checkbox("Look in the Armoury Chest as well as my bags", ref v)) { c.UseArmouryChest = v; changed = true; }

        v = c.SkipItemsWithMateria;
        if (ImGui.Checkbox("Skip gear with materia melded", ref v)) { c.SkipItemsWithMateria = v; changed = true; }

        v = c.GathererStatTiebreak;
        if (ImGui.Checkbox("Gatherers: break item level ties with Gathering + Perception", ref v)) { c.GathererStatTiebreak = v; changed = true; }

        var delay = c.MoveDelayMs;
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderInt("Delay between moves (ms)", ref delay, 100, 2000)) { c.MoveDelayMs = delay; changed = true; }

        ImGui.Separator();
        ImGui.Text("Never give these items to a retainer:");
        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##exclude", "Item name or ID", ref excludeInput, 100);
        ImGui.SameLine();
        if (ImGui.Button("Add") && !string.IsNullOrWhiteSpace(excludeInput))
        {
            var sheet = Plugin.DataManager.GetExcelSheet<Item>();
            if (uint.TryParse(excludeInput, out var id) && sheet.HasRow(id))
            {
                c.ExcludedItemIds.Add(id);
                changed = true;
            }
            else
            {
                var match = sheet.FirstOrDefault(i => i.Name.ToString().Equals(excludeInput.Trim(), System.StringComparison.OrdinalIgnoreCase));
                if (match.RowId != 0)
                {
                    c.ExcludedItemIds.Add(match.RowId);
                    changed = true;
                }
            }
            excludeInput = "";
        }

        using (var list = ImRaii.Child("excluded", new Vector2(0, 0), true))
        {
            if (list)
            {
                foreach (var id in c.ExcludedItemIds.ToList())
                {
                    var name = Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(id, out var row) ? row.Name.ToString() : $"#{id}";
                    if (ImGui.SmallButton($"x##{id}"))
                    {
                        c.ExcludedItemIds.Remove(id);
                        changed = true;
                    }
                    ImGui.SameLine();
                    ImGui.Text(name);
                }
            }
        }

        if (changed) c.Save();
    }
}
