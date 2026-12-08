using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace AutoGearRetainer.Gear;

/// <summary>
/// Works out the "recommended gear" for the retainer that is currently open.
/// Rules:
///  * Only gear the retainer's class/job can wear at its current level.
///  * Highest item level wins (Gathering + Perception breaks ties for gatherers if enabled).
///  * Never takes items saved in your gearsets (one physical copy is protected per gearset reference).
///  * Never takes items you have currently equipped (they are not in the searched containers).
///  * Respects the game's unique-item rules for retainers.
/// </summary>
public sealed unsafe class GearPlanner
{
    private const uint BaseParamGathering = 72;
    private const uint BaseParamPerception = 73;

    private static readonly InventoryType[] Bags =
        [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4];

    public static readonly InventoryType[] Armoury =
    [
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead, InventoryType.ArmoryBody,
        InventoryType.ArmoryHands, InventoryType.ArmoryLegs, InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
        InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings,
    ];

    private static readonly InventoryType[] RetainerPages =
    [
        InventoryType.RetainerPage1, InventoryType.RetainerPage2, InventoryType.RetainerPage3, InventoryType.RetainerPage4,
        InventoryType.RetainerPage5, InventoryType.RetainerPage6, InventoryType.RetainerPage7,
    ];

    private readonly Configuration config;
    private readonly Dictionary<uint, PropertyInfo?> classJobColumn = new();

    public GearPlanner(Configuration config) => this.config = config;

    public IEnumerable<InventoryType> SourceContainers =>
        config.UseArmouryChest ? Bags.Concat(Armoury) : Bags;

