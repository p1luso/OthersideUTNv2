using UnityEngine;
using UnityEngine.AI;

// A statue that only moves while nobody is looking at it. In the dark (candle
// off, or the flame guttering) it counts as unseen. While it moves you hear heavy
// stone footsteps; the moment you look, it freezes and goes silent. If it reaches
// you unseen it strikes, then vanishes somewhere else in the dark.
//
// Ways out: it's slower than walking, so you can always back away from it while
// watching it; it never steps into the glow of the level's lamps; and it loses
// interest once you're far enough away.
//
// The model can be this object's own renderer or any children's. If there's a
// child named "Model", it gets a new crooked lean every time the Watcher moves
// unseen, so each time you look back it's standing a little differently.
public class Watcher : FearSource
{
    [Header("Movement")]
    [Tooltip("Slower than the player's walk (6) so walking away always works.")]
    public float moveSpeed = 5.2f;
    [Tooltip("It only hunts when the player is closer than this.")]
    public float activationRadius = 45f;

    [Header("Being seen")]
    public float sightDistance = 40f;
    [Tooltip("With the candle off, the player only sees it this close.")]
    public float darkSightDistance = 3f;

    [Header("Attack")]
    public float attackDistance = 1.6f;
    public float damage = 45f;
    [Tooltip("Turning around to find it this close is a scare of its own.")]
    public float revealDistance = 4f;
    public Vector2 relocateDistance = new Vector2(25f, 40f);

    [Header("Fear")]
    public float fearRadius = 20f;

    [Header("Model")]
    [Tooltip("Turn this if the statue's face doesn't point at the player.")]
    public float modelYawOffset = 0f;
    [Tooltip("Largest random lean (degrees) given to the 'Model' child each time it moves.")]
    public float maxLean = 14f;

    [Header("Safe light")]
    [Tooltip("It won't move while it's inside this fraction of a lamp's range.")]
    [Range(0f, 1f)] public float lampSafeFraction = 0.55f;
    [Tooltip("Lamps dimmer than this don't count as safe.")]
    public float minLampIntensity = 2f;

    [Header("Sound")]
    [Range(0f, 1f)] public float stepVolume = 1f;
    [Tooltip("Metres between footsteps, give or take a little.")]
    public float stepSpacing = 1.9f;

    [Header("Waking and spawning")]
    [Tooltip("Stays still and harmless until the player takes the first soul.")]
    public bool sleepUntilFirstSoul = true;
    [Tooltip("Start each game somewhere random on the map instead of where it was placed.")]
    public bool randomStart = true;
    [Tooltip("A random start is at least this far from the player.")]
    public float minStartDistance = 55f;

    public bool Observed { get; private set; }
    public bool IsAwake { get; private set; }

    // Wakes every Watcher (WorldDirector calls this on the first soul).
    public static void WakeAll()
    {
        foreach (var w in FindObjectsByType<Watcher>()) w.IsAwake = true;
    }

    // Random starts already taken this game, so two Watchers don't share one.
    static readonly System.Collections.Generic.List<Vector3> _takenStarts = new System.Collections.Generic.List<Vector3>();
    static Vector3[] _navVertices;

    // Lamps shared by every Watcher, found once per scene.
    static Light[] _lamps;

    NavMeshAgent _agent;
    Renderer[] _renderers;
    Transform _model;
    Quaternion _modelRestRotation;
    bool _posedThisSpell;
    Camera _camera;
    Transform _player;
    Player _playerHealth;
    CandleLight _candle;
    AudioSource _steps;
    AudioClip[] _stepClips;
    float _untilNextStep;
    Vector3 _lastSeenPosition;
    float _repath;

