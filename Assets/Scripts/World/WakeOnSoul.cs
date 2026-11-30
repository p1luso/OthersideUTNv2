using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Keeps a creature out of the world (invisible, silent, no AI) until the player
// takes a given number of souls, so the fear builds up instead of everything
// hunting from the first second. Runs before the creature's own scripts.
[DefaultExecutionOrder(-1000)]
public class WakeOnSoul : MonoBehaviour
{
    [Tooltip("Wakes when the player has taken this many souls (0 = awake from the start).")]
    public int soul = 1;

    public bool IsAwake { get; private set; }

    readonly List<Behaviour> _paused = new List<Behaviour>();
    readonly List<Renderer> _hidden = new List<Renderer>();
    readonly List<Collider> _blocked = new List<Collider>();
    readonly List<AudioSource> _muted = new List<AudioSource>();

    void Awake()
    {
        if (soul <= 0) { IsAwake = true; enabled = false; return; }

        // Remember exactly what was on, so waking restores the same setup.
        foreach (var b in GetComponentsInChildren<Behaviour>(true))
        {
            if (b == this || b is WakeOnSoul || !b.enabled || b is Animator) continue;
            if (b is AudioSource s) { if (!s.mute) { s.mute = true; _muted.Add(s); } continue; }
            b.enabled = false;
            _paused.Add(b);
        }
        foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; _hidden.Add(r); }
        foreach (var c in GetComponentsInChildren<Collider>(true)) if (c.enabled) { c.enabled = false; _blocked.Add(c); }
    }

    void Update()
    {
        var world = WorldDirector.Instance;
        if (world != null && world.SoulsCollected >= soul) Wake();
    }

    public void Wake()
    {
        if (IsAwake) return;
        IsAwake = true;
        // NavMeshAgent first, so the AI finds itself on the NavMesh when it starts.
        foreach (var b in _paused) if (b is NavMeshAgent) b.enabled = true;
        foreach (var b in _paused) if (b != null && !(b is NavMeshAgent)) b.enabled = true;
        foreach (var r in _hidden) if (r != null) r.enabled = true;
        foreach (var c in _blocked) if (c != null) c.enabled = true;
        foreach (var s in _muted) if (s != null) s.mute = false;
        enabled = false;
    }
}
