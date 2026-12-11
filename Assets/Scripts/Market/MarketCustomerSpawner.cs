using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

namespace Market
{
    public sealed class MarketCustomerSpawner : MonoBehaviour
    {
        [SerializeField] private MarketCustomerAgent customerPrefab;
        public MarketCustomerAgent CustomerPrefab => customerPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private MarketGraph graph;

        [Header("Entry Flow")]
        [SerializeField] private Transform marketEntryPoint;
        public Transform MarketEntryPoint => marketEntryPoint;
        [SerializeField] private List<int> startWaypointIds = new();
        [SerializeField] private bool useForcedStartId = true;
        [SerializeField] private int forcedStartWaypointId = 1;

        [Header("Spawning")]
        [SerializeField] private bool spawnOnStart = true;
        [SerializeField] private float spawnIntervalSeconds = 4f;
        [SerializeField] private int maxAlive = 5;
        [SerializeField] private int customerPhysicsLayer = 2;
        [SerializeField] private bool ignoreCustomerCustomerCollision = true;
        [SerializeField] private float spawnNavMeshSampleDistance = 6f;

        private readonly List<MarketCustomerAgent> alive = new();
        private readonly Dictionary<MarketCustomerAgent, Collider[]> collidersByCustomer = new();
        private float nextSpawnTime;

        private void Start()
        {
            if (spawnPoint == null) spawnPoint = transform;
            nextSpawnTime = Time.time + Mathf.Max(0f, spawnIntervalSeconds);

            if (ignoreCustomerCustomerCollision)
            {
                Physics.IgnoreLayerCollision(customerPhysicsLayer, customerPhysicsLayer, true);
            }

            if (FindObjectOfType<MarketEventManager>() == null)
            {
                GameObject go = new GameObject("MarketEventManager");
                go.AddComponent<MarketEventManager>();
            }
        }

        private void Update()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                if (alive[i] == null)
                {
                    alive.RemoveAt(i);
                    continue;
                }
            }

            // In multiplayer, only the Server/Host should execute the spawning updates
            if (NetworkManager.Singleton != null)
            {
                if (!NetworkManager.Singleton.IsListening) return;
                if (!NetworkManager.Singleton.IsServer) return;
            }

            if (!spawnOnStart) return;
            if (customerPrefab == null) return;
            if (marketEntryPoint == null) return;
            if (alive.Count >= maxAlive) return;
            if (Time.time < nextSpawnTime) return;

