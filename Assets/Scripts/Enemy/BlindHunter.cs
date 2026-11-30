using UnityEngine;
using UnityEngine.AI;

// The Blind One: it can't see the player, only hear them.
//
// Running is loud, walking is quieter, crouching is almost silent; the candle
// doesn't matter. When it hears the player it shrieks and rushes to where the
// noise came from (slower than running, faster than walking), sniffs around
// there, then goes back to wandering. While hunting it clicks, so the player can
// hear it coming. It wakes on a chosen soul and starts somewhere random.
//
// Uses the Ghoul's Animator parameters (Walk, Run, Idle, Attack).
[RequireComponent(typeof(NavMeshAgent))]
public class BlindHunter : FearSource
{
    [Header("Hearing (metres the player's noise carries)")]
    public float runNoise = 26f;
    public float walkNoise = 11f;
    public float crouchNoise = 3f;
    [Tooltip("Within this distance it hears even breathing: standing still won't save you.")]
    public float touchRange = 2.2f;

    [Header("Movement")]
    public float wanderSpeed = 2.2f;
    [Tooltip("Faster than the player's walk (6), slower than their run (8).")]
    public float huntSpeed = 7.2f;
    public float wanderRadius = 25f;
    public float sniffSeconds = 3.5f;

    [Header("Attack")]
    public float attackDistance = 2f;
    public float damage = 35f;
    public float attackCooldown = 2f;

    [Header("Waking")]
    [Tooltip("Wakes when the player takes this many souls (0 = awake from the start).")]
    public int wakeOnSoul = 2;
    public bool randomStart = true;
    public float minStartDistance = 45f;

    [Header("Sound")]
    [Range(0f, 1f)] public float clickVolume = 0.9f;
    [Range(0f, 1f)] public float shriekVolume = 1f;

    public bool IsAwake { get; private set; }
    public bool Hunting => _state == State.Hunt;

    enum State { Wander, Hunt, Sniff }
    State _state;

    NavMeshAgent _agent;
    Animator _animator;
    Transform _player;
    Movement _movement;
    Player _health;
    AudioSource _voice;
    AudioClip[] _clicks;
    AudioClip _shriek;
    Vector3 _home, _noiseAt;
    float _stateTimer, _nextClick, _attackTimer, _repath;
    float _sameSpotTimer;
    Vector3 _sameSpotFrom;

    void Start()
    {
        _agent = GetComponent<NavMeshAgent>();
        _animator = GetComponentInChildren<Animator>();
        var p = GameObject.FindGameObjectWithTag("Player");
        _player = p.transform;
        _movement = p.GetComponent<Movement>();
        _health = p.GetComponent<Player>();

        _voice = gameObject.AddComponent<AudioSource>();
        _voice.spatialBlend = 1f;
        _voice.rolloffMode = AudioRolloffMode.Linear;
        _voice.minDistance = 3f;
        _voice.maxDistance = 40f;
        _voice.priority = 10;
        _clicks = new AudioClip[4];
        for (int i = 0; i < _clicks.Length; i++) _clicks[i] = ProceduralAudio.Click(300 + i * 13);
        _shriek = ProceduralAudio.Shriek();

        IsAwake = wakeOnSoul <= 0;
        SetState(State.Wander);
        Animate(false, false);
        if (IsAwake) Arrive();
        else
        {
            // Asleep it isn't in the world at all: a frozen body standing around looked like a bug.
            SetVisible(false);
            if (_agent.isOnNavMesh) _agent.isStopped = true;
        }
    }

    // Appears somewhere far away and out of sight, the moment it wakes.
    void Arrive()
    {
        if (randomStart) MoveToRandomStart();
        _home = transform.position;
        SetVisible(true);
        if (_agent.isOnNavMesh) _agent.isStopped = false;
    }

    void SetVisible(bool visible)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        if (_voice != null) _voice.mute = !visible;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (!IsAwake)
        {
            var world = WorldDirector.Instance;
            if (world == null || world.SoulsCollected < wakeOnSoul) return;
            IsAwake = true;
            Arrive();
            HintSystem.Instance?.Show("blind-awake", "Otra cosa despertó. No te ve.\nTe escucha. Agachate y caminá despacio.");
        }

        _attackTimer -= Time.deltaTime;
        float distance = Flat(transform.position, _player.position);

        if (HearsPlayer(distance))
        {
            if (_state != State.Hunt)
            {
                _voice.PlayOneShot(_shriek, shriekVolume);
                FearDirector.Instance?.Jolt(0.8f, false);
            }
            _noiseAt = _player.position;
            SetState(State.Hunt);
        }

