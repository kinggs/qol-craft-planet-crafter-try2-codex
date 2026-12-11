using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using SpaceCraft;
using UnityEngine;

namespace QolCraft;

internal static class Transfers
{
    static readonly Dictionary<int, Role> roles = new();
    // Positive identification prevents new machine types silently becoming communal.
    static readonly HashSet<string> storage = new(StringComparer.Ordinal) { "Container1", "Container2", "Container3", "Locker1", "Container2Black", "Container2Grey", "Container3Holo" };
    static readonly Action<InventoriesHandler, int, ulong, bool> dirty =
        AccessTools.MethodDelegate<Action<InventoriesHandler, int, ulong, bool>>(AccessTools.Method(typeof(InventoriesHandler), "DirtyInventory"));
    static readonly AccessTools.FieldRef<InventoriesHandler, Dictionary<int, Dictionary<ulong, uint>>> watchers =
        AccessTools.FieldRefAccess<InventoriesHandler, Dictionary<int, Dictionary<ulong, uint>>>("_clientInventoryWatchers");
    static bool active;
    static Role Classify(Group group)
    {
        if (roles.TryGetValue(group.stableHashCode, out var role)) return role;
        var prefab = group.GetAssociatedGameObject();
        role = Role.Excluded;
        if (prefab && !prefab.GetComponentInChildren<MachineGrowerBase>(true) &&
            !prefab.GetComponentInChildren<MachineConvertRecipe>(true) && !prefab.GetComponentInChildren<MachineDestructInventoryIfFull>(true))
        {
            if (prefab.GetComponentInChildren<MachineGenerator>(true) || prefab.GetComponentInChildren<MachineAutoCrafter>(true)) role = Role.ProducerOutput;
            else if (storage.Contains(group.GetId())) role = Role.CommunalStorage;
        }
        return roles[group.stableHashCode] = role;
    }
    static Bin Snapshot(Inventory inventory, Role role, float distance)
    {
        var bin = new Bin { Id = inventory.GetId(), Capacity = inventory.GetSize(), Role = role, Distance = distance };
        foreach (var wo in inventory.GetInsideWorldObjects())
        {
            var group = wo.GetGroup() as GroupItem;
            var supply = group?.GetUsableType() switch
            {
                DataConfig.UsableType.Eatable => Supply.Food,
                DataConfig.UsableType.Breathable => Supply.Oxygen,
                DataConfig.UsableType.Drinkable => Supply.Water,
                DataConfig.UsableType.Purify => Supply.Purify,
                _ => Supply.None
            };
            bin.Items.Add(new Item
            {
                Id = wo.GetId(),
                Group = wo.GetGroup().GetId(),
                Supply = supply,
                Quality = group?.GetGroupValue() ?? 0,
                Protected = wo.GetIsLockedInInventory() || group == null || group.GetCantBeDestroyed() || group.GetEquipableType() != DataConfig.EquipableType.Null || Plugin.Locks.Has(bin.Id, wo.GetId())
            });
        }
        return bin;
    }
    internal static string Execute(PlayerMainController player, Packet request)
    {
        if (active || !player || !player.IsServer || !WorldObjectsHandler.Instance) return "Inventory unavailable";
        active = true;
        try { return ExecuteOnce(player, request); }
        finally { active = false; }
    }
    static string ExecuteOnce(PlayerMainController player, Packet request)
    {
        var clock = Plugin.DebugLog.Value ? Stopwatch.StartNew() : null;
        var pack = player.GetPlayerBackpack().GetInventory();
        var handler = InventoriesHandler.Instance;
        var planet = Managers.GetManager<PlanetLoader>()?.GetCurrentPlanetData();
        if (pack == null || !handler || !planet) return "Inventory unavailable";
        var inventories = new Dictionary<int, Inventory> { [pack.GetId()] = pack };
        var touched = new HashSet<Inventory>();
        var bins = new List<Bin>();
        var origin = player.transform.position;
        if (ProceduralInstancesHandler.Instance && ProceduralInstancesHandler.Instance.IsInsideAnInstance(origin))
            return "Base storage unavailable inside a procedural instance";
        var radius = Math.Min(Plugin.Reach.Value, request.Reach);
        bool allowProducer = Plugin.Producers.Value && request.Producers && Plugin.Restock.Value && request.Restock;
        int busy = 0, planetId = planet.GetPlanetHash();
        var observed = watchers(handler);
        var all = WorldObjectsHandler.Instance.GetConstructedWorldObjects();
        // Host UI watches may be local-only. Check the native displayer as well.
        foreach (var wo in all)
        {
            int id = wo.GetLinkedInventoryId();
            if (id <= 0 || wo.GetPlanetHash() != planetId || inventories.ContainsKey(id)) continue;
            var offset = wo.GetPosition() - origin;
            float distance = offset.sqrMagnitude;
            if (distance > radius * radius) continue;
            var role = Classify(wo.GetGroup());
            if (role == Role.Excluded || (role == Role.ProducerOutput && !allowProducer) || Stock.IsPrivate(wo.GetText())) continue;
            var instance = wo.GetGameObject();
            if (instance && instance.GetComponent<InventoryDestroyWhenEmpty>()) continue;
            if ((Plugin.Sight.Value || request.Sight) && Physics.Linecast(origin + Vector3.up, wo.GetPosition() + Vector3.up, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && (!instance || !hit.transform.IsChildOf(instance.transform))) continue;
            var inv = handler.GetInventoryById(id);
            if (inv == null || inv.IsEmpty()) continue;
            if ((observed.TryGetValue(id, out var peers) && peers.Any(kv => kv.Value > 0 && kv.Key != player.OwnerClientId)) ||
                (!player.IsLocalPlayer && inv.GetInventoryDisplayer() != null)) { busy++; continue; }
            inventories.Add(id, inv);
            bins.Add(Snapshot(inv, role, distance));
        }
        bool Move(int fromId, int toId, int itemId)
        {
            var from = inventories[fromId];
            var to = inventories[toId];
            var item = WorldObjectsHandler.Instance.GetWorldObjectViaId(itemId);
            if (item == null || item.GetIsLockedInInventory() || !from.ContainWorldObject(item) || to.ContainWorldObject(item) || !to.AddItem(item)) return false;
            if (!from.RemoveItem(item)) { to.RemoveItem(item); return false; }
            touched.Add(from);
            touched.Add(to);
            from.PropagateModification(item, false);
            to.PropagateModification(item, true);
            return true;
        }
        Outcome result;
        try { result = Stock.Run(Snapshot(pack, Role.Excluded, 0), bins, new Dictionary<Supply, int> { { Supply.Water, request.Water }, { Supply.Food, request.Food }, { Supply.Oxygen, request.Oxygen }, { Supply.Purify, request.Purify } }, Plugin.Restock.Value && request.Restock, Move); }
        finally { foreach (var inv in touched) { inv.RefreshDisplayerContent(); dirty(handler, inv.GetId(), 0, true); } }
        result.Busy = busy;
        if (clock != null) Plugin.Log.LogInfo($"Scan {all.Count} constructed, {bins.Count} eligible, {clock.Elapsed.TotalMilliseconds:F3} ms");
        return result.Summary(id =>
        {
            var group = GroupsHandler.GetGroupViaId(id);
            return group == null ? null : Readable.GetGroupName(group);
        });
    }
}
