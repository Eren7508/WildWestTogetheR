using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market
{
    public sealed class MarketCashierReportUI : MonoBehaviour
    {
        [SerializeField] private Transform cashierPoint;
        [SerializeField] private float interactDistance = 2.2f;
        [SerializeField] private bool showHint = true;
        [SerializeField] private bool show = false;

        private Rect windowRect = new(420f, 10f, 520f, 520f);
        private Vector2 scroll;
        private float totalCash;

        private void Awake()
        {
            if (cashierPoint == null)
            {
                MarketCheckoutQueue q = FindAnyObjectByType<MarketCheckoutQueue>();
                if (q != null) cashierPoint = q.transform;
            }
        }

        private void Update()
        {
            if (!CanUseLocalInput()) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (show && kb.escapeKey.wasPressedThisFrame)
            {
                show = false;
                return;
            }

            if (!kb.eKey.wasPressedThisFrame) return;
            if (!IsNearCashier()) return;

            show = !show;
        }

        private bool CanUseLocalInput()
        {
            NetworkObject no = GetComponent<NetworkObject>();
            if (no != null && no.IsSpawned && !no.IsOwner) return false;
            return true;
        }

        private bool IsNearCashier()
        {
            if (cashierPoint == null) return false;
            Vector3 p = transform.position;
            Vector3 c = cashierPoint.position;
            float sqr = (p - c).sqrMagnitude;
            return sqr <= interactDistance * interactDistance;
        }

        private void OnGUI()
        {
            if (MarketMenuFlow.Instance != null &&
                !string.IsNullOrWhiteSpace(MarketMenuFlow.Instance.MenuSceneName) &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MarketMenuFlow.Instance.MenuSceneName)
            {
                return;
            }

            if (!CanUseLocalInput()) return;

            if (showHint && !show && IsNearCashier())
            {
                GUI.Label(new Rect(420f, 10f, 520f, 24f), "E: Rapor (Müşteri Talepleri)");
            }

            if (!show) return;
            windowRect = GUI.Window(75291, windowRect, DrawWindow, "Cashier Report");
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginVertical();

            MarketCheckoutQueue queue = cashierPoint != null ? cashierPoint.GetComponentInParent<MarketCheckoutQueue>() : null;
            if (queue == null) queue = FindAnyObjectByType<MarketCheckoutQueue>();

            MarketCustomerAgent customer = queue != null ? queue.GetCustomerAtSlot(0) : null;

            if (customer == null)
            {
                GUILayout.Label("Sırada müşteri yok.");
                GUILayout.Space(10);
                if (GUILayout.Button("Close"))
                {
                    show = false;
                }

                GUILayout.EndVertical();
                GUI.DragWindow();
                return;
            }

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            int repScore = rep != null ? rep.GetScore(customer.Gang) : 0;
            float repMult = rep != null ? rep.GetChanceMultiplier(customer.Gang) : 1f;

            IReadOnlyList<MarketCustomerAgent.PurchasedEntry> bought = customer.InventoryRequests;
            IReadOnlyList<MarketCustomerAgent.NotPurchasedEntry> missing = customer.NotPurchased;

            int boughtCount = bought != null ? bought.Count : 0;
            int missingCount2 = missing != null ? missing.Count : 0;

            GUILayout.Label($"Kasadaki Para: {totalCash:0.##}");
            GUILayout.Label($"{customer.name} | Gang: {customer.Gang} | Rep: {repScore} | x{repMult:0.0} | Aldı: {customer.TotalPurchasedCount}/{customer.TotalRequestedCount} | Borç: {customer.TotalOwed:0.##}");
            GUILayout.Label($"Chance Bonus: {(repMult - 1f) * 100f:+0;-0;0}%");
            if (!customer.IsInCheckoutQueue)
            {
                GUILayout.Label("Durum: Kasaya geliyor...");
            }
            GUILayout.Space(6);

            GUI.enabled = !customer.IsPaid && customer.IsInCheckoutQueue && customer.CheckoutSlotIndex == 0;
            if (GUILayout.Button("Ödeme Al"))
            {
                float add = customer.TotalOwed;
                if (customer.TakePayment())
                {
                    totalCash += add;
                }
            }
            GUI.enabled = true;
            GUILayout.Space(6);

            scroll = GUILayout.BeginScrollView(scroll);

            if (boughtCount > 0)
            {
                GUILayout.Label("Aldıkları");
                for (int i = 0; i < boughtCount; i++)
                {
                    var e = bought[i];
                    var r = e.Request;
                    GUILayout.Label($"- {r.ProductName} | {e.UnitPrice:0.##} | {e.FinalChance * 100f:0}% (base {e.PriceChance * 100f:0}% x{e.ReputationMultiplier:0.0})");
                }
                GUILayout.Space(8);
            }

            if (missingCount2 > 0)
            {
                GUILayout.Label("Satın Alınamadı");
                for (int i = 0; i < missingCount2; i++)
                {
                    var e = missing[i];
                    var r = e.Request;
                    string reason = e.Reason == MarketCustomerAgent.NotPurchasedReason.OutOfStock
                        ? "Stokta yoktu"
                        : (e.Reason == MarketCustomerAgent.NotPurchasedReason.Forfeited ? "Satıştan vazgeçildi" : "Çok pahalı buldu");
                    GUILayout.Label($"- {r.ProductName} | {reason}");
                }
            }
            else
            {
                GUILayout.Label("Satın Alınamadı: Yok");
            }

            GUILayout.EndScrollView();
            GUILayout.Space(10);

            if (GUILayout.Button("Close"))
            {
                show = false;
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
        }
    }
}
