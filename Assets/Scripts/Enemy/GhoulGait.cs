using UnityEngine;
using UnityEngine.AI;

// Keeps the Ghoul's animation in step with how fast it's really moving, so its
// feet don't slide when it slows, stops or speeds up.
[RequireComponent(typeof(NavMeshAgent))]
public class GhoulGait : MonoBehaviour
{
    [Tooltip("Speed (m/s) at which the walk animation looks right at normal playback.")]
    public float walkAnimSpeed = 1.9f;
    [Tooltip("Speed (m/s) at which the run animation looks right at normal playback.")]
    public float runAnimSpeed = 6.8f;
    public Vector2 playbackRange = new Vector2(0.5f, 1.35f);

    NavMeshAgent _agent;
    Animator _animator;

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (_animator == null || !_agent.enabled) return;
        bool running = _animator.GetBool("Run");
        bool walking = _animator.GetBool("Walk");
        if (!running && !walking) { _animator.speed = 1f; return; }
        float reference = running ? runAnimSpeed : walkAnimSpeed;
        float target = Mathf.Clamp(_agent.velocity.magnitude / reference, playbackRange.x, playbackRange.y);
        _animator.speed = Mathf.MoveTowards(_animator.speed, target, Time.deltaTime * 2f);
    }
}
