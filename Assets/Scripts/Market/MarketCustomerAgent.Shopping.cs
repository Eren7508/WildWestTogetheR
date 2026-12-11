using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Market
{
    public partial class MarketCustomerAgent
    {
        private void DecideAfterEntry()
        {
            if (graph == null)
            {
                StartRoam();
                return;
            }

            currentWaypoint = graph.GetNearestWaypoint(transform.position);
            BuildShelfQueueFromWishList();
            Debug.Log($"[MarketCustomerAgent] DecideAfterEntry: Name={name}, currentWaypoint={currentWaypoint?.Id}, wishlistCount={wishList.Count}, shelfQueueCount={shelfQueue.Count}");

            MarketWaypoint start = PickStartWaypoint();
            if (logStartWaypointSelection && !loggedStartWaypointSelection)
            {
                loggedStartWaypointSelection = true;
                string ids = startWaypointIds != null ? string.Join(",", startWaypointIds) : "null";
                int currentId = currentWaypoint != null ? currentWaypoint.Id : -1;
                int startId = start != null ? start.Id : -1;
                Debug.Log($"MarketCustomerAgent: Start pick. currentWp={currentId} startWp={startId} startIds=[{ids}] entry={(entryPoint != null ? entryPoint.position.ToString() : "null")} pos={transform.position}", this);
                if (start != null)
                {
                    Vector3 desired = start.WorldPosition;
                    bool ok = TrySampleValidDestination(desired, out Vector3 sampled);
                    float snap = Vector3.Distance(desired, sampled);
                    int sampledNearestId = graph != null ? (graph.GetNearestWaypoint(sampled) != null ? graph.GetNearestWaypoint(sampled).Id : -1) : -1;
                    Debug.Log($"MarketCustomerAgent: Start desired={desired} sampledOk={ok} sampled={sampled} snapDist={snap:0.00} sampledNearestWp={sampledNearestId}", this);
                }
                if (start == null && graph != null && startWaypointIds != null)
                {
                    for (int i = 0; i < startWaypointIds.Count; i++)
                    {
                        int id = startWaypointIds[i];
                        if (id <= 0) continue;
                        if (graph.GetWaypoint(id) == null)
                        {
                            Debug.LogError($"MarketCustomerAgent: startWaypointIds içindeki id={id} graph'ta yok (duplicate id, inactive obje, yanlış graph vs).", this);
                        }
                    }
                }
            }
            if (start != null && currentWaypoint != null)
            {
                if (TryPlanPath(currentWaypoint, start))
                {
                    state = State.FollowWaypoints;
                    ContinuePlannedWaypoints();
                    return;
                }

                currentWaypoint = start;
                if (!TrySetDestination(start.WorldPosition))
                {
                    if (logStartWaypointSelection)
                    {
                        Debug.LogError($"MarketCustomerAgent: Start waypoint destination set edilemedi. startWp={start.Id} worldPos={start.WorldPosition}", this);
                    }
                    HandlePathFailed();
                    return;
                }
                state = State.ToStartWaypoint;
                return;
            }

            MoveToNextShelfOrIdle();
        }

        private void ContinuePlannedWaypoints()
        {
            if (plannedWaypointIndex < plannedWaypoints.Count)
            {
                currentWaypoint = plannedWaypoints[plannedWaypointIndex];
                plannedWaypointIndex++;
                if (!TrySetDestination(currentWaypoint.WorldPosition))
                {
                    HandlePathFailed();
                    return;
                }
                state = plannedWaypointIndex < plannedWaypoints.Count ? State.FollowWaypoints : State.ToStartWaypoint;
                return;
            }

            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;

            if (goToCheckoutSlotAfterPlannedWaypoints)
            {
                goToCheckoutSlotAfterPlannedWaypoints = false;
                state = State.ToCheckoutSlot;
                if (!TrySetDestination(checkoutSlotPosition))
                {
                    DisableAndStop();
                }
                return;
            }

            if (pendingShelfAfterApproach != null)
            {
                currentShelfTarget = pendingShelfAfterApproach;
                pendingShelfAfterApproach = null;
                if (visitPendingShelfAtApproach)
                {
                    visitPendingShelfAtApproach = false;
                    state = State.PauseAtShelf;
                    shelfPauseEndTime = Time.time + Mathf.Max(0f, shelfPauseSeconds);
                    if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                    return;
                }
                lastShelfEntryWaypoint = currentWaypoint;
                state = State.ToShelf;
                if (!TrySetDestination(currentShelfTarget.WorldPosition))
                {
                    HandlePathFailed();
                }
                return;
            }

            if (pendingShelfAfterExit != null)
            {
                MarketShelfPoint nextShelf = pendingShelfAfterExit;
                pendingShelfAfterExit = null;

                if (pendingGoDirectToShelfAfterExit || pendingEntryWaypointAfterExit == null)
                {
                    pendingEntryWaypointAfterExit = null;
                    pendingGoDirectToShelfAfterExit = false;
                    currentShelfTarget = nextShelf;
                    state = State.ToShelf;
                    if (!TrySetDestination(currentShelfTarget.WorldPosition))
                    {
                        visitedShelfPoints.Add(currentShelfTarget);
                        currentShelfTarget = null;
                        MoveToNextShelfOrIdle();
                    }
                    return;
                }

                MarketWaypoint entryWp = pendingEntryWaypointAfterExit;
                pendingEntryWaypointAfterExit = null;
                pendingGoDirectToShelfAfterExit = false;

                if (currentWaypoint != null && entryWp != null && currentWaypoint != entryWp)
                {
                    pendingShelfAfterApproach = nextShelf;
                    visitPendingShelfAtApproach = false;
                    if (TryPlanPath(currentWaypoint, entryWp))
                    {
                        state = State.FollowWaypoints;
                        ContinuePlannedWaypoints();
                        return;
                    }
                }

                currentShelfTarget = nextShelf;
                state = State.ToShelf;
                if (!TrySetDestination(currentShelfTarget.WorldPosition))
                {
                    visitedShelfPoints.Add(currentShelfTarget);
                    currentShelfTarget = null;
                    MoveToNextShelfOrIdle();
                }
                return;
            }

            MoveToNextShelfOrIdle();
        }

        private void CompleteShelfVisit()
        {
            if (currentShelfTarget != null)
            {
                TransferWishListToInventory(currentShelfTarget);
                visitedShelfPoints.Add(currentShelfTarget);
                lastShelfVisited = currentShelfTarget;
                currentShelfTarget = null;
            }

            currentWaypoint = graph != null ? graph.GetNearestWaypoint(transform.position) : null;
            MoveToNextShelfOrIdle();
        }

        private void DisableAndStop()
        {
            state = State.Disabled;
            hasDestination = false;
            pendingShelfAfterApproach = null;
            visitPendingShelfAtApproach = false;
            pendingShelfAfterExit = null;
            pendingEntryWaypointAfterExit = null;
            pendingGoDirectToShelfAfterExit = false;
            goToCheckoutSlotAfterPlannedWaypoints = false;
            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;
            if (checkoutQueue != null)
            {
                checkoutQueue.ReleaseCustomer(this);
                checkoutQueue = null;
                checkoutSlotIndex = -1;
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        public bool TakePayment()
        {
            if (state != State.InCheckoutQueue) return false;
            if (checkoutSlotIndex != 0) return false;
            if (paid) return false;
            paid = true;
            paidAmount = TotalOwed;
            FinalizeShoppingIfNeeded();

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            if (rep != null)
            {
                int soldCount = 0;
                int giftedCount = 0;
                for (int i = 0; i < inventory.Count; i++)
                {
                    if (inventory[i].UnitPrice > 0.0001f) soldCount++;
                    else giftedCount++;
                }
                int notSoldCount = notPurchased.Count - forfeitedCount;
                if (notSoldCount < 0) notSoldCount = 0;
                rep.ApplySaleInfluence(gang, soldCount, notSoldCount, giftedCount, forfeitedCount);
            }

            BeginExit();
            return true;
        }

        private List<Vector3> externalPath = new();
        private int externalPathIndex = 0;

        public void SetExternalPath(List<Vector3> pathPoints)
        {
            externalPath.Clear();
            externalPathIndex = 0;
            if (pathPoints != null && pathPoints.Count > 0)
            {
                externalPath.AddRange(pathPoints);
                state = State.ExternalOverride;
                TrySetDestination(externalPath[0]);
            }
        }

        public Vector3? GetCurrentExternalTarget()
        {
            if (state == State.ExternalOverride && externalPath != null && externalPathIndex < externalPath.Count)
            {
                return externalPath[externalPathIndex];
            }
            return null;
        }

        private float originalDirectMoveSpeed = -1f;
        private float originalNavMeshSpeed = -1f;

        public void ResetSpeed()
        {
            if (originalDirectMoveSpeed > 0f)
            {
                directMoveSpeed = originalDirectMoveSpeed;
            }
            if (agent != null && originalNavMeshSpeed > 0f)
            {
                agent.speed = originalNavMeshSpeed;
            }
        }

        public void IncreaseSpeed(float multiplier)
        {
            if (originalDirectMoveSpeed < 0f)
            {
                originalDirectMoveSpeed = directMoveSpeed;
            }
            if (agent != null && originalNavMeshSpeed < 0f)
            {
                originalNavMeshSpeed = agent.speed;
            }

            directMoveSpeed = originalDirectMoveSpeed * multiplier;
            if (agent != null)
            {
                agent.speed = originalNavMeshSpeed * multiplier;
            }
        }

        public void SetExternalOverride(bool active)
        {
            if (active)
            {
                state = State.ExternalOverride;
                isWalkingToSpawnForInvasion = false;
                isWaitingAtSpawnForInvasion = false;
                invasionRequested = false;
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                }
                hasDestination = false;
                externalPath.Clear();
                externalPathIndex = 0;
            }
            else
            {
                state = State.Decide;
                nextDecisionTime = Time.time;
                externalPath.Clear();
                externalPathIndex = 0;
            }
        }

        public bool SetExternalDestination(Vector3 destination)
        {
            externalPath.Clear();
            externalPathIndex = 0;
            return TrySetDestination(destination);
        }

        public void BeginExit()
        {
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap != null) cap.isTrigger = false;

            // Check if we should trigger invasion
            bool triggersInvasion = false;
            if (MarketReputationManager.Instance != null && Time.timeSinceLevelLoad > 5f)
            {
                var manager = MarketGangInvasionManager.Instance;
                if (manager == null) manager = FindAnyObjectByType<MarketGangInvasionManager>();
                
                bool activeOrScheduled = manager != null && manager.IsInvasionActiveOrScheduled;

                if (!activeOrScheduled)
                {
                    int score = MarketReputationManager.Instance.GetScore(gang);
                    if (score < 0 || (isBanned && willTriggerInvasionOnBan))
                    {
                        triggersInvasion = true;
                    }
                }
            }

            Vector3 targetExitPos;
            if (triggersInvasion)
            {
                isWalkingToSpawnForInvasion = true;
                
                var manager = MarketGangInvasionManager.Instance;
                if (manager == null) manager = FindAnyObjectByType<MarketGangInvasionManager>();
                
                Transform spawnT = (manager != null) ? manager.MarketSpawnPoint : null;
                targetExitPos = spawnT != null ? spawnT.position : (entryPoint != null ? entryPoint.position : transform.position);
                Debug.Log($"[MarketCustomerAgent] BeginExit: Banned customer triggers invasion! Routing to marketSpawnPoint {targetExitPos}");
            }
            else
            {
                isWalkingToSpawnForInvasion = false;
                if (entryPoint != null)
                {
                    targetExitPos = entryPoint.position;
                    reachedEntryOnExit = false;
                    Debug.Log($"[MarketCustomerAgent] BeginExit: Routing first to entryPoint {targetExitPos} for {name}");
                }
                else
                {
                    targetExitPos = GetExitPosition(out bool hasExit);
                    reachedEntryOnExit = true;
                    Debug.Log($"[MarketCustomerAgent] BeginExit: No entryPoint. Routing directly to exitPos {targetExitPos} for {name}");
                }
            }

            if (checkoutQueue != null)
            {
                checkoutQueue.ReleaseCustomer(this);
                checkoutQueue = null;
                checkoutSlotIndex = -1;
            }

            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh) agent.isStopped = false;
                agent.updateRotation = true;
            }

            EnsureOnNavMesh();
            hasDestination = false;
            if (!TrySetDestination(targetExitPos))
            {
                EnsureOnNavMesh();
                if (!TrySetDestination(targetExitPos))
                {
                    // Fallback to final exit if entry point is unreachable
                    if (!triggersInvasion && entryPoint != null)
                    {
                        reachedEntryOnExit = true;
                        Vector3 finalExit = GetExitPosition(out bool hasExit);
                        if (hasExit && TrySetDestination(finalExit))
                        {
                            state = State.ToExit;
                            return;
                        }
                    }
                    
                    // If triggers invasion but can't reach spawn, trigger it immediately here
                    if (triggersInvasion)
                    {
                        isWalkingToSpawnForInvasion = false;
                        var manager = MarketGangInvasionManager.Instance;
                        if (manager == null) manager = FindAnyObjectByType<MarketGangInvasionManager>();
                        if (manager != null)
                        {
                            manager.StartInvasion(this);
                            return;
                        }
                    }

                    DisableAndStop();
                    return;
                }
            }

            state = State.ToExit;
        }

        private Vector3 GetExitPosition(out bool hasExit)
        {
            hasExit = false;

            Transform exit = null;
            if (checkoutQueue != null && checkoutQueue.ExitPoint != null)
            {
                exit = checkoutQueue.ExitPoint;
            }

            if (exit == null)
            {
                MarketCheckoutQueue q = FindObjectOfType<MarketCheckoutQueue>();
                if (q != null) exit = q.ExitPoint;
            }

            if (exit == null)
            {
                if (entryPoint != null)
                {
                    hasExit = true;
                    return entryPoint.position;
                }

                return transform.position;
            }

            hasExit = true;
            return exit.position;
        }

        private void MoveToNextShelfOrIdle()
        {
            if (graph == null)
            {
                StartRoam();
                return;
            }

            for (int safety = 0; safety < 16; safety++)
            {
                MarketShelfPoint nextShelf = DequeueNextUnvisitedShelf();
                if (nextShelf == null)
                {
                    if (inventory.Count == 0)
                    {
                        FinalizeShoppingIfNeeded();
                        BeginExit();
                        return;
                    }

                    if (!TryJoinCheckoutQueue())
                    {
                        EnsureOnNavMesh();
                        if (!TryRoamToNeighborWaypoint())
                        {
                            StartRoam();
                            if (!hasDestination)
                            {
                                DisableAndStop();
                            }
                        }
                    }
                    return;
                }

                if (currentWaypoint == null)
                {
                    currentWaypoint = graph.GetNearestWaypoint(transform.position);
                }

                bool forceWaypointBetweenShelves = RequiresWaypointBetweenShelves(lastShelfVisited, nextShelf);
                bool hasCommonApproach = HasAnyCommonApproachWaypoint(lastShelfVisited, nextShelf);
                bool canSkipWaypointBecauseSameApproach = hasCommonApproach && !forceWaypointBetweenShelves;

                if (!canSkipWaypointBecauseSameApproach && useApproachWaypointsAsExit && lastShelfVisited != null)
                {
                    MarketWaypoint exitGateWp = PickExitWaypointForShelf(lastShelfVisited);
                    MarketWaypoint exitStartWp = currentWaypoint ?? graph.GetNearestWaypoint(transform.position);
                    if (exitGateWp != null && exitStartWp != null)
                    {
                        MarketWaypoint entryWp = null;
                        if (useApproachWaypoints)
                        {
                            entryWp = PickApproachWaypointForShelf(nextShelf);
                        }
                        else if (useWaypointGraphBetweenShelves)
                        {
                            entryWp = graph.GetNearestWaypoint(nextShelf.WorldPosition);
                        }

                        pendingShelfAfterExit = nextShelf;
                        pendingEntryWaypointAfterExit = entryWp;
                        pendingGoDirectToShelfAfterExit = entryWp == null;

                        if (exitStartWp != exitGateWp)
                        {
                            bool planned = TryPlanPath(exitStartWp, exitGateWp);
                            if (!planned)
                            {
                                plannedWaypoints.Clear();
                                plannedWaypoints.Add(exitGateWp);
                                plannedWaypointIndex = 0;
                            }
                        }

                        state = State.ToStartWaypoint;
                        currentWaypoint = exitStartWp;
                        if (Vector3.Distance(transform.position, exitStartWp.WorldPosition) > arriveDistance)
                        {
                            if (!TrySetDestination(exitStartWp.WorldPosition))
                            {
                                pendingShelfAfterExit = null;
                                pendingEntryWaypointAfterExit = null;
                                pendingGoDirectToShelfAfterExit = false;
                                plannedWaypoints.Clear();
                                plannedWaypointIndex = 0;
                                continue;
                            }
                            return;
                        }

                        state = State.FollowWaypoints;
                        ContinuePlannedWaypoints();
                        return;
                    }
                }

                Vector3 shelfDesired = nextShelf.WorldPosition;
                bool shelfOk = TrySampleValidDestination(shelfDesired, out Vector3 shelfSampled);
                float shelfSnap = shelfOk ? Vector3.Distance(shelfDesired, shelfSampled) : float.PositiveInfinity;
                bool shelfReachableEnough = shelfOk && shelfSnap <= Mathf.Max(0f, maxShelfSnapDistance);

                if (canSkipWaypointBecauseSameApproach)
                {
                    lastShelfEntryWaypoint = null;
                    currentShelfTarget = nextShelf;
                    state = State.ToShelf;
                    if (!TrySetDestination(nextShelf.WorldPosition))
                    {
                        visitedShelfPoints.Add(nextShelf);
                        currentShelfTarget = null;
                        continue;
                    }
                    return;
                }

                if (!shelfReachableEnough && allowShelfVisitAtApproachWhenUnreachable)
                {
                    MarketWaypoint approachWaypoint = PickApproachWaypointForShelf(nextShelf);
                    if (approachWaypoint != null && currentWaypoint != null && currentWaypoint != approachWaypoint)
                    {
                        pendingShelfAfterApproach = nextShelf;
                        visitPendingShelfAtApproach = true;

                        if (TryPlanPath(currentWaypoint, approachWaypoint))
                        {
                            state = State.FollowWaypoints;
                            ContinuePlannedWaypoints();
                            return;
                        }

                        state = State.ToStartWaypoint;
                        currentWaypoint = approachWaypoint;
                        if (!TrySetDestination(approachWaypoint.WorldPosition))
                        {
                            pendingShelfAfterApproach = null;
                            visitPendingShelfAtApproach = false;
                            continue;
                        }
                        return;
                    }
                }

                MarketWaypoint travelWaypoint = null;
                if (useApproachWaypoints)
                {
                    travelWaypoint = PickApproachWaypointForShelf(nextShelf);
                }
                else if (useWaypointGraphBetweenShelves)
                {
                    travelWaypoint = graph.GetNearestWaypoint(nextShelf.WorldPosition);
                }

                if (useWaypointGraphBetweenShelves && travelWaypoint != null && currentWaypoint != null && currentWaypoint != travelWaypoint)
                {
                    pendingShelfAfterApproach = nextShelf;
                    visitPendingShelfAtApproach = false;
                    if (TryPlanPath(currentWaypoint, travelWaypoint))
                    {
                        state = State.FollowWaypoints;
                        ContinuePlannedWaypoints();
                        return;
                    }

                    pendingShelfAfterApproach = null;
                    visitPendingShelfAtApproach = false;
                }

                currentShelfTarget = nextShelf;
                state = State.ToShelf;
                lastShelfEntryWaypoint = null;
                if (!TrySetDestination(nextShelf.WorldPosition))
                {
                    visitedShelfPoints.Add(nextShelf);
                    currentShelfTarget = null;
                    continue;
                }
                return;
            }

            if (!TryRoamToNeighborWaypoint())
            {
                StartRoam();
            }
        }

        public void SetCheckoutSlot(MarketCheckoutQueue queue, int slotIndex)
        {
            if (queue == null) return;
            if (slotIndex < 0) return;

            checkoutQueue = queue;
            checkoutSlotIndex = slotIndex;
            checkoutSlotPosition = queue.GetSlotPosition(slotIndex);
            goToCheckoutSlotAfterPlannedWaypoints = false;

            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
            hasDestination = false;

            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap != null) cap.isTrigger = false;

            bool isAlreadyInQueueState = (state == State.ToCheckoutSlot || state == State.InCheckoutQueue);

            if (graph == null || isAlreadyInQueueState)
            {
                state = State.ToCheckoutSlot;
                TrySetDestination(checkoutSlotPosition);
                return;
            }

            MarketWaypoint fromWp = graph.GetNearestWaypoint(transform.position);
            MarketWaypoint approachWp = graph.GetNearestWaypoint(checkoutSlotPosition);

            if (fromWp != null && approachWp != null && fromWp != approachWp)
            {
                checkoutSlotPosition = queue.GetSlotPosition(slotIndex);
                goToCheckoutSlotAfterPlannedWaypoints = true;
                if (TryPlanPath(fromWp, approachWp))
                {
                    state = State.FollowWaypoints;
                    ContinuePlannedWaypoints();
                    return;
                }
                goToCheckoutSlotAfterPlannedWaypoints = false;
            }

            state = State.ToCheckoutSlot;
            TrySetDestination(checkoutSlotPosition);
        }

        private bool TryJoinCheckoutQueue()
        {
            MarketCheckoutQueue[] queues = FindObjectsByType<MarketCheckoutQueue>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (queues == null || queues.Length == 0) return false;

            MarketCheckoutQueue best = null;
            int bestCount = int.MaxValue;
            float bestSqr = float.PositiveInfinity;

            for (int i = 0; i < queues.Length; i++)
            {
                MarketCheckoutQueue q = queues[i];
                if (q == null) continue;
                if (!q.HasFreeSlot()) continue;

                int count = q.GetOccupiedCount();
                float sqr = (q.transform.position - transform.position).sqrMagnitude;
                if (count < bestCount || (count == bestCount && sqr < bestSqr))
                {
                    best = q;
                    bestCount = count;
                    bestSqr = sqr;
                }
            }

            if (best == null) return false;
            if (!best.TryReserveSlot(this, out int slotIndex)) return false;
            SetCheckoutSlot(best, slotIndex);
            return true;
        }

        private bool TryRoamToNeighborWaypoint()
        {
            if (graph == null) return false;
            if (currentWaypoint == null)
            {
                currentWaypoint = graph.GetNearestWaypoint(transform.position);
            }

            if (currentWaypoint == null) return false;

            var neighbors = currentWaypoint.Neighbors;
            if (neighbors == null || neighbors.Count == 0) return false;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                MarketWaypoint next = neighbors[Random.Range(0, neighbors.Count)];
                if (next == null) continue;
                if (next == currentWaypoint) continue;
                if (!TrySetDestination(next.WorldPosition)) continue;

                currentWaypoint = next;
                state = State.ToStartWaypoint;
                pendingShelfAfterApproach = null;
                return true;
            }

            return false;
        }

        private MarketWaypoint PickApproachWaypointForShelf(MarketShelfPoint shelf)
        {
            if (graph == null) return null;
            if (shelf == null) return null;

            var approachIds = shelf.ApproachWaypointIds;
            if (approachIds == null || approachIds.Count == 0) return null;

            MarketWaypoint bestWp = null;
            float bestSqr = float.PositiveInfinity;
            Vector3 refPos = shelf.WorldPosition;

            for (int i = 0; i < approachIds.Count; i++)
            {
                int id = approachIds[i];
                MarketWaypoint wp = graph.GetWaypoint(id);
                if (wp == null) continue;
                float sqr = (wp.WorldPosition - refPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestWp = wp;
                }
            }

            return bestWp;
        }

        private MarketWaypoint PickExitWaypointForShelf(MarketShelfPoint shelf)
        {
            if (graph == null) return null;
            if (shelf == null) return null;

            var approachIds = shelf.ApproachWaypointIds;
            if (approachIds == null || approachIds.Count == 0) return null;

            if (lastShelfEntryWaypoint != null)
            {
                int entryId = lastShelfEntryWaypoint.Id;
                for (int i = 0; i < approachIds.Count; i++)
                {
                    if (approachIds[i] == entryId) return lastShelfEntryWaypoint;
                }
            }

            MarketWaypoint bestWp = null;
            float bestSqr = float.PositiveInfinity;
            Vector3 refPos = transform.position;

            for (int i = 0; i < approachIds.Count; i++)
            {
                int id = approachIds[i];
                MarketWaypoint wp = graph.GetWaypoint(id);
                if (wp == null) continue;
                float sqr = (wp.WorldPosition - refPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestWp = wp;
                }
            }

            return bestWp;
        }

        private static bool RequiresWaypointBetweenShelves(MarketShelfPoint fromShelf, MarketShelfPoint toShelf)
        {
            if (fromShelf == null || toShelf == null) return false;
            var req = toShelf.RequireWaypointFromShelves;
            if (req == null || req.Count == 0) return false;
            for (int i = 0; i < req.Count; i++)
            {
                if (req[i] == fromShelf) return true;
            }
            return false;
        }

        private static bool HasAnyCommonApproachWaypoint(MarketShelfPoint a, MarketShelfPoint b)
        {
            if (a == null || b == null) return false;
            var aIds = a.ApproachWaypointIds;
            var bIds = b.ApproachWaypointIds;
            if (aIds == null || bIds == null) return false;
            if (aIds.Count == 0 || bIds.Count == 0) return false;

            IReadOnlyList<int> small = aIds.Count <= bIds.Count ? aIds : bIds;
            IReadOnlyList<int> large = aIds.Count <= bIds.Count ? bIds : aIds;

            for (int i = 0; i < small.Count; i++)
            {
                int id = small[i];
                for (int j = 0; j < large.Count; j++)
                {
                    if (large[j] == id) return true;
                }
            }

            return false;
        }

        private MarketShelfPoint DequeueNextUnvisitedShelf()
        {
            while (shelfQueue.Count > 0)
            {
                MarketShelfPoint s = shelfQueue.Dequeue();
                if (s == null) continue;
                if (visitedShelfPoints.Contains(s)) continue;
                return s;
            }

            return null;
        }

        private void BuildShelfQueueFromWishList()
        {
            shelfQueue.Clear();
            var unique = new HashSet<MarketShelfPoint>();

            for (int i = 0; i < wishList.Count; i++)
            {
                MarketShelfPoint shelf = wishList[i].Shelf;
                if (shelf == null) continue;
                if (!unique.Add(shelf)) continue;
                shelfQueue.Enqueue(shelf);
            }
        }

        private MarketWaypoint PickStartWaypoint()
        {
            if (graph == null) return null;
            if (startWaypointIds == null || startWaypointIds.Count == 0) return null;

            Vector3 refPos = entryPoint != null ? entryPoint.position : transform.position;
            MarketWaypoint refWaypoint = graph.GetNearestWaypoint(refPos);
            MarketWaypoint goalWaypoint = chooseStartWaypointByTargetPath ? GetPrimaryGoalWaypoint() : null;

            if (startWaypointIds.Count == 1)
            {
                int forcedId = startWaypointIds[0];
                if (forcedId > 0) return graph.GetWaypoint(forcedId);
                return null;
            }

            if (chooseStartWaypointByTargetPath && goalWaypoint != null && refWaypoint != null)
            {
                MarketWaypoint chosenByPath = null;
                float bestCost = float.PositiveInfinity;

                for (int i = 0; i < startWaypointIds.Count; i++)
                {
                    int id = startWaypointIds[i];
                    if (id <= 0) continue;
                    MarketWaypoint startWp = graph.GetWaypoint(id);
                    if (startWp == null) continue;

                    float costToStart = ComputeGraphPathCost(refWaypoint, startWp);
                    if (float.IsPositiveInfinity(costToStart)) continue;

                    float costToGoal = ComputeGraphPathCost(startWp, goalWaypoint);
                    if (float.IsPositiveInfinity(costToGoal)) continue;

                    float total = costToStart + costToGoal;
                    if (total < bestCost)
                    {
                        bestCost = total;
                        chosenByPath = startWp;
                    }
                }

                if (chosenByPath != null) return chosenByPath;
            }

            MarketWaypoint chosen = null;
            float bestSqr = float.PositiveInfinity;

            for (int i = 0; i < startWaypointIds.Count; i++)
            {
                int id = startWaypointIds[i];
                if (id <= 0) continue;
                MarketWaypoint wp = graph.GetWaypoint(id);
                if (wp == null) continue;
                float sqr = (wp.WorldPosition - refPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    chosen = wp;
                }
            }

            return chosen;
        }

        private MarketWaypoint GetPrimaryGoalWaypoint()
        {
            if (graph == null) return null;
            if (wishList == null || wishList.Count == 0) return null;

            MarketShelfPoint shelf = null;
            for (int i = 0; i < wishList.Count; i++)
            {
                if (wishList[i].Shelf == null) continue;
                shelf = wishList[i].Shelf;
                break;
            }

            if (shelf == null) return null;

            var approachIds = shelf.ApproachWaypointIds;
            if (approachIds != null && approachIds.Count > 0)
            {
                for (int i = 0; i < approachIds.Count; i++)
                {
                    int id = approachIds[i];
                    if (id <= 0) continue;
                    MarketWaypoint wp = graph.GetWaypoint(id);
                    if (wp != null) return wp;
                }
            }

            return graph.GetNearestWaypoint(shelf.WorldPosition);
        }

        private float ComputeGraphPathCost(MarketWaypoint from, MarketWaypoint to)
        {
            if (from == null || to == null) return float.PositiveInfinity;
            if (from == to) return 0f;

            var dist = new Dictionary<MarketWaypoint, float>();
            var visited = new HashSet<MarketWaypoint>();

            if (graph != null)
            {
                foreach (MarketWaypoint wp in graph.Waypoints)
                {
                    if (wp == null) continue;
                    dist[wp] = float.PositiveInfinity;
                }
            }

            dist[from] = 0f;

            while (true)
            {
                MarketWaypoint current = null;
                float best = float.PositiveInfinity;

                foreach (KeyValuePair<MarketWaypoint, float> kvp in dist)
                {
                    if (visited.Contains(kvp.Key)) continue;
                    if (kvp.Value < best)
                    {
                        best = kvp.Value;
                        current = kvp.Key;
                    }
                }

                if (current == null) break;
                if (current == to) return best;

                visited.Add(current);

                var neighbors = current.Neighbors;
                if (neighbors == null) continue;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    MarketWaypoint n = neighbors[i];
                    if (n == null) continue;
                    if (!dist.ContainsKey(n)) dist[n] = float.PositiveInfinity;
                    if (visited.Contains(n)) continue;

                    float alt = best + Vector3.Distance(current.WorldPosition, n.WorldPosition);
                    if (alt < dist[n]) dist[n] = alt;
                }
            }

            return float.PositiveInfinity;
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

        private void HandlePathFailed()
        {
            hasDestination = false;
            if (agent != null && agent.enabled) agent.ResetPath();

            if (state == State.ToEntry)
            {
                Debug.LogWarning($"[MarketCustomerAgent] Path to entry point failed for {name}. Forcing DecideAfterEntry to start shopping anyway.");
                state = State.Decide;
                DecideAfterEntry();
                return;
            }

            if (state == State.ToShelf && currentShelfTarget != null)
            {
                visitedShelfPoints.Add(currentShelfTarget);
                currentShelfTarget = null;
            }

            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;
            pendingShelfAfterApproach = null;
            pendingShelfAfterExit = null;
            pendingEntryWaypointAfterExit = null;
            pendingGoDirectToShelfAfterExit = false;
            goToCheckoutSlotAfterPlannedWaypoints = false;

            if (graph == null)
            {
                StartRoam();
                return;
            }

            currentWaypoint = graph.GetNearestWaypoint(transform.position);
            MoveToNextShelfOrIdle();
        }

        private void StartRoam()
        {
            state = State.Roam;
            hasDestination = false;
            pendingShelfAfterApproach = null;
            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;

            if (useNavMesh)
            {
                if (agent == null) return;
                if (!agent.enabled) return;
                if (!agent.isOnNavMesh) return;
            }

            if (graph != null)
            {
                if (currentWaypoint == null)
                {
                    currentWaypoint = graph.GetNearestWaypoint(transform.position);
                }

                if (currentWaypoint != null)
                {
                    var neighbors = currentWaypoint.Neighbors;
                    if (neighbors != null && neighbors.Count > 0)
                    {
                        for (int attempt = 0; attempt < 8; attempt++)
                        {
                            MarketWaypoint next = neighbors[Random.Range(0, neighbors.Count)];
                            if (next == null) continue;
                            if (!TrySetDestination(next.WorldPosition)) continue;
                            currentWaypoint = next;
                            return;
                        }
                    }
                }
            }

            if (useNavMesh)
            {
                if (TryGetRandomNavMeshPoint(transform.position, roamRadius, out Vector3 p))
                {
                    TrySetDestination(p);
                }
                return;
            }

            Vector3 center = transform.position;
            float r = Mathf.Max(0.1f, roamRadius);
            Vector2 circle = Random.insideUnitCircle * r;
            Vector3 target = center + new Vector3(circle.x, 0f, circle.y);
            TrySetDestination(target);
        }

        private void RefreshDebugWishList()
        {
            if (debugWishList == null) debugWishList = new List<string>();
            debugWishList.Clear();

            for (int i = 0; i < wishList.Count; i++)
            {
                ProductRequest r = wishList[i];
                string shelfName = r.Shelf != null ? r.Shelf.name : "None";
                debugWishList.Add($"{i + 1}. {r.Category.ToDisplayName()} / {r.ProductName} @ {shelfName}");
            }
        }

        private void RefreshDebugInventory()
        {
            if (debugInventory == null) debugInventory = new List<string>();
            debugInventory.Clear();

            for (int i = 0; i < inventory.Count; i++)
            {
                PurchasedEntry e = inventory[i];
                ProductRequest r = e.Request;
                string shelfName = r.Shelf != null ? r.Shelf.name : "None";
                debugInventory.Add($"{i + 1}. {r.Category.ToDisplayName()} / {r.ProductName} @ {shelfName} | {e.UnitPrice:0.##} | {e.FinalChance * 100f:0}%");
            }
        }

        private void RefreshDebugOutOfStock()
        {
            RefreshDebugNotPurchased();
        }

        private void RefreshDebugNotPurchased()
        {
            if (debugNotPurchased == null) debugNotPurchased = new List<string>();
            debugNotPurchased.Clear();

            for (int i = 0; i < notPurchased.Count; i++)
            {
                NotPurchasedEntry e = notPurchased[i];
                ProductRequest r = e.Request;
                string shelfName = r.Shelf != null ? r.Shelf.name : "None";
                string reason = e.Reason == NotPurchasedReason.OutOfStock
                    ? "Stokta yoktu"
                    : (e.Reason == NotPurchasedReason.Forfeited ? "Satıştan vazgeçildi" : "Çok pahalı buldu");
                debugNotPurchased.Add($"{i + 1}. {r.Category.ToDisplayName()} / {r.ProductName} @ {shelfName} | {reason}");
            }
        }

        private void TransferWishListToInventory(MarketShelfPoint shelf)
        {
            if (shelf == null) return;

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            float repMultiplier = rep != null ? rep.GetChanceMultiplier(gang) : 1f;

            bool movedAny = false;
            bool oosAny = false;
            bool notPurchasedAny = false;
            for (int i = wishList.Count - 1; i >= 0; i--)
            {
                ProductRequest r = wishList[i];
                if (r.Shelf != shelf) continue;

                int idx = r.ProductIndex;
                var products = shelf.Products;
                if (products != null && products.Count > 0)
                {
                    if (idx < 0 || idx >= products.Count)
                    {
                        idx = 0;
                    }

                    MarketShelfPoint.ProductEntry entry = products[idx];
                    if (entry != null)
                    {
                        if (entry.Amount > 0)
                        {
                            float priceChance = MarketPurchaseChance.Calculate(entry.BaseChance, entry.SuggestedPrice, entry.CurrentPrice);
                            float finalChance = Mathf.Clamp01(priceChance * repMultiplier);
                            if (isRobber || Random.value <= finalChance)
                            {
                                entry.Amount = Mathf.Max(0, entry.Amount - 1);
                                inventory.Add(new PurchasedEntry(r, entry.CurrentPrice, priceChance, isRobber ? 1f : finalChance, repMultiplier));
                                wishList.RemoveAt(i);
                                movedAny = true;
                            }
                            else
                            {
                                notPurchased.Add(new NotPurchasedEntry(r, NotPurchasedReason.TooExpensive));
                                wishList.RemoveAt(i);
                                notPurchasedAny = true;
                            }
                        }
                        else
                        {
                            notPurchased.Add(new NotPurchasedEntry(r, NotPurchasedReason.OutOfStock));
                            wishList.RemoveAt(i);
                            oosAny = true;
                            notPurchasedAny = true;
                        }
                        continue;
                    }
                }

                notPurchased.Add(new NotPurchasedEntry(r, NotPurchasedReason.OutOfStock));
                wishList.RemoveAt(i);
                oosAny = true;
                notPurchasedAny = true;
            }

            if (!movedAny && !oosAny && !notPurchasedAny) return;
            debugWishListCount = wishList.Count;
            debugInventoryCount = inventory.Count;
            debugNotPurchasedCount = notPurchased.Count;
            RefreshDebugWishList();
            RefreshDebugInventory();
            RefreshDebugNotPurchased();
        }

        private string BuildDebugTarget()
        {
            if (!hasDestination) return "None";
            return $"{currentDestination.x:0.0}, {currentDestination.y:0.0}, {currentDestination.z:0.0}";
        }

        private void FinalizeShoppingIfNeeded()
        {
            if (shoppingFinalized) return;
            shoppingFinalized = true;

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();

            if (rep == null) return;

            int soldCount = 0;
            int giftedCount = 0;
            for (int i = 0; i < inventory.Count; i++)
            {
                if (inventory[i].UnitPrice > 0.0001f) soldCount++;
                else giftedCount++;
            }

            int notSoldCount = notPurchased.Count - forfeitedCount;
            if (notSoldCount < 0) notSoldCount = 0;

            int buyerDelta = (soldCount * 2) + (notSoldCount * -1) + (giftedCount * 3) + (forfeitedCount * -3);
            rep.AddScore(gang, buyerDelta);
        }
    }
}