    public GearPlan BuildPlan()
    {
        var rm = RetainerManager.Instance();
        if (rm == null || !rm->IsReady)
            return GearPlan.Fail("Retainer data isn't loaded. Talk to a summoning bell and open a retainer first.");

        var retainer = rm->GetActiveRetainer();
        if (retainer == null || retainer->RetainerId == 0)
            return GearPlan.Fail("No retainer is open. Open a retainer from a summoning bell.");

        var im = InventoryManager.Instance();
        var equipped = im->GetInventoryContainer(InventoryType.RetainerEquippedItems);
        if (equipped == null || !equipped->IsLoaded)
            return GearPlan.Fail("The retainer's equipment isn't loaded yet. Open the retainer's gear window.");

        if (retainer->ClassJob == 0)
            return GearPlan.Fail("This retainer has no class yet.");

        var classJobSheet = Plugin.DataManager.GetExcelSheet<ClassJob>();
        var plan = new GearPlan
        {
            RetainerId = retainer->RetainerId,
            RetainerName = retainer->NameString,
            ClassJob = retainer->ClassJob,
            ClassJobName = classJobSheet.TryGetRow(retainer->ClassJob, out var cj) ? cj.Abbreviation.ToString() : $"#{retainer->ClassJob}",
            Level = retainer->Level,
            OnVenture = RetainerState.IsOnVenture(retainer),
        };
        var isGatherer = retainer->ClassJob is 16 or 17 or 18;

        // --- What the retainer is wearing now -------------------------------------------------
        var current = new GearItem?[RetainerSlot.Count];
        for (var i = 0; i < RetainerSlot.Count; i++)
        {
            var slotItem = equipped->GetInventorySlot(i);
            if (slotItem != null && slotItem->ItemId != 0)
                current[i] = Describe(slotItem, InventoryType.RetainerEquippedItems, (ushort)i, i);
        }

        // --- Candidates from your bags / Armoury Chest ------------------------------------------
        var reserved = config.ProtectGearsetItems ? GearsetReservations() : new Dictionary<(uint, bool), int>();
        var retainerHeld = ItemIdsIn(RetainerPages);
        var playerHeld = ItemIdsIn(SourceContainers);

        var candidates = new List<GearItem>();
        foreach (var type in SourceContainers)
        {
            var container = im->GetInventoryContainer(type);
            if (container == null || !container->IsLoaded) continue;
            for (var s = 0; s < container->Size; s++)
            {
                var it = container->GetInventorySlot(s);
                if (it == null || it->ItemId == 0) continue;
                if (!IsWearable(it->ItemId, plan.ClassJob, plan.Level, out var targetSlot)) continue;
                if (config.ExcludedItemIds.Contains(it->ItemId)) continue;
                if (config.SkipItemsWithMateria && it->GetMateriaCount() > 0) continue;

                var g = Describe(it, type, (ushort)s, targetSlot);
                // Game rule: a retainer can't receive a unique item if it already has a copy in its own inventory.
                if (g.IsUnique && retainerHeld.Contains(g.ItemId)) continue;
                candidates.Add(g);
            }
        }

        // Protect gearset items: for each (item, HQ) referenced by gearsets, hold back that many copies.
        // Keep the copies with the most materia (most likely to be the "real" melded piece).
        candidates = candidates
            .GroupBy(c => (c.ItemId, c.IsHq))
            .SelectMany(grp =>
            {
                reserved.TryGetValue(grp.Key, out var hold);
                return grp.OrderByDescending(c => c.MateriaCount).Skip(hold);
            })
            .ToList();

        // Game rule: replacing a unique item that you also carry a copy of would leave you with two, so it's blocked.
        bool IsLocked(int slot) => current[slot] is { IsUnique: true } cur && playerHeld.Contains(cur.ItemId);
        void NoteLocked(int slot) =>
            plan.Notes.Add($"{RetainerSlot.Name(slot)}: can't swap out {current[slot]!.Name}, you're carrying another copy of that unique item.");

        long Score(GearItem g) =>
            (long)g.ItemLevel * 1_000_000
            + (isGatherer && config.GathererStatTiebreak ? Math.Min(g.GatherStats, 99_999) * 10L : 0)
            + (g.IsHq ? 1 : 0);

        var final = (GearItem?[])current.Clone();

        // --- Main hand ---------------------------------------------------------------------------
        {
            var hasOffHand = current[RetainerSlot.OffHand] != null;
            var best = candidates
                .Where(c => c.TargetSlot == RetainerSlot.MainHand)
                // Don't pick a two-hander if it would knock an equipped off hand into your bags.
                .Where(c => !(c.BlocksOffHand && hasOffHand))
                .OrderByDescending(Score)
                .FirstOrDefault();
            if (best != null && (current[RetainerSlot.MainHand] == null || Score(best) > Score(current[RetainerSlot.MainHand]!)))
            {
                if (IsLocked(RetainerSlot.MainHand)) NoteLocked(RetainerSlot.MainHand);
                else final[RetainerSlot.MainHand] = best;
            }
        }

        // --- Single slots ------------------------------------------------------------------------
        foreach (var slot in new[] { RetainerSlot.OffHand, RetainerSlot.Head, RetainerSlot.Body, RetainerSlot.Hands, RetainerSlot.Legs, RetainerSlot.Feet, RetainerSlot.Ears, RetainerSlot.Neck, RetainerSlot.Wrists })
        {
            if (slot == RetainerSlot.OffHand && final[RetainerSlot.MainHand] is { BlocksOffHand: true }) continue;
            var best = candidates.Where(c => c.TargetSlot == slot).OrderByDescending(Score).FirstOrDefault();
            if (best != null && (current[slot] == null || Score(best) > Score(current[slot]!)))
            {
                if (IsLocked(slot)) NoteLocked(slot);
                else final[slot] = best;
            }
        }

        // --- Rings: pick the best two overall (current rings included), never two of the same unique ring.
        {
            var lockR = IsLocked(RetainerSlot.RingRight);
            var lockL = IsLocked(RetainerSlot.RingLeft);
            var bestRingScore = candidates.Where(c => c.TargetSlot == RetainerSlot.RingRight).Select(Score).DefaultIfEmpty(-1).Max();
            if (lockR && bestRingScore > Score(current[RetainerSlot.RingRight]!)) NoteLocked(RetainerSlot.RingRight);
            if (lockL && bestRingScore > Score(current[RetainerSlot.RingLeft]!)) NoteLocked(RetainerSlot.RingLeft);
            var pool = new List<GearItem>();
            pool.AddRange(candidates.Where(c => c.TargetSlot == RetainerSlot.RingRight));
            if (current[RetainerSlot.RingRight] != null) pool.Add(current[RetainerSlot.RingRight]!);
            if (current[RetainerSlot.RingLeft] != null) pool.Add(current[RetainerSlot.RingLeft]!);

            var picked = new List<GearItem>();
            // A locked slot keeps its ring.
            if (lockR) picked.Add(current[RetainerSlot.RingRight]!);
            if (lockL) picked.Add(current[RetainerSlot.RingLeft]!);
            foreach (var r in pool.OrderByDescending(Score))
            {
                if (picked.Count >= 2) break;
                if (picked.Contains(r)) continue;
                if (r.IsUnique && picked.Any(p => p.ItemId == r.ItemId)) continue;
                picked.Add(r);
            }

            // Rings already worn stay where they are; new rings fill the remaining finger(s).
            var newRings = new Queue<GearItem>(picked.Where(p => p.Container != InventoryType.RetainerEquippedItems));
            foreach (var slot in new[] { RetainerSlot.RingRight, RetainerSlot.RingLeft })
            {
                var cur = current[slot];
                if (cur != null && picked.Contains(cur)) continue;
                if (newRings.Count > 0) final[slot] = newRings.Dequeue();
            }
        }

        // --- Build the change list -----------------------------------------------------------------
        foreach (var slot in RetainerSlot.Planned)
        {
            var n = final[slot];
            if (n != null && !ReferenceEquals(n, current[slot]))
                plan.Changes.Add(new PlannedChange { RetainerSlot = slot, Current = current[slot], New = n });
        }

        plan.CurrentAverageItemLevel = AverageItemLevel(current);
        plan.NewAverageItemLevel = AverageItemLevel(final);
        return plan;
    }

