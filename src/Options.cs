using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using SpaceCraft;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace QolCraft;

[HarmonyPatch(typeof(OptionsPanel), "Start")]
internal static class Options
{
    static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }
    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    // Detach cloned widgets from vanilla translation, game preferences and persistent events.
    static void Unbind(GameObject obj)
    {
        foreach (var script in obj.GetComponentsInChildren<MonoBehaviour>(true))
            if (script && script is not Selectable && script.GetType().Assembly == typeof(OptionsPanel).Assembly) Object.DestroyImmediate(script);
    }
    static TMP_Text Text(Transform parent, string caption, TMP_FontAsset font, float size)
    {
        var label = Rect(caption, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        label.text = caption;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        return label;
    }
    static void Width(Component c, float value)
    {
        var layout = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
        layout.minWidth = value;
        layout.preferredWidth = value;
    }
    static void Postfix(OptionsPanel __instance)
    {
        var panels = __instance.tabsContent;
        if (panels.Count == 0 || panels.Any(p => p.name == "QoL-Craft")) return;
        var controls = panels.SelectMany(p => p.GetComponentsInChildren<Selectable>(true)).ToList();
        var toggle = controls.OfType<Toggle>().FirstOrDefault(t => !t.GetComponentInParent<TMP_Dropdown>(true) && !t.GetComponentInParent<Dropdown>(true));
        var slider = controls.OfType<Slider>().FirstOrDefault();
        var original = __instance.tabsButtons.Select(b => b.GetComponent<Button>()).LastOrDefault(b => b && b.GetComponentInChildren<TMP_Text>(true));
        if (!toggle || !slider || !original) { Plugin.Log.LogWarning("Native Options templates unavailable"); return; }
        var button = Object.Instantiate(original, original.transform.parent);
        // Some panels position tab buttons explicitly. Continue their spacing when
        // a layout group does not already own the strip.
        if (!button.transform.parent.GetComponent<LayoutGroup>() && __instance.tabsButtons.Count >= 2)
        {
            var last = (RectTransform)original.transform;
            var previous = (RectTransform)__instance.tabsButtons[__instance.tabsButtons.Count - 2].transform;
            ((RectTransform)button.transform).anchoredPosition = last.anchoredPosition + (last.anchoredPosition - previous.anchoredPosition);
        }
        Unbind(button.gameObject);
        var buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
        buttonLabel.text = "QoL-Craft";
        int index = panels.Count;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => __instance.OnClickTab(index));
        button.interactable = true;

        var template = (RectTransform)panels[0].transform;
        var panel = Rect("QoL-Craft", template.parent);
        panel.gameObject.SetActive(false);
        panel.anchorMin = template.anchorMin;
        panel.anchorMax = template.anchorMax;
        panel.pivot = template.pivot;
        panel.offsetMin = template.offsetMin;
        panel.offsetMax = template.offsetMax;
        var scroll = panel.gameObject.AddComponent<ScrollRect>();
        var viewport = Rect("Viewport", panel);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var background = viewport.gameObject.AddComponent<Image>();
        background.color = Color.clear;
        var content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1);
        content.sizeDelta = Vector2.zero;
        var list = content.gameObject.AddComponent<VerticalLayoutGroup>();
        list.padding = new RectOffset(22, 22, 14, 14);
        list.spacing = 6;
        list.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 36;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var font = buttonLabel.font;
        var status = Text(content, "STATUS", font, 22);
        status.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
        status.gameObject.AddComponent<StatusHeader>().Label = status;
        RectTransform Row(string caption)
        {
            var row = Rect(caption, content);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false;
            layout.childControlHeight = false;
            var label = Text(row, caption, font, 22);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            return row;
        }
        void ToggleRow(string caption, ConfigEntry<bool> entry)
        {
            var row = Row(caption);
            var widget = Object.Instantiate(toggle, row, false);
            Unbind(widget.gameObject);
            foreach (var text in widget.GetComponentsInChildren<TMP_Text>(true)) text.gameObject.SetActive(false);
            widget.onValueChanged = new Toggle.ToggleEvent();
            widget.group = null;
            widget.interactable = true;
            widget.SetIsOnWithoutNotify(entry.Value);
            widget.onValueChanged.AddListener(v => entry.Value = v);
            Width(widget, 72);
        }
        void SliderRow(string caption, ConfigEntry<int> entry)
        {
            var row = Row(caption);
            var widget = Object.Instantiate(slider, row, false);
            Unbind(widget.gameObject);
            foreach (var text in widget.GetComponentsInChildren<TMP_Text>(true)) text.gameObject.SetActive(false);
            widget.onValueChanged = new Slider.SliderEvent();
            widget.interactable = true;
            var range = (AcceptableValueRange<int>)entry.Description.AcceptableValues;
            widget.wholeNumbers = true;
            widget.minValue = range.MinValue;
            widget.maxValue = range.MaxValue;
            widget.SetValueWithoutNotify(entry.Value);
            Width(widget, 190);
            var value = Text(row, entry.Value.ToString(), font, 22);
            Width(value, 50);
            widget.onValueChanged.AddListener(v => { entry.Value = (int)v; value.text = entry.Value.ToString(); });
        }
        SliderRow("Reach (m)", Plugin.Reach);
        ToggleRow("Require line of sight", Plugin.Sight);
        ToggleRow("Restock after deposit", Plugin.Restock);
        ToggleRow("Pull from producers", Plugin.Producers);
        foreach (var stock in Plugin.Stocks) SliderRow(stock.Key + " target", stock.Value);
        ToggleRow("Debug logging", Plugin.DebugLog);
        panels.Add(panel.gameObject);
        __instance.tabsButtons.Add(button.gameObject);
    }
}
public sealed class StatusHeader : MonoBehaviour
{
    internal TMP_Text Label;
    float next;
    void Update()
    {
        if (Time.unscaledTime < next || !Label) return;
        next = Time.unscaledTime + .5f;
        Label.text = $"STATUS   {Plugin.DisplayVersion}   ·   {Coop.Status}";
    }
}
