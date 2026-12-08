using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AutoGearRetainer.Gear;

/// <summary>
/// Executes a plan one item at a time, Artisan-style: issue one MoveItemSlot, wait for the
/// server to confirm (the item shows up in the retainer slot), then move on. Retries a few
/// times and aborts cleanly if anything looks wrong (window closed, retainer changed, item gone).
/// </summary>
public sealed unsafe class EquipQueue
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan ConfirmTimeout = TimeSpan.FromSeconds(3);

    private sealed class Step
    {
        public required PlannedChange Change { get; init; }
        public int Attempts;
        public DateTime IssuedAt = DateTime.MinValue;
    }

    private readonly Queue<Step> steps = new();
    private ulong retainerId;
    private DateTime nextActionAt = DateTime.MinValue;
    private int moveDelayMs = 300;

    public bool IsRunning => steps.Count > 0;
    public int Remaining => steps.Count;
    public int Done { get; private set; }
    public string Status { get; private set; } = "";

    public void Start(GearPlan plan, int moveDelay)
    {
        steps.Clear();
        Done = 0;
        retainerId = plan.RetainerId;
        moveDelayMs = Math.Clamp(moveDelay, 100, 2000);
        foreach (var c in plan.Changes)
            steps.Enqueue(new Step { Change = c });
        nextActionAt = DateTime.UtcNow;
        Status = steps.Count > 0 ? "Equipping..." : "Nothing to do.";
    }

    public void Abort(string reason)
    {
        if (steps.Count == 0) return;
        steps.Clear();
        Status = $"Stopped: {reason}";
        Plugin.Chat.PrintError($"[AutoGearRetainer] Stopped: {reason}");
    }

    public void OnUpdate(IFramework framework)
    {
        if (steps.Count == 0 || DateTime.UtcNow < nextActionAt) return;

        // Safety checks every tick: same retainer, gear window still open.
        var rm = RetainerManager.Instance();
        var active = rm != null ? rm->GetActiveRetainer() : null;
        if (active == null || active->RetainerId != retainerId) { Abort("the retainer was closed or changed"); return; }
        if (!RetainerWindow.IsOpen) { Abort("the retainer's gear window was closed"); return; }
        if (RetainerState.IsOnVenture(active)) { Abort("the retainer is on a venture, so the game won't allow gear changes"); return; }

        var im = InventoryManager.Instance();
        var step = steps.Peek();
        var change = step.Change;
        var target = (ushort)change.RetainerSlot;

        // Done? The intended item is now in the retainer slot.
        var equipped = im->GetInventorySlot(InventoryType.RetainerEquippedItems, target);
        if (equipped != null && equipped->ItemId == change.New.ItemId &&
            equipped->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality) == change.New.IsHq)
        {
            steps.Dequeue();
            Done++;
            nextActionAt = DateTime.UtcNow.AddMilliseconds(moveDelayMs);
            if (steps.Count == 0)
            {
                Status = $"Done: equipped {Done} item(s).";
                Plugin.Chat.Print($"[AutoGearRetainer] Equipped {Done} item(s).");
            }
            return;
        }

        // Still waiting for the server to answer the last move.
        if (step.IssuedAt != DateTime.MinValue && DateTime.UtcNow - step.IssuedAt < ConfirmTimeout) return;

        if (step.Attempts >= MaxAttempts)
        {
            Abort($"couldn't equip {change.New.Name} after {MaxAttempts} tries");
            return;
        }

        // Find the item: where we saw it, or anywhere else it may have moved to.
        if (!TryLocate(change.New, out var srcType, out var srcSlot))
        {
            Abort($"{change.New.Name} is no longer in your inventory");
            return;
        }

        step.Attempts++;
        step.IssuedAt = DateTime.UtcNow;
        Status = $"Equipping {change.New.Name} ({RetainerSlot.Name(change.RetainerSlot)})...";
        Plugin.Log.Debug($"MoveItemSlot {srcType}[{srcSlot}] -> RetainerEquippedItems[{target}] ({change.New.Name}), attempt {step.Attempts}");
        var result = im->MoveItemSlot(srcType, srcSlot, InventoryType.RetainerEquippedItems, target, true);
        if (result != 0)
            Plugin.Log.Debug($"MoveItemSlot returned {result}");
    }

    private static bool TryLocate(GearItem item, out InventoryType type, out ushort slot)
    {
        var im = InventoryManager.Instance();

        bool Matches(InventoryItem* it) =>
            it != null && it->ItemId == item.ItemId &&
            it->Flags.HasFlag(InventoryItem.ItemFlags.HighQuality) == item.IsHq &&
            it->GetMateriaCount() == item.MateriaCount;

        // Fast path: still where the planner saw it.
        if (Matches(im->GetInventorySlot(item.Container, item.Slot)))
        {
            type = item.Container;
            slot = item.Slot;
            return true;
        }

        foreach (var t in GearPlanner.Armoury.Concat([InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4]))
        {
            var c = im->GetInventoryContainer(t);
            if (c == null || !c->IsLoaded) continue;
            for (var i = 0; i < c->Size; i++)
            {
                if (Matches(c->GetInventorySlot(i)))
                {
                    type = t;
                    slot = (ushort)i;
                    return true;
                }
            }
        }

        type = default;
        slot = 0;
        return false;
    }
}
