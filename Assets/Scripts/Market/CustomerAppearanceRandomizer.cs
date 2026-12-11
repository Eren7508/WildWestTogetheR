using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public sealed class CustomerAppearanceRandomizer : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private CustomerAppearanceConfig config;
        
        [Header("Renderers")]
        [SerializeField] private SkinnedMeshRenderer headRenderer;
        [SerializeField] private SkinnedMeshRenderer torsoRenderer;
        [Tooltip("Additional skinned meshes that expose skin and need their skin material tinted (e.g. bare feet, legs, hands).")]
        [SerializeField] private List<SkinnedMeshRenderer> extraSkinRenderers = new();

        [Header("Material Slot Indices")]
        [Tooltip("The index of the skin material slot on the head renderer.")]
        [SerializeField] private int headSkinMaterialIndex = 0;
        
        [Tooltip("The index of the skin material slot on the torso renderer (Option A: 2 materials on torso).")]
        [SerializeField] private int torsoSkinMaterialIndex = 1;

        [Tooltip("The index of the clothing material slot on the torso renderer.")]
        [SerializeField] private int torsoClothingMaterialIndex = 0;

        [Header("Accessory Anchors (Empty GameObjects under Head bone)")]
        [SerializeField] private Transform hatAnchor;
        [SerializeField] private Transform hairAnchor;
        [SerializeField] private Transform glassesAnchor;
        [SerializeField] private Transform bandanaAnchor;
        [SerializeField] private Transform mustacheAnchor;
        [SerializeField] private Transform beardAnchor;

        private readonly List<GameObject> spawnedAccessories = new();
        private GameObject spawnedHatInstance;
        private Material instantiatedSkinMaterial;
        private bool initialized = false;

        private void Start()
        {
            if (!initialized)
            {
                InitializeAppearance();
            }
        }

        private void OnDestroy()
        {
            // Clean up instantiated material to prevent memory leaks
            if (instantiatedSkinMaterial != null)
            {
                Destroy(instantiatedSkinMaterial);
            }
        }

        [ContextMenu("Market/NPC/Randomize Appearance")]
        public void InitializeAppearance()
        {
            if (config == null)
            {
                Debug.LogWarning($"CustomerAppearanceRandomizer: Config is missing on {gameObject.name}!", this);
                return;
            }

            initialized = true;
            ClearSpawnedAccessories();

            // 1. Skin Color Customization
            ApplySkinColor();

            // 2. Torso (Clothing) Customization
            ApplyTorsoMeshAndMaterial();

            // 3. Accessory Spawning (Select a single hair color for synchronization)
            Color hairColor = Color.black;
            if (config.hairColors != null && config.hairColors.Count > 0)
            {
                hairColor = config.hairColors[Random.Range(0, config.hairColors.Count)];
            }

            spawnedHatInstance = TrySpawnAccessory(config.hats, config.hatChance, hatAnchor);
            
            GameObject hair = TrySpawnAccessory(config.hairs, config.hairChance, hairAnchor);
            if (hair != null) ApplyColorToAccessory(hair, hairColor);

            TrySpawnAccessory(config.glasses, config.glassesChance, glassesAnchor);
            TrySpawnAccessory(config.bandanas, config.bandanaChance, bandanaAnchor);

            GameObject mustache = TrySpawnAccessory(config.mustaches, config.mustacheChance, mustacheAnchor);
            if (mustache != null) ApplyColorToAccessory(mustache, hairColor);

            GameObject beard = TrySpawnAccessory(config.beards, config.beardChance, beardAnchor);
            if (beard != null) ApplyColorToAccessory(beard, hairColor);
        }

        private void ApplySkinColor()
        {
            if (config.skinColors == null || config.skinColors.Count == 0) return;

            Color selectedColor = config.skinColors[Random.Range(0, config.skinColors.Count)];

            // Create a unique material instance for the skin so they don't share and overwrite each other's colors
            if (instantiatedSkinMaterial == null)
            {
                if (config.skinMaterialTemplate != null)
                {
                    instantiatedSkinMaterial = Instantiate(config.skinMaterialTemplate);
                }
                else if (headRenderer != null && headRenderer.sharedMaterials.Length > headSkinMaterialIndex)
                {
                    // Fallback to duplicating the existing material on the head
                    Material sourceMat = headRenderer.sharedMaterials[headSkinMaterialIndex];
                    if (sourceMat != null)
                    {
                        instantiatedSkinMaterial = Instantiate(sourceMat);
                    }
                }
            }

            if (instantiatedSkinMaterial == null)
            {
                Debug.LogWarning("CustomerAppearanceRandomizer: Could not resolve a skin material to tint.", this);
                return;
            }

            // Set the color (supports standard shader properties: _Color and _BaseColor)
            if (instantiatedSkinMaterial.HasProperty("_BaseColor"))
            {
                instantiatedSkinMaterial.SetColor("_BaseColor", selectedColor);
            }
            else if (instantiatedSkinMaterial.HasProperty("_Color"))
            {
                instantiatedSkinMaterial.SetColor("_Color", selectedColor);
            }

            // Apply to Head
            if (headRenderer != null && headRenderer.sharedMaterials.Length > headSkinMaterialIndex)
            {
                Material[] headMats = headRenderer.sharedMaterials;
                headMats[headSkinMaterialIndex] = instantiatedSkinMaterial;
                headRenderer.sharedMaterials = headMats;
            }

            // Apply to Torso (Option A: slot 1 is skin)
            if (torsoRenderer != null && torsoRenderer.sharedMaterials.Length > torsoSkinMaterialIndex)
            {
                Material[] torsoMats = torsoRenderer.sharedMaterials;
                torsoMats[torsoSkinMaterialIndex] = instantiatedSkinMaterial;
                torsoRenderer.sharedMaterials = torsoMats;
            }

            // Apply to any extra skin renderers (e.g. feet showing skin)
            if (extraSkinRenderers != null && extraSkinRenderers.Count > 0)
            {
                for (int i = 0; i < extraSkinRenderers.Count; i++)
                {
                    SkinnedMeshRenderer extraRenderer = extraSkinRenderers[i];
                    if (extraRenderer == null) continue;

                    if (extraRenderer.sharedMaterials.Length > 0)
                    {
                        Material[] extraMats = extraRenderer.sharedMaterials;
                        extraMats[0] = instantiatedSkinMaterial;
                        extraRenderer.sharedMaterials = extraMats;
                    }
                }
            }
        }

        private void ApplyTorsoMeshAndMaterial()
        {
            if (torsoRenderer == null) return;

            // Swap torso mesh
            if (config.torsoMeshes != null && config.torsoMeshes.Count > 0)
            {
                Mesh selectedMesh = config.torsoMeshes[Random.Range(0, config.torsoMeshes.Count)];
                if (selectedMesh != null)
                {
                    torsoRenderer.sharedMesh = selectedMesh;
                }
            }

            // Swap clothing material if configured
            if (config.clothingMaterials != null && config.clothingMaterials.Count > 0 && torsoRenderer.sharedMaterials.Length > torsoClothingMaterialIndex)
            {
                Material selectedClothingMat = config.clothingMaterials[Random.Range(0, config.clothingMaterials.Count)];
                if (selectedClothingMat != null)
                {
                    Material[] torsoMats = torsoRenderer.sharedMaterials;
                    torsoMats[torsoClothingMaterialIndex] = selectedClothingMat;
                    torsoRenderer.sharedMaterials = torsoMats;
                }
            }
        }

        [Header("Cosmetic Pivot Configuration")]
        [Tooltip("The name of the empty GameObject inside the accessory prefab used for alignment.")]
        [SerializeField] private string cosmeticPivotName = "AttachPoint";

        private GameObject TrySpawnAccessory(List<GameObject> prefabs, float chance, Transform anchor)
        {
            if (anchor == null || prefabs == null || prefabs.Count == 0) return null;

            if (Random.value <= chance)
            {
                GameObject selectedPrefab = prefabs[Random.Range(0, prefabs.Count)];
                if (selectedPrefab != null)
                {
                    GameObject instance = Instantiate(selectedPrefab, anchor);
                    
                    // Look for the custom pivot inside the instantiated prefab
                    Transform pivot = FindChildRecursive(instance.transform, cosmeticPivotName);
                    
                    if (pivot != null)
                    {
                        // Match the local scale to prefab's scale first (so we can use it in position calculations)
                        instance.transform.localScale = selectedPrefab.transform.localScale;
                        
                        // Align the custom pivot to the anchor by offsetting and rotating the root instance
                        instance.transform.localRotation = Quaternion.Inverse(pivot.localRotation) * selectedPrefab.transform.localRotation;
                        
                        // CRITICAL: We must scale the pivot's local position by the instance's local scale 
                        // because child localPosition in Unity is relative to its parent's scale!
                        Vector3 scaledPivotPos = Vector3.Scale(pivot.localPosition, instance.transform.localScale);
                        instance.transform.localPosition = -(instance.transform.localRotation * scaledPivotPos);
                    }
                    else
                    {
                        // Fallback to default snapping if no custom pivot is found
                        instance.transform.localPosition = Vector3.zero;
                        instance.transform.localRotation = selectedPrefab.transform.localRotation;
                        instance.transform.localScale = selectedPrefab.transform.localScale;
                    }
                    
                    spawnedAccessories.Add(instance);
                    return instance;
                }
            }
            return null;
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

        private void ApplyColorToAccessory(GameObject instance, Color color)
        {
            if (instance == null) return;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;

                // Getting r.materials automatically instantiates materials for this instance
                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;

                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", color);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        mat.SetColor("_Color", color);
                    }
                }
                r.materials = mats;
            }
        }

        public void DetachAndFlyAccessories(Vector3 force)
        {
            if (spawnedHatInstance != null)
            {
                GameObject acc = spawnedHatInstance;
                spawnedAccessories.Remove(acc); // Remove so ClearSpawnedAccessories doesn't duplicate destroy it
                
                acc.transform.SetParent(null);

                Rigidbody rb = acc.GetComponent<Rigidbody>();
                if (rb == null) rb = acc.AddComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = false;
                    rb.useGravity = true;
                }

                Collider col = acc.GetComponent<Collider>();
                if (col == null) col = acc.AddComponent<BoxCollider>();
                if (col != null)
                {
                    col.enabled = true;
                }

                // Hat upward pop and force
                Vector3 randForce = force + new Vector3(
                    Random.Range(-3f, 3f),
                    Random.Range(5f, 10f),
                    Random.Range(-3f, 3f)
                );
                rb.AddForce(randForce, ForceMode.Impulse);
                
                rb.AddTorque(new Vector3(
                    Random.Range(-180f, 180f),
                    Random.Range(-180f, 180f),
                    Random.Range(-180f, 180f)
                ), ForceMode.Impulse);

                Destroy(acc, 15f);
                spawnedHatInstance = null;
            }
        }

        private void ClearSpawnedAccessories()
        {
            for (int i = spawnedAccessories.Count - 1; i >= 0; i--)
            {
                if (spawnedAccessories[i] != null)
                {
                    Destroy(spawnedAccessories[i]);
                }
            }
            spawnedAccessories.Clear();

            // Destroy any untracked child GameObjects under the cosmetic anchors to prevent duplicates from instantiation
            DestroyAnchorChildren(hatAnchor);
            DestroyAnchorChildren(hairAnchor);
            DestroyAnchorChildren(glassesAnchor);
            DestroyAnchorChildren(bandanaAnchor);
            DestroyAnchorChildren(mustacheAnchor);
            DestroyAnchorChildren(beardAnchor);

            spawnedHatInstance = null;
        }

        private void DestroyAnchorChildren(Transform anchor)
        {
            if (anchor == null) return;
            for (int i = anchor.childCount - 1; i >= 0; i--)
            {
                Transform child = anchor.GetChild(i);
                if (child != null)
                {
                    Destroy(child.gameObject);
                }
            }
        }
    }
}
