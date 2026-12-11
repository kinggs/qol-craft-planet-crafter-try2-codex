using System;
using System.Collections.Generic;
using System.Linq;
using SpaceCraft;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace QolCraft;

internal static class Coop
{
    const string Channel = "qolcraft.try2.v1";
    static NetworkManager manager;
    static CustomMessagingManager messaging;
    static readonly Peers peers = new();
    static readonly HashSet<int> remoteLocks = new();
    static int sequence, attempts;
    static bool warned;
    static float retry;
    static string hostVersion;
    internal static string Status => messaging == null ? "Offline" : manager.IsServer ?
        (manager.ConnectedClientsIds.Count <= 1 ? "Solo host" : $"Co-op host · {peers.Count} synced") :
        hostVersion == Plugin.DisplayVersion ? "Guest · host matched" : hostVersion != null ? $"Guest · host {hostVersion} (mismatch)" :
        attempts >= 2 && Time.unscaledTime >= retry ? "Guest · host unavailable" : "Guest · awaiting host";
    internal static void Tick()
    {
        var net = NetworkManager.Singleton;
        var current = net && net.IsListening ? net.CustomMessagingManager : null;
        if (current != messaging)
        {
            Stop();
            if (current == null) return;
            manager = net;
            messaging = current;
            messaging.RegisterNamedMessageHandler(Channel, Receive);
            manager.OnClientDisconnectCallback += Disconnected;
        }
        if (messaging != null && !manager.IsServer && manager.IsConnectedClient && Plugin.Pack != null && hostVersion == null &&
            attempts < 2 && Time.unscaledTime >= retry)
        {
            attempts++;
            retry = Time.unscaledTime + 2f;
            Send(NetworkManager.ServerClientId, new Packet { Kind = Kind.Hello, Text = Plugin.DisplayVersion });
            Plugin.Log.LogInfo($"Hello {attempts} sent");
        }
    }
    internal static void Stop()
    {
        if (messaging != null) messaging.UnregisterNamedMessageHandler(Channel);
        if (manager) manager.OnClientDisconnectCallback -= Disconnected;
        messaging = null;
        manager = null;
        peers.Clear();
        remoteLocks.Clear();
        sequence = attempts = 0;
        hostVersion = null;
        warned = false;
        retry = 0;
    }
    static void Disconnected(ulong id) { peers.Disconnect(id); Plugin.Log.LogInfo($"Peer {id} disconnected"); }
    static bool GuestReady()
    {
        if (messaging != null && hostVersion == Plugin.DisplayVersion) return true;
        if (messaging != null && hostVersion == null && (attempts < 2 || Time.unscaledTime < retry))
        {
            Plugin.Notice("Waiting for the host handshake");
            return false;
        }
        if (!warned) { Plugin.Notice("Quick Deposit requires the host to have QoL-Craft " + Plugin.DisplayVersion); warned = true; }
        return false;
    }
    internal static void Deposit()
    {
        if (messaging != null && manager.IsServer) Plugin.NoticeSummary(Transfers.Execute(Plugin.Local, Plugin.Request(0)));
        else if (GuestReady()) Send(NetworkManager.ServerClientId, Plugin.Request(++sequence));
    }
    internal static bool Has(Inventory bag, int id) => bag != null && (manager && manager.IsServer ? Plugin.Locks.Has(bag.GetId(), id) : remoteLocks.Contains(id));
    internal static void Forget(int id) => remoteLocks.Remove(id);
    internal static void Toggle(WorldObject item)
    {
        var bag = Plugin.Pack;
        if (bag == null || !bag.ContainWorldObject(item)) return;
        bool locked = !Has(bag, item.GetId());
        if (manager && manager.IsServer)
        {
            Plugin.Locks.Set(bag.GetId(), item.GetId(), locked);
            bag.RefreshDisplayerContent();
        }
        else if (GuestReady()) Send(NetworkManager.ServerClientId, new Packet { Kind = Kind.SetLock, Serial = ++sequence, Item = item.GetId(), Locked = locked });
    }
    static void Send(ulong to, Packet packet)
    {
        var bytes = Wire.Encode(packet);
        using var writer = new FastBufferWriter(bytes.Length, Allocator.Temp);
        writer.WriteBytesSafe(bytes);
        messaging.SendNamedMessage(Channel, to, writer, NetworkDelivery.ReliableFragmentedSequenced);
    }
    static void Receive(ulong sender, FastBufferReader reader)
    {
        int size = reader.Length - reader.Position;
        if (size < 6 || size > Wire.Limit) return;
        var bytes = new byte[size];
        reader.ReadBytesSafe(ref bytes, size);
        var packet = Wire.Decode(bytes);
        if (packet == null) return;
        if (manager.IsServer)
        {
            if (sender == NetworkManager.ServerClientId) return;
            var player = Managers.GetManager<PlayersManager>()?.GetOwnedPlayerController(sender);
            var bag = player?.GetPlayerBackpack()?.GetInventory();
            if (bag == null) return;
            if (packet.Kind == Kind.Hello)
            {
                Send(sender, new Packet { Kind = Kind.Ack, Text = Plugin.DisplayVersion });
                Plugin.Log.LogInfo($"Hello from {sender}: {packet.Text}");
                if (peers.Hello(sender, packet.Text, Plugin.DisplayVersion)) SyncLocks(sender, bag);
                return;
            }
            if (!peers.Accept(sender, packet)) return;
            if (packet.Kind == Kind.Deposit)
            {
                string summary = Transfers.Execute(player, packet);
                Plugin.Log.LogInfo($"Guest {sender}: {summary}");
                Send(sender, new Packet { Kind = Kind.Result, Text = summary });
            }
            else
            {
                if (bag.GetInsideWorldObjects().Any(w => w.GetId() == packet.Item)) Plugin.Locks.Set(bag.GetId(), packet.Item, packet.Locked);
                SyncLocks(sender, bag);
            }
        }
        else if (sender == NetworkManager.ServerClientId)
        {
            if (packet.Kind == Kind.Ack) { hostVersion = packet.Text; Plugin.Log.LogInfo(Status); }
            else if (hostVersion == Plugin.DisplayVersion && packet.Kind == Kind.Result) Plugin.NoticeSummary(packet.Text);
            else if (hostVersion == Plugin.DisplayVersion && packet.Kind == Kind.Locks)
            {
                remoteLocks.Clear();
                remoteLocks.UnionWith(packet.Ids);
                Plugin.Pack?.RefreshDisplayerContent();
            }
        }
    }
    static void SyncLocks(ulong sender, Inventory bag) => Send(sender, new Packet
    {
        Kind = Kind.Locks,
        Ids = bag.GetInsideWorldObjects().Where(w => Plugin.Locks.Has(bag.GetId(), w.GetId())).Select(w => w.GetId()).ToArray()
    });
}
