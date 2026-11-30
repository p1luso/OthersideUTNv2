using UnityEngine;

// The candle burns down while it's lit and is renewed only in a lamp's glow.
// As the wax runs low the flame shrinks and gutters; at zero it goes out and
// won't light again until the player reaches a lamp that's still burning.
// Every soul taken puts a lamp out, so there are fewer places to renew it.
public class CandleWax : MonoBehaviour
{
    public static CandleWax Instance { get; private set; }

    [Tooltip("Seconds a full candle lasts while lit.")]
    public float burnSeconds = 240f;
    [Tooltip("Burns this much faster at the last soul.")]
    public float finalBurnMultiplier = 1.6f;
    [Tooltip("Seconds standing in a lamp's glow to go from empty to full.")]
    public float refillSeconds = 6f;
    [Tooltip("Counts as 'in the glow' inside this fraction of a lamp's range.")]
    [Range(0f, 1f)] public float lampFraction = 0.55f;
    [Tooltip("Below this the flame starts to shrink and gutter.")]
    [Range(0f, 1f)] public float lowWax = 0.25f;

    [Range(0f, 1f)] public float wax = 1f;

    // 0-1 multiplier for the candle light: full until the wax runs low.
    public float Brightness => wax >= lowWax ? 1f : Mathf.Lerp(0.25f, 1f, wax / lowWax);
    public bool InLamplight { get; private set; }

    CandleLight _candle;
    Light[] _lamps;
    AudioSource _hiss;

    void Awake() { Instance = this; }

    void Start()
    {
        _candle = FindAnyObjectByType<CandleLight>();
        var all = FindObjectsByType<Light>();
        var list = new System.Collections.Generic.List<Light>();
        foreach (var l in all)
        {
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (_candle != null && l == _candle._light) continue;
            if (l.range < 3f || l.transform.IsChildOf(transform)) continue;
            list.Add(l);
        }
        _lamps = list.ToArray();

        _hiss = gameObject.AddComponent<AudioSource>();
        _hiss.spatialBlend = 0f;
        _hiss.playOnAwake = false;
        _hiss.clip = ProceduralAudio.Hiss();
    }

    void Update()
    {
        if (_candle == null || Time.timeScale == 0f) return;

        InLamplight = CheckLamplight();

        if (InLamplight)
        {
            wax = Mathf.MoveTowards(wax, 1f, Time.deltaTime / refillSeconds);
            if (!_candle.canLight && wax > 0.1f) _candle.canLight = true;
        }
        else if (_candle.IsLit)
        {
            float progress = WorldDirector.Instance != null ? WorldDirector.Instance.Progress : 0f;
            float rate = Mathf.Lerp(1f, finalBurnMultiplier, progress) / burnSeconds;
            wax = Mathf.MoveTowards(wax, 0f, Time.deltaTime * rate);
        }

        if (wax <= 0f && _candle.IsLit)
        {
            _candle.SetLit(false);
            _candle.canLight = false;
            _hiss.Play();
            FearDirector.Instance?.Jolt(0.6f, false);
        }
    }

    bool CheckLamplight()
    {
        Vector3 me = transform.position;
        me.y = 0f;
        foreach (var l in _lamps)
        {
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
            Vector3 p = l.transform.position;
            p.y = 0f;
            if (Vector3.Distance(me, p) < l.range * lampFraction) return true;
        }
        return false;
    }
}
