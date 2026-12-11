using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    [CreateAssetMenu(fileName = "CustomerAppearanceConfig", menuName = "Market/Customer Appearance Config")]
    public sealed class CustomerAppearanceConfig : ScriptableObject
    {
        [Header("Skin Customization")]
        [Tooltip("The material used for the skin (e.g. on Head and Torso Skin slot).")]
        public Material skinMaterialTemplate;
        
        [Tooltip("The list of possible skin colors.")]
        public List<Color> skinColors = new()
        {
            new Color(0.88f, 0.71f, 0.58f), // Light
            new Color(0.77f, 0.56f, 0.40f), // Medium
            new Color(0.48f, 0.32f, 0.22f), // Dark
            new Color(0.92f, 0.79f, 0.68f)  // Pale
        };

        [Header("Hair & Facial Hair Colors")]
        [Tooltip("The list of possible hair and facial hair colors.")]
        public List<Color> hairColors = new()
        {
            Color.black,
            new Color(0.35f, 0.2f, 0.08f),  // Brown
            new Color(0.85f, 0.7f, 0.3f),   // Yellow / Blonde
            new Color(0.8f, 0.4f, 0.1f),    // Orange / Ginger
            new Color(0.6f, 0.15f, 0.15f),  // Red
            new Color(0.55f, 0.55f, 0.55f), // Gray
            Color.white
        };

        [Header("Torso (Clothing) Customization")]
        [Tooltip("Available torso meshes for the customers.")]
        public List<Mesh> torsoMeshes = new();

        [Tooltip("Optional clothing materials if clothing changes dynamically, or null if materials are baked into torso meshes.")]
        public List<Material> clothingMaterials = new();

        [Header("Accessory Prefabs")]
        public List<GameObject> hats = new();
        public List<GameObject> hairs = new();
        public List<GameObject> glasses = new();
        public List<GameObject> bandanas = new();
        public List<GameObject> mustaches = new();
        public List<GameObject> beards = new();

        [Header("Spawn Probabilities (0.0 to 1.0)")]
        [Range(0f, 1f)] public float hatChance = 0.5f;
        [Range(0f, 1f)] public float hairChance = 0.7f;
        [Range(0f, 1f)] public float glassesChance = 0.15f;
        [Range(0f, 1f)] public float bandanaChance = 0.1f;
        [Range(0f, 1f)] public float mustacheChance = 0.3f;
        [Range(0f, 1f)] public float beardChance = 0.2f;
    }
}
