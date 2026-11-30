using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class PatrolState : Enemy
{
    public Transform[] _wayPoints;
    private int _nextWayPoint;
    private NavMeshAgent _agent;

    protected override void Awake()
    {
        base.Awake();
        _agent = GetComponent<NavMeshAgent>();
        _stateColor = Color.green;
    }

    void Update()
    {
        _playerPosition = GameObject.FindGameObjectWithTag("Player").transform.position;
        RaycastHit hit;
        if (_visionController.CanSeePlayer(out hit))
        {
            _navMeshController._currentTarget = hit.transform;
            _stateMachine.ChangeState(_stateMachine._chaseState);
            return;
        }
        if (_navMeshController.IsDestinationReached() || IsStuck())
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
        bool stuck = Vector3.Distance(transform.position, _stuckFrom) < 0.5f;
        _stuckFrom = transform.position;
        _stuckTimer = 0f;
        return stuck;
    }

    void OnEnable()
    {
        SetAnimator(EnemyAnimatorState.Walk);
        UpdateWayPoints();
    }

    void UpdateWayPoints()
    {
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
