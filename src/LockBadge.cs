using HarmonyLib;
using SpaceCraft;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace QolCraft;

[HarmonyPatch]
internal static class LockBadge
{
    [HarmonyPrefix, HarmonyPatch(typeof(InventoryDisplayer), "OnImageClicked")]
    static bool Click(EventTriggerCallbackData __0)
    {
        if (Keyboard.current?.altKey.isPressed != true || __0.pointerEventData.button != PointerEventData.InputButton.Left ||
           !Plugin.AllowsInput() || Plugin.Pack?.ContainWorldObject(__0.worldObject) != true) return true;
        Coop.Toggle(__0.worldObject);
        return false;
    }
    [HarmonyPostfix, HarmonyPatch(typeof(InventoryBlock), "Start")]
    static void AfterStart(InventoryBlock __instance, WorldObject ___worldObject) => Display(__instance, ___worldObject);
    [HarmonyPostfix, HarmonyPatch(typeof(InventoryBlock), nameof(InventoryBlock.SetDisplay))]
    static void Display(InventoryBlock __instance, WorldObject ___worldObject)
    {
        const string name = "QoL-Craft lock";
        var existing = __instance.transform.Find(name);
        var pack = Plugin.Pack;
        bool show = ___worldObject != null && Coop.Has(pack, ___worldObject.GetId()) && pack.ContainWorldObject(___worldObject);
        if (existing) { existing.gameObject.SetActive(show); return; }
        if (!show) return;
        var badge = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge.transform.SetParent(__instance.transform, false);
        var r = badge.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(2, -2);
        r.sizeDelta = new Vector2(20, 20);
        var nativeLock = __instance.lockedImage.GetComponentInChildren<Image>(true);
        badge.sprite = nativeLock && nativeLock.sprite ? nativeLock.sprite : __instance.lockBigIcon.sprite;
        badge.preserveAspect = true;
        badge.color = new Color(1f, .78f, .15f);
        badge.raycastTarget = false;
    }
}
