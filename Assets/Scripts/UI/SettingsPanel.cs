using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The options screen. Built in code in the game's style, opened from the pause
// menu and the main menu with SettingsPanel.Open(). Every change applies at once
// and is saved (GameSettings). Esc or VOLVER closes it.
public class SettingsPanel : MonoBehaviour
{
    public static SettingsPanel Current { get; private set; }
    public static bool IsOpen => Current != null && Current.gameObject.activeSelf;
    // Frame the panel last closed on, so the same Esc press doesn't also act on the pause menu.
    public static int LastClosedFrame { get; private set; } = -1;

    UIStyle _style;
    Action _onClose;
    Resolution[] _resolutions;

    public static void Open(Action onClose = null)
    {
        if (Current == null)
        {
            var go = new GameObject("SettingsPanel");
            Current = go.AddComponent<SettingsPanel>();
            Current.Build();
        }
        Current._onClose = onClose;
        Current.gameObject.SetActive(true);
        Current.transform.SetAsLastSibling();
        EnsureEventSystem();
    }

    public static void Close()
    {
        if (!IsOpen) return;
        GameSettings.Save();
        LastClosedFrame = Time.frameCount;
        Current.gameObject.SetActive(false);
        var cb = Current._onClose;
        Current._onClose = null;
        cb?.Invoke();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void OnDestroy() { if (Current == this) Current = null; }

    // ---------- Layout ----------

    void Build()
    {
        _style = UIStyle.Load();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var backdrop = Rect("Backdrop", transform, Vector2.zero, Vector2.one);
        var bg = backdrop.gameObject.AddComponent<Image>();
        bg.color = _style.backdrop;   // also blocks clicks to whatever is behind

        var column = Rect("Column", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        column.sizeDelta = new Vector2(1000f, 900f);
        var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 22f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;

        Label(column, "OPCIONES", 84f, _style.accent, 120f);

        SliderRow(column, "Volumen general", GameSettings.MasterVolume, 0f, 1f, v => GameSettings.MasterVolume = v, v => Mathf.RoundToInt(v * 100) + "%");
        SliderRow(column, "Música", GameSettings.MusicVolume, 0f, 1f, v => GameSettings.MusicVolume = v, v => Mathf.RoundToInt(v * 100) + "%");
        SliderRow(column, "Sensibilidad del mouse", GameSettings.MouseSensitivity, 0.1f, 1.5f, v => GameSettings.MouseSensitivity = v, v => v.ToString("0.00"));
        SliderRow(column, "Brillo", GameSettings.Brightness, -1f, 1f, v => GameSettings.Brightness = v, v => (v >= 0 ? "+" : "") + Mathf.RoundToInt(v * 100) + "%");

        var qualityNames = QualitySettings.names.Select(Spanish).ToArray();
        ChoiceRow(column, "Calidad", qualityNames, GameSettings.Quality, i => GameSettings.Quality = i);

        _resolutions = Screen.resolutions
            .GroupBy(r => (r.width, r.height)).Select(g => g.First())
            .OrderBy(r => r.width).ThenBy(r => r.height).ToArray();
        if (_resolutions.Length > 0)
        {
            int current = Array.FindIndex(_resolutions, r => r.width == Screen.width && r.height == Screen.height);
            if (current < 0) current = _resolutions.Length - 1;
            ChoiceRow(column, "Resolución", _resolutions.Select(r => r.width + " x " + r.height).ToArray(), current,
                i => GameSettings.SetResolution(_resolutions[i].width, _resolutions[i].height));
        }

        ChoiceRow(column, "Pantalla completa", new[] { "No", "Sí" }, GameSettings.Fullscreen ? 1 : 0, i => GameSettings.Fullscreen = i == 1);

        var spacer = Rect("Spacer", column, Vector2.zero, Vector2.one);
        spacer.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
        PlankButton(column, "VOLVER", Close);
    }

    void SliderRow(RectTransform parent, string label, float value, float min, float max, Action<float> onChange, Func<float, string> format)
    {
        var row = Row(parent, label);
        var valueText = Label(row, format(value), 34f, _style.text, 60f);
        var valueLayout = valueText.gameObject.GetComponent<LayoutElement>();
        valueLayout.preferredWidth = 140f;
        valueLayout.flexibleWidth = 0f;

        var sliderRt = Rect("Slider", row, Vector2.zero, Vector2.one);
        sliderRt.SetSiblingIndex(1);
        var le = sliderRt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 420f;
        le.preferredHeight = 60f;

        var track = Rect("Track", sliderRt, new Vector2(0f, 0.42f), new Vector2(1f, 0.58f));
        track.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
        var fillArea = Rect("Fill Area", sliderRt, new Vector2(0f, 0.42f), new Vector2(1f, 0.58f));
        var fill = Rect("Fill", fillArea, Vector2.zero, Vector2.one);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.color = _style.accent;
        var handleArea = Rect("Handle Area", sliderRt, Vector2.zero, Vector2.one);
        var handle = Rect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f));
        handle.sizeDelta = new Vector2(26f, 0f);
        var handleImg = handle.gameObject.AddComponent<Image>();
        if (_style.plank != null) handleImg.sprite = _style.plank;
        handleImg.color = Color.white;

        var slider = sliderRt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.onValueChanged.AddListener(v => { onChange(v); valueText.text = format(v); });
    }