            SpawnOne();
            nextSpawnTime = Time.time + Mathf.Max(0.1f, spawnIntervalSeconds);
        }

        public int GetCustomerIndex(MarketCustomerAgent agent) => alive.IndexOf(agent);
        public MarketCustomerAgent GetCustomerByIndex(int index) => (index >= 0 && index < alive.Count) ? alive[index] : null;

        [ContextMenu("Market/Customers/Spawn One")]
        public void SpawnOne()
        {
            int seed = Random.Range(0, 10000000);
            int forcedStartId = useForcedStartId ? forcedStartWaypointId : -1;

            // Spawn locally using the seed
            MarketCustomerAgent agent = SpawnOneWithSeed(seed, forcedStartId, false);
            if (agent == null) return;

            // Determine if they are a robber on the Host
            bool isRobber = false;
            MarketEventManager eventManager = MarketEventManager.Instance;
            if (eventManager != null && eventManager.IsRobberPending && agent.Gang == eventManager.PendingRobberGang)
            {
                agent.MarkAsRobber();
                eventManager.ConsumePendingRobber();
                isRobber = true;
            }

            // Sync spawn to clients in multiplayer
            if (NetworkManager.Singleton != null && 
                NetworkManager.Singleton.IsListening && 
                NetworkManager.Singleton.IsServer)
            {
                var localPlayer = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (localPlayer != null)
                {
                    localPlayer.RequestSpawnCustomerServerRpc(seed, forcedStartId, isRobber, (int)agent.Gang);
                }
            }
        }

        public MarketCustomerAgent SpawnOneWithSeed(int seed, int forcedStartId, bool forceRobber, int forcedGangIndex = -1)
        {
            if (customerPrefab == null) return null;
            if (spawnPoint == null) spawnPoint = transform;

            MarketCustomerAgent agent = Instantiate(customerPrefab, spawnPoint.position, spawnPoint.rotation);
            if (forcedGangIndex >= 0)
            {
                agent.SetGang((MarketGang)forcedGangIndex);
            }
            else
            {
                AssignGang(agent);
            }

            // Initialize deterministic random state using the seed AFTER gang has been assigned
            Random.State oldState = Random.state;
            Random.InitState(seed);

            if (forceRobber)
            {
                agent.MarkAsRobber();
                MarketEventManager eventManager = MarketEventManager.Instance;
                if (eventManager != null)
                {
                    eventManager.ConsumePendingRobber();
                }
            }
            
            CustomerAppearanceRandomizer randomizer = agent.GetComponent<CustomerAppearanceRandomizer>();
            if (randomizer != null)
            {
                randomizer.InitializeAppearance();
            }

            SetLayerRecursively(agent.gameObject, customerPhysicsLayer);
            TryWarpToNavMesh(agent);

            if (graph == null)
            {
                MarketGraph[] graphs = FindObjectsByType<MarketGraph>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                graph = graphs != null && graphs.Length > 0 ? graphs[0] : null;
            }
            if (graph != null && !graph.IsBuilt) graph.Build();

            List<int> idsToUse = startWaypointIds;
            if (forcedStartId >= 0)
            {
                idsToUse = new List<int>(1) { forcedStartId };
            }

            agent.Configure(graph, marketEntryPoint, idsToUse, GenerateWishList());

            IgnoreCustomerCollisions(agent);
            alive.Add(agent);

            // Restore the original random state
            Random.state = oldState;

            return agent;
        }

        public void SpawnCustom(bool forceRobber, MarketGang forceGang)
        {
            if (customerPrefab == null) return;
            if (spawnPoint == null) spawnPoint = transform;

            MarketCustomerAgent agent = Instantiate(customerPrefab, spawnPoint.position, spawnPoint.rotation);
            agent.SetGang(forceGang);

            if (forceRobber)
            {
                agent.MarkAsRobber();
            }
            
            CustomerAppearanceRandomizer randomizer = agent.GetComponent<CustomerAppearanceRandomizer>();
            if (randomizer != null)
            {
                randomizer.InitializeAppearance();
            }

            SetLayerRecursively(agent.gameObject, customerPhysicsLayer);
            TryWarpToNavMesh(agent);

            if (graph == null)
            {
                MarketGraph[] graphs = FindObjectsByType<MarketGraph>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                graph = graphs != null && graphs.Length > 0 ? graphs[0] : null;
            }
            if (graph != null && !graph.IsBuilt) graph.Build();

            List<int> idsToUse = startWaypointIds;
            if (useForcedStartId)
            {
                idsToUse = new List<int>(1) { forcedStartWaypointId };
                if (forcedStartWaypointId > 0 && graph != null && graph.GetWaypoint(forcedStartWaypointId) == null)
                {
                    Debug.LogError($"MarketCustomerSpawner: forcedStartWaypointId={forcedStartWaypointId} bulunamadı. Waypoint objesi inactive/disable olabilir, ID farklı olabilir veya duplicate ID olabilir.", graph);
                }
            }

            agent.Configure(graph, marketEntryPoint, idsToUse, GenerateWishList());

            IgnoreCustomerCollisions(agent);
            alive.Add(agent);
        }

        private void AssignGang(MarketCustomerAgent customer)
        {
            if (customer == null) return;

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            if (rep == null) return;

            int gangCount = System.Enum.GetValues(typeof(MarketGang)).Length;
            if (gangCount <= 0) return;

            float total = 0f;
            float[] weights = new float[gangCount];
            for (int i = 0; i < gangCount; i++)
            {
                float w = rep.GetSpawnMultiplier((MarketGang)i);
                w = Mathf.Max(0f, w);
                weights[i] = w;
                total += w;
            }

            if (total <= 0.0001f)
            {
                return;
            }

            float r = Random.value * total;
            for (int i = 0; i < gangCount; i++)
            {
                r -= weights[i];
                if (r <= 0f)
                {
                    customer.SetGang((MarketGang)i);
                    return;
                }
            }
        }

        private void TryWarpToNavMesh(MarketCustomerAgent customer)
        {
            if (customer == null) return;
            NavMeshAgent nav = customer.GetComponent<NavMeshAgent>();
            if (nav == null) return;
            if (!nav.enabled) return;
            if (nav.isOnNavMesh) return;

            if (NavMesh.SamplePosition(customer.transform.position, out NavMeshHit hit, spawnNavMeshSampleDistance, NavMesh.AllAreas))
            {
                nav.Warp(hit.position);
            }
        }

        private void IgnoreCustomerCollisions(MarketCustomerAgent newCustomer)
        {
            if (newCustomer == null) return;

            Collider[] newColliders = GetCustomerColliders(newCustomer);
            if (newColliders == null || newColliders.Length == 0) return;

            for (int i = 0; i < alive.Count; i++)
            {
                MarketCustomerAgent existing = alive[i];
                if (existing == null) continue;

                Collider[] existingColliders = GetCustomerColliders(existing);
                if (existingColliders == null || existingColliders.Length == 0) continue;

                for (int a = 0; a < newColliders.Length; a++)
                {
                    Collider ca = newColliders[a];
                    if (ca == null) continue;
                    for (int b = 0; b < existingColliders.Length; b++)
                    {
                        Collider cb = existingColliders[b];
                        if (cb == null) continue;
                        Physics.IgnoreCollision(ca, cb, true);
                    }
                }
            }
        }

        private Collider[] GetCustomerColliders(MarketCustomerAgent customer)
        {
            if (customer == null) return null;
            if (collidersByCustomer.TryGetValue(customer, out Collider[] cached) && cached != null) return cached;

            Collider[] colliders = customer.GetComponentsInChildren<Collider>(true);
            collidersByCustomer[customer] = colliders;
            return colliders;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;

            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                if (child == null) continue;
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private List<MarketCustomerAgent.ProductRequest> GenerateWishList()
        {
            var shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            
            // Sort shelves by name and position to guarantee deterministic order across all clients
            if (shelves != null)
            {
                System.Array.Sort(shelves, (a, b) =>
                {
                    if (a == null || b == null) return 0;
                    int nameCompare = string.Compare(a.name, b.name, System.StringComparison.Ordinal);
                    if (nameCompare != 0) return nameCompare;
                    return a.transform.position.sqrMagnitude.CompareTo(b.transform.position.sqrMagnitude);
                });
            }

            var pool = new List<MarketCustomerAgent.ProductRequest>();
            var shelfPool = new List<MarketShelfPoint>();
            var shelfUnique = new HashSet<MarketShelfPoint>();

            for (int i = 0; i < shelves.Length; i++)
            {
                MarketShelfPoint shelf = shelves[i];
                if (shelf == null) continue;

                if (shelfUnique.Add(shelf))
                {
                    shelfPool.Add(shelf);
                }

                var products = shelf.Products;
                for (int p = 0; p < products.Count; p++)
                {
                    var entry = products[p];
                    if (entry == null) continue;
                    string name = entry.ProductName;
                    if (string.IsNullOrWhiteSpace(name)) name = $"Item {p + 1}";
                    pool.Add(new MarketCustomerAgent.ProductRequest(shelf, p, shelf.Category, name));
                }
            }

            int targetCount = Random.Range(1, 7);
            if (pool.Count == 0)
            {
                if (shelfPool.Count == 0) return new List<MarketCustomerAgent.ProductRequest>();
                if (targetCount > shelfPool.Count) targetCount = shelfPool.Count;

                for (int i = 0; i < targetCount; i++)
                {
                    int pick = Random.Range(i, shelfPool.Count);
                    (shelfPool[i], shelfPool[pick]) = (shelfPool[pick], shelfPool[i]);
                }

                var result = new List<MarketCustomerAgent.ProductRequest>(targetCount);
                for (int i = 0; i < targetCount; i++)
                {
                    MarketShelfPoint shelf = shelfPool[i];
                    result.Add(new MarketCustomerAgent.ProductRequest(shelf, -1, shelf.Category, $"{shelf.Category.ToDisplayName()} Item"));
                }
                return result;
            }

            if (targetCount > pool.Count) targetCount = pool.Count;

            for (int i = 0; i < targetCount; i++)
            {
                int pick = Random.Range(i, pool.Count);
                (pool[i], pool[pick]) = (pool[pick], pool[i]);
            }

            pool.RemoveRange(targetCount, pool.Count - targetCount);
            return pool;
        }
    }
}
