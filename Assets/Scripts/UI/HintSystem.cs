using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// One-time hints that teach the new rules the first time they matter: the
// lamps, the wax and the Watcher. Each shows once, fades in near the bottom of
// the screen, lingers and fades out. They never pause the game.
public class HintSystem : MonoBehaviour
{
    public static HintSystem Instance { get; private set; }

    [Tooltip("Font for the hints. Use the game's IM Fell English SDF.")]
    public TMP_FontAsset font;
    public float fontSize = 30f;
    public Color color = new Color(0.86f, 0.82f, 0.74f);
    public float fadeIn = 1f, hold = 4.5f, fadeOut = 1.5f;

    [Header("When to teach")]
    public float watcherHintDistance = 18f;
    [Range(0f, 1f)] public float lowWaxHint = 0.3f;

    readonly HashSet<string> _shown = new HashSet<string>();
    readonly Queue<string> _queue = new Queue<string>();
    TextMeshProUGUI _text;
    bool _busy;
    bool _candleWasLit = true;

    void Awake()
    {
        Instance = this;
        BuildCanvas();
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        var wax = CandleWax.Instance;
        var candle = FindCandle();
        if (wax != null)
        {
            if (wax.InLamplight)
                Show("lamp", "La luz de las lámparas te protege.\nAhí la vela vuelve a crecer.");
            if (wax.wax < lowWaxHint && candle != null && candle.IsLit)
                Show("lowwax", "La vela se consume...\nBuscá una lámpara antes de que se apague.");
        }
        if (candle != null)
        {
            if (_candleWasLit && !candle.IsLit && !candle.canLight)
                Show("waxout", "La vela se apagó.\nSolo una lámpara encendida puede volver a prenderla.");
            _candleWasLit = candle.IsLit;
        }

        foreach (var w in FearSource.All)
        {
            if (w is Watcher watcher && watcher.Observed &&
                Vector3.Distance(watcher.transform.position, Camera.main.transform.position) < watcherHintDistance)
            {
                Show("watcher", "Mientras lo mires, no se mueve.\nNo dejes de mirarlo.");
            }
        }

        if (!_busy && _queue.Count > 0) StartCoroutine(Play(_queue.Dequeue()));
    }

    // Shows a hint once per play session; later calls with the same key do nothing.
    public void Show(string key, string message)
    {
        if (!_shown.Add(key)) return;
        _queue.Enqueue(message);
    }

    IEnumerator Play(string message)
    {
        _busy = true;
        _text.text = message;
        yield return Fade(0f, 1f, fadeIn);
        float t = 0f;
        while (t < hold) { if (Time.timeScale > 0f) t += Time.deltaTime; yield return null; }
        yield return Fade(1f, 0f, fadeOut);
        _busy = false;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            _text.alpha = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        _text.alpha = to;
    }

    CandleLight _candle;
    CandleLight FindCandle() => _candle != null ? _candle : (_candle = FindAnyObjectByType<CandleLight>());

    void BuildCanvas()
    {
        var canvasGo = new GameObject("HintCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var textGo = new GameObject("Hint");
        textGo.transform.SetParent(canvasGo.transform, false);
        _text = textGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _text.font = font;
        _text.fontSize = fontSize;
        _text.color = color;
        _text.alignment = TextAlignmentOptions.Center;
        _text.raycastTarget = false;
        _text.alpha = 0f;
        _text.outlineWidth = 0.15f;
        _text.outlineColor = new Color32(0, 0, 0, 200);

        var rt = _text.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(1400f, 160f);
        rt.anchoredPosition = new Vector2(0f, 400f);   // above the tutorial (40-150) and soul (170-330) lines
    }
}
