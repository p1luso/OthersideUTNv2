using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

// Drives the player's fear from how close the enemies are and what they're doing,
// and turns it into sound (heartbeat, drone, stinger), screen effects, tunnel
// vision, a flickering candle and phantom footsteps. Put it on the Player.
[DisallowMultipleComponent]
public class FearDirector : MonoBehaviour
{
    [Header("Fear from enemies")]
    [Tooltip("Fear starts building when an enemy is closer than this.")]
    public float dreadRadius = 35f;
    [Tooltip("At this distance or closer, fear is at its maximum.")]
    public float panicRadius = 6f;
    [Tooltip("Minimum fear while any enemy is chasing, wherever it is.")]
    [Range(0f, 1f)] public float chaseFloor = 0.6f;
    public float riseSpeed = 1.5f;
    public float fallSpeed = 0.3f;

    [Header("Heartbeat and drone")]
    public float minBpm = 55f;
    public float maxBpm = 150f;
    [Range(0f, 1f)] public float maxHeartbeatVolume = 0.9f;
    [Range(0f, 1f)] public float maxDroneVolume = 0.35f;

    [Header("Screen")]
    [Range(0f, 1f)] public float maxVignette = 0.55f;
    [Range(0f, 1f)] public float maxChromatic = 0.8f;
    [Range(0f, 1f)] public float maxGrain = 0.8f;
    [Range(-100f, 0f)] public float minSaturation = -55f;
    [Tooltip("Degrees the field of view narrows at full fear (tunnel vision).")]
    public float fovSqueeze = 9f;

    [Header("Enemy spots you")]
    [Range(0f, 1f)] public float stingerVolume = 0.8f;
    public float stingerFovPunch = 14f;
    public float stingerDutch = 6f;

    [Header("Candle")]
    [Range(0f, 1f)] public float calmFlicker = 0.15f;
    [Range(0f, 1f)] public float panicFlicker = 0.7f;

    [Header("Phantom footsteps")]
    [Tooltip("Sounds played behind the player while things are calm. Empty = the enemy's own walk and breath sounds.")]
    public AudioClip[] phantomClips;
    public Vector2 phantomInterval = new Vector2(35f, 80f);
    [Range(0f, 1f)] public float phantomVolume = 0.6f;
    [Range(0f, 1f)] public float phantomMaxFear = 0.25f;

    public float Fear { get; private set; }

    StateMachine[] _enemies;
    readonly Dictionary<StateMachine, Enemy> _lastStates = new Dictionary<StateMachine, Enemy>();

    AudioSource _heartbeatSource, _droneSource, _stingerSource;
    AudioClip _heartbeatClip;
    float _nextBeat;

    PostProcessVolume _volume;
    Vignette _vignette;
    ChromaticAberration _chromatic;
    Grain _grain;
    ColorGrading _grading;

    CandleLight _candle;
    float _baseFov, _baseCandleIntensity;
    float _punch;            // 1 right after an enemy spots you, fades to 0
    float _gutterTimer;      // candle almost goes out while > 0

    float _nextPhantom;

    void Start()
    {
        _enemies = FindObjectsByType<StateMachine>();

        _heartbeatClip = ProceduralAudio.Heartbeat();
        _heartbeatSource = MakeSource("Fear Heartbeat", null, false);
        _droneSource = MakeSource("Fear Drone", ProceduralAudio.Drone(), true);
        _droneSource.Play();
        _stingerSource = MakeSource("Fear Stinger", ProceduralAudio.Stinger(), false);

        SetUpVolume();

        _candle = FindAnyObjectByType<CandleLight>();
        if (_candle != null)
        {
            if (_candle._camera != null) _baseFov = _candle._camera.m_Lens.FieldOfView;
            if (_candle._light != null) _baseCandleIntensity = _candle._light.intensity;
        }

        if (phantomClips == null || phantomClips.Length == 0)
        {
            var sfx = FindAnyObjectByType<EnemySFX>();
            if (sfx != null) phantomClips = new[] { sfx.enemyWalk, sfx.enemyBreathPatrol };
        }
        ScheduleNextPhantom();
    }

    void OnDestroy()
    {
        if (_volume != null) RuntimeUtilities.DestroyVolume(_volume, true, true);
    }

