using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Market.UI
{
    public sealed class MarketGangUIController : MonoBehaviour
    {
        [Header("Interaction Settings")]
        [SerializeField] private float interactionDistance = 2f;
        [SerializeField] private Color gizmoColor = Color.green;

        [Header("UI Canvas References")]
        [SerializeField] private Canvas creationCanvas;
        [SerializeField] private Canvas managementCanvas;

        [Header("Gang Creation UI Elements")]
        [SerializeField] private TMP_InputField gangNameInputField;
        [SerializeField] private Image logoPreviewImage;
        [SerializeField] private Slider logoSelectionSlider;
        [SerializeField] private Button confirmButton;

        [Header("Gang Management UI Elements (Placeholder)")]
        [SerializeField] private TMP_Text managementGangNameText;
        [SerializeField] private Image managementGangLogoImage;

        [Header("Logo Assets")]
        [SerializeField] private List<Sprite> gangLogos = new();

        // Static fields so other systems can access the created gang info
        public static string CreatedGangName { get; private set; }
        public static Sprite CreatedGangLogo { get; private set; }
        public static bool IsGangCreated { get; private set; }

        private bool isPlayerNear;

        private void Start()
        {
            // Ensure canvases are disabled at start
            if (creationCanvas != null) creationCanvas.enabled = false;
            if (managementCanvas != null) managementCanvas.enabled = false;

            // Setup Slider
            if (logoSelectionSlider != null)
            {
                logoSelectionSlider.minValue = 0;
                logoSelectionSlider.maxValue = Mathf.Max(0, gangLogos.Count - 1);
                logoSelectionSlider.wholeNumbers = true;
                logoSelectionSlider.value = 0;
                logoSelectionSlider.onValueChanged.AddListener(OnLogoSliderValueChanged);
            }

            // Setup Confirm Button
            if (confirmButton != null)
            {
                confirmButton.onClick.AddListener(OnConfirmButtonClicked);
            }

            // Setup Initial Preview
            UpdateLogoPreview(0);
        }

        private void Update()
        {
            CheckPlayerProximity();
        }

        private void CheckPlayerProximity()
        {
            var player = FindObjectOfType<Market.Networking.NetworkPlayerController>();
            if (player == null)
            {
                if (isPlayerNear) HideAllUI();
                return;
            }

            float distance = Vector3.Distance(transform.position, player.transform.position);
            bool near = distance <= interactionDistance;

            if (near != isPlayerNear)
            {
                isPlayerNear = near;
                if (isPlayerNear)
                {
                    ShowAppropriateUI();
                }
                else
                {
                    HideAllUI();
                }
            }
        }

        private void ShowAppropriateUI()
        {
            if (IsGangCreated)
            {
                if (creationCanvas != null) creationCanvas.enabled = false;
                if (managementCanvas != null) managementCanvas.enabled = true;
                UpdateManagementUI();
            }
            else
            {
                if (creationCanvas != null) creationCanvas.enabled = true;
                if (managementCanvas != null) managementCanvas.enabled = false;
            }
        }

        private void HideAllUI()
        {
            if (creationCanvas != null) creationCanvas.enabled = false;
            if (managementCanvas != null) managementCanvas.enabled = false;
        }

        private void OnLogoSliderValueChanged(float value)
        {
            int index = Mathf.Clamp((int)value, 0, gangLogos.Count - 1);
            UpdateLogoPreview(index);
        }

        private void UpdateLogoPreview(int index)
        {
            if (logoPreviewImage == null) return;

            if (gangLogos != null && index >= 0 && index < gangLogos.Count)
            {
                logoPreviewImage.sprite = gangLogos[index];
                logoPreviewImage.enabled = gangLogos[index] != null;
            }
            else
            {
                logoPreviewImage.sprite = null;
                logoPreviewImage.enabled = false;
            }
        }

        private void OnConfirmButtonClicked()
        {
            if (gangNameInputField == null) return;

            string gangName = gangNameInputField.text;
            if (string.IsNullOrWhiteSpace(gangName))
            {
                Debug.LogWarning("[Çete Sistemi] Çete ismi boş olamaz!");
                return;
            }

            // Save Gang Info
            CreatedGangName = gangName.Trim();
            int logoIndex = logoSelectionSlider != null ? (int)logoSelectionSlider.value : 0;
            if (gangLogos != null && logoIndex >= 0 && logoIndex < gangLogos.Count)
            {
                CreatedGangLogo = gangLogos[logoIndex];
            }
            IsGangCreated = true;

            Debug.Log($"[Çete Sistemi] Yeni çete başarıyla kuruldu! İsim: {CreatedGangName}");

            // Transition UI
            ShowAppropriateUI();
        }

        private void UpdateManagementUI()
        {
            if (managementGangNameText != null)
            {
                managementGangNameText.text = CreatedGangName;
            }

            if (managementGangLogoImage != null)
            {
                managementGangLogoImage.sprite = CreatedGangLogo;
                managementGangLogoImage.enabled = CreatedGangLogo != null;
            }
        }

        private void OnDestroy()
        {
            if (logoSelectionSlider != null)
            {
                logoSelectionSlider.onValueChanged.RemoveListener(OnLogoSliderValueChanged);
            }

            if (confirmButton != null)
            {
                confirmButton.onClick.RemoveListener(OnConfirmButtonClicked);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireSphere(transform.position, interactionDistance);
        }
    }
}
