using UnityEngine;

// Fades a screen in every time it's shown, even while the game is paused
// (the death and pause screens set timeScale to 0).
[RequireComponent(typeof(CanvasGroup))]
public class UIFadeIn : MonoBehaviour
{
    public float seconds = 1.2f;
    [Tooltip("Wait this long (unscaled) before fading in.")]
    public float delay = 0f;

    CanvasGroup _group;
    float _t;

    void Awake() { _group = GetComponent<CanvasGroup>(); }

    void OnEnable()
    {
        _t = -delay;
        if (_group == null) _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f;
    }

    void Update()
    {
        if (_group.alpha >= 1f) return;
        _t += Time.unscaledDeltaTime;
        _group.alpha = Mathf.Clamp01(_t / Mathf.Max(seconds, 0.01f));
    }
}
