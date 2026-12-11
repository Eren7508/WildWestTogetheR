using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Market
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class MarketNpcCustomer : MonoBehaviour
    {
        [Header("Graph")]
        [SerializeField] private MarketGraph graph;
        [SerializeField] private int startWaypointId = 1;

        [Header("Movement")]
        [SerializeField] private float arriveDistance = 0.3f;
        [SerializeField] private Vector2 waitSecondsRange = new(0.2f, 1.0f);
        [SerializeField] private float navMeshSampleDistance = 2f;

        [Header("Behavior")]
        [SerializeField, Range(0f, 1f)] private float shelfVisitChance = 0.35f;

        private NavMeshAgent agent;
        private MarketWaypoint currentWaypoint;
        private MarketWaypoint lastWaypointBeforeShelf;
        private MarketShelfPoint currentShelfTarget;
        private MarketShelfPoint pendingShelfTarget;
        private MarketWaypoint pendingApproachWaypoint;
        private readonly List<MarketWaypoint> plannedWaypoints = new();
        private int plannedWaypointIndex;
        private readonly HashSet<MarketShelfPoint> visitedShelfPoints = new();
        private Vector3 currentDestination;
        private bool hasDestination;
        private float nextDecisionTime;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
        }

        private void Start()
        {
            if (graph == null)
            {
                MarketGraph[] graphs = FindObjectsByType<MarketGraph>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                graph = graphs != null && graphs.Length > 0 ? graphs[0] : null;
            }

            if (graph != null && !graph.IsBuilt)
            {
                graph.Build();
            }

            currentWaypoint = graph != null ? graph.GetWaypoint(startWaypointId) : null;
            if (currentWaypoint == null && graph != null)
            {
                currentWaypoint = graph.GetNearestWaypoint(transform.position);
            }

            if (currentWaypoint != null)
            {
                SetDestination(currentWaypoint.WorldPosition);
            }
        }

        private void Update()
        {
            if (Time.time < nextDecisionTime) return;
            if (!HasArrived()) return;

            float wait = Random.Range(waitSecondsRange.x, waitSecondsRange.y);
            nextDecisionTime = Time.time + wait;

            if (currentShelfTarget != null)
            {
                visitedShelfPoints.Add(currentShelfTarget);
                currentShelfTarget = null;

                if (lastWaypointBeforeShelf != null)
                {
                    currentWaypoint = lastWaypointBeforeShelf;
                    lastWaypointBeforeShelf = null;
                    SetDestination(currentWaypoint.WorldPosition);
                    return;
                }
            }

            if (graph == null)
            {
                return;
            }

            if (currentWaypoint == null)
            {
                currentWaypoint = graph.GetNearestWaypoint(transform.position);
                if (currentWaypoint == null) return;
                SetDestination(currentWaypoint.WorldPosition);
                return;
            }

            if (plannedWaypointIndex < plannedWaypoints.Count)
            {
                currentWaypoint = plannedWaypoints[plannedWaypointIndex];
                plannedWaypointIndex++;
                SetDestination(currentWaypoint.WorldPosition);
                return;
            }

            if (pendingShelfTarget != null && pendingApproachWaypoint != null)
            {
                currentWaypoint = pendingApproachWaypoint;
                pendingApproachWaypoint = null;
                currentShelfTarget = pendingShelfTarget;
                pendingShelfTarget = null;
                plannedWaypoints.Clear();
                plannedWaypointIndex = 0;
                SetDestination(currentShelfTarget.WorldPosition);
                return;
            }

            if (TryPickShelfTarget(currentWaypoint.AisleId, out MarketShelfPoint shelf))
            {
                lastWaypointBeforeShelf = currentWaypoint;
                if (TryStartShelfVisit(currentWaypoint, shelf))
                {
                    return;
                }
                return;
            }

            MarketWaypoint next = PickNextWaypoint(currentWaypoint);
            if (next != null)
            {
                currentWaypoint = next;
                SetDestination(currentWaypoint.WorldPosition);
            }
        }

        private bool TryPickShelfTarget(int aisleId, out MarketShelfPoint shelf)
        {
            shelf = null;
            if (aisleId <= 0) return false;
            if (Random.value > shelfVisitChance) return false;

            var shelves = graph.GetShelfPointsForAisle(aisleId);
            if (shelves.Count == 0) return false;

            int chosenIndex = -1;
            int candidateCount = 0;

            for (int i = 0; i < shelves.Count; i++)
            {
                MarketShelfPoint s = shelves[i];
                if (s == null) continue;
                if (visitedShelfPoints.Contains(s)) continue;

                candidateCount++;
                if (Random.Range(0, candidateCount) == 0)
                {
                    chosenIndex = i;
                }
            }

            if (chosenIndex < 0) return false;
            shelf = shelves[chosenIndex];
            return shelf != null;
        }

        private bool TryStartShelfVisit(MarketWaypoint fromWaypoint, MarketShelfPoint shelf)
        {
            if (fromWaypoint == null) return false;
            if (shelf == null) return false;

            var approachIds = shelf.ApproachWaypointIds;
            if (approachIds != null && approachIds.Count > 0)
            {
                for (int i = 0; i < approachIds.Count; i++)
                {
                    if (approachIds[i] == fromWaypoint.Id)
                    {
                        currentShelfTarget = shelf;
                        SetDestination(shelf.WorldPosition);
                        return true;
                    }
                }

                int chosenId = approachIds[Random.Range(0, approachIds.Count)];
                MarketWaypoint approachWaypoint = graph.GetWaypoint(chosenId);
                if (approachWaypoint != null)
                {
                    pendingShelfTarget = shelf;
                    pendingApproachWaypoint = approachWaypoint;
                    if (TryPlanPath(fromWaypoint, approachWaypoint))
                    {
                        return true;
                    }
                    plannedWaypoints.Clear();
                    plannedWaypointIndex = 0;
                    SetDestination(approachWaypoint.WorldPosition);
                    return true;
                }
            }

            currentShelfTarget = shelf;
            SetDestination(shelf.WorldPosition);
            return true;
        }

        private bool TryPlanPath(MarketWaypoint from, MarketWaypoint to)
        {
            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;

            if (from == null) return false;
            if (to == null) return false;
            if (from == to) return false;

            var queue = new Queue<MarketWaypoint>();
            var cameFrom = new Dictionary<MarketWaypoint, MarketWaypoint>();

            queue.Enqueue(from);
            cameFrom[from] = null;

            while (queue.Count > 0)
            {
                MarketWaypoint current = queue.Dequeue();
                if (current == to) break;

                var neighbors = current.Neighbors;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    MarketWaypoint n = neighbors[i];
                    if (n == null) continue;
                    if (cameFrom.ContainsKey(n)) continue;
                    cameFrom[n] = current;
                    queue.Enqueue(n);
                }
            }

            if (!cameFrom.ContainsKey(to))
            {
                return false;
            }

            var reversed = new List<MarketWaypoint>();
            MarketWaypoint step = to;
            while (step != null && step != from)
            {
                reversed.Add(step);
                step = cameFrom[step];
            }

            for (int i = reversed.Count - 1; i >= 0; i--)
            {
                plannedWaypoints.Add(reversed[i]);
            }

            return plannedWaypoints.Count > 0;
        }

        private MarketWaypoint PickNextWaypoint(MarketWaypoint from)
        {
            if (from == null) return null;

            var neighbors = from.Neighbors;
            if (neighbors.Count == 0) return from;

            MarketWaypoint chosen = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                chosen = neighbors[Random.Range(0, neighbors.Count)];
                if (chosen != null) break;
            }

            return chosen ?? from;
        }

        private void SetDestination(Vector3 destination)
        {
            if (!agent.isOnNavMesh)
            {
                return;
            }

            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
            {
                destination = hit.position;
            }

            currentDestination = destination;
            hasDestination = true;
            agent.SetDestination(destination);
        }

        private bool HasArrived()
        {
            if (!hasDestination) return false;
            if (Vector3.Distance(transform.position, currentDestination) <= arriveDistance) return true;
            if (agent.pathPending) return false;
            if (agent.pathStatus == NavMeshPathStatus.PathInvalid) return false;
            if (!agent.hasPath) return false;
            if (agent.remainingDistance > arriveDistance) return false;
            return agent.velocity.sqrMagnitude < 0.01f;
        }
    }
}
