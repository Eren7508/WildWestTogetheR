using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Market
{
    [System.Serializable]
    public class AisleInfo
    {
        public string name;
        public Transform centerWaypoint;
        public List<AisleEntryNode> entryWaypoints = new();
    }

    [System.Serializable]
    public class MarketCoverPoint
    {
        public string name;
        public Transform coverTransform;
        public List<Transform> entryWaypoints = new();
    }

    [System.Serializable]
    public class MarketCombatZone
    {
        public string zoneName;
        public Collider zoneCollider;
        public List<MarketCoverPoint> coverPoints = new();
    }

    public partial class MarketGangInvasionManager : MonoBehaviour
    {
        public static MarketGangInvasionManager Instance { get; private set; }

        private enum InvasionState
        {
            None,
            MarchingToLineup,
            LeaderStepForward,
            Countdown,
            MovingToRing,
            BeatingPlayer,
            ExitingStore,
            Completed,
            CombatAttack
        }

        private enum WarningState
        {
            None,
            WalkingToBystander,
            Speaking,
            Returning
        }

        [Header("Invasion Setup")]
        [SerializeField] private MarketCustomerAgent customerPrefab;
        [SerializeField] private Vector3 bubbleOffset = new Vector3(0f, 2.8f, 0f);
        [SerializeField] private List<Transform> mainStoreWaypoints = new();
        [SerializeField] private List<Transform> room1Waypoints = new();
        [SerializeField] private List<Transform> room2Waypoints = new();
        [SerializeField] private Transform room1DoorWaypoint;
        [SerializeField] private Transform room2DoorWaypoint;

        [Header("Custom Invasion Waypoints")]
        [SerializeField] private Transform marketEntryPoint;
        [SerializeField] private Transform marketSpawnPoint;
        [SerializeField] private List<Transform> lineupWaypoints = new();
        [SerializeField] private Transform leaderStepForwardWaypoint;
        [SerializeField] private Transform hostageDropWaypoint;
        [SerializeField] private List<Transform> ringWaypoints = new();

        [Header("Aisle Settings")]
        [SerializeField] private AisleInfo reyon1;
        [SerializeField] private AisleInfo reyon2;
        [SerializeField] private AisleInfo reyon3;
        [SerializeField] private AisleInfo reyon3Ust;

        [Header("Room Door Access Entries")]
        [SerializeField] private List<Transform> room1DoorAccessEntries = new();
        [SerializeField] private List<Transform> room2DoorAccessEntries = new();

        private int offendingPlayerZone = 0;
        private int bystanderPlayerZone = 0;

        private Transform offendingPlayerClosestWp = null;
        private Transform bystanderPlayerClosestWp = null;

        private float chaseSpeedTimer = 0f;
        private float currentSpeedMultiplier = 1.0f;

        public Transform MarketEntryPoint => marketEntryPoint;
        public Transform MarketSpawnPoint => marketSpawnPoint;

        public bool IsInvasionActiveOrScheduled
        {
            get
            {
                if (state != InvasionState.None && state != InvasionState.Completed)
                    return true;

                var agents = FindObjectsByType<MarketCustomerAgent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var agent in agents)
                {
                    if (agent != null && (agent.IsWalkingToSpawnForInvasion || agent.IsWaitingAtSpawnForInvasion))
                        return true;
                }
                return false;
            }
        }

        [Header("Combat Setup")]
        [SerializeField] private GameObject bulletPrefab;
        [SerializeField] private List<GameObject> oneHandedWeaponPrefabs = new();
        [SerializeField] private List<GameObject> twoHandedWeaponPrefabs = new();
        [SerializeField] private List<MarketCombatZone> combatZones = new();

        private enum EnemyCombatState
        {
            MovingToEntryWaypoint,
            MovingToCoverPoint,
            InCoverIdle,
            InCoverShooting,
            DirectChasing,
            DirectShooting
        }

        private sealed class InvaderCombatAI
        {
            public MarketCustomerAgent agent;
            public string role; // "Cover", "Direct", "Mixed"
            public EnemyCombatState state;
            public MarketCoverPoint currentCover;
            public int currentEntryIndex = 0;
            public float stateTimer = 0f;
            public float shootCooldownTimer = 0f;
            public Vector3 lastTargetPos;
        }

        private readonly List<InvaderCombatAI> combatAIs = new();

        [Header("Gizmo Settings")]
        [SerializeField] private bool showLineupGizmos = true;
        [SerializeField] private bool showStoreWaypointsGizmos = true;

        private InvasionState state = InvasionState.None;
        private List<MarketCustomerAgent> invaders = new();
        private List<int> invaderProgress = new(); // 0: walking to entry, 1: walking to lineup, 2: arrived at lineup
        private List<Vector3> invaderTargets = new(); // Track last sent target position for each invader to prevent replanning every frame
        private MarketCustomerAgent leaderAgent;
        private MarketCustomerAgent grabberAgent;
        private MarketCustomerAgent warningAgent;

        private Market.Networking.NetworkPlayerController offendingPlayer;
        private Market.Networking.NetworkPlayerController bystanderPlayer;

        private Vector3[] lineupPositions;
        private Vector3 leaderStepForwardPosition;
        private Vector3 hostageDropPoint;
        private Vector3[] ringPositions;

        private float countdownTimer = 0f;
        private bool isCarryingPlayer = false;

        // Pre-grab hit phase variables
        private bool offendingPlayerInPreGrab = false;
        private float offendingPlayerPreGrabTimer = 0f;
        private MarketCustomerAgent offendingPlayerPreGrabChaser = null;

        private bool bystanderPlayerInPreGrab = false;
        private float bystanderPlayerPreGrabTimer = 0f;
        private MarketCustomerAgent bystanderPlayerPreGrabChaser = null;
        private bool offendingPlayerHitTriggered = false;
        private bool bystanderPlayerHitTriggered = false;

        private bool offendingPlayerLaunchActive = false;
        private Vector3 offendingPlayerLaunchVelocity;
        private float offendingPlayerLaunchTimer = 0f;
        private float offendingPlayerOriginalY = 0f;

        private bool bystanderPlayerLaunchActive = false;
        private Vector3 bystanderPlayerLaunchVelocity;
        private float bystanderPlayerLaunchTimer = 0f;
        private float bystanderPlayerOriginalY = 0f;

        private WarningState warningState = WarningState.None;
        private float warningTimer = 0f;
        private Canvas warningCanvas;
        private Canvas leaderCanvas;

        private Transform entryPoint;
        private bool spawningFinished = false;
        private int[] invaderRingIndices;
        private bool grabberDashing = false;
        private bool isReturningToEmpty = false;
        private float grabberDashTimer = 0f;
        private float grabberReplanTimer = 0f;

        // Bystander dialogue variables
        private bool bystanderAccepted = false;
        private bool bystanderRejected = false;
        private bool isBystanderDialogueActive = false;
        private Canvas bystanderOptionCanvas = null;
        private TextMeshProUGUI bystanderOptionText = null;
        private bool inBystanderParting = false;
        private float bystanderPartingTimer = 0f;

        // Warning agent chase variables (when bystander rejects)
        private bool isCarryingBystander = false;
        private MarketCustomerAgent bystanderCarrier = null;
        private bool warningDashing = false;
        private bool warningReturningToEmpty = false;
        private float warningDashTimer = 0f;
        private float warningReplanTimer = 0f;

        // Backup helper chase variables (after 20s timeout)
        private float grabBackupTimer = 20.0f;
        private bool backupChasing = false;
        private MarketCustomerAgent backupAgent = null;
        private bool backupDashing = false;
        private bool backupReturningToEmpty = false;
        private float backupDashTimer = 0f;
        private float backupReplanTimer = 0f;

        private MarketCustomerAgent playerCarrier = null;
        private bool hasOffendingPlayerBeenGrabbed = false;
        private bool hasBystanderPlayerBeenGrabbed = false;
        private bool ringMovementTriggered = false;
        private float phase2ReplanTimer = 0f;
        private Dictionary<Transform, Vector3> originalLocalPositions = new();
        private Dictionary<Transform, Quaternion> originalLocalRotations = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private Vector3 GetLineupPosition(int index)
        {
            if (lineupWaypoints != null && index < lineupWaypoints.Count && lineupWaypoints[index] != null)
            {
                return lineupWaypoints[index].position;
            }
            if (lineupPositions != null && index < lineupPositions.Length)
            {
                return lineupPositions[index];
            }
            return transform.position;
        }

        private Vector3 GetLeaderStepForwardPosition()
        {
            if (leaderStepForwardWaypoint != null)
            {
                return leaderStepForwardWaypoint.position;
            }
            return leaderStepForwardPosition;
        }

        private Vector3 GetHostageDropPoint()
        {
            if (hostageDropWaypoint != null)
            {
                return hostageDropWaypoint.position;
            }
            return hostageDropPoint;
        }

        private Vector3 GetRingPosition(int index)
        {
            if (ringWaypoints != null && index < ringWaypoints.Count && ringWaypoints[index] != null)
            {
                return ringWaypoints[index].position;
            }
            if (ringPositions != null && index < ringPositions.Length)
            {
                return ringPositions[index];
            }
            return transform.position;
        }

        public void StartInvasionFromNetwork(int gangIndex, ulong offenderNetworkObjectId)
        {
            if (state != InvasionState.None && state != InvasionState.Completed)
            {
                return;
            }

            MarketCustomerAgent leader = null;
            var agents = FindObjectsByType<MarketCustomerAgent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var agent in agents)
            {
                if (agent != null && (agent.IsWaitingAtSpawnForInvasion || agent.IsWalkingToSpawnForInvasion) && agent.Gang == (MarketGang)gangIndex)
                {
                    leader = agent;
                    break;
                }
            }

            if (leader == null)
            {
                MarketCustomerAgent prefab = customerPrefab;
                if (prefab == null)
                {
                    var spawner = FindAnyObjectByType<MarketCustomerSpawner>();
                    if (spawner != null)
                    {
                        prefab = spawner.CustomerPrefab;
                    }
                }

                if (prefab != null)
                {
                    Vector3 spawnPos = (marketSpawnPoint != null) ? marketSpawnPoint.position : transform.position;
                    leader = Instantiate(prefab, spawnPos, Quaternion.identity);
                    leader.SetGang((MarketGang)gangIndex);
                }
            }

            if (leader != null)
            {
                leader.isBanned = false;
                StartInvasion(leader, offenderNetworkObjectId);
            }
            else
            {
                Debug.LogError("[MarketGangInvasionManager] Cannot start network invasion: leader is null!");
            }
        }

        private Market.Networking.NetworkPlayerController FindPlayerByNetworkId(ulong id)
        {
            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in players)
            {
                if (p != null && p.NetworkObjectId == id)
                {
                    return p;
                }
            }
            return null;
        }

        public void StartInvasion(MarketCustomerAgent leader, ulong? offenderNetworkObjectId = null)
        {
            if (state != InvasionState.None && state != InvasionState.Completed)
            {
                Destroy(leader.gameObject);
                return;
            }

            int score = MarketReputationManager.Instance != null ? MarketReputationManager.Instance.GetScore(leader.Gang) : 55;
            if (score < 0)
            {
                StartCombatAttack(leader, score, offenderNetworkObjectId);
                return;
            }

            leaderAgent = leader;

            if (offenderNetworkObjectId.HasValue)
            {
                offendingPlayer = FindPlayerByNetworkId(offenderNetworkObjectId.Value);
            }
            else
            {
                offendingPlayer = FindClosestPlayer(leader.transform.position);
            }

            if (offendingPlayer != null)
            {
                offendingPlayerZone = DetectRoom(offendingPlayer.transform.position);
            }
            else
            {
                offendingPlayerZone = 0;
            }

            if (offendingPlayer == null)
            {
                // Fallback: If no player, destroy the agent normally
                Destroy(leader.gameObject);
                return;
            }

            // Get entry point
            if (marketEntryPoint != null)
            {
                entryPoint = marketEntryPoint;
            }
            else
            {
                entryPoint = null;
                var spawner = FindAnyObjectByType<MarketCustomerSpawner>();
                if (spawner != null)
                {
                    entryPoint = spawner.MarketEntryPoint;
                }
                if (entryPoint == null)
                {
                    GameObject entryGO = GameObject.Find("EntryPoint") ?? GameObject.Find("MarketEntryPoint");
                    if (entryGO != null) entryPoint = entryGO.transform;
                }
                if (entryPoint == null)
                {
                    entryPoint = leader.transform;
                }
            }

            // Calculate coordinates immediately so they are available for early arrivals
            CalculatePositions(entryPoint);

            // Setup initial leader override
            invaders.Clear();
            invaderProgress.Clear();
            invaderTargets.Clear();
            invaderRingIndices = null;
            grabberDashing = false;
            ringMovementTriggered = false;
            isReturningToEmpty = false;
            currentSpeedMultiplier = 1.0f;
            chaseSpeedTimer = 0f;
            offendingPlayerClosestWp = null;
            bystanderPlayerClosestWp = null;

            warningState = WarningState.None;
            if (bystanderOptionCanvas != null) Destroy(bystanderOptionCanvas.gameObject);
            bystanderOptionCanvas = null;
            if (warningCanvas != null) Destroy(warningCanvas.gameObject);
            warningCanvas = null;

            offendingPlayerInPreGrab = false;
            offendingPlayerPreGrabTimer = 0f;
            offendingPlayerPreGrabChaser = null;
            bystanderPlayerInPreGrab = false;
            bystanderPlayerPreGrabTimer = 0f;
            bystanderPlayerPreGrabChaser = null;

            invaders.Add(leader);
            invaderProgress.Add(0); // 0: walking to entry
            invaderTargets.Add(Vector3.zero);
            leader.SetExternalOverride(true);

            // Turn off leader's normal collision trigger during movement to avoid bumping
            CapsuleCollider leaderCap = leader.GetComponent<CapsuleCollider>();
            if (leaderCap != null) leaderCap.isTrigger = true;

            // Start marching
            state = InvasionState.MarchingToLineup;
            spawningFinished = false;

            if (entryPoint != null)
            {
                SetInvaderDestination(0, entryPoint.position);
            }

            // Start spawning followers over time with 1 second delay
            StartCoroutine(SpawnGangCoroutine(leader));
        }

        private System.Collections.IEnumerator SpawnGangCoroutine(MarketCustomerAgent leader)
        {
            // Seed deterministically using offendingPlayer's network object ID to keep host and client in sync
            int seed = 12345;
            if (offendingPlayer != null)
            {
                seed = (int)(offendingPlayer.NetworkObjectId ^ 54321);
            }
            System.Random prng = new System.Random(seed);

            // Spawn between 2 and 6 backup gang followers
            int numFollowers = prng.Next(2, 7);

            for (int i = 0; i < numFollowers; i++)
            {
                yield return new WaitForSeconds(1.0f);

                if (leader == null) break;

                // Spawn at the custom spawn point if assigned, otherwise fallback to entryPoint
                Vector3 spawnPos = (marketSpawnPoint != null) ? marketSpawnPoint.position : 
                                   ((entryPoint != null) ? entryPoint.position : leader.transform.position);

                // Generate deterministic sphere offset using prng
                double theta = prng.NextDouble() * 2.0 * System.Math.PI;
                double phi = prng.NextDouble() * System.Math.PI;
                double r = prng.NextDouble() * 0.5;
                float rx = (float)(r * System.Math.Sin(phi) * System.Math.Cos(theta));
                float ry = (float)(r * System.Math.Sin(phi) * System.Math.Sin(theta));
                float rz = (float)(r * System.Math.Cos(phi));
                Vector3 offset = new Vector3(rx, ry, rz);

                GameObject clone = Instantiate(leader.gameObject, spawnPos + offset, leader.transform.rotation);

                MarketCustomerAgent agent = clone.GetComponent<MarketCustomerAgent>();
                if (agent != null)
                {
                    agent.isBanned = false; // Reset banned flag
                    agent.SetExternalOverride(true);
                    agent.SpawnStick();
                    
                    invaders.Add(agent);
                    invaderProgress.Add(0); // 0: walking to entry
                    invaderTargets.Add(Vector3.zero);

                    // Disable collision to prevent stacking/bumping
                    CapsuleCollider agentCap = agent.GetComponent<CapsuleCollider>();
                    if (agentCap != null) agentCap.isTrigger = true;

                    // Move to entry point
                    if (entryPoint != null)
                    {
                        SetInvaderDestination(invaders.Count - 1, entryPoint.position);
                    }
                }

                // Destroy interaction canvas to avoid duplicate prompts
                var interaction = clone.GetComponent<MarketCustomerInteraction>();
                if (interaction != null)
                {
                    Destroy(interaction);
                }
            }

            spawningFinished = true;
        }

        private void CalculatePositions(Transform entryPoint)
        {
            Vector3 entryPos = entryPoint.position;
            Vector3 entryForward = entryPoint.forward;
            Vector3 rightDir = Quaternion.Euler(0, 90, 0) * entryForward;

            // Use stable count of 7 for fallback lineup positions so coordinates don't shift dynamically
            int N = 7;
            lineupPositions = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float offset = (i - (N - 1) / 2f) * 1.2f;
                lineupPositions[i] = entryPos + entryForward * 2.0f + rightDir * offset;
            }

            leaderStepForwardPosition = entryPos + entryForward * 3.5f;
            hostageDropPoint = entryPos + entryForward * 5.5f;

            // Use stable follower count of 6 for fallback ring positions
            int followerCount = 6;
            ringPositions = new Vector3[followerCount];
            for (int i = 0; i < followerCount; i++)
            {
                float angle = i * (360f / followerCount);
                ringPositions[i] = hostageDropPoint + Quaternion.Euler(0, angle, 0) * Vector3.forward * 2.5f;
            }
        }

        private Market.Networking.NetworkPlayerController FindClosestPlayer(Vector3 position)
        {
            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Market.Networking.NetworkPlayerController closest = null;
            float bestDist = float.PositiveInfinity;
            foreach (var p in players)
            {
                float d = Vector3.Distance(position, p.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    closest = p;
                }
            }
            return closest;
        }

        private Market.Networking.NetworkPlayerController FindBystanderPlayer(Market.Networking.NetworkPlayerController offender)
        {
            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in players)
            {
                if (p != offender)
                {
                    return p;
                }
            }
            return null;
        }

        private int GetPlayerZone(Market.Networking.NetworkPlayerController player, int currentZone)
        {
            if (player == null) return currentZone;
            return DetectRoom(player.transform.position);
        }

        private void Update()
        {
            if (state == InvasionState.None) return;

            // Update player launch trajectories (defined in Launch.cs)
            UpdatePlayerLaunchTrajectories();

            // Update player zones based on triggers
            offendingPlayerZone = GetPlayerZone(offendingPlayer, offendingPlayerZone);
            bystanderPlayerZone = GetPlayerZone(bystanderPlayer, bystanderPlayerZone);

            // Update trail waypoints for players (defined in Pathing.cs)
            UpdatePlayerWaypointTrails();

            // Handle lineup orientation matching
            for (int i = 0; i < invaders.Count; i++)
            {
                if (invaders[i] == null) continue;
                if (i < invaderProgress.Count && invaderProgress[i] == 2)
                {
                    bool isActivelyTasked = false;
                    if (state == InvasionState.LeaderStepForward && invaders[i] == leaderAgent)
                    {
                        isActivelyTasked = true;
                    }
                    else if (state == InvasionState.Countdown)
                    {
                        if (invaders[i] == grabberAgent && (!isReturningToEmpty || grabberDashing || isCarryingPlayer))
                        {
                            isActivelyTasked = true;
                        }
                        if (invaders[i] == warningAgent && warningState != WarningState.None && warningState != WarningState.Returning)
                        {
                            isActivelyTasked = true;
                        }
                        if (invaders[i] == warningAgent && bystanderRejected && (!warningReturningToEmpty || warningDashing || isCarryingBystander))
                        {
                            isActivelyTasked = true;
                        }
                        if (invaders[i] == backupAgent && backupChasing && (!backupReturningToEmpty || backupDashing || isCarryingPlayer))
                        {
                            isActivelyTasked = true;
                        }
                        if (ringMovementTriggered && i > 0 && invaders[i] != playerCarrier && invaders[i] != bystanderCarrier)
                        {
                            isActivelyTasked = true;
                        }
                    }
                    else if (state == InvasionState.MovingToRing || state == InvasionState.Completed || state == InvasionState.BeatingPlayer || state == InvasionState.ExitingStore)
                    {
                        isActivelyTasked = true;
                    }

                    if (!isActivelyTasked)
                    {
                        if (lineupWaypoints != null && i < lineupWaypoints.Count && lineupWaypoints[i] != null)
                        {
                            invaders[i].transform.rotation = lineupWaypoints[i].rotation;
                        }
                    }
                }
            }

            // Handle player carrying position updates
            if (isCarryingPlayer && offendingPlayer != null && playerCarrier != null)
            {
                offendingPlayer.transform.position = playerCarrier.transform.position + playerCarrier.transform.forward * 0.5f + Vector3.up * 1.0f;
                offendingPlayer.transform.rotation = playerCarrier.transform.rotation;
            }
            if (isCarryingBystander && bystanderPlayer != null && bystanderCarrier != null)
            {
                bystanderPlayer.transform.position = bystanderCarrier.transform.position + bystanderCarrier.transform.forward * 0.5f + Vector3.up * 1.0f;
                bystanderPlayer.transform.rotation = bystanderCarrier.transform.rotation;
            }

            // Update bystander input during countdown
            if (state == InvasionState.Countdown)
            {
                UpdateBystanderInput();
            }

            // Handle bystander dialogue parting timer
            if (inBystanderParting)
            {
                bystanderPartingTimer -= Time.deltaTime;
                if (bystanderPartingTimer <= 0f)
                {
                    inBystanderParting = false;
                    if (bystanderRejected)
                    {
                        // Warning agent starts chasing bystander!
                        int warningIdx = invaders.IndexOf(warningAgent);
                        if (warningIdx >= 0)
                        {
                            invaderTargets[warningIdx] = Vector3.zero;
                        }
                    }
                }
            }

            // State machine execution (defined in States.cs)
            UpdateInvasionState();
        }

        private void OnDestroy()
        {
            CleanupAllDialogueBubbles();
            if (offendingPlayer != null) TogglePlayerNetworkTransforms(offendingPlayer, true);
            if (bystanderPlayer != null) TogglePlayerNetworkTransforms(bystanderPlayer, true);
        }

        private void SetInvaderDestination(int index, Vector3 targetPos, float threshold = 0.1f)
        {
            if (index < 0 || index >= invaders.Count || invaders[index] == null) return;

            while (invaderTargets.Count <= index)
            {
                invaderTargets.Add(Vector3.zero);
            }

            if (Vector3.Distance(invaderTargets[index], targetPos) > threshold)
            {
                invaderTargets[index] = targetPos;
                MoveInvaderToTarget(invaders[index], targetPos);
            }
        }

        private void MoveInvaderToTarget(MarketCustomerAgent invader, Vector3 targetPos)
        {
            if (invader == null) return;

            int targetZone = 0;
            Transform targetTransform = null;
            if (offendingPlayer != null && (Vector3.Distance(targetPos, offendingPlayer.transform.position) < 2.0f ||
                                             (offendingPlayerClosestWp != null && offendingPlayerClosestWp.position == targetPos)))
            {
                targetZone = offendingPlayerZone;
                targetTransform = offendingPlayer.transform;
            }
            else if (bystanderPlayer != null && (Vector3.Distance(targetPos, bystanderPlayer.transform.position) < 2.0f ||
                                                 (bystanderPlayerClosestWp != null && bystanderPlayerClosestWp.position == targetPos)))
            {
                targetZone = bystanderPlayerZone;
                targetTransform = bystanderPlayer.transform;
            }
            else
            {
                targetZone = DetectRoom(targetPos);
            }

            // CRITICAL: If there is a clear line of sight to the target position, go directly!
            if (HasLineOfSight(invader.transform.position, targetPos, targetTransform))
            {
                invader.SetExternalDestination(targetPos);
                return;
            }

            Vector3 startPos = invader.transform.position;
            Vector3 agentForward = invader.transform.forward;

            Vector3? currentTarget = invader.GetCurrentExternalTarget();
            if (currentTarget.HasValue)
            {
                startPos = currentTarget.Value;
                Vector3 toTarget = (startPos - invader.transform.position).normalized;
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    agentForward = toTarget;
                }
            }

            List<Vector3> path = PlanInvasionPath(startPos, targetPos, agentForward, targetZone, targetTransform);
            if (path != null && path.Count > 0)
            {
                Vector3 lastPathPoint = path[path.Count - 1];
                bool appendedTarget = false;

                if (offendingPlayer != null && (invader == grabberAgent || invader == backupAgent))
                {
                    if (offendingPlayerClosestWp != null && offendingPlayerClosestWp.position == lastPathPoint)
                    {
                        path.Add(offendingPlayer.transform.position);
                        appendedTarget = true;
                    }
                }
                else if (bystanderPlayer != null && invader == warningAgent && bystanderRejected)
                {
                    if (bystanderPlayerClosestWp != null && bystanderPlayerClosestWp.position == lastPathPoint)
                    {
                        path.Add(bystanderPlayer.transform.position);
                        appendedTarget = true;
                    }
                }

                if (!appendedTarget)
                {
                    if (Vector3.Distance(lastPathPoint, targetPos) > 0.1f)
                    {
                        path.Add(targetPos);
                    }
                }

                invader.SetExternalPath(path);
            }
            else
            {
                Vector3 finalTarget = targetPos;
                if (offendingPlayer != null && (invader == grabberAgent || invader == backupAgent))
                {
                    if (offendingPlayerClosestWp != null && offendingPlayerClosestWp.position == targetPos)
                    {
                        finalTarget = offendingPlayer.transform.position;
                    }
                }
                else if (bystanderPlayer != null && invader == warningAgent && bystanderRejected)
                {
                    if (bystanderPlayerClosestWp != null && bystanderPlayerClosestWp.position == targetPos)
                    {
                        finalTarget = bystanderPlayer.transform.position;
                    }
                }

                invader.SetExternalDestination(finalTarget);
            }
        }

        private bool IsOutsidePoint(Vector3 position)
        {
            if (marketEntryPoint != null && Vector3.Distance(position, marketEntryPoint.position) < 0.1f)
                return true;
            if (marketSpawnPoint != null && Vector3.Distance(position, marketSpawnPoint.position) < 0.1f)
                return true;
            if (leaderStepForwardWaypoint != null && Vector3.Distance(position, leaderStepForwardWaypoint.position) < 0.1f)
                return true;
            if (Vector3.Distance(position, leaderStepForwardPosition) < 0.1f)
                return true;

            // Check if it's one of the lineup waypoints
            if (lineupWaypoints != null)
            {
                for (int i = 0; i < lineupWaypoints.Count; i++)
                {
                    if (lineupWaypoints[i] != null && Vector3.Distance(position, lineupWaypoints[i].position) < 0.1f)
                        return true;
                }
            }

            // Check if it's one of the fallback lineup positions
            if (lineupPositions != null)
            {
                for (int i = 0; i < lineupPositions.Length; i++)
                {
                    if (Vector3.Distance(position, lineupPositions[i]) < 0.1f)
                        return true;
                }
            }

            return false;
        }



        public void ExecuteBystanderChoiceFromNetwork(bool accept)
        {
            HandleBystanderChoice(accept);
        }

        private void OnDrawGizmos()
        {
            if (showStoreWaypointsGizmos)
            {
                Gizmos.color = Color.yellow;

                if (mainStoreWaypoints != null)
                {
                    for (int i = 0; i < mainStoreWaypoints.Count; i++)
                    {
                        if (mainStoreWaypoints[i] != null)
                            Gizmos.DrawSphere(mainStoreWaypoints[i].position, 0.25f);
                    }
                }

                if (room1Waypoints != null)
                {
                    for (int i = 0; i < room1Waypoints.Count; i++)
                    {
                        if (room1Waypoints[i] != null)
                            Gizmos.DrawSphere(room1Waypoints[i].position, 0.25f);
                    }
                }

                if (room2Waypoints != null)
                {
                    for (int i = 0; i < room2Waypoints.Count; i++)
                    {
                        if (room2Waypoints[i] != null)
                            Gizmos.DrawSphere(room2Waypoints[i].position, 0.25f);
                    }
                }

                if (room1DoorWaypoint != null)
                {
                    Gizmos.DrawSphere(room1DoorWaypoint.position, 0.3f);
                }

                if (room2DoorWaypoint != null)
                {
                    Gizmos.DrawSphere(room2DoorWaypoint.position, 0.3f);
                }
            }

            if (showLineupGizmos)
            {
                // Draw lineup waypoints in red
                Gizmos.color = Color.red;
                if (lineupWaypoints != null)
                {
                    for (int i = 0; i < lineupWaypoints.Count; i++)
                    {
                        if (lineupWaypoints[i] != null)
                            Gizmos.DrawSphere(lineupWaypoints[i].position, 0.25f);
                    }
                }

                // Draw other custom invasion waypoints in yellow
                Gizmos.color = Color.yellow;

                if (marketEntryPoint != null)
                {
                    Gizmos.DrawSphere(marketEntryPoint.position, 0.35f);
                }

                if (marketSpawnPoint != null)
                {
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawSphere(marketSpawnPoint.position, 0.35f);
                }

                Gizmos.color = Color.yellow;

                if (leaderStepForwardWaypoint != null)
                {
                    Gizmos.DrawSphere(leaderStepForwardWaypoint.position, 0.3f);
                }

                if (hostageDropWaypoint != null)
                {
                    Gizmos.DrawSphere(hostageDropWaypoint.position, 0.3f);
                }

                if (ringWaypoints != null)
                {
                    Gizmos.color = Color.green;
                    for (int i = 0; i < ringWaypoints.Count; i++)
                    {
                        if (ringWaypoints[i] != null)
                            Gizmos.DrawSphere(ringWaypoints[i].position, 0.25f);
                    }
                }
            }
        }
    }
}
