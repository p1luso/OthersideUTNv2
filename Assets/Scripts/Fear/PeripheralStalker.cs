using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Hallucinations for the corner of the player's eye. A faint figure appears at
// the edge of the screen and vanishes the instant the player looks straight at
// it. Now and then something whispers right beside them. Nothing here can hurt
// the player; it's there to make them doubt what they saw.
public class PeripheralStalker : MonoBehaviour
{
    [Tooltip("Model used for the figure. Its scripts, colliders and AI are stripped off.")]
    public GameObject figurePrefab;
    public Color figureColor = new Color(0.16f, 0.15f, 0.14f);
    public float figureScale = 1.5f;

    [Header("Figures")]
    public Vector2 figureInterval = new Vector2(14f, 32f);
    public Vector2 figureDistance = new Vector2(7f, 16f);
    [Tooltip("How far toward the screen edge it appears (0 = centre, 1 = edge).")]
    public Vector2 edgeRange = new Vector2(0.65f, 0.92f);
    [Tooltip("Looking within this many degrees of it makes it vanish.")]
    public float vanishAngle = 14f;
    public float maxLifetime = 6f;
    [Tooltip("No figures above this fear: they belong to the quiet moments.")]
    [Range(0f, 1f)] public float maxFear = 0.6f;

    [Header("Pacing")]
    [Tooltip("No figures at all for this many seconds after the game starts.")]
    public float quietStartSeconds = 90f;
    [Tooltip("Figures behind the player only start after this many souls.")]
    public int behindFromSoul = 1;

    [Header("Behind you")]
    [Tooltip("Chance that a scare is a figure standing right behind the player instead of at the screen edge.")]
    [Range(0f, 1f)] public float behindChance = 0.55f;
    public Vector2 behindDistance = new Vector2(2.2f, 3.5f);
    [Tooltip("If the player doesn't turn around within this time, it leaves unseen.")]
    public float behindTimeout = 7f;
    [Tooltip("How long it stays once seen, before vanishing (seconds).")]
    public Vector2 revealHold = new Vector2(0.25f, 0.45f);

    [Header("Whispers")]
    public Vector2 whisperInterval = new Vector2(25f, 60f);
    [Range(0f, 1f)] public float whisperVolume = 0.5f;

    GameObject _figure;
    GameObject _behind;          // the real-looking one that waits behind you
    float _figureAge;
    float _behindAge, _revealTimer = -1f;
    float _nextFigure, _nextWhisper;
    Camera _camera;
    readonly List<AudioClip> _whispers = new List<AudioClip>();

    void Start()
    {
        _camera = Camera.main;
        _figure = BuildFigure(true);
        _behind = BuildFigure(false);
        if (_behind != null) _behind.name = "Behind You";
        for (int i = 1; i <= 3; i++) _whispers.Add(ProceduralAudio.Whisper(i * 17));
        _nextFigure = Time.time + Random.Range(figureInterval.x, figureInterval.y);
        _nextWhisper = Time.time + Random.Range(whisperInterval.x, whisperInterval.y);
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        float fear = FearDirector.Instance != null ? FearDirector.Instance.Fear : 0f;

        if (_behind != null && _behind.activeSelf) TrackBehind();
        else if (_figure != null && _figure.activeSelf) TrackFigure();
        else if (Time.time >= _nextFigure)
        {
            _nextFigure = Time.time + Random.Range(figureInterval.x, figureInterval.y);
            int souls = WorldDirector.Instance != null ? WorldDirector.Instance.SoulsCollected : 0;
            if (fear <= maxFear && Time.timeSinceLevelLoad >= quietStartSeconds)
            {
                bool shown = souls >= behindFromSoul && Random.value < behindChance && TryShowBehind();
                if (!shown) TryShowFigure();
            }
        }

        if (Time.time >= _nextWhisper)
        {
            _nextWhisper = Time.time + Random.Range(whisperInterval.x, whisperInterval.y);
            Whisper();
        }
    }

    // Public so it can be triggered on purpose (scripted scares, testing).
    float _floorY;
    Transform _player;
    readonly RaycastHit[] _hits = new RaycastHit[16];

    // True if nothing but the player's own body is in the way.
    bool ClearLine(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        int count = Physics.RaycastNonAlloc(from, d.normalized, _hits, d.magnitude - 0.2f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (_player != null && _hits[i].transform.IsChildOf(_player)) continue;
            return false;
        }
        return true;
    }