        switch (_state)
        {
            case State.Wander: Wander(); break;
            case State.Hunt: Hunt(distance); break;
            case State.Sniff: Sniff(); break;
        }

        if (distance <= attackDistance && _attackTimer <= 0f) Attack();
    }

    bool HearsPlayer(float distance)
    {
        if (distance <= touchRange) return true;
        if (_movement == null || !_movement._isMoving) return false;
        float noise = _movement.crouch ? crouchNoise : (_movement._speed > 7f ? runNoise : walkNoise);
        return distance <= noise;
    }

    void Wander()
    {
        _agent.speed = wanderSpeed;
        if (!_agent.pathPending && (_agent.remainingDistance < 1f || StuckFor(3f)))
        {
            Vector2 r = Random.insideUnitCircle * wanderRadius;
            if (NavMesh.SamplePosition(_home + new Vector3(r.x, 0f, r.y), out var hit, 4f, NavMesh.AllAreas))
                _agent.SetDestination(hit.position);
        }
        Animate(true, false);
    }

    void Hunt(float distance)
    {
        _agent.speed = huntSpeed;
        _repath -= Time.deltaTime;
        if (_repath <= 0f)
        {
            if (NavMesh.SamplePosition(_noiseAt, out var hit, 5f, NavMesh.AllAreas)) _agent.SetDestination(hit.position);
            _repath = 0.3f;
        }
        Animate(false, true);
        Clicks(0.9f);

        bool arrived = !_agent.pathPending && _agent.remainingDistance < 1.5f;
        if (arrived || StuckFor(2.5f)) SetState(State.Sniff);
    }

    // Stands at the last noise, head turning, clicking slowly.
    void Sniff()
    {
        _agent.speed = 0f;
        Animate(false, false);
        transform.Rotate(0f, Mathf.Sin(Time.time * 1.7f) * 90f * Time.deltaTime, 0f);
        Clicks(1.6f);
        _stateTimer -= Time.deltaTime;
        if (_stateTimer <= 0f) SetState(State.Wander);
    }

    void Attack()
    {
        _attackTimer = attackCooldown;
        if (_animator != null) _animator.SetBool("Attack", true);
        FearDirector.Instance?.Jolt(1f, true);
        if (_health != null && !_health._isPlayerDead) _health.TakeDamage(damage);
    }

    void Clicks(float interval)
    {
        if (Time.time < _nextClick) return;
        _nextClick = Time.time + interval * Random.Range(0.8f, 1.2f);
        _voice.pitch = Random.Range(0.9f, 1.1f);
        _voice.PlayOneShot(_clicks[Random.Range(0, _clicks.Length)], clickVolume);
    }

    void SetState(State s)
    {
        if (_state == s && s != State.Hunt) return;
        _state = s;
        _stateTimer = s == State.Sniff ? sniffSeconds : 0f;
        _sameSpotFrom = transform.position;
        _sameSpotTimer = 0f;
        if (_animator != null) _animator.SetBool("Attack", false);
    }

    bool StuckFor(float seconds)
    {
        _sameSpotTimer += Time.deltaTime;
        if (_sameSpotTimer < seconds) return false;
        bool stuck = Flat(transform.position, _sameSpotFrom) < 0.5f;
        _sameSpotFrom = transform.position;
        _sameSpotTimer = 0f;
        return stuck;
    }

    void Animate(bool walk, bool run)
    {
        if (_animator == null) return;
        _animator.SetBool("Walk", walk);
        _animator.SetBool("Run", run);
        _animator.SetBool("Idle", !walk && !run);
    }

    void MoveToRandomStart()
    {
        var verts = NavMesh.CalculateTriangulation().vertices;
        if (verts.Length == 0) return;
        Vector3 eye = _player.position + Vector3.up * 0.5f;
        for (int i = 0; i < 300; i++)
        {
            if (!NavMesh.SamplePosition(verts[Random.Range(0, verts.Length)], out var hit, 1.5f, NavMesh.AllAreas)) continue;
            if (Flat(hit.position, _player.position) < minStartDistance) continue;
            if (!Physics.Linecast(eye, hit.position + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) continue;
            _agent.Warp(hit.position);
            return;
        }
    }

    public override float FearFor(Vector3 playerPosition)
    {
        if (!IsAwake) return 0f;
        float d = Flat(transform.position, playerPosition);
        float closeness = Mathf.Clamp01(1f - d / 25f);
        return closeness * (Hunting ? 1f : 0.7f);
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
}
