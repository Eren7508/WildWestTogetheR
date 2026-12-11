using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Market
{
    public sealed class MarketProductionStation : MonoBehaviour
    {
        [Serializable]
        public sealed class WeaponOffer
        {
            [SerializeField] private string productName;
            [SerializeField] private float buyReadyCostUsd = 200f;
            [SerializeField] private float buyPartsCostUsd = 120f;
            [SerializeField, Range(0f, 1f)] private float craftSuccessChance = 0.65f;
            [SerializeField] private float deliveryDelaySeconds = 10f;
            [SerializeField] private float courierDeliveryDelaySeconds = 60f;
            [SerializeField] private int amountPerOrder = 1;
            [SerializeField] private GameObject readyShipmentPrefab;
            [SerializeField] private GameObject partsShipmentPrefab;
            [SerializeField] private GameObject previewPrefab;
            [SerializeField] private float previewYawOffsetDegrees;
            [SerializeField] private Sprite buttonIconSprite;
            [SerializeField] private bool buttonIconFillArea = true;
            [SerializeField] private Vector4 buttonIconPadding = Vector4.zero;
            [SerializeField] private Vector2 buttonIconScale = Vector2.one;

            public string ProductName => productName;
            public float BuyReadyCostUsd => Mathf.Max(0f, buyReadyCostUsd);
            public float BuyPartsCostUsd => Mathf.Max(0f, buyPartsCostUsd);
            public float CraftSuccessChance => Mathf.Clamp01(craftSuccessChance);
            public float DeliveryDelaySeconds => Mathf.Max(0f, deliveryDelaySeconds);
            public float CourierDeliveryDelaySeconds => Mathf.Max(0f, courierDeliveryDelaySeconds);
            public int AmountPerOrder => Mathf.Max(1, amountPerOrder);
            public GameObject ReadyShipmentPrefab => readyShipmentPrefab;
            public GameObject PartsShipmentPrefab => partsShipmentPrefab;
            public GameObject PreviewPrefab => previewPrefab;
            public float PreviewYawOffsetDegrees => previewYawOffsetDegrees;
            public Sprite ButtonIconSprite => buttonIconSprite;
            public bool ButtonIconFillArea => buttonIconFillArea;
            public Vector4 ButtonIconPadding => buttonIconPadding;
            public Vector2 ButtonIconScale => buttonIconScale;
        }

        [Header("Station")]
        [SerializeField] private Transform interactPoint;
        [SerializeField] private Transform deliverySpawnPoint;
        [SerializeField] private float interactDistance = 1.75f;
        [SerializeField] private List<WeaponOffer> offers = new();

        [Header("Courier Delivery (Ready Order)")]
        [SerializeField] private bool useCourierDeliveryForReadyOrders;
        [SerializeField] private GameObject courierPrefab;
        [SerializeField] private Transform courierNpc;
        [SerializeField] private Transform courierSpawnPoint;
        [SerializeField] private Transform courierEnterStorePoint;
        [SerializeField] private Transform courierExitPoint;
        [SerializeField] private float courierArriveDistance = 0.35f;
        [SerializeField] private float courierMoveSpeed = 2.25f;
        [SerializeField] private bool courierUseNavMeshAgent;
        [SerializeField] private bool spawnCourierPerDelivery = true;
        [SerializeField] private float courierConsolidationWaitSeconds = 10f;
        [SerializeField] private float courierDeliveryDelaySeconds = 60f;
        [SerializeField] private float courierPlaceIntervalSeconds = 1f;
        [SerializeField] private float courierPlaceBounceDurationSeconds = 0.5f;
        [SerializeField] private float courierPlaceBounceScaleMultiplier = 1.06f;
        [SerializeField] private bool destroySpawnedCourierOnExit = true;
        [SerializeField] private Transform courierDropPointsRoot;
        [SerializeField] private List<Transform> courierDropPoints = new();

        private readonly Dictionary<string, int> partsByProduct = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<CourierOrder> courierOrders = new();
        private Coroutine courierRoutine;
        private int courierNextDropIndex;
        private float courierNextDispatchTime = -1f;

        public float InteractDistance => interactDistance;
        public IReadOnlyList<WeaponOffer> Offers => offers;
        public Vector3 ReferencePosition => interactPoint != null ? interactPoint.position : transform.position;

        public bool TryGetCourierOrdersStatusLines(out List<string> lines)
        {
            if (courierOrders == null || courierOrders.Count == 0)
            {
                lines = null;
                return false;
            }

            lines = new List<string>(courierOrders.Count);

            float now = Time.time;
            float consolidate = Mathf.Max(0f, courierConsolidationWaitSeconds);
            float dispatch = courierNextDispatchTime;

            for (int i = 0; i < courierOrders.Count; i++)
            {
                CourierOrder o = courierOrders[i];
                if (o == null || o.Offer == null) continue;
                string n = o.Offer.ProductName;
                if (string.IsNullOrWhiteSpace(n)) continue;

                float remaining;
                if (dispatch > 0f && o.ReadyTime <= dispatch)
                {
                    remaining = Mathf.Max(0f, dispatch - now);
                }
                else
                {
                    remaining = Mathf.Max(0f, (o.ReadyTime - now) + consolidate);
                }

                int sec = Mathf.Max(0, Mathf.CeilToInt(remaining));
                lines.Add($"{n.Trim()}  Remaining time: {sec} seconds");
            }

            return lines.Count > 0;
        }

        public bool IsInRange(Vector3 playerPosition)
        {
            Vector3 p = interactPoint != null ? interactPoint.position : transform.position;
            float max = Mathf.Max(0.01f, interactDistance);
            return (playerPosition - p).sqrMagnitude <= (max * max);
        }

        public bool TryOrderReady(string productName, out string message)
        {
            message = null;
            if (!TryGetOffer(productName, out WeaponOffer offer))
            {
                message = "Item not found.";
                return false;
            }

            if (offer.ReadyShipmentPrefab == null)
            {
                message = "Ready shipment prefab missing.";
                return false;
            }

            if (useCourierDeliveryForReadyOrders && !HasCourierConfiguration(out string courierError))
            {
                message = courierError;
                return false;
            }

            if (!MarketPaymentUI.TrySpendCashUsd(offer.BuyReadyCostUsd))
            {
                message = "Not enough cash.";
                return false;
            }

            if (useCourierDeliveryForReadyOrders)
            {
                EnqueueCourierOrder(offer, offer.AmountPerOrder);
                message = "Order placed (courier delivery).";
                return true;
            }

            StartCoroutine(SpawnShipmentAfterDelay(offer.ReadyShipmentPrefab, MarketShipmentPackage.ShipmentType.ReadyWeapon, offer, offer.AmountPerOrder));
            message = "Order placed.";
            return true;
        }

        public bool TryOrderParts(string productName, out string message)
        {
            message = null;
            if (!TryGetOffer(productName, out WeaponOffer offer))
            {
                message = "Item not found.";
                return false;
            }

            if (offer.PartsShipmentPrefab == null)
            {
                message = "Parts shipment prefab missing.";
                return false;
            }

            if (!MarketPaymentUI.TrySpendCashUsd(offer.BuyPartsCostUsd))
            {
                message = "Not enough cash.";
                return false;
            }

            StartCoroutine(SpawnShipmentAfterDelay(offer.PartsShipmentPrefab, MarketShipmentPackage.ShipmentType.Parts, offer, offer.AmountPerOrder));
            message = "Parts ordered.";
            return true;
        }

        public bool TryDeliverParts(MarketShipmentPackage pkg, out string message)
        {
            message = null;
            if (pkg == null)
            {
                message = "No package.";
                return false;
            }

            if (pkg.Type != MarketShipmentPackage.ShipmentType.Parts)
            {
                message = "Not parts.";
                return false;
            }

            string key = string.IsNullOrWhiteSpace(pkg.ProductName) ? null : pkg.ProductName.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                message = "Unknown parts.";
                return false;
            }

            int add = Mathf.Max(1, pkg.Amount);
            if (partsByProduct.TryGetValue(key, out int existing))
            {
                partsByProduct[key] = existing + add;
            }
            else
            {
                partsByProduct.Add(key, add);
            }

            message = "Parts delivered.";
            return true;
        }

        public bool CanCraft(string productName)
        {
            if (!TryGetOffer(productName, out WeaponOffer offer)) return false;
            string key = string.IsNullOrWhiteSpace(offer.ProductName) ? null : offer.ProductName.Trim();
            if (string.IsNullOrWhiteSpace(key)) return false;
            return partsByProduct.TryGetValue(key, out int count) && count >= offer.AmountPerOrder;
        }

        public bool TryCraft(string productName, out bool success, out string message)
        {
            success = false;
            message = null;

            if (!TryGetOffer(productName, out WeaponOffer offer))
            {
                message = "Item not found.";
                return false;
            }

            if (offer.ReadyShipmentPrefab == null)
            {
                message = "Ready shipment prefab missing.";
                return false;
            }

            string key = string.IsNullOrWhiteSpace(offer.ProductName) ? null : offer.ProductName.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                message = "Invalid item.";
                return false;
            }

            if (!partsByProduct.TryGetValue(key, out int count) || count < offer.AmountPerOrder)
            {
                message = "Not enough parts.";
                return false;
            }

            partsByProduct[key] = Mathf.Max(0, count - offer.AmountPerOrder);

            float roll = UnityEngine.Random.value;
            success = roll <= offer.CraftSuccessChance;
            if (!success)
            {
                message = "Craft failed.";
                return true;
            }

            StartCoroutine(SpawnShipmentAfterDelay(offer.ReadyShipmentPrefab, MarketShipmentPackage.ShipmentType.ReadyWeapon, offer, offer.AmountPerOrder));
            message = "Craft success.";
            return true;
        }

        public int GetPartsCount(string productName)
        {
            if (string.IsNullOrWhiteSpace(productName)) return 0;
            string key = productName.Trim();
            return partsByProduct.TryGetValue(key, out int count) ? Mathf.Max(0, count) : 0;
        }

        private bool TryGetOffer(string productName, out WeaponOffer offer)
        {
            offer = null;
            if (offers == null) return false;
            if (string.IsNullOrWhiteSpace(productName)) return false;

            string key = productName.Trim();
            for (int i = 0; i < offers.Count; i++)
            {
                WeaponOffer o = offers[i];
                if (o == null) continue;
                if (string.IsNullOrWhiteSpace(o.ProductName)) continue;
                if (!string.Equals(o.ProductName.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                offer = o;
                return true;
            }

            return false;
        }

        private IEnumerator SpawnShipmentAfterDelay(GameObject prefab, MarketShipmentPackage.ShipmentType type, WeaponOffer offer, int amount)
        {
            float delay = offer != null ? offer.DeliveryDelaySeconds : 0f;
            if (delay > 0f) yield return new WaitForSeconds(delay);

            Transform spawn = deliverySpawnPoint != null ? deliverySpawnPoint : (interactPoint != null ? interactPoint : transform);
            GameObject go = Instantiate(prefab, spawn.position, spawn.rotation);
            MarketShipmentPackage pkg = go.GetComponent<MarketShipmentPackage>();
            if (pkg == null) pkg = go.AddComponent<MarketShipmentPackage>();
            string name = offer != null ? offer.ProductName : null;
            Sprite icon = offer != null ? offer.ButtonIconSprite : null;
            pkg.Configure(type, name, amount, icon);
        }

        private sealed class CourierOrder
        {
            public readonly WeaponOffer Offer;
            public readonly int Amount;
            public readonly float ReadyTime;

            public CourierOrder(WeaponOffer offer, int amount, float readyTime)
            {
                Offer = offer;
                Amount = amount;
                ReadyTime = readyTime;
            }
        }

        private void EnqueueCourierOrder(WeaponOffer offer, int amount)
        {
            if (offer == null) return;
            int a = Mathf.Max(1, amount);
            float baseDelay = offer.CourierDeliveryDelaySeconds > 0.0001f ? offer.CourierDeliveryDelaySeconds : courierDeliveryDelaySeconds;
            float delay = Mathf.Max(0f, baseDelay);
            courierOrders.Add(new CourierOrder(offer, a, Time.time + delay));
            Debug.Log($"[MarketProductionStation] Courier order queued: {(offer.ProductName != null ? offer.ProductName.Trim() : "Item")} (x{a}) delivery in {delay:0.#}s");

            if (courierRoutine == null)
            {
                courierRoutine = StartCoroutine(CourierDeliveryRoutine());
            }
        }

        private IEnumerator CourierDeliveryRoutine()
        {
            while (courierOrders.Count > 0)
            {
                CourierOrder next = FindNextCourierOrder();
                if (next == null || next.Offer == null || next.Offer.ReadyShipmentPrefab == null)
                {
                    RemoveCourierOrder(next);
                    continue;
                }

                float now = Time.time;
                float nextReady = next.ReadyTime;
                if (now < nextReady)
                {
                    courierNextDispatchTime = -1f;
                    yield return new WaitForSeconds(nextReady - now);
                }

                float consolidate = Mathf.Max(0f, courierConsolidationWaitSeconds);
                courierNextDispatchTime = Time.time + consolidate;
                if (consolidate > 0f) yield return new WaitForSeconds(consolidate);

                float dispatchTime = Time.time;
                List<CourierOrder> batch = CollectReadyOrders(dispatchTime);
                courierNextDispatchTime = -1f;

                if (batch != null && batch.Count > 0)
                {
                    yield return DeliverCourierBatch(batch);
                }
            }

            courierRoutine = null;
        }

        private CourierOrder FindNextCourierOrder()
        {
            if (courierOrders == null || courierOrders.Count == 0) return null;
            CourierOrder best = null;
            float bestTime = float.PositiveInfinity;
            for (int i = 0; i < courierOrders.Count; i++)
            {
                CourierOrder o = courierOrders[i];
                if (o == null) continue;
                if (o.ReadyTime < bestTime)
                {
                    bestTime = o.ReadyTime;
                    best = o;
                }
            }
            return best;
        }

        private void RemoveCourierOrder(CourierOrder order)
        {
            if (order == null) return;
            if (courierOrders == null) return;
            courierOrders.Remove(order);
        }

        private List<CourierOrder> CollectReadyOrders(float dispatchTime)
        {
            if (courierOrders == null || courierOrders.Count == 0) return null;
            List<CourierOrder> batch = new();
            for (int i = courierOrders.Count - 1; i >= 0; i--)
            {
                CourierOrder o = courierOrders[i];
                if (o == null) { courierOrders.RemoveAt(i); continue; }
                if (o.Offer == null) { courierOrders.RemoveAt(i); continue; }
                if (o.Offer.ReadyShipmentPrefab == null) { courierOrders.RemoveAt(i); continue; }
                if (o.ReadyTime > dispatchTime) continue;
                batch.Add(o);
                courierOrders.RemoveAt(i);
            }
            return batch;
        }

        private IEnumerator DeliverCourierBatch(List<CourierOrder> batch)
        {
            if (batch == null || batch.Count == 0) yield break;

            Transform courier = ResolveOrSpawnCourier(out bool courierSpawned);
            if (courier == null)
            {
                Debug.LogWarning("[MarketProductionStation] Courier delivery is enabled, but courier could not be resolved/spawned. Packages will still spawn.");
            }
            else
            {
                Debug.Log($"[MarketProductionStation] Courier delivery started. Courier='{courier.name}', spawned={courierSpawned}, batchCount={batch.Count}");
            }

            if (courier != null)
            {
                if (courierSpawnPoint != null) courier.position = courierSpawnPoint.position;
                if (courierSpawnPoint != null) courier.rotation = courierSpawnPoint.rotation;

                if (courierEnterStorePoint != null)
                {
                    yield return MoveCourierTo(courier, courierEnterStorePoint.position);
                }
            }

            List<Transform> points = GetCourierDropPointsList();
            bool hasPoints = points != null && points.Count > 0;

            for (int b = 0; b < batch.Count; b++)
            {
                CourierOrder order = batch[b];
                if (order == null || order.Offer == null) continue;
                GameObject prefab = order.Offer.ReadyShipmentPrefab;
                if (prefab == null) continue;

                int total = Mathf.Max(1, order.Amount);
                for (int i = 0; i < total; i++)
                {
                    Transform drop = hasPoints ? points[courierNextDropIndex % points.Count] : null;
                    courierNextDropIndex = hasPoints ? (courierNextDropIndex + 1) : courierNextDropIndex;

                    if (drop != null)
                    {
                        if (courier != null) yield return MoveCourierTo(courier, drop.position);
                        SpawnReadyPackageAt(prefab, order.Offer, drop.position, drop.rotation, 1);
                        if (courier != null) yield return BounceScale(courier, courierPlaceBounceScaleMultiplier, courierPlaceBounceDurationSeconds);
                    }
                    else
                    {
                        Transform spawn = deliverySpawnPoint != null ? deliverySpawnPoint : (interactPoint != null ? interactPoint : transform);
                        Vector3 p = spawn.position + new Vector3(0.2f * i, 0f, 0f);
                        SpawnReadyPackageAt(prefab, order.Offer, p, spawn.rotation, 1);
                        if (courier != null) yield return BounceScale(courier, courierPlaceBounceScaleMultiplier, courierPlaceBounceDurationSeconds);
                    }

                    float gap = Mathf.Max(0f, courierPlaceIntervalSeconds);
                    if (gap > 0f) yield return new WaitForSeconds(gap);
                }
            }

            if (courier != null && courierExitPoint != null)
            {
                yield return MoveCourierTo(courier, courierExitPoint.position);
            }

            if (courierSpawned && destroySpawnedCourierOnExit && courier != null)
            {
                Destroy(courier.gameObject);
            }
        }

        private Transform ResolveOrSpawnCourier(out bool spawned)
        {
            spawned = false;

            if (spawnCourierPerDelivery && courierPrefab != null)
            {
                Transform sp = courierSpawnPoint != null ? courierSpawnPoint : transform;
                GameObject courierGo = Instantiate(courierPrefab, sp.position, sp.rotation);
                if (courierGo != null && !courierGo.activeSelf) courierGo.SetActive(true);
                spawned = true;
                return courierGo != null ? courierGo.transform : null;
            }

            if (courierNpc != null && IsSceneObject(courierNpc.gameObject))
            {
                if (!courierNpc.gameObject.activeSelf) courierNpc.gameObject.SetActive(true);
                return courierNpc;
            }

            if (courierPrefab == null) return null;
            Transform sp2 = courierSpawnPoint != null ? courierSpawnPoint : transform;
            GameObject courierGo2 = Instantiate(courierPrefab, sp2.position, sp2.rotation);
            if (courierGo2 != null && !courierGo2.activeSelf) courierGo2.SetActive(true);
            spawned = true;
            return courierGo2 != null ? courierGo2.transform : null;
        }

        private static bool IsSceneObject(GameObject go)
        {
            if (go == null) return false;
            var s = go.scene;
            return s.IsValid() && s.isLoaded;
        }

        private bool HasCourierConfiguration(out string error)
        {
            error = null;
            if (!useCourierDeliveryForReadyOrders) return true;

            if (courierPrefab == null && (courierNpc == null || !IsSceneObject(courierNpc.gameObject)))
            {
                error = "Courier is missing (assign Courier NPC or Courier Prefab).";
                return false;
            }

            if (courierSpawnPoint == null)
            {
                error = "Courier Spawn Point is missing.";
                return false;
            }

            if (courierEnterStorePoint == null)
            {
                error = "Courier Enter Store Point is missing.";
                return false;
            }

            if (courierExitPoint == null)
            {
                error = "Courier Exit Point is missing.";
                return false;
            }

            bool hasDropRoot = courierDropPointsRoot != null && courierDropPointsRoot.childCount > 0;
            bool hasDropRootSelf = courierDropPointsRoot != null;
            bool hasDropList = courierDropPoints != null && courierDropPoints.Count > 0;
            if (!hasDropRoot && !hasDropList)
            {
                if (hasDropRootSelf) return true;
                error = "Courier Drop Points are missing.";
                return false;
            }

            return true;
        }

        private List<Transform> GetCourierDropPointsList()
        {
            if (courierDropPoints != null && courierDropPoints.Count > 0) return courierDropPoints;
            if (courierDropPointsRoot == null) return courierDropPoints;

            if (courierDropPoints == null) courierDropPoints = new List<Transform>();
            courierDropPoints.Clear();

            if (courierDropPointsRoot.childCount == 0)
            {
                courierDropPoints.Add(courierDropPointsRoot);
                return courierDropPoints;
            }

            for (int i = 0; i < courierDropPointsRoot.childCount; i++)
            {
                Transform t = courierDropPointsRoot.GetChild(i);
                if (t != null) courierDropPoints.Add(t);
            }

            return courierDropPoints;
        }

        private IEnumerator MoveCourierTo(Transform courier, Vector3 worldPosition)
        {
            if (courier == null) yield break;

            if (!courierUseNavMeshAgent)
            {
                yield return MoveCourierDirect(courier, worldPosition);
                yield break;
            }

            NavMeshAgent agent = courier.GetComponent<NavMeshAgent>();
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                yield return MoveCourierDirect(courier, worldPosition);
                yield break;
            }

            Vector3 dest = worldPosition;
            if (NavMesh.SamplePosition(dest, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                dest = hit.position;
            }

            agent.isStopped = false;
            agent.SetDestination(dest);

            float arrive = Mathf.Max(0.05f, courierArriveDistance);
            while (true)
            {
                if (!agent.enabled || !agent.isOnNavMesh) break;
                if (agent.pathPending)
                {
                    yield return null;
                    continue;
                }
                if (agent.pathStatus == NavMeshPathStatus.PathInvalid) break;
                if (agent.remainingDistance <= arrive && agent.velocity.sqrMagnitude < 0.01f) break;
                yield return null;
            }
        }

        private IEnumerator MoveCourierDirect(Transform courier, Vector3 worldPosition)
        {
            if (courier == null) yield break;

            float arrive = Mathf.Max(0.01f, courierArriveDistance);
            float speed = Mathf.Max(0.01f, courierMoveSpeed);

            float timeout = Mathf.Max(2f, Vector3.Distance(courier.position, worldPosition) / speed + 5f);
            float endTime = Time.time + timeout;

            while (Vector3.Distance(courier.position, worldPosition) > arrive)
            {
                courier.position = Vector3.MoveTowards(courier.position, worldPosition, speed * Time.deltaTime);
                if (Time.time > endTime) break;
                yield return null;
            }

            courier.position = worldPosition;
        }

        private void SpawnReadyPackageAt(GameObject prefab, WeaponOffer offer, Vector3 position, Quaternion rotation, int amount)
        {
            GameObject go = Instantiate(prefab, position, rotation);
            MarketShipmentPackage pkg = go.GetComponent<MarketShipmentPackage>();
            if (pkg == null) pkg = go.AddComponent<MarketShipmentPackage>();
            string name = offer != null ? offer.ProductName : null;
            Sprite icon = offer != null ? offer.ButtonIconSprite : null;
            pkg.Configure(MarketShipmentPackage.ShipmentType.ReadyWeapon, name, Mathf.Max(1, amount), icon);
        }

        private static IEnumerator BounceScale(Transform t, float multiplier, float durationSeconds)
        {
            if (t == null) yield break;
            float d = Mathf.Max(0.01f, durationSeconds);
            float upTime = d * 0.5f;
            float downTime = d - upTime;
            float m = Mathf.Max(0.01f, multiplier);

            Vector3 baseScale = t.localScale;
            Vector3 peak = baseScale * m;

            float time = 0f;
            while (time < upTime)
            {
                time += Time.deltaTime;
                float a = Mathf.Clamp01(time / upTime);
                t.localScale = Vector3.LerpUnclamped(baseScale, peak, a);
                yield return null;
            }

            time = 0f;
            while (time < downTime)
            {
                time += Time.deltaTime;
                float a = Mathf.Clamp01(time / downTime);
                t.localScale = Vector3.LerpUnclamped(peak, baseScale, a);
                yield return null;
            }

            t.localScale = baseScale;
        }

        private void OnDrawGizmos()
        {
            Color prev = Gizmos.color;
            Gizmos.color = Color.yellow;
            const float r = 0.15f;

            if (courierSpawnPoint != null) Gizmos.DrawSphere(courierSpawnPoint.position, r);
            if (courierEnterStorePoint != null) Gizmos.DrawSphere(courierEnterStorePoint.position, r);
            if (courierExitPoint != null) Gizmos.DrawSphere(courierExitPoint.position, r);

            if (courierDropPointsRoot != null)
            {
                if (courierDropPointsRoot.childCount == 0)
                {
                    Gizmos.DrawSphere(courierDropPointsRoot.position, r);
                }
                for (int i = 0; i < courierDropPointsRoot.childCount; i++)
                {
                    Transform t = courierDropPointsRoot.GetChild(i);
                    if (t != null) Gizmos.DrawSphere(t.position, r);
                }
            }
            else if (courierDropPoints != null)
            {
                for (int i = 0; i < courierDropPoints.Count; i++)
                {
                    Transform p = courierDropPoints[i];
                    if (p == null) continue;
                    Gizmos.DrawSphere(p.position, r);
                }
            }
            Gizmos.color = prev;
        }
    }

    public sealed partial class MarketShipmentPackage : MonoBehaviour
    {
        public enum ShipmentType
        {
            ReadyWeapon = 0,
            Parts = 1,
        }

        [SerializeField] private ShipmentType shipmentType;
        [SerializeField] private string productName;
        [SerializeField] private int amount = 1;
        [SerializeField] private Sprite iconSprite;

        private Rigidbody cachedRb;
        private Collider[] cachedColliders;

        public ShipmentType Type => shipmentType;
        public string ProductName => productName;
        public int Amount => amount;
        public Sprite IconSprite => iconSprite;

        private void Awake()
        {
            cachedRb = GetComponent<Rigidbody>();
            cachedColliders = GetComponentsInChildren<Collider>(true);
        }

        public void Configure(ShipmentType type, string name, int count, Sprite icon = null)
        {
            shipmentType = type;
            productName = name;
            amount = Mathf.Max(1, count);
            iconSprite = icon;
        }

        public void AttachToCarryPoint(Transform carryPoint)
        {
            if (carryPoint == null) return;

            if (cachedRb == null) cachedRb = GetComponent<Rigidbody>();
            if (cachedColliders == null || cachedColliders.Length == 0) cachedColliders = GetComponentsInChildren<Collider>(true);

            if (cachedRb != null)
            {
                cachedRb.isKinematic = true;
                cachedRb.useGravity = false;
                cachedRb.linearVelocity = Vector3.zero;
                cachedRb.angularVelocity = Vector3.zero;
            }

            if (cachedColliders != null)
            {
                for (int i = 0; i < cachedColliders.Length; i++)
                {
                    Collider c = cachedColliders[i];
                    if (c == null) continue;
                    c.enabled = false;
                }
            }

            transform.SetParent(carryPoint, worldPositionStays: false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }
    }
}
