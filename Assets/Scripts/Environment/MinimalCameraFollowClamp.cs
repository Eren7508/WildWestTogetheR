using UnityEngine;
using UnityEngine.SceneManagement;

namespace Market
{
    public sealed class MinimalCameraFollowClamp : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private bool autoFindLocalPlayer = true;
        [SerializeField] private bool followX = true;
        [SerializeField] private bool followY = true;
        [SerializeField] private bool followZ = true;
        [SerializeField] private bool keepInitialOffset = true;
        [SerializeField] private bool autoSetClampCenterOnStart = true;

        [Header("Soft Follow")]
        [SerializeField] private float followSpeed = 8.0f;
        [SerializeField] private float maxOffsetDistance = 2.5f;

        [Header("Clamp")]
        [SerializeField] private Vector3 clampCenter;
        [SerializeField] private Vector3 clampHalfExtents = new(6f, 6f, 6f);
        [SerializeField] private bool showClampGizmo = true;
        [SerializeField] private Color gizmoColor = new(0.35f, 1f, 0.8f, 0.55f);

        private Vector3 offset;
        private bool hasOffset;
        private Transform lastTarget;

        public void SetTarget(Transform newTarget, bool disableAutoFind = true, bool resetOffsetCache = true)
        {
            target = newTarget;
            if (disableAutoFind) autoFindLocalPlayer = false;
            if (resetOffsetCache)
            {
                hasOffset = false;
                lastTarget = null;
            }
        }

        private void Awake()
        {
            TryResolveTarget(forcePreferOwner: true);
            CacheOffset();
            if (autoSetClampCenterOnStart)
            {
                clampCenter = transform.position;
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void LateUpdate()
        {
            TryResolveTarget(forcePreferOwner: true);
            if (target == null) return;
            CacheOffset();

            Vector3 pos = transform.position;
            Vector3 targetPos = target.position;

            Vector3 desired = pos;
            Vector3 desiredTarget = keepInitialOffset && hasOffset ? targetPos + offset : targetPos;
            if (followX) desired.x = desiredTarget.x;
            if (followY) desired.y = desiredTarget.y;
            if (followZ) desired.z = desiredTarget.z;

            float s = Mathf.Max(0f, followSpeed);
            Vector3 moved = s > 0f ? Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-s * Time.deltaTime)) : desired;

            float max = Mathf.Max(0f, maxOffsetDistance);
            Vector3 finalDelta = desired - moved;
            if (max > 0f && finalDelta.sqrMagnitude > max * max)
            {
                // Pull the camera closer so it never lags behind the desired target position by more than maxOffsetDistance.
                // This also handles sudden teleports by snapping the camera instantly within range.
                moved = desired - finalDelta.normalized * max;
            }

            Vector3 c = clampCenter;
            Vector3 e = new(
                Mathf.Max(0f, clampHalfExtents.x),
                Mathf.Max(0f, clampHalfExtents.y),
                Mathf.Max(0f, clampHalfExtents.z)
            );

            // Only apply camera clamping if the target is within the clamp bounds.
            // This prevents the camera from getting stuck at start or during teleports if the player is spawned outside.
            bool targetInsideClamp = 
                targetPos.x >= c.x - e.x && targetPos.x <= c.x + e.x &&
                targetPos.y >= c.y - e.y && targetPos.y <= c.y + e.y &&
                targetPos.z >= c.z - e.z && targetPos.z <= c.z + e.z;

            if (targetInsideClamp)
            {
                moved.x = Mathf.Clamp(moved.x, c.x - e.x, c.x + e.x);
                moved.y = Mathf.Clamp(moved.y, c.y - e.y, c.y + e.y);
                moved.z = Mathf.Clamp(moved.z, c.z - e.z, c.z + e.z);
            }

            transform.position = moved;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (autoSetClampCenterOnStart)
            {
                clampCenter = transform.position;
            }
            hasOffset = false;
            lastTarget = null;
            if (autoFindLocalPlayer)
            {
                target = null;
            }
        }

        private void CacheOffset()
        {
            if (!keepInitialOffset) return;
            if (target == null) return;

            if (target != lastTarget)
            {
                hasOffset = false;
                lastTarget = target;
            }

            if (!hasOffset)
            {
                Vector3 referencePlayerPos = target.position;
                var spawner = Market.Networking.NetworkPlayerSpawnManager.FindGameSpawnManager();
                if (spawner == null)
                {
                    spawner = Market.Networking.NetworkPlayerSpawnManager.FindForActiveScene();
                }

                if (spawner != null && spawner.TryGetSpawnForClient(0UL, out Vector3 spawnPos, out _))
                {
                    referencePlayerPos = spawnPos;
                }

                offset = transform.position - referencePlayerPos;
                hasOffset = true;
            }
        }

        private void TryResolveTarget(bool forcePreferOwner)
        {
            if (!autoFindLocalPlayer) return;

            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude);
            if (players == null || players.Length == 0) return;

            Market.Networking.NetworkPlayerController owner = null;
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (p.IsOwner)
                {
                    owner = p;
                    break;
                }
            }

            if (owner != null)
            {
                target = owner.transform;
                return;
            }

            if (forcePreferOwner)
            {
                return;
            }

            if (target == null)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (players[i] != null)
                    {
                        target = players[i].transform;
                        return;
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!showClampGizmo) return;
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireCube(clampCenter, clampHalfExtents * 2f);
        }
    }
}
