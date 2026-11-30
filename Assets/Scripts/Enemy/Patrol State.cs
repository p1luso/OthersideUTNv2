using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Slow, heavy patrol: the cascarón shambles from waypoint to waypoint and stops
// at each one to listen, head turning, before moving on.
public class PatrolState : Enemy
{
    public Transform[] _wayPoints;
    [Tooltip("Walking speed while patrolling (the player walks at 6).")]
    public float patrolSpeed = 1.9f;
    [Tooltip("Seconds it stands listening at each waypoint.")]
    public Vector2 listenPause = new Vector2(2f, 5f);
    private int _nextWayPoint;
    private NavMeshAgent _agent;
    private float _listenTimer;
    private Transform _player;

    protected override void Awake()
    {
        base.Awake();
        _agent = GetComponent<NavMeshAgent>();
        _stateColor = Color.green;
    }

    void Update()
    {
        if (_player == null) _player = GameObject.FindGameObjectWithTag("Player").transform;
        _playerPosition = _player.position;
        RaycastHit hit;
        if (_visionController.CanSeePlayer(out hit))
        {
            _navMeshController._currentTarget = hit.transform;
            _stateMachine.ChangeState(_stateMachine._chaseState);
            return;
        }

        // Standing still, listening.
        if (_listenTimer > 0f)
        {
            _listenTimer -= Time.deltaTime;
            transform.Rotate(0f, Mathf.Sin(Time.time * 0.9f) * 35f * Time.deltaTime, 0f);
            if (_listenTimer <= 0f)
            {
                _nextWayPoint = (_nextWayPoint + 1) % _wayPoints.Length;
                SetAnimator(EnemyAnimatorState.Walk);
                UpdateWayPoints();
            }
            return;
        }

        if (_navMeshController.IsDestinationReached())
        {
            _listenTimer = Random.Range(listenPause.x, listenPause.y);
            _navMeshController.Stop();
            SetAnimator(EnemyAnimatorState.Idle);
        }
        else if (IsStuck())
        {
            _nextWayPoint = (_nextWayPoint + 1) % _wayPoints.Length;
            UpdateWayPoints();
        }
    }

    // A waypoint it can't reach (partial path, blocked) used to leave it standing
    // there forever. If it barely moves for a while, give up on that waypoint.
    const float StuckSeconds = 2.5f;
    Vector3 _stuckFrom;
    float _stuckTimer;

    bool IsStuck()
    {
        _stuckTimer += Time.deltaTime;
        if (_stuckTimer < StuckSeconds) return false;
        bool stuck = Vector3.Distance(transform.position, _stuckFrom) < 0.3f;
        _stuckFrom = transform.position;
        _stuckTimer = 0f;
        return stuck;
    }

    void OnEnable()
    {
        _agent.speed = patrolSpeed;
        _listenTimer = 0f;
        SetAnimator(EnemyAnimatorState.Walk);
        UpdateWayPoints();
    }

    void UpdateWayPoints()
    {
        _agent.speed = patrolSpeed;
        _stuckFrom = transform.position;
        _stuckTimer = 0f;
        // Aim at the NavMesh under the waypoint, not the marker itself (it may float or sit in a wall).
        Vector3 target = _wayPoints[_nextWayPoint].position;
        if (NavMesh.SamplePosition(target, out var hit, 4f, NavMesh.AllAreas)) target = hit.position;
        _navMeshController.SetDestination(target);
    }

    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && enabled)
        {
            _agent.transform.LookAt(_playerPosition);
            _navMeshController._currentTarget = other.transform;
            _stateMachine.ChangeState(_stateMachine._chaseState);
        }
    }

}
