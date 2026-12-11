using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Market
{
    public static class MarketPurchaseChance
    {
        public static float Calculate(float baseChance, float suggestedPrice, float currentPrice)
        {
            float chance = Mathf.Clamp01(baseChance);

            if (suggestedPrice <= 0f)
            {
                return chance;
            }

            if (currentPrice <= 0f)
            {
                return Mathf.Clamp01(chance * 2f);
            }

            float priceFactor = suggestedPrice / currentPrice;
            priceFactor = Mathf.Clamp(priceFactor, 0.1f, 2f);
            return Mathf.Clamp01(chance * priceFactor);
        }
    }

    public enum MarketShelfCategory
    {
        [InspectorName("Pistol")] Revolver = 0,
        [InspectorName("Lever-Action Rifle")] LeverActionRifle = 1,
        [InspectorName("Shotgun")] Shotgun = 2,
        [InspectorName("Single-Shot Rifle")] SingleShotRifle = 3,
        [InspectorName("Melee Weapons")] MeleeWeapons = 4,
        [InspectorName("Explosives")] Explosives = 5,
    }

    public static class MarketShelfCategoryExtensions
    {
        public static string ToDisplayName(this MarketShelfCategory category)
        {
            return category switch
            {
                MarketShelfCategory.Revolver => "Revolver",
                MarketShelfCategory.LeverActionRifle => "Lever-Action Rifle",
                MarketShelfCategory.Shotgun => "Shotgun",
                MarketShelfCategory.SingleShotRifle => "Single-Shot Rifle",
                MarketShelfCategory.MeleeWeapons => "Melee Weapons",
                MarketShelfCategory.Explosives => "Explosives",
                _ => category.ToString(),
            };
        }
    }

    public sealed class MarketShelfPoint : MonoBehaviour
    {
        [System.Serializable]
        public sealed class ProductEntry
        {
            [SerializeField] private string productName;
            [SerializeField] private int amount = 1;
            [SerializeField] private float cost;
            [SerializeField] private float suggestedPrice;
            [FormerlySerializedAs("price")]
            [SerializeField] private float currentPrice;
            [Range(0f, 1f)]
            [SerializeField] private float baseChance = 0.7f;

            public string ProductName
            {
                get => productName;
                set => productName = value;
            }

            public int Amount
            {
                get => amount;
                set => amount = value;
            }

            public float Cost
            {
                get => cost;
                set => cost = Mathf.Max(0f, value);
            }

            public float SuggestedPrice
            {
                get => suggestedPrice;
                set => suggestedPrice = Mathf.Max(0f, value);
            }

            public float CurrentPrice
            {
                get => currentPrice;
                set => currentPrice = Mathf.Max(0f, value);
            }

            public float BaseChance
            {
                get => baseChance;
                set => baseChance = Mathf.Clamp01(value);
            }

            public float Price
            {
                get => currentPrice;
                set => currentPrice = Mathf.Max(0f, value);
            }
        }

        [SerializeField] private int aisleId;
        [SerializeField] private MarketShelfCategory category;
        [SerializeField] private List<ProductEntry> products = new();
        [SerializeField] private Transform target;
        [SerializeField] private List<int> approachWaypointIds = new();
        [SerializeField] private List<MarketShelfPoint> requireWaypointFromShelves = new();
        [SerializeField] private bool showInScene = true;
        [SerializeField] private float sceneRadius = 0.12f;
        [SerializeField] private string shelfNetId;

        public string ShelfNetId => shelfNetId;

        public int AisleId
        {
            get => aisleId;
            set => aisleId = value;
        }

        public IReadOnlyList<int> ApproachWaypointIds => approachWaypointIds;
        public IReadOnlyList<MarketShelfPoint> RequireWaypointFromShelves => requireWaypointFromShelves;

        public MarketShelfCategory Category
        {
            get => category;
            set => category = value;
        }

        public IReadOnlyList<ProductEntry> Products => products;

        public Vector3 WorldPosition => target != null ? target.position : transform.position;

        private void Awake()
        {
            EnsureNetId();
        }

        private void OnValidate()
        {
            EnsureNetId();
            if (products == null) return;
            for (int i = 0; i < products.Count; i++)
            {
                ProductEntry p = products[i];
                if (p == null) continue;
                if (p.Amount < 0) p.Amount = 0;
                if (p.Cost < 0f) p.Cost = 0f;
                if (p.SuggestedPrice < 0f) p.SuggestedPrice = 0f;
                if (p.CurrentPrice < 0f) p.CurrentPrice = 0f;
                p.BaseChance = Mathf.Clamp01(p.BaseChance);
            }
        }

        private void EnsureNetId()
        {
            if (!string.IsNullOrWhiteSpace(shelfNetId)) return;

            if (Application.isPlaying)
            {
                shelfNetId = BuildFallbackNetId();
                return;
            }

            shelfNetId = Guid.NewGuid().ToString("N");
        }

        private string BuildFallbackNetId()
        {
            Transform t = transform;
            string path = t != null ? t.name : name;
            while (t != null && t.parent != null)
            {
                t = t.parent;
                path = $"{t.name}/{path}";
            }

            Vector3 p = transform.position;
            int px = Mathf.RoundToInt(p.x * 1000f);
            int py = Mathf.RoundToInt(p.y * 1000f);
            int pz = Mathf.RoundToInt(p.z * 1000f);

            string sceneName = gameObject.scene.name;
            return $"{sceneName}:{path}:{px},{py},{pz}";
        }

        private void OnDrawGizmos()
        {
            if (!showInScene) return;
            Gizmos.color = new Color(0.2f, 0.55f, 1f, 0.9f);
            Gizmos.DrawSphere(WorldPosition, sceneRadius);
        }

        public bool TryAddStock(string productName, int amountToAdd, out int addedAmount)
        {
            addedAmount = 0;
            if (products == null) products = new List<ProductEntry>();
            if (string.IsNullOrWhiteSpace(productName)) return false;

            int add = Mathf.Max(0, amountToAdd);
            if (add <= 0) return false;

            string key = productName.Trim();
            for (int i = 0; i < products.Count; i++)
            {
                ProductEntry p = products[i];
                if (p == null) continue;
                if (string.IsNullOrWhiteSpace(p.ProductName)) continue;
                if (!string.Equals(p.ProductName.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;

                int before = Mathf.Max(0, p.Amount);
                p.Amount = before + add;
                addedAmount = add;
                return true;
            }

            ProductEntry created = new()
            {
                ProductName = key,
                Amount = add,
                Cost = 0f,
                SuggestedPrice = 0f,
                CurrentPrice = 0f,
                BaseChance = 0.7f
            };
            products.Add(created);
            addedAmount = add;
            return true;
        }
    }
}