    void Start()
    {
        _renderers = GetComponentsInChildren<Renderer>();
        _model = transform.Find("Model");
        if (_model != null) _modelRestRotation = _model.localRotation;
        _camera = Camera.main;
        var playerObject = GameObject.FindGameObjectWithTag("Player");
        _player = playerObject.transform;
        _playerHealth = playerObject.GetComponent<Player>();
        _candle = FindAnyObjectByType<CandleLight>();

        // The model's pivot isn't at its feet. Drop it onto the NavMesh first, or
        // Unity refuses to create the agent.
        IsAwake = !sleepUntilFirstSoul;

        Bounds start = ModelBounds();
        float pivotHeight = transform.position.y - start.min.y;
        if (randomStart && PickRandomStart(out var spot))
        {
            transform.position = spot + Vector3.up * pivotHeight;
            start = ModelBounds();
        }
        Vector3 feet = new Vector3(transform.position.x, start.min.y, transform.position.z);
        if (NavMesh.SamplePosition(feet, out var floor, 5f, NavMesh.AllAreas)) transform.position = floor.position;

        _agent = GetComponent<NavMeshAgent>();
        if (_agent == null) _agent = gameObject.AddComponent<NavMeshAgent>();
        _agent.speed = moveSpeed;
        _agent.acceleration = 200f;
        _agent.angularSpeed = 0f;
        _agent.updateRotation = false;
        // Agent sizes are in the object's local units, and this model is scaled
        // way down, so convert from metres.
        float unit = Mathf.Max(transform.lossyScale.y, 0.0001f);
        _agent.radius = 0.6f / unit;
        _agent.height = 4f / unit;
        _agent.autoBraking = false;
        _agent.baseOffset = pivotHeight / unit;   // keeps its base on the floor
        if (_agent.isOnNavMesh) _agent.Warp(floor.position);
        else Debug.LogWarning($"Watcher '{name}' isn't on the NavMesh; it won't move.", this);

        _steps = gameObject.AddComponent<AudioSource>();
        _steps.spatialBlend = 1f;
        _steps.rolloffMode = AudioRolloffMode.Linear;
        _steps.minDistance = 2f;
        _steps.maxDistance = 30f;
        _steps.playOnAwake = false;
        _stepClips = new AudioClip[6];
        for (int i = 0; i < _stepClips.Length; i++) _stepClips[i] = ProceduralAudio.StoneStep(100 + i * 31);
        _untilNextStep = stepSpacing;

        if (_lamps == null || _lamps.Length == 0 || _lamps[0] == null) FindLamps();

        _lastSeenPosition = transform.position;
    }

