using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Market
{
    public partial class MarketCustomerAgent
    {
        private void ApplyDirectMovement()
        {
            if (useNavMesh) return;
            if (!hasDestination) return;
            if (state == State.PauseAtShelf) return;
            if (directMoveSpeed <= 0f) return;

            Vector3 pos = transform.position;
            Vector3 dest = currentDestination;
            float step = directMoveSpeed * Time.deltaTime;
            Vector3 next = Vector3.MoveTowards(pos, dest, step);
            transform.position = next;

            Vector3 dir = dest - next;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                float maxStep = Mathf.Max(0f, directTurnSpeed) * Time.deltaTime;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, maxStep);
            }
        }

        private bool HasArrived()
        {
            if (!hasDestination) return false;
            
            float distance = Vector3.Distance(transform.position, currentDestination);
            if (distance <= arriveDistance) return true;
            
            if (!useNavMesh) return false;
            if (agent == null || !agent.enabled) return false;
            if (agent.pathPending) return false;
            if (agent.pathStatus == NavMeshPathStatus.PathInvalid) return false;

            if (agent.isOnNavMesh && agent.velocity.sqrMagnitude < 0.01f)
            {
                if (!agent.hasPath || agent.remainingDistance <= arriveDistance)
                {
                    // Allow arrival if we are reasonably close to the target (handles off-mesh targets)
                    if (distance <= 2.0f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasPathFailed()
        {
            if (state == State.PauseAtShelf) return false;
            if (!hasDestination) return false;
            if (!useNavMesh) return false;
            if (agent == null || !agent.enabled) return false;
            if (Time.time - destinationSetTime < 0.35f) return false;

            float distance = Vector3.Distance(transform.position, currentDestination);
            if (distance <= arriveDistance) return false;
            if (agent.isOnNavMesh && agent.velocity.sqrMagnitude < 0.01f && distance <= 2.0f) return false;

            if (agent.pathPending) return false;

            if (agent.pathStatus == NavMeshPathStatus.PathInvalid) return true;
            if (!agent.hasPath) return true;

            return false;
        }

        private void TrackStuck()
        {
            if (state == State.PauseAtShelf) return;
            if (!useNavMesh) return;
            if (agent == null || !agent.enabled) return;
            Vector3 pos = transform.position;
            if ((pos - lastPosition).sqrMagnitude > 0.0025f)
            {
                lastPosition = pos;
                lastMovedTime = Time.time;
                return;
            }

            if (!hasDestination) return;
            if (Vector3.Distance(transform.position, currentDestination) <= arriveDistance) return;
            if (Time.time - destinationSetTime < 0.5f) return;
            if (Time.time - lastMovedTime < stuckSeconds) return;

            HandlePathFailed();
        }

        private bool TrySetDestination(Vector3 destination)
        {
            if (!useNavMesh)
            {
                currentDestination = destination;
                hasDestination = true;
                destinationSetTime = Time.time;
                return true;
            }

            if (agent == null)
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySetDestination failed: NavMeshAgent component is null on {name}.");
                return false;
            }
            if (!agent.enabled)
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySetDestination failed: NavMeshAgent is disabled on {name}.");
                return false;
            }
            if (!agent.isOnNavMesh)
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySetDestination failed: NavMeshAgent is NOT on NavMesh on {name}. Position: {transform.position}");
                return false;
            }
            agent.isStopped = false;
            agent.updateRotation = true;

            if (TrySampleValidDestination(destination, out Vector3 validDestination))
            {
                destination = validDestination;
            }
            else
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySetDestination failed: TrySampleValidDestination returned false for destination {destination} on {name}.");
                return false;
            }

            currentDestination = destination;
            hasDestination = true;
            destinationSetTime = Time.time;
            bool set = agent.SetDestination(destination);
            if (!set)
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySetDestination failed: agent.SetDestination({destination}) returned false on {name}.");
                hasDestination = false;
                agent.ResetPath();
                return false;
            }

            return true;
        }

        private bool TrySampleValidDestination(Vector3 desired, out Vector3 valid)
        {
            valid = desired;
            if (!useNavMesh) return true;
            if (agent == null || !agent.enabled) return false;

            if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
            {
                if (NavMesh.SamplePosition(desired, out hit, pathCheckSampleDistance, NavMesh.AllAreas))
                {
                    valid = hit.position;
                }
                else
                {
                    if (graph != null)
                    {
                        MarketWaypoint nearest = graph.GetNearestWaypoint(desired);
                        if (nearest != null && NavMesh.SamplePosition(nearest.WorldPosition, out hit, pathCheckSampleDistance, NavMesh.AllAreas))
                        {
                            valid = hit.position;
                        }
                        else
                        {
                            Debug.LogWarning($"[MarketCustomerAgent] TrySampleValidDestination failed: Could not sample NavMesh position near {desired} on {name}.");
                            return false;
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[MarketCustomerAgent] TrySampleValidDestination failed: Could not sample NavMesh position near {desired} and graph is null on {name}.");
                        return false;
                    }
                }
            }
            else
            {
                valid = hit.position;
            }

            var path = new NavMeshPath();
            if (!agent.CalculatePath(valid, path))
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySampleValidDestination: CalculatePath to {valid} returned false on {name}.");
                return false;
            }
            if (path.status == NavMeshPathStatus.PathInvalid)
            {
                Debug.LogWarning($"[MarketCustomerAgent] TrySampleValidDestination: path.status is PathInvalid to {valid} on {name}.");
                return false;
            }
            if (path.status == NavMeshPathStatus.PathPartial)
            {
                float endDist = Vector3.Distance(path.corners[path.corners.Length - 1], valid);
                Debug.LogWarning($"[MarketCustomerAgent] TrySampleValidDestination: path.status is PathPartial to {valid} on {name}. Path ends {endDist:F2}m away from the target. This indicates a disconnected NavMesh island (door gap)!");
                if (endDist > 1.5f)
                {
                    Debug.LogWarning($"[MarketCustomerAgent] Rejecting PathPartial because the distance to actual target is too large ({endDist:F2}m).");
                    return false;
                }
            }
            return true;
        }

        private bool TryGetRandomNavMeshPoint(Vector3 center, float radius, out Vector3 result)
        {
            result = center;
            if (radius <= 0f) return false;

            for (int i = 0; i < 12; i++)
            {
                Vector3 random = center + Random.insideUnitSphere * radius;
                if (NavMesh.SamplePosition(random, out NavMeshHit hit, navMeshSampleDistance, NavMesh.AllAreas))
                {
                    result = hit.position;
                    return true;
                }
            }

            return false;
        }

        private void EnsureOnNavMesh()
        {
            if (!useNavMesh) return;
            if (agent == null) return;
            if (!agent.enabled) return;
            if (agent.isOnNavMesh) return;

            Debug.LogWarning($"[MarketCustomerAgent] {name} is NOT on NavMesh. Attempting to warp using sample distance {pathCheckSampleDistance} from position {transform.position}...");
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, pathCheckSampleDistance, NavMesh.AllAreas))
            {
                Debug.Log($"[MarketCustomerAgent] Warp succeeded to {hit.position}.");
                agent.Warp(hit.position);
            }
            else
            {
                Debug.LogError($"[MarketCustomerAgent] Warp failed. {name} is outside the baked NavMesh boundary at position {transform.position}.");
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null) return;
            if (isPingPongingAnimation || isPlayingOnceAnimation) return;

            float currentSpeed = 0f;
            if (useNavMesh && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                currentSpeed = agent.velocity.magnitude;
            }
            else
            {
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                currentSpeed = (transform.position - lastAnimPos).magnitude / dt;
            }
            lastAnimPos = transform.position;

            if (isInCombat)
            {
                bool isWalking = currentSpeed > 0.1f;
                UpdateCombatAnimations(isWalking, combatIsAiming, combatIsCovered, combatIsShootingFromCover);
            }
            else
            {
                animator.SetFloat(speedParamHash, currentSpeed);
            }
        }

        public void UpdateCombatAnimations(bool isWalking, bool isAiming, bool isCovered, bool isShootingFromCover)
        {
            if (animator == null) return;

            string targetAnimState = "";
            bool twoHanded = HasTwoHandedWeapon;

            if (isCovered)
            {
                if (isShootingFromCover)
                {
                    targetAnimState = twoHanded ? twoHandedCoverShootAnim : oneHandedCoverShootAnim;
                }
                else
                {
                    targetAnimState = twoHanded ? twoHandedCoverAnim : oneHandedCoverAnim;
                }
            }
            else if (isWalking)
            {
                if (isAiming)
                {
                    targetAnimState = twoHanded ? twoHandedAimWalkAnim : oneHandedAimWalkAnim;
                }
                else
                {
                    targetAnimState = twoHanded ? twoHandedNormalWalkAnim : oneHandedNormalWalkAnim;
                }
            }
            else
            {
                if (isAiming)
                {
                    targetAnimState = twoHanded ? twoHandedAimWalkAnim : oneHandedAimWalkAnim;
                }
                else
                {
                    targetAnimState = twoHanded ? twoHandedNormalWalkAnim : oneHandedNormalWalkAnim;
                }
            }

            if (!string.IsNullOrEmpty(targetAnimState))
            {
                string resolved = ResolveStateName(new List<string> { targetAnimState });
                if (!string.IsNullOrEmpty(resolved))
                {
                    if (!animator.GetCurrentAnimatorStateInfo(0).IsName(resolved) && !animator.IsInTransition(0))
                    {
                        animator.CrossFade(resolved, 0.2f);
                    }
                }
            }
        }

        private void UpdateFootsteps()
        {
            if (footstepSource == null) return;
            if (footstepClips == null || footstepClips.Count == 0) return;

            float dt = Time.deltaTime;
            if (dt <= 0.0001f)
            {
                lastFootstepPos = transform.position;
                return;
            }

            Vector3 pos = transform.position;
            float speed = Vector3.Distance(pos, lastFootstepPos) / dt;
            lastFootstepPos = pos;

            if (speed < footstepMoveSpeedThreshold) return;
            if (Time.time < nextFootstepTime) return;

            int maxPerSec = Mathf.Max(0, maxFootstepsPerSecondGlobal);
            if (maxPerSec == 0)
            {
                float a0 = Mathf.Max(0.01f, footstepIntervalSeconds.x);
                float b0 = Mathf.Max(a0, footstepIntervalSeconds.y);
                nextFootstepTime = Time.time + Random.Range(a0, b0);
                return;
            }

            float now = Time.time;
            while (globalFootstepTimes.Count > 0 && now - globalFootstepTimes.Peek() > 1f)
            {
                globalFootstepTimes.Dequeue();
            }
            if (globalFootstepTimes.Count >= maxPerSec)
            {
                float a1 = Mathf.Max(0.01f, footstepIntervalSeconds.x);
                float b1 = Mathf.Max(a1, footstepIntervalSeconds.y);
                nextFootstepTime = Time.time + Random.Range(a1, b1);
                return;
            }

            AudioClip clip = footstepClips[Random.Range(0, footstepClips.Count)];
            if (clip != null)
            {
                float vol = Mathf.Clamp01(footstepBaseVolume);
                Transform listener = GetListenerTransform();
                if (useFootstepDistanceFade && listener != null)
                {
                    float d = Vector3.Distance(listener.position, transform.position);
                    float minD = Mathf.Max(0f, footstepFadeMinDistance);
                    float maxD = Mathf.Max(minD + 0.01f, footstepFadeMaxDistance);
                    float fade = 1f - Mathf.InverseLerp(minD, maxD, d);
                    vol *= fade;
                }

                if (vol > 0.001f)
                {
                    globalFootstepTimes.Enqueue(now);
                    footstepSource.PlayOneShot(clip, vol);
                }
            }

            float a = Mathf.Max(0.01f, footstepIntervalSeconds.x);
            float b = Mathf.Max(a, footstepIntervalSeconds.y);
            nextFootstepTime = Time.time + Random.Range(a, b);
        }

        private static Transform GetListenerTransform()
        {
            if (cachedListenerTransform != null) return cachedListenerTransform;

            AudioListener l = FindObjectOfType<AudioListener>();
            if (l != null)
            {
                cachedListenerTransform = l.transform;
                return cachedListenerTransform;
            }

            if (Camera.main != null)
            {
                cachedListenerTransform = Camera.main.transform;
            }

            return cachedListenerTransform;
        }
    }
}
