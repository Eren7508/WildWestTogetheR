using System;
using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    [ExecuteAlways]
    public sealed class MarketShelfVisualManager : MonoBehaviour
    {
        private sealed class ShelfVisualTag : MonoBehaviour
        {
            [SerializeField] private string productKey;
            [SerializeField] private GameObject prefab;
            [SerializeField] private int slotIndex;

            public string ProductKey => productKey;
            public GameObject Prefab => prefab;
            public int SlotIndex => slotIndex;

            public void Set(string key, GameObject sourcePrefab, int index)
            {
                productKey = key;
                prefab = sourcePrefab;
                slotIndex = index;
            }
        }

        [Serializable]
        private sealed class ProductVisualGroup
        {
            [SerializeField] private string productName;
            [SerializeField] private GameObject prefab;
            [SerializeField] private List<Transform> slots = new();

            public string ProductName => productName;
            public GameObject Prefab => prefab;
            public List<Transform> Slots => slots;
        }

        [Serializable]
        private sealed class ShelfSetup
        {
            [SerializeField] private MarketShelfPoint shelf;
            [SerializeField] private List<ProductVisualGroup> groups = new();

            public MarketShelfPoint Shelf => shelf;
            public List<ProductVisualGroup> Groups => groups;
        }

        private sealed class GroupRuntime
        {
            public string ProductKey;
            public GameObject Prefab;
            public Transform[] Slots;
            public GameObject[] Instances;
            public bool MissingReported;
        }

        private sealed class ShelfRuntime
        {
            public List<GroupRuntime> Groups;
        }

        [SerializeField] private float refreshIntervalSeconds = 0.25f;
        [SerializeField] private bool allowMissingPrefabs = true;
        [SerializeField] private bool previewInEditMode = true;
        [SerializeField] private bool usePrefabLocalTransform = true;
        [SerializeField] private bool usePrefabLocalPositionOffset;
        [SerializeField] private bool preservePrefabWorldScale = true;
        [SerializeField] private bool preservePrefabWorldRotation = true;
        [SerializeField] private List<ShelfSetup> shelves = new();
        [SerializeField] private bool showSlotGizmos = true;
        [SerializeField] private float slotGizmoRadius = 0.08f;
        [SerializeField] private Color slotGizmoColor = new(0.75f, 0.2f, 1f, 0.9f);

        private readonly Dictionary<MarketShelfPoint, ShelfRuntime> runtimeByShelf = new();
        private float nextRefreshTime;
        private bool editorRefreshRequested;

        private void OnEnable()
        {
            BuildRuntime();
            RefreshAll(true);
            nextRefreshTime = Now + Mathf.Max(0.05f, refreshIntervalSeconds);
        }

        private void OnDisable()
        {
            DestroyAllInstances();
        }

        private void Update()
        {
            if (!Application.isPlaying && !previewInEditMode) return;

            if (!Application.isPlaying && editorRefreshRequested)
            {
                editorRefreshRequested = false;
                BuildRuntime();
                RefreshAll(true);
            }

            float now = Now;
            if (now < nextRefreshTime) return;
            nextRefreshTime = now + Mathf.Max(0.05f, refreshIntervalSeconds);
            RefreshAll(!Application.isPlaying);
        }

        private void OnValidate()
        {
            if (Application.isPlaying) return;
            if (!previewInEditMode) return;
            editorRefreshRequested = true;
            nextRefreshTime = 0f;
        }

        private void BuildRuntime()
        {
            runtimeByShelf.Clear();
            if (shelves == null) shelves = new List<ShelfSetup>();

            for (int i = 0; i < shelves.Count; i++)
            {
                ShelfSetup s = shelves[i];
                if (s == null || s.Shelf == null) continue;

                var rt = new ShelfRuntime { Groups = new List<GroupRuntime>() };

                if (s.Groups != null)
                {
                    for (int g = 0; g < s.Groups.Count; g++)
                    {
                        ProductVisualGroup group = s.Groups[g];
                        if (group == null) continue;
                        if (string.IsNullOrWhiteSpace(group.ProductName)) continue;

                        Transform[] slots = group.Slots != null ? group.Slots.ToArray() : Array.Empty<Transform>();
                        var gr = new GroupRuntime
                        {
                            ProductKey = group.ProductName.Trim(),
                            Prefab = group.Prefab,
                            Slots = slots,
                            Instances = new GameObject[slots.Length],
                        };

                        rt.Groups.Add(gr);
                    }
                }

                runtimeByShelf[s.Shelf] = rt;
            }
        }

        private void RefreshAll(bool force)
        {
            if (shelves == null) return;

            for (int i = 0; i < shelves.Count; i++)
            {
                ShelfSetup setup = shelves[i];
                if (setup == null || setup.Shelf == null) continue;
                if (!runtimeByShelf.TryGetValue(setup.Shelf, out ShelfRuntime rt) || rt == null) continue;
                SyncRuntime(setup, rt);
                RefreshShelf(setup.Shelf, rt);
            }
        }

        private void SyncRuntime(ShelfSetup setup, ShelfRuntime rt)
        {
            if (setup == null || rt == null) return;
            if (rt.Groups == null) rt.Groups = new List<GroupRuntime>();

            var byKey = new Dictionary<string, GroupRuntime>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rt.Groups.Count; i++)
            {
                GroupRuntime g = rt.Groups[i];
                if (g == null) continue;
                if (string.IsNullOrWhiteSpace(g.ProductKey)) continue;
                byKey[g.ProductKey.Trim()] = g;
            }

            var keepKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (setup.Groups != null)
            {
                for (int i = 0; i < setup.Groups.Count; i++)
                {
                    ProductVisualGroup cfg = setup.Groups[i];
                    if (cfg == null) continue;
                    if (string.IsNullOrWhiteSpace(cfg.ProductName)) continue;

                    string key = cfg.ProductName.Trim();
                    keepKeys.Add(key);

                    if (!byKey.TryGetValue(key, out GroupRuntime gr) || gr == null)
                    {
                        gr = new GroupRuntime
                        {
                            ProductKey = key,
                            Prefab = cfg.Prefab,
                            Slots = cfg.Slots != null ? cfg.Slots.ToArray() : Array.Empty<Transform>(),
                            Instances = new GameObject[cfg.Slots != null ? cfg.Slots.Count : 0],
                        };
                        rt.Groups.Add(gr);
                        byKey[key] = gr;
                    }
                    else
                    {
                        gr.Prefab = cfg.Prefab;

                        Transform[] newSlots = cfg.Slots != null ? cfg.Slots.ToArray() : Array.Empty<Transform>();
                        if (gr.Slots == null || gr.Slots.Length != newSlots.Length)
                        {
                            if (gr.Slots != null)
                            {
                                var used = new HashSet<Transform>(newSlots);
                                for (int s = 0; s < gr.Slots.Length; s++)
                                {
                                    Transform oldSlot = gr.Slots[s];
                                    if (oldSlot == null) continue;
                                    if (used.Contains(oldSlot)) continue;
                                    DestroyAllTaggedChildren(oldSlot);
                                }
                            }

                            gr.Slots = newSlots;
                            gr.Instances = new GameObject[newSlots.Length];
                        }
                        else
                        {
                            gr.Slots = newSlots;
                            if (gr.Instances == null || gr.Instances.Length != newSlots.Length)
                            {
                                gr.Instances = new GameObject[newSlots.Length];
                            }
                        }
                    }
                }
            }

            for (int i = rt.Groups.Count - 1; i >= 0; i--)
            {
                GroupRuntime g = rt.Groups[i];
                if (g == null)
                {
                    rt.Groups.RemoveAt(i);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(g.ProductKey) || !keepKeys.Contains(g.ProductKey.Trim()))
                {
                    if (g.Slots != null)
                    {
                        for (int s = 0; s < g.Slots.Length; s++)
                        {
                            Transform slot = g.Slots[s];
                            if (slot == null) continue;
                            DestroyAllTaggedChildren(slot);
                        }
                    }

                    rt.Groups.RemoveAt(i);
                }
            }
        }

        private void RefreshShelf(MarketShelfPoint shelf, ShelfRuntime rt)
        {
            if (rt.Groups == null || rt.Groups.Count == 0) return;

            IReadOnlyList<MarketShelfPoint.ProductEntry> products = shelf.Products;

            for (int g = 0; g < rt.Groups.Count; g++)
            {
                GroupRuntime gr = rt.Groups[g];
                if (gr == null || gr.Slots == null || gr.Slots.Length == 0) continue;

                int amount = GetProductAmount(products, gr.ProductKey);
                int desiredCount = Mathf.Max(0, amount);

                if (gr.Prefab == null)
                {
                    if (!allowMissingPrefabs && !gr.MissingReported)
                    {
                        gr.MissingReported = true;
                        Debug.LogError($"Missing shelf prefab for product '{gr.ProductKey}' on shelf '{shelf.name}'.", shelf);
                    }
                    desiredCount = 0;
                }

                int placed = 0;
                for (int i = 0; i < gr.Slots.Length; i++)
                {
                    Transform slot = gr.Slots[i];
                    if (slot == null)
                    {
                        if (gr.Instances[i] != null) DestroyInstance(gr.Instances[i]);
                        gr.Instances[i] = null;
                        continue;
                    }

                    bool shouldExist = placed < desiredCount;
                    if (!shouldExist)
                    {
                        DestroyTaggedSlotInstance(slot, gr.ProductKey, gr.Prefab, i);
                        gr.Instances[i] = null;
                        continue;
                    }

                    GameObject existing = FindExistingSlotInstance(slot, gr.ProductKey, gr.Prefab, i);
                    if (existing != null)
                    {
                        EnsureOnlyOneInstance(slot, existing);
                        ApplyInstanceTransform(existing.transform, slot, gr.Prefab.transform);
                        gr.Instances[i] = existing;
                        placed++;
                        continue;
                    }

                    DestroySlotChildren(slot, gr.ProductKey, gr.Prefab, i);
                    GameObject instance = Instantiate(gr.Prefab, slot, false);
                    ApplyInstanceTransform(instance.transform, slot, gr.Prefab.transform);
                    ShelfVisualTag tag = instance.GetComponent<ShelfVisualTag>();
                    if (tag == null) tag = instance.AddComponent<ShelfVisualTag>();
                    tag.Set(gr.ProductKey, gr.Prefab, i);
                    if (!Application.isPlaying)
                    {
                        instance.hideFlags = HideFlags.DontSaveInEditor;
                        tag.hideFlags = HideFlags.DontSaveInEditor;
                    }
                    gr.Instances[i] = instance;
                    placed++;
                }
            }
        }

        private void ApplyInstanceTransform(Transform instance, Transform slot, Transform prefab)
        {
            if (instance == null || slot == null || prefab == null) return;

            if (!usePrefabLocalTransform)
            {
                instance.localPosition = Vector3.zero;
                instance.localRotation = Quaternion.identity;
                instance.localScale = Vector3.one;
                return;
            }

            if (!usePrefabLocalPositionOffset)
            {
                instance.localPosition = Vector3.zero;
            }

            if (preservePrefabWorldRotation)
            {
                instance.rotation = prefab.rotation;
            }

            if (preservePrefabWorldScale)
            {
                Vector3 prefabLocalScale = prefab.localScale;
                Vector3 parentScale = slot.lossyScale;
                instance.localScale = new Vector3(
                    parentScale.x != 0f ? prefabLocalScale.x / parentScale.x : prefabLocalScale.x,
                    parentScale.y != 0f ? prefabLocalScale.y / parentScale.y : prefabLocalScale.y,
                    parentScale.z != 0f ? prefabLocalScale.z / parentScale.z : prefabLocalScale.z
                );
            }
        }

        private static int GetProductAmount(IReadOnlyList<MarketShelfPoint.ProductEntry> products, string productKey)
        {
            if (products == null) return 0;
            if (string.IsNullOrWhiteSpace(productKey)) return 0;

            for (int i = 0; i < products.Count; i++)
            {
                MarketShelfPoint.ProductEntry p = products[i];
                if (p == null) continue;
                if (string.IsNullOrWhiteSpace(p.ProductName)) continue;
                if (!string.Equals(p.ProductName.Trim(), productKey, StringComparison.OrdinalIgnoreCase)) continue;
                return Mathf.Max(0, p.Amount);
            }

            return 0;
        }

        private static GameObject FindExistingSlotInstance(Transform slot, string productKey, GameObject prefab, int slotIndex)
        {
            if (slot == null) return null;
            if (prefab == null) return null;

            for (int i = 0; i < slot.childCount; i++)
            {
                Transform c = slot.GetChild(i);
                if (c == null) continue;
                ShelfVisualTag tag = c.GetComponent<ShelfVisualTag>();
                if (tag == null) continue;
                if (tag.Prefab != prefab) continue;
                if (tag.SlotIndex != slotIndex) continue;
                if (!string.Equals(tag.ProductKey, productKey, StringComparison.OrdinalIgnoreCase)) continue;
                return c.gameObject;
            }

            return null;
        }

        private static void EnsureOnlyOneInstance(Transform slot, GameObject keep)
        {
            if (slot == null) return;
            if (keep == null) return;

            for (int i = slot.childCount - 1; i >= 0; i--)
            {
                Transform c = slot.GetChild(i);
                if (c == null) continue;
                if (c.gameObject == keep) continue;
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
        }

        private void DestroyAllTaggedChildren(Transform slot)
        {
            if (slot == null) return;

            for (int i = slot.childCount - 1; i >= 0; i--)
            {
                Transform c = slot.GetChild(i);
                if (c == null) continue;
                if (c.GetComponent<ShelfVisualTag>() == null) continue;
                DestroyInstance(c.gameObject);
            }
        }

        private void DestroySlotChildren(Transform slot, string productKey, GameObject prefab, int slotIndex)
        {
            if (slot == null) return;

            for (int i = slot.childCount - 1; i >= 0; i--)
            {
                Transform c = slot.GetChild(i);
                if (c == null) continue;

                ShelfVisualTag tag = c.GetComponent<ShelfVisualTag>();
                if (tag != null)
                {
                    if (tag.Prefab == prefab &&
                        tag.SlotIndex == slotIndex &&
                        string.Equals(tag.ProductKey, productKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                DestroyInstance(c.gameObject);
            }
        }

        private void DestroyTaggedSlotInstance(Transform slot, string productKey, GameObject prefab, int slotIndex)
        {
            if (slot == null) return;

            for (int i = slot.childCount - 1; i >= 0; i--)
            {
                Transform c = slot.GetChild(i);
                if (c == null) continue;
                ShelfVisualTag tag = c.GetComponent<ShelfVisualTag>();
                if (tag == null) continue;

                if (tag.Prefab == prefab &&
                    tag.SlotIndex == slotIndex &&
                    string.Equals(tag.ProductKey, productKey, StringComparison.OrdinalIgnoreCase))
                {
                    DestroyInstance(c.gameObject);
                }
            }
        }

        private void DestroyAllInstances()
        {
            foreach (var kvp in runtimeByShelf)
            {
                ShelfRuntime rt = kvp.Value;
                if (rt == null || rt.Groups == null) continue;

                for (int g = 0; g < rt.Groups.Count; g++)
                {
                    GroupRuntime gr = rt.Groups[g];
                    if (gr == null || gr.Instances == null) continue;
                    for (int i = 0; i < gr.Instances.Length; i++)
                    {
                        if (gr.Instances[i] == null) continue;
                        DestroyInstance(gr.Instances[i]);
                        gr.Instances[i] = null;
                    }
                }
            }
        }

        private float Now => Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

        private void DestroyInstance(GameObject instance)
        {
            if (instance == null) return;
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }

        private void OnDrawGizmos()
        {
            if (!showSlotGizmos) return;
            if (shelves == null) return;

            Gizmos.color = slotGizmoColor;
            float r = Mathf.Max(0.001f, slotGizmoRadius);

            for (int i = 0; i < shelves.Count; i++)
            {
                ShelfSetup s = shelves[i];
                if (s == null || s.Groups == null) continue;

                for (int g = 0; g < s.Groups.Count; g++)
                {
                    ProductVisualGroup group = s.Groups[g];
                    if (group == null || group.Slots == null) continue;

                    for (int k = 0; k < group.Slots.Count; k++)
                    {
                        Transform t = group.Slots[k];
                        if (t == null) continue;
                        Gizmos.DrawSphere(t.position, r);
                    }
                }
            }
        }

        public bool TryGetProductCapacity(MarketShelfPoint shelf, string productName, out int capacity)
        {
            capacity = 0;
            if (shelf == null) return false;
            if (string.IsNullOrWhiteSpace(productName)) return false;

            if (!runtimeByShelf.TryGetValue(shelf, out ShelfRuntime rt) || rt == null || rt.Groups == null) return false;

            string key = productName.Trim();
            for (int i = 0; i < rt.Groups.Count; i++)
            {
                GroupRuntime gr = rt.Groups[i];
                if (gr == null) continue;
                if (string.IsNullOrWhiteSpace(gr.ProductKey)) continue;
                if (!string.Equals(gr.ProductKey.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                capacity = gr.Slots != null ? gr.Slots.Length : 0;
                return true;
            }

            return false;
        }

        public static MarketShelfVisualManager FindAny()
        {
            return FindAnyObjectByType<MarketShelfVisualManager>();
        }
    }
}