    public bool TryShowFigure()
    {
        if (_figure == null) return false;
        if (_player == null) _player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (_player == null) return false;
        if (!NavMesh.SamplePosition(_player.position, out var underPlayer, 5f, NavMesh.AllAreas)) return false;
        _floorY = underPlayer.position.y;
        Transform cam = _camera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        float halfFov = Camera.VerticalToHorizontalFieldOfView(_camera.fieldOfView, _camera.aspect) * 0.5f;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            float angle = side * halfFov * Random.Range(edgeRange.x, edgeRange.y);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
            Vector3 guess = cam.position + dir * Random.Range(figureDistance.x, figureDistance.y);

            // The camera is a few metres above the floor: look for floor below the guess.
            guess.y = _floorY;
            if (!NavMesh.SamplePosition(guess, out var hit, 2.5f, NavMesh.AllAreas)) continue;
            Vector3 head = hit.position + Vector3.up * 1.6f;
            if (!ClearLine(cam.position, head)) continue;

            _figure.transform.position = hit.position;
            Vector3 look = cam.position - hit.position;
            look.y = 0f;
            _figure.transform.rotation = Quaternion.LookRotation(look);
            _figure.SetActive(true);
            _figureAge = 0f;
            return true;
        }
        return false;
    }

    // Something stands right behind the player. A whisper behind them invites
    // them to turn; when they do, it's there, lit by their candle, for a moment.
    public bool TryShowBehind()
    {
        if (_behind == null) return false;
        if (_player == null) _player = GameObject.FindGameObjectWithTag("Player")?.transform;
        if (_player == null) return false;
        if (!NavMesh.SamplePosition(_player.position, out var under, 5f, NavMesh.AllAreas)) return false;

        Transform cam = _camera.transform;
        Vector3 back = -Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * back;
            Vector3 guess = under.position + dir * Random.Range(behindDistance.x, behindDistance.y);
            if (!NavMesh.SamplePosition(guess, out var hit, 1f, NavMesh.AllAreas)) continue;
            if (!ClearLine(cam.position, hit.position + Vector3.up * 1.4f)) continue;

            _behind.transform.position = hit.position;
            Vector3 look = cam.position - hit.position;
            look.y = 0f;
            _behind.transform.rotation = Quaternion.LookRotation(look);
            _behind.SetActive(true);
            // Parameters reset when the object is re-enabled, so set the pose now.
            var animator = _behind.GetComponent<Animator>();
            if (animator != null) animator.SetBool("Attack", true);
            _behindAge = 0f;
            _revealTimer = -1f;

            // Breath / whisper right behind them, so they turn around.
            if (_whispers.Count > 0)
                AudioSource.PlayClipAtPoint(_whispers[Random.Range(0, _whispers.Count)], hit.position + Vector3.up * 1.6f, Mathf.Min(1f, whisperVolume * 1.6f));
            return true;
        }
        return false;
    }

    void TrackBehind()
    {
        _behindAge += Time.deltaTime;
        Transform cam = _camera.transform;
        Vector3 toIt = _behind.transform.position + Vector3.up * 1.3f - cam.position;
        float halfFov = Camera.VerticalToHorizontalFieldOfView(_camera.fieldOfView, _camera.aspect) * 0.5f;

        if (_revealTimer < 0f)
        {
            // Waiting: the moment it comes into view, scare and start the countdown.
            if (Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), Vector3.ProjectOnPlane(toIt, Vector3.up)) < halfFov * 0.85f)
            {
                FearDirector.Instance?.Jolt(1f, true);
                _revealTimer = Random.Range(revealHold.x, revealHold.y);
            }
            else if (_behindAge > behindTimeout)
            {
                _behind.SetActive(false);   // they never turned around
            }
        }
        else
        {
            _revealTimer -= Time.deltaTime;
            if (_revealTimer <= 0f) _behind.SetActive(false);
        }
    }

    void TrackFigure()
    {
        _figureAge += Time.deltaTime;
        Transform cam = _camera.transform;
        Vector3 toFigure = _figure.transform.position + Vector3.up * 1.4f - cam.position;
        bool lookedAt = Vector3.Angle(cam.forward, toFigure) < vanishAngle;
        bool tooClose = toFigure.magnitude < 4f;

        if (lookedAt || tooClose)
        {
            _figure.SetActive(false);
            // A skipped heartbeat, no stinger: "did I just see that?"
            FearDirector.Instance?.Jolt(0.35f, false);
        }
        else if (_figureAge > maxLifetime)
        {
            _figure.SetActive(false);
        }
    }

    void Whisper()
    {
        if (_whispers.Count == 0) return;
        Transform cam = _camera.transform;
        // Just behind one ear.
        Vector3 offset = (cam.right * (Random.value < 0.5f ? -1f : 1f) - cam.forward * 0.6f).normalized * 1.2f;
        AudioSource.PlayClipAtPoint(_whispers[Random.Range(0, _whispers.Count)], cam.position + offset, whisperVolume);
    }

    // faint = the pale, unlit silhouette for the screen edge; otherwise it keeps
    // the model's own materials so the candle lights it up close.
    GameObject BuildFigure(bool faint)
    {
        if (figurePrefab == null) return null;
        var figure = Instantiate(figurePrefab, transform);
        figure.name = "Hallucination";
        figure.tag = "Untagged";   // never mistaken for a real enemy
        figure.transform.localScale = Vector3.one * figureScale;

        // Strip everything that would make it act like a real enemy.
        foreach (var behaviour in figure.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(behaviour);
        foreach (var agent in figure.GetComponentsInChildren<NavMeshAgent>(true)) DestroyImmediate(agent);
        foreach (var collider in figure.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
        foreach (var source in figure.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(source);
        // The Ghoul prefab sleeps (WakeOnSoul hides it on Awake): make sure this copy is visible.
        foreach (var r in figure.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        foreach (var a in figure.GetComponentsInChildren<Animator>(true)) a.enabled = true;

        if (!faint)
        {
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true)) r.allowOcclusionWhenDynamic = false;
            var animator = figure.GetComponent<Animator>();
            if (animator != null) animator.SetBool("Attack", true);   // arms up, mid-lunge
            figure.SetActive(false);
            return figure;
        }

        var shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            var material = new Material(shader) { color = figureColor };
            foreach (var renderer in figure.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                renderer.sharedMaterials = mats;
            }
        }
        else
        {
            Debug.LogError("PeripheralStalker: shader 'Unlit/Color' not found; the figure keeps its own materials.");
        }

        figure.SetActive(false);
        return figure;
    }
}
