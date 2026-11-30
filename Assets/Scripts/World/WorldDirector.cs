using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The world gets worse with every soul the player frees.
//
// Each soul sits under a lamp. Taking it puts that lamp out for good, so the
// refuges the Watchers can't enter disappear one by one. The fog thickens, the
// hallucinations come more often and the Watchers get bolder (never faster than
// the player can walk). With the last soul every remaining lamp dies and the
// player has to reach the exit in the dark.
public class WorldDirector : MonoBehaviour
{
    public static WorldDirector Instance { get; private set; }

    [Tooltip("Souls needed to finish. Read from PlayerInteraction when it exists.")]
    public int totalSouls = 5;

    [Header("Pacing")]
    [Tooltip("Soul that wakes the Watchers.")]
    public int watcherWakeSoul = 2;

    [Header("Lamps")]
    [Tooltip("A lamp this close to a soul belongs to it and dies when the soul is taken.")]
    public float soulLampRadius = 9f;
    public float lampDeathSeconds = 2.5f;

    [Header("Escalation per soul")]
    [Tooltip("Fog density multiplier at the last soul (1 = unchanged).")]
    public float finalFogMultiplier = 2.6f;
    [Tooltip("Watcher speed at the last soul. Keep it under the player's walk (6).")]
    public float finalWatcherSpeed = 5.8f;
    public float finalWatcherRadius = 80f;
    [Tooltip("Hallucination interval multiplier at the last soul.")]
    public float finalHallucinationInterval = 0.35f;

    public int SoulsCollected { get; private set; }
    public float Progress => totalSouls > 0 ? (float)SoulsCollected / totalSouls : 0f;
    public float FogMultiplier => Mathf.Lerp(1f, finalFogMultiplier, Progress);

    public event System.Action<int> SoulTaken;

    readonly List<Light> _lamps = new List<Light>();
    Vector2 _baseFigureInterval, _baseWhisperInterval;
    float _baseWatcherSpeed = -1f, _baseWatcherRadius = -1f;

    void Awake() { Instance = this; }

    void Start()
    {
        var interaction = FindAnyObjectByType<PlayerInteraction>();
        if (interaction != null) totalSouls = interaction.maxInteractions;

        var candle = FindAnyObjectByType<CandleLight>();
        foreach (var l in FindObjectsByType<Light>())
        {
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (candle != null && l == candle._light) continue;
            if (l.range < 3f) continue;
            _lamps.Add(l);
        }

        var stalker = FindAnyObjectByType<PeripheralStalker>();
        if (stalker != null)
        {
            _baseFigureInterval = stalker.figureInterval;
            _baseWhisperInterval = stalker.whisperInterval;
        }
    }

    // Called by Interactable when the player takes a soul.
    public void SoulCollected(Vector3 soulPosition, int count)
    {
        SoulsCollected = Mathf.Clamp(count, 0, totalSouls);

        // The cascarones wake with the first soul (WakeOnSoul); the Watchers with the second.
        if (SoulsCollected == 1)
        {
            HintSystem.Instance?.Show("ghouls-awake", "A lo lejos, algo empezó a caminar.");
        }
        if (SoulsCollected == watcherWakeSoul)
        {
            Watcher.WakeAll();
            HintSystem.Instance?.Show("watchers-awake", "Algo despertó en la oscuridad.\nNo dejes de mirar a tu alrededor.");
        }

        // The soul's own lamp dies.
        Light nearest = null;
        float best = soulLampRadius;
        foreach (var l in _lamps)
        {
            if (l == null || !l.enabled) continue;
            float d = Vector3.Distance(Flat(l.transform.position), Flat(soulPosition));
            if (d < best) { best = d; nearest = l; }
        }
        if (nearest != null) StartCoroutine(KillLamp(nearest, 0f));

        // The last soul: every light left goes out, one after another.
        if (SoulsCollected >= totalSouls)
        {
            float delay = 1.5f;
            foreach (var l in _lamps)
            {
                if (l == null || !l.enabled || l == nearest) continue;
                StartCoroutine(KillLamp(l, delay));
                delay += Random.Range(0.6f, 1.4f);
            }
        }

        Escalate();
        FearDirector.Instance?.Jolt(Mathf.Lerp(0.5f, 0.9f, Progress), true);
        SoulTaken?.Invoke(SoulsCollected);
    }

    void Escalate()
    {
        float p = Progress;

        foreach (var w in FindObjectsByType<Watcher>())
        {
            if (_baseWatcherSpeed < 0f) { _baseWatcherSpeed = w.moveSpeed; _baseWatcherRadius = w.activationRadius; }
            w.moveSpeed = Mathf.Lerp(_baseWatcherSpeed, finalWatcherSpeed, p);
            w.activationRadius = Mathf.Lerp(_baseWatcherRadius, finalWatcherRadius, p);
            var agent = w.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.speed = w.moveSpeed;
        }

        var stalker = FindAnyObjectByType<PeripheralStalker>();
        if (stalker != null && _baseFigureInterval != Vector2.zero)
        {
            float m = Mathf.Lerp(1f, finalHallucinationInterval, p);
            stalker.figureInterval = _baseFigureInterval * m;
            stalker.whisperInterval = _baseWhisperInterval * m;
            stalker.maxFear = Mathf.Lerp(stalker.maxFear, 0.9f, p);
        }
    }

    // A lamp sputters, flares once, and dies.
    IEnumerator KillLamp(Light lamp, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (lamp == null) yield break;

        float start = lamp.intensity;
        float seed = Random.value * 100f;
        float t = 0f;
        while (t < lampDeathSeconds)
        {
            t += Time.deltaTime;
            float k = t / lampDeathSeconds;
            float sputter = Mathf.PerlinNoise(Time.time * 25f, seed) > 0.5f ? 1f : 0.2f;
            lamp.intensity = start * (1f - k) * sputter * (k > 0.85f ? 1.6f : 1f);
            yield return null;
        }
        lamp.intensity = 0f;
        lamp.enabled = false;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
