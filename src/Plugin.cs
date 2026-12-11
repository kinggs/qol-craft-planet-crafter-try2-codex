using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SpaceCraft;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace QolCraft;

[BepInPlugin("local.qolcraft.planetcrafter", "QoL-Craft", "0.2.0")]
public sealed class Plugin : BaseUnityPlugin
{
    internal static readonly string DisplayVersion = typeof(Plugin).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
    internal static ManualLogSource Log;
    internal static LockBook Locks;
    internal static ConfigEntry<bool> DebugLog, Restock, Sight, Producers;
    internal static ConfigEntry<int> Reach;
    internal static ConfigEntry<Key> Hotkey;
    internal static readonly Dictionary<Supply, ConfigEntry<int>> Stocks = new();
    internal static Packet Request(int serial) => new Packet
    {
        Kind = Kind.Deposit,
        Serial = serial,
        Reach = (byte)Reach.Value,
        Sight = Sight.Value,
        Restock = Restock.Value,
        Producers = Producers.Value,
        Water = (byte)Stocks[Supply.Water].Value,
        Food = (byte)Stocks[Supply.Food].Value,
        Oxygen = (byte)Stocks[Supply.Oxygen].Value,
        Purify = (byte)Stocks[Supply.Purify].Value
    };
    internal static PlayerMainController Local => Managers.GetManager<PlayersManager>()?.GetActivePlayerController();
    internal static Inventory Pack => Local?.GetPlayerBackpack()?.GetInventory();
    Harmony harmony;
    void Awake()
    {
        Log = Logger;
        Locks = new LockBook(Path.Combine(Paths.ConfigPath, "QoL-Craft", "locks"));
        Hotkey = Config.Bind("Input", "QuickDepositKey", Key.G, "Deposit matching items and restock.");
        Reach = Range("Reach", 20, 1, 100, "Search radius in metres.");
        Sight = Config.Bind("Storage", "RequireLineOfSight", false, "Require a clear line to the container.");
        Producers = Config.Bind("Storage", "PullFromProducers", true, "Allow pulling finished consumables from output machines.");
        Restock = Config.Bind("Storage", "RestockEnabled", true, "Pull missing target stocks after depositing.");
        foreach (var supply in new[] { Supply.Water, Supply.Food, Supply.Oxygen, Supply.Purify })
            Stocks[supply] = Range("Target" + supply + "Stock", supply == Supply.Purify ? 0 : 1, 0, 20, "Carried reserve.");
        DebugLog = Config.Bind("Diagnostics", "DebugLogging", false, "Log scan counts and stopwatch time per operation.");
        harmony = new Harmony("local.qolcraft.planetcrafter");
        harmony.PatchAll(typeof(Plugin).Assembly);
        Log.LogInfo($"QoL-Craft try2-codex {DisplayVersion} | game {Application.version} | {Hotkey.Value} | host authority, reach {Reach.Value}m");
    }
    ConfigEntry<int> Range(string name, int value, int min, int max, string description) =>
        Config.Bind("Storage", name, value, new ConfigDescription(description, new AcceptableValueRange<int>(min, max)));
    internal static bool AllowsInput()
    {
        var windows = Managers.GetManager<WindowsHandler>();
        if (!windows) return false;
        var ui = windows.GetOpenedUi();
        if (ui != DataConfig.UiType.Null && ui != DataConfig.UiType.Container && ui != DataConfig.UiType.Equipment) return false;
        var selected = EventSystem.current?.currentSelectedGameObject;
        return !selected || !(selected.GetComponentInParent<TMP_InputField>()?.isFocused == true || selected.GetComponentInParent<InputField>()?.isFocused == true);
    }
    void Update()
    {
        Coop.Tick();
        var keyboard = Keyboard.current;
        if (keyboard != null && Hotkey.Value != Key.None && keyboard[Hotkey.Value].wasPressedThisFrame && AllowsInput() && Pack != null) Coop.Deposit();
    }
    internal static void Notice(string text)
    {
        Log.LogInfo(text);
        Managers.GetManager<DisplayersHandler>()?.GetInformationsDisplayer()?.AddInformation(3f, "QoL-Craft · " + text, DataConfig.UiInformationsType.InInventory);
    }
    internal static void NoticeSummary(string summary)
    {
        Log.LogInfo(summary);
        var hud = Managers.GetManager<DisplayersHandler>()?.GetInformationsDisplayer();
        if (!hud) return;
        string text = Outcome.HudText(summary);
        int previousRows = hud.grid.transform.childCount;
        hud.AddInformation(3f, text, DataConfig.UiInformationsType.InInventory);
        // AddInformation appends a cloned row. Respect its actual width for wide
        // glyphs and UI scales where even a short line can overflow.
        if (hud.grid.transform.childCount <= previousRows) return;
        var row = hud.grid.transform.GetChild(previousRows);
        foreach (var label in row.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.text != text) continue;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }
    }
    void OnDestroy() { Coop.Stop(); harmony?.UnpatchSelf(); }
}

[HarmonyPatch]
internal static class SaveHooks
{
    [HarmonyPostfix, HarmonyPatch(typeof(SavedDataHandler), nameof(SavedDataHandler.InitSavedData))]
    static void Load(SavedDataHandler __instance)
    {
        try { Plugin.Locks.Load(__instance.GetCurrentSaveFileName()); }
        catch (IOException e) { Plugin.Log.LogWarning(e.Message); }
    }
    // SaveWorldData may defer or skip a save. This writer returns after the vanilla
    // platform write; its filename also covers a forced Save As destination.
    [HarmonyPostfix, HarmonyPatch(typeof(JSONExport), nameof(JSONExport.SaveToJson))]
    static void Save(string __0)
    {
        try { Plugin.Locks.Saved(__0); }
        catch (Exception e) { Plugin.Log.LogWarning("Lock sidecar: " + e.Message); }
    }
    [HarmonyPostfix, HarmonyPatch(typeof(Inventory), nameof(Inventory.PropagateModification))]
    static void Changed(Inventory __instance, WorldObject __0, bool __1)
    {
        if (__1 || __0 == null || !NetworkManager.Singleton) return;
        if (NetworkManager.Singleton.IsServer) Plugin.Locks.Set(__instance.GetId(), __0.GetId(), false);
        else if (__instance == Plugin.Pack) Coop.Forget(__0.GetId());
    }
}