    void Update()
    {
        // Paused or dead: everything goes quiet and nothing advances.
        if (Time.timeScale == 0f)
        {
            _droneSource.volume = 0f;
            if (_panicSource != null) _panicSource.volume = 0f;
            return;
        }

        UpdateFear();
        UpdateHeartbeat();
        _droneSource.volume = Fear * Fear * maxDroneVolume;
        UpdatePanicBreath();
        UpdateScreen();
        UpdateCandle();
        UpdatePhantoms();
    }

    void UpdateFear()
    {
        float target = 0f;
        Vector3 me = transform.position;

        foreach (var sm in _enemies)
        {
            if (sm == null || !sm.isActiveAndEnabled) continue;   // asleep (WakeOnSoul)
            Enemy state = sm._currentState;

            // An enemy switching into chase from anything else just spotted you.
            _lastStates.TryGetValue(sm, out Enemy previous);
            if (state is ChaseState && !(previous is ChaseState) && !(previous is AttackState))
            {
                OnSpotted();
            }
            _lastStates[sm] = state;

            float distance = Vector3.Distance(me, sm.transform.position);
            float proximity = 1f - Mathf.InverseLerp(panicRadius, dreadRadius, distance);
            proximity = proximity * proximity * (3f - 2f * proximity);   // smoothstep

            float stateFactor = 0.55f;
            bool chasing = state is ChaseState || state is AttackState;
            var sfx = sm.GetComponent<EnemySFX>();
            if (sfx != null) sfx.SetChasing(chasing);
            if (state is AlertState) stateFactor = 0.8f;
            if (chasing)
            {
                stateFactor = 1f;
                target = Mathf.Max(target, chaseFloor);
            }
            target = Mathf.Max(target, proximity * stateFactor);
        }

        foreach (var source in FearSource.All)
        {
            if (source != null) target = Mathf.Max(target, source.FearFor(me));
        }

        float speed = target > Fear ? riseSpeed : fallSpeed;
        Fear = Mathf.MoveTowards(Fear, target, speed * Time.deltaTime);
        _punch = Mathf.MoveTowards(_punch, 0f, Time.deltaTime * 1.2f);
    }

    // Lets other scares (the Watcher, hallucinations) jolt the player.
    public static FearDirector Instance { get; private set; }

    void Awake() { Instance = this; }

    // True while the candle has nearly gone out: the player is effectively blind.
    public bool CandleGuttering => _gutterTimer > 0f;

    public void Jolt(float fear, bool stinger)
    {
        if (stinger) _stingerSource.PlayOneShot(_stingerSource.clip, stingerVolume);
        _punch = Mathf.Max(_punch, stinger ? 1f : 0.5f);
        Fear = Mathf.Max(Fear, fear);
        _nextBeat = 0f;
    }

    void OnSpotted()
    {
        _stingerSource.PlayOneShot(_stingerSource.clip, stingerVolume);
        _punch = 1f;
        Fear = Mathf.Max(Fear, 0.75f);
        _gutterTimer = 0.6f;
        _nextBeat = 0f;   // heart jumps right away
    }

    // The player's own ragged breathing, rising with fear (uses the game's AGITATED clip).
    [Header("Player's breathing")]
    [Range(0f, 1f)] public float maxPanicBreathVolume = 0.75f;
    [Tooltip("Fear at which the player starts breathing hard.")]
    [Range(0f, 1f)] public float panicBreathStart = 0.5f;
    AudioSource _panicSource;

    void UpdatePanicBreath()
    {
        if (_panicSource == null)
        {
            var playerSfx = GetComponent<SFX>();
            if (playerSfx == null || playerSfx._agitated == null) return;
            _panicSource = MakeSource("Fear Panic Breath", playerSfx._agitated, true);
            _panicSource.Play();
        }
        float k = Mathf.InverseLerp(panicBreathStart, 1f, Fear);
        _panicSource.volume = Mathf.MoveTowards(_panicSource.volume, k * k * maxPanicBreathVolume, Time.deltaTime * 0.8f);
        _panicSource.pitch = Mathf.Lerp(0.95f, 1.12f, k);
    }

    void UpdateHeartbeat()
    {
        if (Fear < 0.05f) return;
        _nextBeat -= Time.deltaTime;
        if (_nextBeat > 0f) return;

        float bpm = Mathf.Lerp(minBpm, maxBpm, Fear);
        _nextBeat = 60f / bpm;
        _heartbeatSource.pitch = Mathf.Lerp(0.95f, 1.12f, Fear);
        _heartbeatSource.PlayOneShot(_heartbeatClip, Mathf.Lerp(0.15f, 1f, Fear) * maxHeartbeatVolume);
    }