    // A walkable spot far from the player, out of their sight, with a path to them.
    bool PickRandomStart(out Vector3 spot)
    {
        spot = transform.position;
        if (_navVertices == null || _navVertices.Length == 0) _navVertices = NavMesh.CalculateTriangulation().vertices;
        if (_navVertices.Length == 0) return false;
        _takenStarts.RemoveAll(p => p == Vector3.zero);

        Vector3 eye = _player.position + Vector3.up * 0.5f;
        var path = new NavMeshPath();
        for (int i = 0; i < 300; i++)
        {
            Vector3 v = _navVertices[Random.Range(0, _navVertices.Length)];
            if (!NavMesh.SamplePosition(v, out var hit, 1.5f, NavMesh.AllAreas)) continue;
            Vector3 p = hit.position;
            if (FlatDistance(p, _player.position) < minStartDistance) continue;
            if (_takenStarts.Exists(t => FlatDistance(t, p) < 25f)) continue;
            if (!Physics.Linecast(eye, p + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) continue;   // visible from the start
            if (!NavMesh.CalculatePath(p, _player.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                // The player's pivot floats; try the floor under them.
                if (!NavMesh.SamplePosition(_player.position, out var under, 5f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(p, under.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
            }
            _takenStarts.Add(p);
            spot = p;
            return true;
        }
        return false;
    }

    void OnDestroy() { _takenStarts.Clear(); _navVertices = null; }

    void FindLamps()
    {
        var all = FindObjectsByType<Light>();
        var lamps = new System.Collections.Generic.List<Light>();
        foreach (var l in all)
        {
            if (l.type != LightType.Point && l.type != LightType.Spot) continue;
            if (l.range < 3f || l.intensity < minLampIntensity) continue;
            if (_candle != null && l == _candle._light) continue;
            if (l.transform.IsChildOf(_player)) continue;
            lamps.Add(l);
        }
        _lamps = lamps.ToArray();
    }

    // Inside a lamp's glow: it can't move there.
    bool InLamplight(Vector3 position)
    {
        foreach (var l in _lamps)
        {
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
            if (FlatDistance(l.transform.position, position) < l.range * lampSafeFraction) return true;
        }
        return false;
    }

    void Update()
    {
        if (Time.timeScale == 0f || _player == null) return;
        if (!IsAwake) { Freeze(); Observed = false; return; }

        float distance = FlatDistance(transform.position, _player.position);
        bool wasObserved = Observed;
        Observed = IsObserved();

        if (Observed)
        {
            Freeze();
            _posedThisSpell = false;
            // You turn around and it's right there.
            if (!wasObserved && distance < revealDistance && Vector3.Distance(transform.position, _lastSeenPosition) > 0.5f)
            {
                FearDirector.Instance?.Jolt(0.95f, true);
            }
            _lastSeenPosition = transform.position;
            return;
        }

        if (distance > activationRadius) { Freeze(); return; }

        // The player is standing in a lamp's glow, or it would have to walk into
        // one: it waits at the edge of the dark.
        if (InLamplight(_player.position) || InLamplight(transform.position + _agent.velocity.normalized * 0.8f))
        {
            Freeze();
            return;
        }

        if (distance <= attackDistance)
        {
            Strike();
            return;
        }

        Hunt();
    }

    Bounds ModelBounds()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in _renderers)
        {
            if (r == null || !r.enabled) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // A new crooked stance for each stretch of moving unseen.
    void NewPose()
    {
        if (_model == null || maxLean <= 0f) return;
        float pitch = Random.Range(-maxLean * 0.6f, maxLean);   // leans toward you more than away
        float roll = Random.Range(-maxLean, maxLean);
        _model.localRotation = _modelRestRotation * Quaternion.Euler(pitch, 0f, roll);
    }

    void Hunt()
    {
        if (!_agent.isOnNavMesh) return;
        if (!_posedThisSpell)
        {
            NewPose();
            _posedThisSpell = true;
        }
        _agent.isStopped = false;
        _repath -= Time.deltaTime;
        if (_repath <= 0f)
        {
            // The player's pivot is above the floor; aim at the floor under them.
            if (NavMesh.SamplePosition(_player.position, out var target, 4f, NavMesh.AllAreas))
            {
                _agent.SetDestination(target.position);
            }
            _repath = 0.25f;
        }
        // Always facing you when you look back.
        Vector3 look = _player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, modelYawOffset, 0f);

        // A heavy footfall every couple of metres, never the same one twice in a row.
        _untilNextStep -= _agent.velocity.magnitude * Time.deltaTime;
        if (_untilNextStep <= 0f)
        {
            _untilNextStep = stepSpacing * Random.Range(0.8f, 1.25f);
            _steps.pitch = Random.Range(0.85f, 1.1f);
            _steps.PlayOneShot(_stepClips[Random.Range(0, _stepClips.Length)], stepVolume * Random.Range(0.75f, 1f));
        }
    }

    void Freeze()
    {
        if (_agent.isOnNavMesh) _agent.isStopped = true;
        _agent.velocity = Vector3.zero;
    }

    void Strike()
    {
        Freeze();
        FearDirector.Instance?.Jolt(1f, true);
        if (_playerHealth != null && !_playerHealth._isPlayerDead) _playerHealth.TakeDamage(damage);
        Relocate();
    }

    // Disappears and turns up somewhere else, out of sight.
    void Relocate()
    {
        for (int i = 0; i < 20; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Vector3 guess = _player.position + new Vector3(dir.x, 0f, dir.y) * Random.Range(relocateDistance.x, relocateDistance.y);
            if (NavMesh.SamplePosition(guess, out var hit, 8f, NavMesh.AllAreas))
            {
                _agent.Warp(hit.position);
                _lastSeenPosition = hit.position;
                if (!IsObserved()) return;
            }
        }
    }

    bool IsObserved()
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return false;

        // A guttering flame is a blink: it gets to move.
        if (FearDirector.Instance != null && FearDirector.Instance.CandleGuttering) return false;

        Vector3 eye = _camera.transform.position;
        Bounds bounds = ModelBounds();
        float distance = Vector3.Distance(eye, bounds.center);
        if (distance > sightDistance) return false;

        bool candleOff = _candle != null && _candle._light != null && !_candle._light.enabled;
        if (candleOff && distance > darkSightDistance) return false;

        var planes = GeometryUtility.CalculateFrustumPlanes(_camera);
        if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return false;

        // Seen if any of a few points on it has a clear line from the eye.
        Vector3[] points =
        {
            bounds.center,
            bounds.center + Vector3.up * bounds.extents.y * 0.8f,
            bounds.center - Vector3.up * bounds.extents.y * 0.6f,
        };
        foreach (var point in points)
        {
            Vector3 toPoint = point - eye;
            float length = toPoint.magnitude - 0.3f;
            if (length <= 0f) return true;
            if (ClearLine(eye, toPoint / toPoint.magnitude, length)) return true;
        }
        return false;
    }

    readonly RaycastHit[] _hits = new RaycastHit[16];

    // True if nothing but the player's own body or this statue is in the way.
    bool ClearLine(Vector3 from, Vector3 direction, float length)
    {
        int count = Physics.RaycastNonAlloc(from, direction, _hits, length, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform t = _hits[i].transform;
            if (t.IsChildOf(transform) || t.IsChildOf(_player)) continue;
            return false;
        }
        return true;
    }

    // Ignores height: the player's pivot sits well above the floor.
    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    public override float FearFor(Vector3 playerPosition)
    {
        if (!IsAwake) return 0f;
        float distance = FlatDistance(transform.position, playerPosition);
        if (distance > fearRadius) return 0f;
        float closeness = 1f - distance / fearRadius;
        // Scarier while it's moving and you can't see it.
        return closeness * (Observed ? 0.7f : 0.95f);
    }
}
