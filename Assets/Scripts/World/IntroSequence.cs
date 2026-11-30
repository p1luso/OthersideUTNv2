using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The opening: black, a heartbeat and breathing, a few lines that hint this has
// all happened before, then the world fades in. It counts how many times the
// player has woken up here (across sessions), feeding the loop the story is about.
// Any key or click skips it.
public class IntroSequence : MonoBehaviour
{
    public float lineSeconds = 3.2f;
    public float fadeInSeconds = 3.5f;

    const string RunsKey = "otherside.runs";

    Image _black;
    TextMeshProUGUI _text;
    Movement _movement;
    bool _skip;

    IEnumerator Start()
    {
        int runs = PlayerPrefs.GetInt(RunsKey, 0) + 1;
        PlayerPrefs.SetInt(RunsKey, runs);
        PlayerPrefs.Save();

        Build();
        _movement = FindAnyObjectByType<Movement>();
        if (_movement != null) _movement.enabled = false;

        var heart = gameObject.AddComponent<AudioSource>();
        heart.spatialBlend = 0f;
        heart.clip = ProceduralAudio.Heartbeat();

        string[] lines = runs <= 1
            ? new[] { "...", "Otra vez esta oscuridad.", "Otra vez la vela en la mano.", "¿Cuántas veces van?" }
            : new[] { "...", "Otra vez.", "Ya van " + runs + ".", "Esta vez no te olvides." };

        float beat = 0f;
        foreach (var line in lines)
        {
            _text.text = line;
            float t = 0f;
            while (t < lineSeconds && !_skip)
            {
                t += Time.deltaTime;
                beat -= Time.deltaTime;
                if (beat <= 0f) { heart.PlayOneShot(heart.clip, 0.6f); beat = 1.3f; }
                float a = Mathf.Min(Mathf.Clamp01(t / 0.8f), Mathf.Clamp01((lineSeconds - t) / 0.8f));
                _text.alpha = a;
                yield return null;
            }
            if (_skip) break;
        }
        _text.alpha = 0f;

        // The world fades in.
        if (_movement != null) _movement.enabled = true;
        float f = 0f;
        float from = _black.color.a;
        while (f < fadeInSeconds)
        {
            f += Time.deltaTime * (_skip ? 3f : 1f);
            var c = _black.color; c.a = Mathf.Lerp(from, 0f, f / fadeInSeconds); _black.color = c;
            yield return null;
        }
        Destroy(_black.canvas.gameObject);
    }

    void Update()
    {
        if (Input.anyKeyDown) _skip = true;
    }

    void Build()
    {
        var go = new GameObject("IntroCanvas");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var blackGo = new GameObject("Black", typeof(RectTransform));
        blackGo.transform.SetParent(go.transform, false);
        var brt = (RectTransform)blackGo.transform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        _black = blackGo.AddComponent<Image>();
        _black.color = Color.black;
        _black.raycastTarget = false;

        var textGo = new GameObject("Line", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = new Vector2(0.1f, 0.4f); trt.anchorMax = new Vector2(0.9f, 0.6f); trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        _text = textGo.AddComponent<TextMeshProUGUI>();
        var style = UIStyle.Load();
        if (style.font != null) _text.font = style.font;
        _text.fontSize = 46f;
        _text.color = style.text;
        _text.alignment = TextAlignmentOptions.Center;
        _text.alpha = 0f;
        _text.raycastTarget = false;
    }
}