    void UpdateScreen()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(minBpm, maxBpm, Fear) / 60f * Mathf.PI * 2f);
        float fx = Mathf.Clamp01(Fear + _punch * 0.5f);

        if (_volume != null)
        {
            _vignette.intensity.value = Mathf.Lerp(0f, maxVignette, fx) + pulse * 0.05f * Fear;
            _chromatic.intensity.value = Mathf.Clamp01(maxChromatic * fx + _punch * 0.6f);
            _grain.intensity.value = Mathf.Lerp(0f, maxGrain, fx);
            _grading.saturation.value = Mathf.Lerp(0f, minSaturation, fx);
        }

        if (_candle != null && _candle._camera != null && _baseFov > 0f)
        {
            var lens = _candle._camera.m_Lens;
            lens.FieldOfView = _baseFov - fovSqueeze * Fear - stingerFovPunch * _punch;
            lens.Dutch = Mathf.Sin(Time.time * 37f) * stingerDutch * _punch;
            _candle._camera.m_Lens = lens;
        }
    }

    void UpdateCandle()
    {
        if (_candle == null || _candle._light == null || _baseCandleIntensity <= 0f) return;

        // A candle running out of wax shrinks and sputters even when calm.
        float wax = CandleWax.Instance != null ? CandleWax.Instance.Brightness : 1f;
        float amount = Mathf.Max(Mathf.Lerp(calmFlicker, panicFlicker, Fear), (1f - wax) * 0.8f);
        float noise = Mathf.PerlinNoise(Time.time * Mathf.Lerp(6f, 18f, Mathf.Max(Fear, 1f - wax)), 0.37f);
        float intensity = _baseCandleIntensity * wax * (1f - amount * noise);

        // Up close, the flame sometimes nearly dies.
        if (_gutterTimer <= 0f && Fear > 0.85f && Random.value < Time.deltaTime * 0.5f)
        {
            _gutterTimer = Random.Range(0.15f, 0.5f);
        }
        if (_gutterTimer > 0f)
        {
            _gutterTimer -= Time.deltaTime;
            intensity *= 0.08f;
        }
        _candle._light.intensity = intensity;
    }

    void UpdatePhantoms()
    {
        if (phantomClips == null || phantomClips.Length == 0) return;
        if (Time.time < _nextPhantom) return;
        ScheduleNextPhantom();
        if (Fear > phantomMaxFear) return;

        var clip = phantomClips[Random.Range(0, phantomClips.Length)];
        if (clip == null) return;

        // Somewhere behind the player, a little to one side.
        Vector3 back = -transform.forward;
        Vector3 side = transform.right * Random.Range(-0.6f, 0.6f);
        Vector3 position = transform.position + (back + side).normalized * Random.Range(5f, 10f);
        AudioSource.PlayClipAtPoint(clip, position, phantomVolume);
    }

    void ScheduleNextPhantom()
    {
        _nextPhantom = Time.time + Random.Range(phantomInterval.x, phantomInterval.y);
    }

    void SetUpVolume()
    {
        var layer = FindAnyObjectByType<PostProcessLayer>();
        if (layer == null) return;

        int index = LayerMask.NameToLayer("Post");
        if (index < 0 || (layer.volumeLayer.value & (1 << index)) == 0)
        {
            for (index = 0; index < 32 && (layer.volumeLayer.value & (1 << index)) == 0; index++) { }
            if (index == 32) return;
        }

        _vignette = ScriptableObject.CreateInstance<Vignette>();
        _vignette.enabled.Override(true);
        _vignette.intensity.Override(0f);
        _vignette.smoothness.Override(0.45f);
        _vignette.color.Override(Color.black);

        _chromatic = ScriptableObject.CreateInstance<ChromaticAberration>();
        _chromatic.enabled.Override(true);
        _chromatic.intensity.Override(0f);

        _grain = ScriptableObject.CreateInstance<Grain>();
        _grain.enabled.Override(true);
        _grain.intensity.Override(0f);
        _grain.size.Override(1.2f);

        _grading = ScriptableObject.CreateInstance<ColorGrading>();
        _grading.enabled.Override(true);
        _grading.saturation.Override(0f);

        _volume = PostProcessManager.instance.QuickVolume(index, 100f, _vignette, _chromatic, _grain, _grading);
    }

    AudioSource MakeSource(string name, AudioClip clip, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;   // inside the player's head
        source.volume = loop ? 0f : 1f;
        return source;
    }
}