    /// <summary>Same formula the game uses for the retainer's average item level (two-handers count twice).</summary>
    public static uint AverageItemLevel(GearItem?[] gear)
    {
        uint sum = 0;
        foreach (var slot in RetainerSlot.Planned)
        {
            if (slot == RetainerSlot.OffHand && gear[RetainerSlot.MainHand] is { BlocksOffHand: true })
            {
                sum += gear[RetainerSlot.MainHand]!.ItemLevel;
                continue;
            }
            sum += gear[slot]?.ItemLevel ?? 0;
        }
        return sum / 12;
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>Can a retainer of this class/level wear the item, and in which slot?</summary>
    public bool IsWearable(uint itemId, byte classJob, byte level, out int targetSlot)
    {
        targetSlot = -1;
        if (!Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item)) return false;
        if (item.LevelEquip > level) return false;
        if (item.EquipRestriction.RowId > 1) return false;   // race/gender-locked: we can't see the retainer's race
        if (item.GrandCompany.RowId != 0) return false;      // GC-locked gear
        if (item.IsPvP) return false;
        if (!ClassJobCanUse(item.ClassJobCategory.RowId, classJob)) return false;

        if (!item.EquipSlotCategory.IsValid) return false;
        var esc = item.EquipSlotCategory.Value;
        targetSlot = PrimarySlot(esc);
        if (targetSlot < 0) return false;

        // Skip gear that blocks other slots (robes that hide legs, etc.) except two-handed weapons.
        var blocks = new[] { esc.Head, esc.Body, esc.Gloves, esc.Legs, esc.Feet, esc.Ears, esc.Neck, esc.Wrists, esc.FingerL, esc.FingerR };
        if (blocks.Any(v => v < 0)) return false;
        if (targetSlot != RetainerSlot.MainHand && esc.OffHand < 0) return false;
        return true;
    }

