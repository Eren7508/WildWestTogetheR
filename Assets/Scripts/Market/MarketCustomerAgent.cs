using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace Market
{
    [RequireComponent(typeof(NavMeshAgent))]
    public partial class MarketCustomerAgent : MonoBehaviour
    {
        public readonly struct ProductRequest
        {
            public readonly MarketShelfPoint Shelf;
            public readonly int ProductIndex;
            public readonly MarketShelfCategory Category;
            public readonly string ProductName;

            public ProductRequest(MarketShelfPoint shelf, int productIndex, MarketShelfCategory category, string productName)
            {
                Shelf = shelf;
                ProductIndex = productIndex;
                Category = category;
                ProductName = productName;
            }
        }

        public readonly struct PurchasedEntry
        {
            public readonly ProductRequest Request;
            public readonly float UnitPrice;
            public readonly float PriceChance;
            public readonly float FinalChance;
            public readonly float ReputationMultiplier;

            public PurchasedEntry(ProductRequest request, float unitPrice, float priceChance, float finalChance, float reputationMultiplier)
            {
                Request = request;
                UnitPrice = Mathf.Max(0f, unitPrice);
                PriceChance = Mathf.Clamp01(priceChance);
                FinalChance = Mathf.Clamp01(finalChance);
                ReputationMultiplier = Mathf.Max(0f, reputationMultiplier);
            }
        }

        public enum NotPurchasedReason
        {
            OutOfStock,
            TooExpensive,
            Forfeited,
        }

        public readonly struct NotPurchasedEntry
        {
            public readonly ProductRequest Request;
            public readonly NotPurchasedReason Reason;

            public NotPurchasedEntry(ProductRequest request, NotPurchasedReason reason)
            {
                Request = request;
                Reason = reason;
            }
        }

        private enum State
        {
            Disabled,
            ToEntry,
            Decide,
            ToStartWaypoint,
            FollowWaypoints,
            ToShelf,
            PauseAtShelf,
            ToCheckoutSlot,
            InCheckoutQueue,
            ToExit,
            Roam,
            ExternalOverride,
        }

        [Header("Gang")]
        [SerializeField] private MarketGang gang = MarketGang.Alpha;

        public MarketGang Gang => gang;

        public void SetGang(MarketGang value)
        {
            gang = value;
        }

        public bool isBanned;

        [Header("Invasion Grabber Settings")]
        [SerializeField] private float grabberDashRange = 4.0f;
        [SerializeField] private bool showDashRangeGizmo = true;

        public float GrabberDashRange => grabberDashRange;

        [Header("Audio")]
        [SerializeField] private AudioSource footstepSource;
        [SerializeField] private List<AudioClip> footstepClips = new();
        [SerializeField] private Vector2 footstepIntervalSeconds = new(0.35f, 0.55f);
        [SerializeField] private float footstepMoveSpeedThreshold = 0.1f;
        [SerializeField, Range(0f, 1f)] private float footstepBaseVolume = 0.35f;
        [SerializeField] private bool useFootstepDistanceFade = true;
        [SerializeField] private float footstepFadeMinDistance = 2f;
        [SerializeField] private float footstepFadeMaxDistance = 25f;
        [SerializeField] private int maxFootstepsPerSecondGlobal = 8;

        [Header("Movement")]
        [SerializeField] private bool useNavMesh = false;
        [SerializeField] private float directMoveSpeed = 2.2f;
        [SerializeField] private float directTurnSpeed = 720f;
        [SerializeField] private float arriveDistance = 0.3f;
        [SerializeField] private Vector2 waitSecondsRange = new(0.1f, 0.4f);
        [SerializeField] private float navMeshSampleDistance = 2f;
        [SerializeField] private float stuckSeconds = 2.5f;
        [SerializeField] private float pathCheckSampleDistance = 6f;
        [SerializeField] private float roamRadius = 8f;
        [SerializeField] private float shelfPauseSeconds = 2f;
        [SerializeField] private bool useApproachWaypoints = true;
        [SerializeField] private bool useApproachWaypointsAsExit = true;
        [SerializeField] private bool useWaypointGraphBetweenShelves = true;
        [SerializeField] private float maxShelfSnapDistance = 1.5f;
        [SerializeField] private bool allowShelfVisitAtApproachWhenUnreachable = true;
        [SerializeField] private bool chooseStartWaypointByTargetPath = true;
        [SerializeField] private bool logStartWaypointSelection;

        [Header("Animations")]
        [SerializeField] private Animator animator;
        [SerializeField] private string speedParameterName = "Speed";
        [SerializeField] private List<string> approvedAnimationStates = new() { "Approved", "onaylama", "Onaylama", "Head|approve" };
        [SerializeField] private List<string> madAnimationStates = new() { "Mad", "mad", "Mad2", "mad2", "Head|mad", "Head|mad2" };
        [SerializeField] private List<string> grabAnimationStates = new() { "Grab", "takeitem", "TakeItem", "takeItem" };
        [SerializeField] private List<string> hittingAnimationStates = new() { "Punch", "punch", "Hit", "hit", "Attack", "attack", "Head|Hit" };
        [SerializeField] private float animationCrossFadeTime = 0.2f;

        [Header("Robbery Event")]
        [SerializeField] private GameObject revolverPrefab;
        [SerializeField] private Transform handBoneOverride;
        [SerializeField] private string handBoneName = "Hand2";
        [SerializeField] private Vector3 revolverPositionOffset = Vector3.zero;
        [SerializeField] private Vector3 revolverRotationOffset = Vector3.zero;
        private bool isRobber = false;
        private GameObject spawnedGunInstance;
        private float phaseTimer;
        private RobberyPhase robberyPhase = RobberyPhase.None;
        private float reverseProgress;
        private float reverseDuration = 1.5f;
        private float robberyDemandAmount;
        public float RobberyDemandAmount => robberyDemandAmount;
        private bool robberBacksDownToNormalCustomer = false;

        [Header("Invasion Weapon")]
        [SerializeField] private GameObject stickPrefab;
        [SerializeField] private Vector3 stickPositionOffset = Vector3.zero;
        [SerializeField] private Vector3 stickRotationOffset = Vector3.zero;
        private GameObject spawnedStickInstance;
        private bool isPingPongingAnimation = false;
        private float pingPongSpeed = 1f;
        private string activePingPongStateName;
        private float pingPongTime = 0f;
        private bool isPlayingOnceAnimation = false;
        private string activeOnceStateName;
        private float onceAnimationTimer = 0f;

        [Header("Combat Weapons & Offsets")]
        [SerializeField] private Vector3 combatWeaponPositionOffset = Vector3.zero;
        [SerializeField] private Vector3 combatWeaponRotationOffset = Vector3.zero;
        private GameObject spawnedWeaponInstance;
        public bool HasTwoHandedWeapon { get; private set; }

        [Header("Combat Animation States")]
        [SerializeField] private string oneHandedNormalWalkAnim = "OneHandedWalk";
        [SerializeField] private string twoHandedNormalWalkAnim = "TwoHandedWalk";
        [SerializeField] private string oneHandedAimWalkAnim = "OneHandedAimWalk";
        [SerializeField] private string twoHandedAimWalkAnim = "TwoHandedAimWalk";
        [SerializeField] private string oneHandedCoverAnim = "OneHandedCover";
        [SerializeField] private string twoHandedCoverAnim = "TwoHandedCover";
        [SerializeField] private string oneHandedCoverShootAnim = "OneHandedCoverShoot";
        [SerializeField] private string twoHandedCoverShootAnim = "TwoHandedCoverShoot";

        [Header("Combat Status")]
        public bool isInCombat = false;
        public bool combatIsAiming = false;
        public bool combatIsCovered = false;
        public bool combatIsShootingFromCover = false;

        private enum RobberyPhase
        {
            None,
            PullingGun,
            DecidingOutcome,
            Surrendering,
            Trembling,
            ReversingSurrender,
            ReversingGun,
            Exiting,
            RagdollDead
        }

        public bool IsRobberActive => isRobber || (robberyPhase != RobberyPhase.None);
        public bool IsRobberReadyForDialogue => spawnedGunInstance != null && 
            (robberyPhase == RobberyPhase.DecidingOutcome || robberyPhase == RobberyPhase.Trembling);
        public bool IsRobberTrembling => robberyPhase == RobberyPhase.Trembling;

        private static readonly string[] RobberQuotes = new string[]
        {
            "If you say a single word, I'll put a bullet through your head.",
            "Everyone who does something wrong to the {Gang} gang in this town dies.",
            "Take this as a warning and make up for the wrong you did to us.",
            "Do you think you're a big fish just because we allow you to sell weapons here?",
            "I'm holding myself back from putting a hole in your head, stop talking and give me the money.",
            "You don't even deserve to speak, you are lucky I didn't shoot you straight away.",
            "Is your life worth more than your money?"
        };

        public string RobberQuote { get; private set; }
        public bool HasSaidEntryThreat { get; set; } = false;

        public void MarkAsRobber()
        {
            isRobber = true;
        }

        [Header("Debug")]
        [SerializeField] private bool showDebugInInspector = true;
        [SerializeField] private List<string> debugWishList = new();
        [SerializeField] private List<string> debugInventory = new();
        [FormerlySerializedAs("debugOutOfStock")]
        [FormerlySerializedAs("debugRejected")]
        [SerializeField] private List<string> debugNotPurchased = new();
        [SerializeField] private string debugState;
        [SerializeField] private string debugTarget;
        [SerializeField] private int debugWishListCount;
        [SerializeField] private int debugInventoryCount;
        [FormerlySerializedAs("debugOutOfStockCount")]
        [FormerlySerializedAs("debugRejectedCount")]
        [SerializeField] private int debugNotPurchasedCount;
        [SerializeField] private bool debugHasDestination;
        [SerializeField] private bool debugIsOnNavMesh;
        [SerializeField] private bool debugIsStopped;
        [SerializeField] private float debugRemainingDistance;

        private NavMeshAgent agent;
        private MarketGraph graph;
        private Transform entryPoint;
        private bool isWalkingToSpawnForInvasion = false;
        private bool isWaitingAtSpawnForInvasion = false;
        private float spawnWaitEndTime;
        private bool willTriggerInvasionOnBan = false;
        private bool invasionRequested = false;
        private List<int> startWaypointIds;
        private readonly List<ProductRequest> wishList = new();
        private readonly List<PurchasedEntry> inventory = new();
        private readonly List<NotPurchasedEntry> notPurchased = new();
        private int forfeitedCount;

        public IReadOnlyList<PurchasedEntry> InventoryRequests => inventory;
        public IReadOnlyList<NotPurchasedEntry> NotPurchased => notPurchased;
        public int ForfeitedCount => forfeitedCount;

        public int TotalRequestedCount
        {
            get
            {
                return wishList.Count + inventory.Count + notPurchased.Count;
            }
        }

        public int TotalPurchasedCount => inventory.Count;

        public int TotalNotPurchasedCount => notPurchased.Count;

        public float TotalOwed
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < inventory.Count; i++)
                {
                    sum += inventory[i].UnitPrice;
                }
                return sum;
            }
        }

        public bool IsPaid => paid;
        public float PaidAmount => paidAmount;
        public bool IsInCheckoutQueue => state == State.InCheckoutQueue;
        public int CheckoutSlotIndex => checkoutSlotIndex;
        public bool IsExiting => state == State.ToExit;
        public bool IsExternalOverride => state == State.ExternalOverride;
        public bool IsWalkingToSpawnForInvasion => isWalkingToSpawnForInvasion;
        public bool IsWaitingAtSpawnForInvasion => isWaitingAtSpawnForInvasion;

        public bool TryGiftPurchasedItem(int purchasedIndex)
        {
            if (state != State.InCheckoutQueue) return false;
            if (checkoutSlotIndex != 0) return false;
            if (paid) return false;
            if (purchasedIndex < 0 || purchasedIndex >= inventory.Count) return false;

            PurchasedEntry old = inventory[purchasedIndex];
            inventory[purchasedIndex] = new PurchasedEntry(old.Request, 0f, old.PriceChance, old.FinalChance, old.ReputationMultiplier);
            
            PlayRandomAnimation(approvedAnimationStates);
            return true;
        }

        public bool TryMovePurchasedToNotPurchased(int purchasedIndex, NotPurchasedReason reason)
        {
            if (state != State.InCheckoutQueue) return false;
            if (checkoutSlotIndex != 0) return false;
            if (paid) return false;
            if (purchasedIndex < 0 || purchasedIndex >= inventory.Count) return false;

            PurchasedEntry old = inventory[purchasedIndex];
            inventory.RemoveAt(purchasedIndex);
            notPurchased.Add(new NotPurchasedEntry(old.Request, reason));
            if (reason == NotPurchasedReason.Forfeited)
            {
                forfeitedCount++;
                PlayRandomAnimation(madAnimationStates);
                MarketSfxPlayer.PlayAtPoint(
                    transform.position,
                    "16_Own_Recordings",
                    "foley_table_hit_01",
                    volume: 1.0f,
                    minDistance: 8f,
                    maxDistance: 32f,
                    cooldownKey: $"table_slam_{GetInstanceID()}",
                    cooldownSeconds: 0.4f);
            }
            return true;
        }



        private readonly Queue<MarketShelfPoint> shelfQueue = new();
        private readonly HashSet<MarketShelfPoint> visitedShelfPoints = new();

        private MarketWaypoint currentWaypoint;
        private MarketShelfPoint currentShelfTarget;
        private MarketShelfPoint pendingShelfAfterApproach;
        private bool visitPendingShelfAtApproach;
        private MarketShelfPoint lastShelfVisited;
        private MarketWaypoint lastShelfEntryWaypoint;
        private MarketShelfPoint pendingShelfAfterExit;
        private MarketWaypoint pendingEntryWaypointAfterExit;
        private bool pendingGoDirectToShelfAfterExit;
        private MarketCheckoutQueue checkoutQueue;
        private int checkoutSlotIndex = -1;
        private bool goToCheckoutSlotAfterPlannedWaypoints;
        private Vector3 checkoutSlotPosition;

        private readonly List<MarketWaypoint> plannedWaypoints = new();
        private int plannedWaypointIndex;

        private Vector3 currentDestination;
        private bool hasDestination;
        private float destinationSetTime;
        private Vector3 lastPosition;
        private float lastMovedTime;

        private float nextDecisionTime;
        private State state = State.Disabled;
        private bool loggedStartWaypointSelection;
        private float shelfPauseEndTime;
        private bool shoppingFinalized;
        private bool paid;
        private float paidAmount;
        private float nextFootstepTime;
        private Vector3 lastFootstepPos;
        private bool reachedEntryOnExit;

        private static readonly Queue<float> globalFootstepTimes = new();
        private static Transform cachedListenerTransform;

        private Vector3 lastAnimPos;
        private int speedParamHash;

        private void Awake()
        {
            // Disable physics/collision for any pre-existing weapons in the hierarchy to prevent crooked hand joints
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child != transform && (child.name.ToLower().Contains("stick") || child.name.ToLower().Contains("sopa") || child.name.ToLower().Contains("gun") || child.name.ToLower().Contains("revolver")))
                {
                    foreach (var rb in child.GetComponentsInChildren<Rigidbody>(true))
                    {
                        rb.isKinematic = true;
                        rb.useGravity = false;
                    }
                    foreach (var col in child.GetComponentsInChildren<Collider>(true))
                    {
                        col.enabled = false;
                    }
                }
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }
            else
            {
                Animator rootAnimator = GetComponent<Animator>();
                if (rootAnimator != null && rootAnimator != animator)
                {
                    rootAnimator.enabled = false;
                }
            }
            speedParamHash = Animator.StringToHash(string.IsNullOrWhiteSpace(speedParameterName) ? "Speed" : speedParameterName);
            lastAnimPos = transform.position;

            agent = GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.enabled = useNavMesh;
                if (agent.enabled)
                {
                    agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                }
            }

            Rigidbody[] bodies = GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                Rigidbody rb = bodies[i];
                if (rb == null) continue;
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void Start()
        {
            if (gameObject.GetComponent<MarketCustomerInteraction>() == null)
            {
                gameObject.AddComponent<MarketCustomerInteraction>();
            }
        }

        private void OnDisable()
        {
            if (checkoutQueue != null)
            {
                checkoutQueue.ReleaseCustomer(this);
                checkoutQueue = null;
                checkoutSlotIndex = -1;
            }
            DestroyCurrentWeapon();
        }

        public void Configure(
            MarketGraph marketGraph,
            Transform marketEntryPoint,
            List<int> redStartWaypointIds,
            List<ProductRequest> requests)
        {
            isBanned = false; // Reset banned status for newly configured customer
            willTriggerInvasionOnBan = (Random.value <= 0.5f);
            invasionRequested = false;
            int gangCount = System.Enum.GetValues(typeof(MarketGang)).Length;
            if (gangCount > 0)
            {
                gang = (MarketGang)Random.Range(0, gangCount);
            }

            if (footstepSource == null)
            {
                footstepSource = GetComponent<AudioSource>();
            }
            if (footstepSource != null)
            {
                footstepSource.spatialBlend = 1f;
                footstepSource.dopplerLevel = 0f;
                footstepSource.rolloffMode = AudioRolloffMode.Logarithmic;
                if (footstepSource.outputAudioMixerGroup == null)
                {
                    footstepSource.outputAudioMixerGroup = MarketSfxPlayer.GetMixerGroup("SFX");
                }
                footstepSource.minDistance = Mathf.Max(0f, footstepFadeMinDistance);
                footstepSource.maxDistance = Mathf.Max(footstepSource.minDistance + 0.01f, footstepFadeMaxDistance);
            }
            lastFootstepPos = transform.position;
            float b = Mathf.Max(Mathf.Max(0.01f, footstepIntervalSeconds.x), footstepIntervalSeconds.y);
            nextFootstepTime = Time.time + Random.Range(0f, b);

            graph = marketGraph;
            entryPoint = marketEntryPoint;
            startWaypointIds = redStartWaypointIds;

            if (requests != null) wishList.AddRange(requests);
            debugWishListCount = wishList.Count;
            RefreshDebugWishList();
            inventory.Clear();
            debugInventoryCount = inventory.Count;
            RefreshDebugInventory();
            notPurchased.Clear();
            debugNotPurchasedCount = notPurchased.Count;
            RefreshDebugNotPurchased();
            forfeitedCount = 0;

            shelfQueue.Clear();
            visitedShelfPoints.Clear();
            currentWaypoint = null;
            currentShelfTarget = null;
            pendingShelfAfterApproach = null;
            plannedWaypoints.Clear();
            plannedWaypointIndex = 0;
            lastPosition = transform.position;
            lastMovedTime = Time.time;
            loggedStartWaypointSelection = false;
            lastShelfVisited = null;
            lastShelfEntryWaypoint = null;
            pendingShelfAfterExit = null;
            pendingEntryWaypointAfterExit = null;
            pendingGoDirectToShelfAfterExit = false;
            checkoutQueue = null;
            checkoutSlotIndex = -1;
            goToCheckoutSlotAfterPlannedWaypoints = false;
            checkoutSlotPosition = default;
            shoppingFinalized = false;

            state = State.ToEntry;
            if (graph != null && !graph.IsBuilt) graph.Build();

            EnsureOnNavMesh();
            hasDestination = false;
        }

        private void Update()
        {
            UpdatePingPongAnimation();
            UpdateOnceAnimation();
#if UNITY_EDITOR
            if (spawnedGunInstance != null)
            {
                spawnedGunInstance.transform.localPosition = revolverPositionOffset;
                spawnedGunInstance.transform.localRotation = Quaternion.Euler(revolverRotationOffset);
            }
            if (spawnedStickInstance != null)
            {
                spawnedStickInstance.transform.localPosition = stickPositionOffset;
                spawnedStickInstance.transform.localRotation = Quaternion.Euler(stickRotationOffset);
            }
            if (spawnedWeaponInstance != null)
            {
                spawnedWeaponInstance.transform.localPosition = combatWeaponPositionOffset;
                spawnedWeaponInstance.transform.localRotation = Quaternion.Euler(combatWeaponRotationOffset);
            }
#endif
            if (robberyPhase != RobberyPhase.None)
            {
                UpdateRobbery();
                return;
            }

            if (state == State.Disabled) return;

            if (state == State.ExternalOverride)
            {
                UpdateAnimator();

                if (isPingPongingAnimation || isPlayingOnceAnimation)
                {
                    // Force character to stand completely still during hitting animation
                    hasDestination = false;
                    externalPath.Clear();
                    if (agent != null && agent.enabled && agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                    }
                    if (animator != null)
                    {
                        animator.SetFloat(speedParamHash, 0f);
                    }
                    return;
                }

                if (externalPath.Count > 0 && externalPathIndex < externalPath.Count)
                {
                    ApplyDirectMovement();

                    float dist = Vector3.Distance(transform.position, externalPath[externalPathIndex]);
                    if (dist <= arriveDistance || (agent != null && agent.enabled && agent.isOnNavMesh && agent.remainingDistance <= arriveDistance))
                    {
                        externalPathIndex++;
                        if (externalPathIndex < externalPath.Count)
                        {
                            TrySetDestination(externalPath[externalPathIndex]);
                        }
                        else
                        {
                            externalPath.Clear();
                            hasDestination = false;
                        }
                    }
                }
                else if (hasDestination)
                {
                    ApplyDirectMovement();

                    float dist = Vector3.Distance(transform.position, currentDestination);
                    if (dist <= arriveDistance || (agent != null && agent.enabled && agent.isOnNavMesh && agent.remainingDistance <= arriveDistance))
                    {
                        hasDestination = false;
                    }
                }
                return;
            }

            var interaction = GetComponent<MarketCustomerInteraction>();
            if (interaction != null && interaction.IsTalking)
            {
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }
                if (animator != null)
                {
                    animator.SetFloat(speedParamHash, 0f);
                }
                return;
            }

            UpdateAnimator();

            if (useNavMesh)
            {
                EnsureOnNavMesh();
            }

            ApplyDirectMovement();
            UpdateFootsteps();

            if (state == State.InCheckoutQueue)
            {
                if (checkoutQueue != null && checkoutSlotIndex >= 0)
                {
                    Transform slotT = checkoutQueue.GetSlotTransform(checkoutSlotIndex);
                    if (slotT != null)
                    {
                        float turnSpeed = directTurnSpeed > 0f ? directTurnSpeed : 720f;
                        transform.rotation = Quaternion.RotateTowards(
                            transform.rotation,
                            slotT.rotation,
                            turnSpeed * Time.deltaTime
                        );
                    }
                }

                if (isRobber && checkoutSlotIndex == 0)
                {
                    MarketPaymentUI paymentUI = FindObjectOfType<MarketPaymentUI>();
                    if (paymentUI != null && paymentUI.IsPlayerNear)
                    {
                        StartRobbery();
                        return;
                    }
                }
            }

            if (state == State.ToEntry && entryPoint != null && !hasDestination && (!useNavMesh || (agent != null && agent.enabled && agent.isOnNavMesh)))
            {
                TrySetDestination(entryPoint.position);
            }
            else if (state == State.ToEntry && entryPoint == null && !hasDestination && (!useNavMesh || (agent != null && agent.enabled && agent.isOnNavMesh)))
            {
                StartRoam();
            }

            if (showDebugInInspector)
            {
                debugState = state.ToString();
                debugTarget = BuildDebugTarget();
                debugHasDestination = hasDestination;
                debugIsOnNavMesh = agent != null && agent.enabled && agent.isOnNavMesh;
                debugIsStopped = agent != null && agent.enabled && agent.isOnNavMesh && agent.isStopped;
                debugRemainingDistance = agent != null && agent.enabled && agent.isOnNavMesh ? agent.remainingDistance : 0f;
            }

            if (state == State.PauseAtShelf)
            {
                if (Time.time < shelfPauseEndTime) return;
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                CompleteShelfVisit();
                float nextWaitSeconds = Random.Range(waitSecondsRange.x, waitSecondsRange.y);
                nextDecisionTime = Time.time + nextWaitSeconds;
                return;
            }

            if (state == State.ToExit)
            {
                if (isWalkingToSpawnForInvasion)
                {
                    if (HasArrived())
                    {
                        isWalkingToSpawnForInvasion = false;
                        isWaitingAtSpawnForInvasion = true;
                        spawnWaitEndTime = Time.time + 10.0f;
                        if (agent != null && agent.enabled && agent.isOnNavMesh)
                        {
                            agent.isStopped = true;
                        }
                        PlayRandomAnimation(madAnimationStates);
                        MarketSfxPlayer.PlayAtPoint(
                            transform.position,
                            "16_Own_Recordings",
                            "foley_table_hit_02",
                            volume: 0.95f,
                            minDistance: 8f,
                            maxDistance: 32f,
                            cooldownKey: $"table_hit2_{GetInstanceID()}",
                            cooldownSeconds: 0.6f);
                    }
                    return;
                }

                if (isWaitingAtSpawnForInvasion)
                {
                    if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
                    {
                        // In multiplayer, only the Host (Server) determines the invasion trigger when timer expires
                        if (Unity.Netcode.NetworkManager.Singleton.IsServer)
                        {
                            if (Time.time >= spawnWaitEndTime && !invasionRequested)
                            {
                                invasionRequested = true;

                                var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                                var localPlayer = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                                var rpcCaller = localPlayer;
                                if (rpcCaller == null && players.Length > 0)
                                {
                                    rpcCaller = players[0];
                                }

                                if (rpcCaller != null)
                                {
                                    // Find the closest player to target
                                    Market.Networking.NetworkPlayerController closestPlayer = rpcCaller;
                                    float closestDist = float.PositiveInfinity;
                                    foreach (var p in players)
                                    {
                                        if (p != null)
                                        {
                                            float d = Vector3.Distance(transform.position, p.transform.position);
                                            if (d < closestDist)
                                            {
                                                closestDist = d;
                                                closestPlayer = p;
                                            }
                                        }
                                    }
                                    rpcCaller.RequestInvasionServerRpc((int)gang, closestPlayer.NetworkObjectId);
                                }
                            }
                        }
                    }
                    else
                    {
                        // Singleplayer behavior
                        if (Time.time >= spawnWaitEndTime)
                        {
                            isWaitingAtSpawnForInvasion = false;
                            var manager = MarketGangInvasionManager.Instance;
                            if (manager == null)
                            {
                                manager = FindAnyObjectByType<MarketGangInvasionManager>();
                            }
                            if (manager == null)
                            {
                                GameObject go = new GameObject("MarketGangInvasionManager");
                                manager = go.AddComponent<MarketGangInvasionManager>();
                            }
                            if (manager != null)
                            {
                                manager.StartInvasion(this);
                                return;
                            }
                            Destroy(gameObject);
                        }
                    }
                    return;
                }

                if (HasArrived())
                {
                    if (!reachedEntryOnExit && entryPoint != null)
                    {
                        reachedEntryOnExit = true;
                        Vector3 finalExitPos = GetExitPosition(out bool hasExit);
                        Debug.Log($"[MarketCustomerAgent] {name} reached entryPoint on exit route. Routing to final exitPos: {finalExitPos}");
                        if (hasExit && TrySetDestination(finalExitPos))
                        {
                            return;
                        }
                    }

                    Destroy(gameObject);
                }
                return;
            }

            TrackStuck();
            if (Time.time < nextDecisionTime) return;
            if (HasPathFailed())
            {
                HandlePathFailed();
                return;
            }
            if (!HasArrived()) return;

            if (state == State.ToShelf)
            {
                state = State.PauseAtShelf;
                shelfPauseEndTime = Time.time + Mathf.Max(0f, shelfPauseSeconds);
                if (agent != null && agent.enabled)
                {
                    agent.isStopped = true;
                    agent.updateRotation = false;
                }
                PlayRandomAnimation(grabAnimationStates);
                return;
            }

            if (state == State.ToCheckoutSlot)
            {
                state = State.InCheckoutQueue;
                hasDestination = false;
                if (agent != null && agent.enabled)
                {
                    if (agent.isOnNavMesh) agent.isStopped = true;
                    agent.updateRotation = false;
                }

                CapsuleCollider cap = GetComponent<CapsuleCollider>();
                if (cap != null) cap.isTrigger = true;

                return;
            }

            float waitSeconds = Random.Range(waitSecondsRange.x, waitSecondsRange.y);
            nextDecisionTime = Time.time + waitSeconds;

            switch (state)
            {
                case State.ToEntry:
                    state = State.Decide;
                    DecideAfterEntry();
                    return;

                case State.ToStartWaypoint:
                case State.FollowWaypoints:
                    ContinuePlannedWaypoints();
                    return;

                case State.ToShelf:
                    CompleteShelfVisit();
                    return;
                case State.InCheckoutQueue:
                    return;
                case State.ToExit:
                    return;

                case State.Roam:
                    if (graph != null)
                    {
                        currentWaypoint = graph.GetNearestWaypoint(transform.position);
                        MoveToNextShelfOrIdle();
                        return;
                    }

                    StartRoam();
                    return;
            }
        }






        private Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform result = FindChildRecursive(parent.GetChild(i), name);
                if (result != null) return result;
            }
            return null;
        }

        public void SpawnStick()
        {
            if (stickPrefab == null) return;

            Transform existing = FindChildRecursive(transform, "SpawnedStickInstance");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            if (spawnedStickInstance != null) return;

            Transform hand = handBoneOverride;
            if (hand == null)
            {
                if (!string.IsNullOrEmpty(handBoneName))
                {
                    hand = FindChildRecursive(transform, handBoneName);
                }
            }

            if (hand == null)
            {
                string[] commonNames = { 
                    "Hand2", "Hand1", "RightHand", "mixamorig:RightHand", 
                    "mixamorig:Hand_R", "hand_R", "Hand_R", "Bip001 R Hand", 
                    "R_hand", "right_hand", "Hand.R" 
                };
                foreach (string name in commonNames)
                {
                    hand = FindChildRecursive(transform, name);
                    if (hand != null) break;
                }
            }

            if (hand == null)
            {
                hand = FindHandBoneDynamically(transform);
            }

            if (hand == null) hand = transform;

            spawnedStickInstance = Instantiate(stickPrefab, hand);
            spawnedStickInstance.name = "SpawnedStickInstance";
            spawnedStickInstance.transform.localPosition = stickPositionOffset;
            spawnedStickInstance.transform.localRotation = Quaternion.Euler(stickRotationOffset);

            // Disable physics/colliders while attached to the hand to prevent joint warping/crooked arms
            foreach (var rb in spawnedStickInstance.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            foreach (var col in spawnedStickInstance.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
            foreach (var joint in spawnedStickInstance.GetComponentsInChildren<Joint>(true))
            {
                Destroy(joint);
            }

            // Match prefab scale
            Vector3 prefabScale = stickPrefab.transform.localScale;
            Vector3 handScale = hand.lossyScale;
            spawnedStickInstance.transform.localScale = new Vector3(
                handScale.x > 0.0001f ? prefabScale.x / handScale.x : prefabScale.x,
                handScale.y > 0.0001f ? prefabScale.y / handScale.y : prefabScale.y,
                handScale.z > 0.0001f ? prefabScale.z / handScale.z : prefabScale.z
            );
        }

        public void DestroyStick()
        {
            if (spawnedStickInstance != null)
            {
                Destroy(spawnedStickInstance);
                spawnedStickInstance = null;
            }
        }

        public void DestroyCurrentWeapon()
        {
            if (spawnedWeaponInstance != null)
            {
                Destroy(spawnedWeaponInstance);
                spawnedWeaponInstance = null;
            }
            DestroyStick();
            DestroyGun();
        }

        public void SpawnCombatWeapon(bool isTwoHanded, GameObject prefab)
        {
            if (prefab == null) return;
            DestroyCurrentWeapon();

            HasTwoHandedWeapon = isTwoHanded;

            Transform hand = handBoneOverride;
            if (hand == null)
            {
                if (!string.IsNullOrEmpty(handBoneName))
                {
                    hand = FindChildRecursive(transform, handBoneName);
                }
            }

            if (hand == null)
            {
                string[] commonNames = { 
                    "Hand2", "Hand1", "RightHand", "mixamorig:RightHand", 
                    "mixamorig:Hand_R", "hand_R", "Hand_R", "Bip001 R Hand", 
                    "R_hand", "right_hand", "Hand.R" 
                };
                foreach (string name in commonNames)
                {
                    hand = FindChildRecursive(transform, name);
                    if (hand != null) break;
                }
            }

            if (hand == null)
            {
                hand = FindHandBoneDynamically(transform);
            }

            if (hand == null) hand = transform;

            spawnedWeaponInstance = Instantiate(prefab, hand);
            spawnedWeaponInstance.name = "SpawnedWeaponInstance";
            spawnedWeaponInstance.transform.localPosition = combatWeaponPositionOffset;
            spawnedWeaponInstance.transform.localRotation = Quaternion.Euler(combatWeaponRotationOffset);

            // Disable physics/colliders while attached to the hand to prevent joint warping/crooked arms
            foreach (var rb in spawnedWeaponInstance.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            foreach (var col in spawnedWeaponInstance.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
            foreach (var joint in spawnedWeaponInstance.GetComponentsInChildren<Joint>(true))
            {
                Destroy(joint);
            }

            // Match prefab scale
            Vector3 prefabScale = prefab.transform.localScale;
            Vector3 handScale = hand.lossyScale;
            spawnedWeaponInstance.transform.localScale = new Vector3(
                handScale.x > 0.0001f ? prefabScale.x / handScale.x : prefabScale.x,
                handScale.y > 0.0001f ? prefabScale.y / handScale.y : prefabScale.y,
                handScale.z > 0.0001f ? prefabScale.z / handScale.z : prefabScale.z
            );
        }

        private void OnDrawGizmos()
        {
            if (showDashRangeGizmo)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(transform.position, grabberDashRange);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (spawnedGunInstance != null)
            {
                spawnedGunInstance.transform.localPosition = revolverPositionOffset;
                spawnedGunInstance.transform.localRotation = Quaternion.Euler(revolverRotationOffset);
            }
            if (spawnedStickInstance != null)
            {
                spawnedStickInstance.transform.localPosition = stickPositionOffset;
                spawnedStickInstance.transform.localRotation = Quaternion.Euler(stickRotationOffset);
            }
            if (spawnedWeaponInstance != null)
            {
                spawnedWeaponInstance.transform.localPosition = combatWeaponPositionOffset;
                spawnedWeaponInstance.transform.localRotation = Quaternion.Euler(combatWeaponRotationOffset);
            }
        }
#endif
    }
}
