using System.Collections.Generic;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market
{
    public sealed class MarketPlayerShelfPricing : NetworkBehaviour
    {
        [SerializeField] private float interactDistance = 1.25f;
        [SerializeField] private bool showHint = true;

        private static readonly Dictionary<string, MarketShelfPoint> shelfByNetId = new();
        private MarketShelfPoint activeShelf;
        private readonly List<string> priceTexts = new();
        private Vector2 scroll;
        private Rect windowRect = new(20f, 320f, 360f, 360f);

        public override void OnNetworkSpawn()
        {
            if (IsOwner && IsClient && !IsServer)
            {
                RequestPricingSnapshotServerRpc();
            }
        }

        private void Update()
        {
            if (!CanUseLocalInput()) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (!kb.eKey.wasPressedThisFrame) return;

            if (activeShelf != null)
            {
                Close();
                return;
            }

            MarketShelfPoint shelf = FindNearestShelf();
            if (shelf == null) return;

            Open(shelf);
        }

        private bool CanUseLocalInput()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return true;
            if (!IsSpawned) return false;
            return IsOwner;
        }

        private void Open(MarketShelfPoint shelf)
        {
            activeShelf = shelf;
            RebuildPriceTexts();
        }

        private void Close()
        {
            activeShelf = null;
            priceTexts.Clear();
        }

        private void RebuildPriceTexts()
        {
            priceTexts.Clear();
            if (activeShelf == null) return;

            var products = activeShelf.Products;
            for (int i = 0; i < products.Count; i++)
            {
                var p = products[i];
                priceTexts.Add(p != null ? p.Price.ToString("0.##", CultureInfo.InvariantCulture) : "0");
            }
        }

        private MarketShelfPoint FindNearestShelf()
        {
            MarketShelfPoint[] shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            MarketShelfPoint best = null;
            float bestSqr = float.PositiveInfinity;

            Vector3 pos = transform.position;
            float maxSqr = interactDistance * interactDistance;

            for (int i = 0; i < shelves.Length; i++)
            {
                MarketShelfPoint s = shelves[i];
                if (s == null) continue;

                float sqr = (s.WorldPosition - pos).sqrMagnitude;
                if (sqr > maxSqr) continue;
                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                best = s;
            }

            return best;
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

            if (showHint && activeShelf == null)
            {
                MarketShelfPoint shelf = FindNearestShelf();
                if (shelf != null)
                {
                    GUI.Label(new Rect(20f, 280f, 520f, 24f), $"E: Fiyat Gir ({shelf.name})");
                }
            }

            if (activeShelf == null) return;

            windowRect = GUI.Window(39210, windowRect, DrawWindow, "Shelf Pricing");
        }

        private void DrawWindow(int id)
        {
            if (activeShelf == null)
            {
                GUI.DragWindow();
                return;
            }

            GUILayout.BeginVertical();
            GUILayout.Label(activeShelf.name);
            GUILayout.Label(activeShelf.Category.ToDisplayName());
            GUILayout.Space(6);

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(240f));

            IReadOnlyList<MarketShelfPoint.ProductEntry> products = activeShelf.Products;
            while (priceTexts.Count < products.Count)
            {
                priceTexts.Add("0");
            }

            for (int i = 0; i < products.Count; i++)
            {
                MarketShelfPoint.ProductEntry p = products[i];
                if (p == null) continue;

                float shownPrice = p.Price;
                float suggested = p.SuggestedPrice;
                float chance = MarketPurchaseChance.Calculate(p.BaseChance, suggested, shownPrice);

                GUILayout.BeginVertical();
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{p.ProductName} (x{p.Amount})", GUILayout.Width(220f));
                priceTexts[i] = GUILayout.TextField(priceTexts[i] ?? string.Empty, GUILayout.Width(90f));
                GUILayout.Label($"{chance * 100f:0}%");
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label($"Base: {p.BaseChance * 100f:0}%", GUILayout.Width(110f));
                GUILayout.Label($"Sug: {suggested:0.##}", GUILayout.Width(110f));
                GUILayout.Label($"Now: {shownPrice:0.##}", GUILayout.Width(110f));
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                GUILayout.EndVertical();
            }

            GUILayout.EndScrollView();
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply"))
            {
                ApplyPrices();
            }
            if (GUILayout.Button("Close"))
            {
                Close();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void ApplyPrices()
        {
            if (activeShelf == null) return;

            var products = activeShelf.Products;
            for (int i = 0; i < products.Count && i < priceTexts.Count; i++)
            {
                var p = products[i];
                if (p == null) continue;

                string t = priceTexts[i];
                if (!TryParseFloat(t, out float price)) continue;
                p.Price = price;
                priceTexts[i] = p.Price.ToString("0.##", CultureInfo.InvariantCulture);

                TrySyncPrice(activeShelf, i, p.Price);
            }
        }

        private void TrySyncPrice(MarketShelfPoint shelf, int productIndex, float price)
        {
            if (shelf == null) return;
            string shelfId = shelf.ShelfNetId;
            if (string.IsNullOrWhiteSpace(shelfId)) return;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return;

            if (IsServer)
            {
                ApplyShelfPriceClientRpc(shelfId, productIndex, price);
                return;
            }

            if (!IsOwner) return;
            SetShelfPriceServerRpc(shelfId, productIndex, price);
        }

        [ServerRpc(RequireOwnership = true)]
        private void SetShelfPriceServerRpc(string shelfId, int productIndex, float price, ServerRpcParams rpcParams = default)
        {
            ApplyShelfPriceInternal(shelfId, productIndex, price);
            ApplyShelfPriceClientRpc(shelfId, productIndex, price);
        }

        [ClientRpc]
        private void ApplyShelfPriceClientRpc(string shelfId, int productIndex, float price, ClientRpcParams rpcParams = default)
        {
            ApplyShelfPriceInternal(shelfId, productIndex, price);
        }

        [ServerRpc(RequireOwnership = true)]
        private void RequestPricingSnapshotServerRpc(ServerRpcParams rpcParams = default)
        {
            NetworkManager nm = NetworkManager;
            if (nm == null || !nm.IsServer) return;

            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender == NetworkManager.ServerClientId) return;

            ClientRpcParams crp = new()
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { sender }
                }
            };

            MarketShelfPoint[] shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int s = 0; s < shelves.Length; s++)
            {
                MarketShelfPoint shelf = shelves[s];
                if (shelf == null) continue;

                string shelfId = shelf.ShelfNetId;
                if (string.IsNullOrWhiteSpace(shelfId)) continue;

                var products = shelf.Products;
                for (int i = 0; i < products.Count; i++)
                {
                    var p = products[i];
                    if (p == null) continue;
                    ApplyShelfPriceClientRpc(shelfId, i, p.Price, crp);
                }
            }
        }

        private static void ApplyShelfPriceInternal(string shelfId, int productIndex, float price)
        {
            MarketShelfPoint shelf = FindShelfById(shelfId);
            if (shelf == null) return;
            var products = shelf.Products;
            if (products == null) return;
            if (productIndex < 0 || productIndex >= products.Count) return;

            var entry = products[productIndex];
            if (entry == null) return;
            entry.Price = price;
        }

        private static MarketShelfPoint FindShelfById(string shelfId)
        {
            if (string.IsNullOrWhiteSpace(shelfId)) return null;

            if (shelfByNetId.TryGetValue(shelfId, out MarketShelfPoint cached) && cached != null)
            {
                return cached;
            }

            shelfByNetId.Clear();
            MarketShelfPoint[] shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < shelves.Length; i++)
            {
                MarketShelfPoint s = shelves[i];
                if (s == null) continue;
                string id = s.ShelfNetId;
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (!shelfByNetId.ContainsKey(id))
                {
                    shelfByNetId.Add(id, s);
                }
            }

            shelfByNetId.TryGetValue(shelfId, out MarketShelfPoint resolved);
            return resolved;
        }

        private static bool TryParseFloat(string value, out float result)
        {
            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ||
                   float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result);
        }
    }
}