    private static int PrimarySlot(EquipSlotCategory e)
    {
        if (e.MainHand > 0) return RetainerSlot.MainHand;
        if (e.OffHand > 0) return RetainerSlot.OffHand;
        if (e.Head > 0) return RetainerSlot.Head;
        if (e.Body > 0) return RetainerSlot.Body;
        if (e.Gloves > 0) return RetainerSlot.Hands;
        if (e.Legs > 0) return RetainerSlot.Legs;
        if (e.Feet > 0) return RetainerSlot.Feet;
        if (e.Ears > 0) return RetainerSlot.Ears;
        if (e.Neck > 0) return RetainerSlot.Neck;
        if (e.Wrists > 0) return RetainerSlot.Wrists;
        if (e.FingerR > 0 || e.FingerL > 0) return RetainerSlot.RingRight;
        return -1; // waist, soul crystal, not equipment
    }

    /// <summary>ClassJobCategory has one bool column per ClassJob, named by its English abbreviation.</summary>
    private bool ClassJobCanUse(uint categoryId, byte classJob)
    {
        if (!classJobColumn.TryGetValue(classJob, out var prop))
        {
            var abbr = Plugin.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English)
                .TryGetRow(classJob, out var cj) ? cj.Abbreviation.ToString() : "";
            prop = typeof(ClassJobCategory).GetProperty(abbr);
            classJobColumn[classJob] = prop;
        }
        if (prop == null) return false;
        if (!Plugin.DataManager.GetExcelSheet<ClassJobCategory>().TryGetRow(categoryId, out var cat)) return false;
        return (bool)prop.GetValue(cat)!;
    }

    private GearItem Describe(InventoryItem* it, InventoryType container, ushort slot, int targetSlot)
    {
        var row = Plugin.DataManager.GetExcelSheet<Item>().GetRow(it->ItemId);
        var esc = row.EquipSlotCategory.ValueNullable;
        var gather = 0;
        try
        {
            gather = (int)InventoryItem.GetParameterValue(BaseParamGathering, it, true, true, false, false)
                   + (int)InventoryItem.GetParameterValue(BaseParamPerception, it, true, true, false, false);
        }
        catch (Exception e)
        {
            Plugin.Log.Verbose(e, "GetParameterValue failed");
        }

        return new GearItem
        {
            ItemId = it->ItemId,
            IsHq = it->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality),
            Name = row.Name.ToString(),
            Icon = row.Icon,
            ItemLevel = row.LevelItem.RowId,
            IsUnique = row.IsUnique,
            MateriaCount = it->GetMateriaCount(),
            GatherStats = gather,
            Container = container,
            Slot = slot,
            TargetSlot = targetSlot,
            BlocksOffHand = targetSlot == RetainerSlot.MainHand && esc is { OffHand: < 0 },
        };
    }

    /// <summary>
    /// How many copies of each (item, HQ) your gearsets need. An item used by several gearsets is one
    /// physical item, so we take the max count inside any single gearset (2 for a doubled ring).
    /// </summary>
    private static Dictionary<(uint, bool), int> GearsetReservations()
    {
        var result = new Dictionary<(uint, bool), int>();
        var module = RaptureGearsetModule.Instance();
        if (module == null) return result;

        foreach (ref var gs in module->Entries)
        {
            if (!gs.Flags.HasFlag(RaptureGearsetModule.GearsetFlag.Exists)) continue;
            var perSet = new Dictionary<(uint, bool), int>();
            foreach (ref var gi in gs.Items)
            {
                if (gi.ItemId == 0) continue;
                var key = (gi.ItemId % 1_000_000, gi.ItemId >= 1_000_000);
                perSet[key] = perSet.GetValueOrDefault(key) + 1;
            }
            foreach (var (k, v) in perSet)
                result[k] = Math.Max(result.GetValueOrDefault(k), v);
        }
        return result;
    }

    private static HashSet<uint> ItemIdsIn(IEnumerable<InventoryType> types)
    {
        var set = new HashSet<uint>();
        var im = InventoryManager.Instance();
        foreach (var t in types)
        {
            var c = im->GetInventoryContainer(t);
            if (c == null || !c->IsLoaded) continue;
            for (var i = 0; i < c->Size; i++)
            {
                var it = c->GetInventorySlot(i);
                if (it != null && it->ItemId != 0) set.Add(it->ItemId);
            }
        }
        return set;
    }
}
