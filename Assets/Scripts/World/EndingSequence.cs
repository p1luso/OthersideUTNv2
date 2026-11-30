using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// What happens at the pillar. The player believes it's the way out; they go
// down, and the last line puts the candle back in their hand. Then the ending
// scene loads, and the next game's intro counts one more attempt.
public class EndingSequence : MonoBehaviour
{
    static readonly string[] Lines =
    {
        "Bajás.",
        "Hace frío, y no hay fondo.",
        "Caés durante mucho tiempo.",
        "Entonces sentís el peso de una vela en la mano.",
        "Otra vez.",
    };

    const float LineSeconds = 3.4f;
    const float FadeSeconds = 2.5f;

    string _nextScene;

    public static void Play(string nextScene)
    {
        if (FindAnyObjectByType<EndingSequence>() != null) return;
        var go = new GameObject("Ending");
        var e = go.AddComponent<EndingSequence>();
        e._nextScene = nextScene;
    }

    IEnumerator Start()
    {
        // Freeze the world; only the ending's own sound plays.
        var movement = FindAnyObjectByType<Movement>();
        if (movement != null) movement.enabled = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        var heart = gameObject.AddComponent<AudioSource>();
        heart.ignoreListenerPause = true;
        heart.spatialBlend = 0f;
        heart.clip = ProceduralAudio.Heartbeat();

        BuildCanvas(out var black, out var text);

        // Fade to black.
        float t = 0f;
        while (t < FadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            var c = black.color; c.a = t / FadeSeconds; black.color = c;
            yield return null;
        }

        float beat = 0f, beatGap = 1.1f;
        foreach (var raw in Lines)
        {
            text.text = LoopStory.Format(raw);
            float s = 0f;
            while (s < LineSeconds)
            {
                s += Time.unscaledDeltaTime;
                beat -= Time.unscaledDeltaTime;
                if (beat <= 0f) { heart.PlayOneShot(heart.clip, 0.55f); beat = beatGap; }
                text.alpha = Mathf.Min(Mathf.Clamp01(s / 0.9f), Mathf.Clamp01((LineSeconds - s) / 0.9f));
                yield return null;
            }
            beatGap *= 0.85f;   // the heart speeds up as they realise
        }

        text.alpha = 0f;
        float hold = 0f;
        while (hold < 1.5f) { hold += Time.unscaledDeltaTime; yield return null; }

        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(_nextScene);
    }

    void BuildCanvas(out Image black, out TextMeshProUGUI text)
    {
        var canvasGo = new GameObject("EndingCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var blackGo = new GameObject("Black", typeof(RectTransform));
        blackGo.transform.SetParent(canvasGo.transform, false);
        var brt = (RectTransform)blackGo.transform;
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
        black = blackGo.AddComponent<Image>();
        black.color = new Color(0f, 0f, 0f, 0f);

        var textGo = new GameObject("Line", typeof(RectTransform));
        textGo.transform.SetParent(canvasGo.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = new Vector2(0.1f, 0.4f); trt.anchorMax = new Vector2(0.9f, 0.6f); trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        text = textGo.AddComponent<TextMeshProUGUI>();
        var style = UIStyle.Load();
        if (style.font != null) text.font = style.font;
        text.fontSize = 46f;
        text.color = style.text;
        text.alignment = TextAlignmentOptions.Center;
        text.alpha = 0f;
        text.raycastTarget = false;
    }
}
