using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Market
{
    public sealed class MarketPlayerCargoCarrier : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField] private float interactDistance = 1.5f;
        [SerializeField] private Transform carryPoint;
        [SerializeField] private MarketProductionUI productionUI;
        [SerializeField] private float stationScanIntervalSeconds = 0.25f;
        [SerializeField] private float uiResolveIntervalSeconds = 1f;

        [Header("Carried Icon")]
        [SerializeField] private float carriedIconHeight = 1.85f;
        [SerializeField] private bool autoCarriedIconHeight = true;
        [SerializeField] private float autoCarriedIconPadding = 0.25f;
        [SerializeField] private float carriedIconScale = 0.35f;
        [SerializeField] private bool billboardCarriedIconToCamera = true;

        [Header("Station Stickiness")]
        [SerializeField] private float stationRangeMargin = 0.2f;
        [SerializeField] private float stationLoseGraceSeconds = 0.6f;
        [SerializeField, Range(0.1f, 1f)] private float stationSwitchHysteresisFactor = 0.8f;

        private MarketShipmentPackage carried;
        private Vector3 carriedPickupWorldPos;
        private MarketProductionStation activeStation;
        private float lastActiveStationInRangeTime;
        private float nextStationScanTime;
        private float nextUiResolveTime;
        private Transform carriedIconTransform;
        private SpriteRenderer carriedIconRenderer;

        private void Update()
        {
            var netPlayer = GetComponent<Market.Networking.NetworkPlayerController>();
            if (netPlayer != null && !netPlayer.IsOwner) return;

            if (IsInMenuScene())
            {
                if (productionUI != null) productionUI.Close();
                ClearCarriedIcon();
                return;
            }

            ResolveUIIfNeeded();
            ScanStationIfNeeded();
            UpdateProductionUI();

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame && productionUI != null && productionUI.IsOpen)
            {
                productionUI.Close();
                return;
            }

            if (kb.gKey.wasPressedThisFrame)
            {
                TryDropCarriedPackageNearPickup();
                return;
            }

            if (!kb.eKey.wasPressedThisFrame) return;

            if (carried == null)
            {
                TryPickupNearestPackage();
                return;
            }

            TryUseCarriedPackage();
        }

        private void LateUpdate()
        {
            if (carriedIconTransform == null) return;
            if (carriedIconRenderer == null || !carriedIconRenderer.enabled) return;

            UpdateCarriedIconTransform();

            if (!billboardCarriedIconToCamera) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 toCam = cam.transform.position - carriedIconTransform.position;
            if (toCam.sqrMagnitude < 0.0001f) return;
            carriedIconTransform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
        }

        private void ScanStationIfNeeded()
        {
            if (Time.unscaledTime < nextStationScanTime) return;
            nextStationScanTime = Time.unscaledTime + Mathf.Max(0.05f, stationScanIntervalSeconds);

            Vector3 pos = transform.position;

            if (activeStation != null)
            {
                if (IsInRangeWithMargin(activeStation, pos))
                {
                    lastActiveStationInRangeTime = Time.unscaledTime;
                }
                else
                {
                    float grace = Mathf.Max(0f, stationLoseGraceSeconds);
                    if (Time.unscaledTime - lastActiveStationInRangeTime <= grace)
                    {
                        return;
                    }
                }
            }

            MarketProductionStation[] stations = FindObjectsByType<MarketProductionStation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            MarketProductionStation best = null;
            float bestSqr = float.PositiveInfinity;

            for (int i = 0; i < stations.Length; i++)
            {
                MarketProductionStation s = stations[i];
                if (s == null) continue;
                if (!IsInRangeWithMargin(s, pos)) continue;

                float sqr = (s.ReferencePosition - pos).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = s;
            }

            if (activeStation != null && best != null && best != activeStation)
            {
                float currentSqr = (activeStation.ReferencePosition - pos).sqrMagnitude;
                float factor = Mathf.Clamp(stationSwitchHysteresisFactor, 0.1f, 1f);
                if (bestSqr >= currentSqr * factor)
                {
                    return;
                }
            }

            activeStation = best;
            if (activeStation != null) lastActiveStationInRangeTime = Time.unscaledTime;
        }

        private bool IsInRangeWithMargin(MarketProductionStation station, Vector3 playerPosition)
        {
            if (station == null) return false;
            Vector3 p = station.ReferencePosition;
            float max = Mathf.Max(0.01f, station.InteractDistance + Mathf.Max(0f, stationRangeMargin));
            return (playerPosition - p).sqrMagnitude <= (max * max);
        }

        private void UpdateProductionUI()
        {
            ResolveUIIfNeeded();
            if (productionUI == null) return;

            if (activeStation == null)
            {
                if (productionUI.IsOpen) productionUI.Close();
                return;
            }

            if (!productionUI.IsOpen || productionUI.Station != activeStation)
            {
                productionUI.Open(activeStation);
            }

            productionUI.Tick();
        }

        private void ResolveUIIfNeeded()
        {
            if (productionUI != null) return;
            if (Time.unscaledTime < nextUiResolveTime) return;
            nextUiResolveTime = Time.unscaledTime + Mathf.Max(0.1f, uiResolveIntervalSeconds);
            productionUI = FindAnyObjectByType<MarketProductionUI>();
        }

        private void TryPickupNearestPackage()
        {
            if (carryPoint == null) return;

            MarketShipmentPackage[] pkgs = FindObjectsByType<MarketShipmentPackage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            MarketShipmentPackage best = null;
            float bestSqr = float.PositiveInfinity;

            Vector3 pos = transform.position;
            float maxSqr = Mathf.Max(0.01f, interactDistance) * Mathf.Max(0.01f, interactDistance);

            for (int i = 0; i < pkgs.Length; i++)
            {
                MarketShipmentPackage p = pkgs[i];
                if (p == null) continue;
                float sqr = (p.transform.position - pos).sqrMagnitude;
                if (sqr > maxSqr) continue;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = p;
            }

            if (best == null) return;
            carriedPickupWorldPos = best.transform.position;
            carried = best;
            carried.AttachToCarryPoint(carryPoint);
            UpdateCarriedIcon();
        }

        private void TryUseCarriedPackage()
        {
            if (carried == null) return;

            if (carried.Type == MarketShipmentPackage.ShipmentType.Parts)
            {
                if (activeStation == null) return;
                if (!activeStation.IsInRange(transform.position)) return;
                if (!activeStation.TryDeliverParts(carried, out _)) return;
                Destroy(carried.gameObject);
                carried = null;
                ClearCarriedIcon();
                return;
            }

            if (carried.Type == MarketShipmentPackage.ShipmentType.ReadyWeapon)
            {
                string productName = carried.ProductName;
                if (string.IsNullOrWhiteSpace(productName)) return;

                MarketShelfPoint shelf = FindNearestShelfForProduct(productName);
                if (shelf == null) return;

                int current = GetShelfAmount(shelf, productName);
                int capacity = int.MaxValue;
                MarketShelfVisualManager v = MarketShelfVisualManager.FindAny();
                if (v != null && v.TryGetProductCapacity(shelf, productName, out int cap))
                {
                    capacity = Mathf.Max(0, cap);
                }

                int canAdd = capacity == int.MaxValue ? carried.Amount : Mathf.Max(0, capacity - current);
                int toAdd = Mathf.Min(carried.Amount, canAdd);
                if (toAdd <= 0) return;

                if (!shelf.TryAddStock(productName, toAdd, out int added)) return;
                if (added <= 0) return;

                Destroy(carried.gameObject);
                carried = null;
                ClearCarriedIcon();
                return;
            }
        }

        private void TryDropCarriedPackageNearPickup()
        {
            if (carried == null) return;

            Vector3 basePos = carriedPickupWorldPos;
            Vector3 target = FindNearestEmptyDropPosition(basePos, searchRadius: 1.25f);

            carried.transform.SetParent(null, worldPositionStays: true);
            carried.transform.position = target;
            carried.transform.rotation = Quaternion.identity;

            ClearCarriedIcon();
            carried = null;
        }

        private static Vector3 FindNearestEmptyDropPosition(Vector3 center, float searchRadius)
        {
            float r = Mathf.Max(0.25f, searchRadius);
            Vector3 best = center;
            float bestSqr = float.PositiveInfinity;

            for (int i = 0; i < 12; i++)
            {
                Vector2 c = UnityEngine.Random.insideUnitCircle * r;
                Vector3 p = center + new Vector3(c.x, 0f, c.y);
                p.y = center.y;

                if (Physics.CheckSphere(p, 0.18f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float sqr = (p - center).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = p;
            }

            return best;
        }

        private void UpdateCarriedIcon()
        {
            if (carried == null)
            {
                ClearCarriedIcon();
                return;
            }

            Sprite sp = carried.IconSprite;
            if (sp == null)
            {
                ClearCarriedIcon();
                return;
            }

            EnsureCarriedIconRenderer();
            if (carriedIconRenderer == null) return;
            carriedIconRenderer.sprite = sp;
            carriedIconRenderer.enabled = true;

            if (carriedIconTransform != null)
            {
                UpdateCarriedIconTransform();
            }
        }

        private void UpdateCarriedIconTransform()
        {
            if (carriedIconTransform == null) return;

            float s = Mathf.Max(0.001f, carriedIconScale);
            carriedIconTransform.localScale = new Vector3(s, s, s);

            if (autoCarriedIconHeight)
            {
                if (TryGetCharacterBounds(out Bounds b))
                {
                    float pad = Mathf.Max(0f, autoCarriedIconPadding);
                    Vector3 pos = transform.position;
                    carriedIconTransform.position = new Vector3(pos.x, b.max.y + pad, pos.z);
                    return;
                }
            }

            carriedIconTransform.localPosition = Vector3.up * Mathf.Max(0f, carriedIconHeight);
        }

        private bool TryGetCharacterBounds(out Bounds bounds)
        {
            bounds = default;

            CapsuleCollider col = GetComponent<CapsuleCollider>();
            if (col != null && col.enabled)
            {
                bounds = col.bounds;
                return true;
            }

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                bounds = cc.bounds;
                return true;
            }

            Renderer[] rs = GetComponentsInChildren<Renderer>(true);
            if (rs == null || rs.Length == 0) return false;

            bool has = false;
            Bounds b = default;

            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                if (carriedIconRenderer != null && r == carriedIconRenderer) continue;

                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                {
                    b.Encapsulate(r.bounds);
                }
            }

            if (!has) return false;
            bounds = b;
            return true;
        }

        private void ClearCarriedIcon()
        {
            if (carriedIconRenderer != null)
            {
                carriedIconRenderer.sprite = null;
                carriedIconRenderer.enabled = false;
            }
        }

        private void EnsureCarriedIconRenderer()
        {
            if (carriedIconRenderer != null) return;

            GameObject go = new("CarriedItemIcon", typeof(Transform), typeof(SpriteRenderer));
            carriedIconTransform = go.transform;
            carriedIconTransform.SetParent(transform, worldPositionStays: false);
            carriedIconTransform.localRotation = Quaternion.identity;

            carriedIconRenderer = go.GetComponent<SpriteRenderer>();
            carriedIconRenderer.drawMode = SpriteDrawMode.Simple;
            carriedIconRenderer.color = Color.white;
            carriedIconRenderer.sortingOrder = 300;
            carriedIconRenderer.enabled = false;
        }

        private MarketShelfPoint FindNearestShelfForProduct(string productName)
        {
            if (string.IsNullOrWhiteSpace(productName)) return null;
            string key = productName.Trim();
            MarketShelfVisualManager visuals = MarketShelfVisualManager.FindAny();
            MarketShelfPoint[] shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            MarketShelfPoint best = null;
            float bestSqr = float.PositiveInfinity;

            Vector3 pos = transform.position;
            float maxSqr = Mathf.Max(0.01f, interactDistance) * Mathf.Max(0.01f, interactDistance);

            for (int i = 0; i < shelves.Length; i++)
            {
                MarketShelfPoint s = shelves[i];
                if (s == null) continue;
                if (!ShelfAcceptsProduct(s, key, visuals)) continue;
                float sqr = (s.WorldPosition - pos).sqrMagnitude;
                if (sqr > maxSqr) continue;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = s;
            }

            return best;
        }

        private static bool ShelfAcceptsProduct(MarketShelfPoint shelf, string productName, MarketShelfVisualManager visuals)
        {
            if (shelf == null) return false;
            if (string.IsNullOrWhiteSpace(productName)) return false;

            if (visuals != null && visuals.TryGetProductCapacity(shelf, productName, out _))
            {
                return true;
            }

            IReadOnlyList<MarketShelfPoint.ProductEntry> products = shelf.Products;
            if (products == null) return false;
            for (int i = 0; i < products.Count; i++)
            {
                MarketShelfPoint.ProductEntry p = products[i];
                if (p == null) continue;
                if (string.IsNullOrWhiteSpace(p.ProductName)) continue;
                if (!string.Equals(p.ProductName.Trim(), productName, StringComparison.OrdinalIgnoreCase)) continue;
                return true;
            }
            return false;
        }

        private static int GetShelfAmount(MarketShelfPoint shelf, string productName)
        {
            if (shelf == null) return 0;
            if (string.IsNullOrWhiteSpace(productName)) return 0;
            var products = shelf.Products;
            if (products == null) return 0;
            string key = productName.Trim();
            for (int i = 0; i < products.Count; i++)
            {
                var p = products[i];
                if (p == null) continue;
                if (string.IsNullOrWhiteSpace(p.ProductName)) continue;
                if (!string.Equals(p.ProductName.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                return Mathf.Max(0, p.Amount);
            }
            return 0;
        }

        private static bool IsInMenuScene()
        {
            MarketMenuFlow flow = MarketMenuFlow.Instance;
            if (flow == null) return false;
            string menuScene = flow.MenuSceneName;
            if (string.IsNullOrWhiteSpace(menuScene)) return false;
            return SceneManager.GetActiveScene().name == menuScene;
        }
    }
}