    void ChoiceRow(RectTransform parent, string label, string[] options, int start, Action<int> onChange)
    {
        var row = Row(parent, label);
        int index = Mathf.Clamp(start, 0, options.Length - 1);
        TextMeshProUGUI shown = null;

        SmallButton(row, "‹", () => { index = (index - 1 + options.Length) % options.Length; shown.text = options[index]; onChange(index); });
        shown = Label(row, options[index], 34f, _style.text, 60f);
        var le = shown.GetComponent<LayoutElement>();
        le.preferredWidth = 300f;
        le.flexibleWidth = 0f;
        SmallButton(row, "›", () => { index = (index + 1) % options.Length; shown.text = options[index]; onChange(index); });
    }

    RectTransform Row(RectTransform parent, string label)
    {
        var row = Rect(label, parent, Vector2.zero, Vector2.one);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

        var name = Label(row, label, 38f, _style.text, 64f);
        name.alignment = TextAlignmentOptions.MidlineLeft;
        var le = name.GetComponent<LayoutElement>();
        le.preferredWidth = 420f;
        le.flexibleWidth = 0f;
        return row;
    }

    TextMeshProUGUI Label(RectTransform parent, string text, float size, Color color, float height)
    {
        var rt = Rect("Label", parent, Vector2.zero, Vector2.one);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (_style.font != null) t.font = _style.font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return t;
    }

    void SmallButton(RectTransform parent, string text, Action onClick)
    {
        var rt = Rect("Button " + text, parent, Vector2.zero, Vector2.one);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 64f;
        le.preferredHeight = 60f;
        var img = rt.gameObject.AddComponent<Image>();
        if (_style.plank != null) img.sprite = _style.plank;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => onClick());
        var label = Label(rt, text, 44f, _style.plankText, 60f);
        Stretch(label.rectTransform);
        Destroy(label.GetComponent<LayoutElement>());
    }

    void PlankButton(RectTransform parent, string text, Action onClick)
    {
        var holder = Rect("Holder", parent, Vector2.zero, Vector2.one);
        holder.gameObject.AddComponent<LayoutElement>().preferredHeight = 100f;

        var rt = Rect(text, holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        rt.sizeDelta = new Vector2(330f, 100f);
        var img = rt.gameObject.AddComponent<Image>();
        if (_style.plank != null) img.sprite = _style.plank;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => onClick());
        var label = Label(rt, text, 40f, _style.plankText, 100f);
        Stretch(label.rectTransform);
        Destroy(label.GetComponent<LayoutElement>());
    }

    // Unity's default quality level names, in Spanish.
    static string Spanish(string quality)
    {
        switch (quality)
        {
            case "Very Low": return "Muy baja";
            case "Low": return "Baja";
            case "Medium": return "Media";
            case "High": return "Alta";
            case "Very High": return "Muy alta";
            case "Ultra": return "Ultra";
            default: return quality;
        }
    }

    static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }
}
