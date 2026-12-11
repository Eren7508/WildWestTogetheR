using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using TMPro;

namespace Market
{
    public partial class MarketPaymentUI : MonoBehaviour
    {
        [System.Serializable]
        private sealed class ProductIcon
        {
            [SerializeField] private string productName;
            [SerializeField] private Sprite sprite;
            [SerializeField] private bool fillArea = true;
            [SerializeField] private Vector4 padding = Vector4.zero;
            [SerializeField] private Vector2 scale = Vector2.one;

            public string ProductName => productName;
            public Sprite Sprite => sprite;
            public bool FillArea => fillArea;
            public Vector4 Padding => padding;
            public Vector2 Scale => scale;
        }

        [System.Serializable]
        private sealed class GangLogo
        {
            [SerializeField] private MarketGang gang;
            [SerializeField] private Sprite sprite;

            public MarketGang Gang => gang;
            public Sprite Sprite => sprite;
        }

        [Header("UI References")]
        [SerializeField] private Canvas paymentCanvas;
        [SerializeField] private Button checkoutButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text totalAmountText;
        [SerializeField] private TMP_Text itemCountText;

        [Header("Payment Info UI")]
        [SerializeField] private TMP_Text customerEarningsText;
        [SerializeField] private TMP_Text gangRelationScoreText;
        [SerializeField] private TMP_Text acceptReputationImpactText;
        [SerializeField] private TMP_Text cashierTotalCashText;

        [Header("Gang Info UI")]
        [SerializeField] private TMP_Text alliedGangsText;
        [SerializeField] private TMP_Text enemyGangsText;

        [Header("Customer Gang UI")]
        [SerializeField] private Image customerGangLogoImage;
        [SerializeField] private TMP_Text customerGangNameText;
        [SerializeField] private List<GangLogo> gangLogos = new();

        [Header("Item Action UI")]
        [SerializeField] private Canvas itemActionCanvas;
        [SerializeField] private Button giftItemButton;
        [SerializeField] private Button forfeitItemButton;
        [SerializeField] private TMP_Text itemActionTitleText;

        [Header("Purchased Item Buttons UI")]
        [SerializeField] private ScrollRect purchasedItemsScrollRect;
        [SerializeField] private RectTransform purchasedItemsContent;
        [SerializeField] private Button purchasedItemButtonTemplate;
        [SerializeField] private Color giftedButtonTint = new Color(0.55f, 1f, 0.55f, 1f);

        [Header("Not Purchased Item Buttons UI")]
        [SerializeField] private ScrollRect notPurchasedItemsScrollRect;
        [SerializeField] private RectTransform notPurchasedItemsContent;
        [SerializeField] private Button notPurchasedItemButtonTemplate;
        [SerializeField] private Color notPurchasedButtonTint = new Color(1f, 0.55f, 0.55f, 1f);

        [Header("Product Icons")]
        [SerializeField] private List<ProductIcon> shelfProductIcons = new();

        [Header("Customer Log UI")]
        [SerializeField] private ScrollRect customerLogScrollRect;
        [SerializeField] private RectTransform customerLogContent;
        [SerializeField] private TMP_Text customerLogRowTemplate;
        
        [Header("Camera System")]
        [SerializeField] private Camera paymentCamera;
        [SerializeField] private RenderTexture renderTexture;
        [SerializeField] private RawImage displayImage;
        [SerializeField] private Transform paymentPlane;
        [SerializeField] private float cameraViewRefreshRate = 0.1f;
        
        [Header("Payment Settings")]
        [SerializeField] private float interactionDistance = 3f;
        [SerializeField] private float customerAtCheckoutDistance = 0.8f;
        [SerializeField] private LayerMask playerLayer;
        [SerializeField] private LayerMask emptyAreaLayer;
        [SerializeField] private string emptyObjectTag = "Seat";
        
        private bool isPlayerNear = false;
        private MarketCustomerAgent currentCustomer;
        private MarketCheckoutQueue checkoutQueue;
        private Transform emptyObject;
        private MarketCustomerAgent lastCustomer;
        private bool uiVisible;
        private readonly List<Button> purchasedItemButtons = new();
        private readonly Dictionary<Button, string> purchasedItemButtonNames = new();
        private readonly List<Button> notPurchasedItemButtons = new();
        private readonly Dictionary<Button, string> notPurchasedItemButtonNames = new();
        private readonly List<TMP_Text> logRows = new();
        private readonly List<string> actionAuditLines = new();
        private int iconConfigDirtyCounter;
        private int appliedIconConfigDirtyCounter;
        private float nextIconConfigPollTime;
        private int lastIconConfigSignature = int.MinValue;
        private static float totalCashUsd;
        private static float dayIncomeUsd;
        private static float dayProductionSpendUsd;
        private int selectedPurchasedIndex = -1;
        private string selectedPurchasedProductName;
        private bool hasPurchasedDefaultTint;
        private Color purchasedDefaultTint;

        [Header("Robbery Dialogue UI")]
        [SerializeField] private TMP_Text robberQuoteText;
        [SerializeField] private Button dialogueThreatenButton;
        [SerializeField] private Button dialoguePersuadeButton;
        [SerializeField] private Button dialogueSubmitButton;
        [SerializeField] private TMP_Text playerResponseText;

        [Header("Robbery Skill Check UI")]
        [SerializeField] private RectTransform skillCheckZoneRect;
        [SerializeField] private RectTransform skillCheckMarkerRect;
        [SerializeField] private TMP_Text skillCheckInstructionText;

        private bool isSkillCheckActive = false;
        private bool isWaitingForDialogueResolution = false;
        private float skillCheckTargetMin = 0.6f;
        private float skillCheckTargetMax = 0.8f;
        private float skillCheckValue = 0f;
        private float skillCheckSpeed = 1.8f; // value per second (0 to 1)
        private int skillCheckDirection = 1;
        private float skillCheckTimer = 4.0f; // 4 seconds time limit
        private bool isTypingRobberQuote = false;
        private Coroutine typewriterCoroutine;
        private Coroutine playerResponseCoroutine;
        private bool isShowingTrembleChoices = false;
        private bool hasSelectedDialogueOption = false;
        
        private enum ThreatStage
        {
            Stage1,
            WaitingForCounter,
            Stage2Choice,
            WaitingForStage2Resolution
        }
        private ThreatStage currentThreatStage = ThreatStage.Stage1;

        private bool hasPrecalculatedSuccess = false;
        private bool precalculatedSuccessValue = false;

        public bool IsPlayerNear => isPlayerNear;

        public static float CashUsd => totalCashUsd;

        public readonly struct DayEndReport
        {
            public readonly float IncomeUsd;
            public readonly float ProductionSpendUsd;
            public readonly float RentUsd;
            public readonly float CashBeforeRentUsd;
            public readonly float CashAfterRentUsd;

            public DayEndReport(float incomeUsd, float productionSpendUsd, float rentUsd, float cashBeforeRentUsd, float cashAfterRentUsd)
            {
                IncomeUsd = incomeUsd;
                ProductionSpendUsd = productionSpendUsd;
                RentUsd = rentUsd;
                CashBeforeRentUsd = cashBeforeRentUsd;
                CashAfterRentUsd = cashAfterRentUsd;
            }
        }

        public static void AddCashUsd(float amount)
        {
            float add = Mathf.Max(0f, amount);
            if (add <= 0f) return;
            totalCashUsd += add;
            dayIncomeUsd += add;
        }

        public static void SetCashUsd(float amount)
        {
            totalCashUsd = Mathf.Max(0f, amount);
        }

        public static bool TrySpendCashUsd(float amount)
        {
            float cost = Mathf.Max(0f, amount);
            if (cost <= 0f) return true;
            if (totalCashUsd + 0.0001f < cost) return false;
            totalCashUsd -= cost;
            if (totalCashUsd < 0f) totalCashUsd = 0f;
            dayProductionSpendUsd += cost;
            return true;
        }

        public static DayEndReport FinalizeDayEndReport(float rentUsd)
        {
            float rent = Mathf.Max(0f, rentUsd);
            float income = dayIncomeUsd;
            float prod = dayProductionSpendUsd;

            float before = totalCashUsd;
            float paid = Mathf.Min(before, rent);
            totalCashUsd -= paid;
            if (totalCashUsd < 0f) totalCashUsd = 0f;
            float after = totalCashUsd;

            dayIncomeUsd = 0f;
            dayProductionSpendUsd = 0f;

            return new DayEndReport(income, prod, paid, before, after);
        }
        
        private void Awake()
        {
            // Canvas'ı başlangıçta kapalı yap
            if (paymentCanvas != null)
                paymentCanvas.enabled = false;
                
            // Button listener'ları ekle
            if (checkoutButton != null)
                checkoutButton.onClick.AddListener(HandleCheckout);
                
            if (cancelButton != null)
                cancelButton.onClick.AddListener(HandleCancel);

            RestoreDefaultDialogueButtonListeners();

            if (giftItemButton != null)
                giftItemButton.onClick.AddListener(HandleGiftSelectedItem);
            if (forfeitItemButton != null)
                forfeitItemButton.onClick.AddListener(HandleForfeitSelectedItem);
                
            // Render texture oluştur
            if (paymentCamera != null && renderTexture == null)
            {
                renderTexture = new RenderTexture(512, 512, 24);
                paymentCamera.targetTexture = renderTexture;
                
                if (displayImage != null)
                    displayImage.texture = renderTexture;
            }
            
            // Checkout queue'yu bul
            checkoutQueue = FindObjectOfType<MarketCheckoutQueue>();
            
            // Seat objesini otomatik bul
            FindSeatObjects();

            DisableRaycastsOnInfoTexts();
            HideItemActionUI();

            ResolvePurchasedItemsReferences();
            if (purchasedItemButtonTemplate != null)
            {
                EnsureTemplateLayoutSizing(purchasedItemButtonTemplate);
                purchasedItemButtonTemplate.gameObject.SetActive(false);
                Image bg = purchasedItemButtonTemplate.targetGraphic as Image;
                if (bg != null)
                {
                    purchasedDefaultTint = bg.color;
                    hasPurchasedDefaultTint = true;
                }
            }

            ResolveNotPurchasedItemsReferences();
            if (notPurchasedItemButtonTemplate != null)
            {
                EnsureTemplateLayoutSizing(notPurchasedItemButtonTemplate);
                notPurchasedItemButtonTemplate.gameObject.SetActive(false);
            }

            if (customerLogRowTemplate != null)
            {
                customerLogRowTemplate.gameObject.SetActive(false);
            }

            if (customerLogScrollRect != null)
            {
                customerLogScrollRect.horizontal = false;
                customerLogScrollRect.vertical = true;
                customerLogScrollRect.movementType = ScrollRect.MovementType.Clamped;
                customerLogScrollRect.inertia = false;
            }

            ConfigurePurchasedItemsViewportClipping();
            ConfigureNotPurchasedItemsViewportClipping();
            ConfigureLogViewportClipping();
            UpdateExtraInfoTexts();
            HideRobberyUI();
        }

        private void DisableRaycastsOnInfoTexts()
        {
            DisableRaycast(customerEarningsText);
            DisableRaycast(gangRelationScoreText);
            DisableRaycast(acceptReputationImpactText);
            DisableRaycast(cashierTotalCashText);
            DisableRaycast(alliedGangsText);
            DisableRaycast(enemyGangsText);
            DisableRaycast(customerGangNameText);
            DisableRaycast(totalAmountText);
            DisableRaycast(itemCountText);

            if (customerGangLogoImage != null) customerGangLogoImage.raycastTarget = false;
        }

        private static void DisableRaycast(TMP_Text t)
        {
            if (t == null) return;
            t.raycastTarget = false;
            Graphic g = t as Graphic;
            if (g != null) g.raycastTarget = false;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            iconConfigDirtyCounter++;
        }
#endif

        private void ResolvePurchasedItemsReferences()
        {
            if (purchasedItemsScrollRect == null) return;

            if (purchasedItemsScrollRect.viewport == null)
            {
                Transform vt = purchasedItemsScrollRect.transform.Find("Viewport");
                if (vt != null)
                {
                    RectTransform vtr = vt as RectTransform;
                    if (vtr != null) purchasedItemsScrollRect.viewport = vtr;
                }
            }

            if (purchasedItemsScrollRect.content == null)
            {
                if (purchasedItemsContent != null)
                {
                    purchasedItemsScrollRect.content = purchasedItemsContent;
                }
                else
                {
                    Transform root = purchasedItemsScrollRect.viewport != null ? purchasedItemsScrollRect.viewport : purchasedItemsScrollRect.transform;
                    Transform ct = root.Find("Content");
                    if (ct == null && purchasedItemsScrollRect.viewport != null)
                    {
                        ct = purchasedItemsScrollRect.transform.Find("Viewport/Content");
                    }

                    RectTransform ctr = ct as RectTransform;
                    if (ctr != null) purchasedItemsScrollRect.content = ctr;
                }
            }

            if (purchasedItemsScrollRect.content != null)
            {
                purchasedItemsContent = purchasedItemsScrollRect.content;
            }

            if (purchasedItemsScrollRect.verticalScrollbar == null)
            {
                Transform sb = purchasedItemsScrollRect.transform.Find("Scrollbar Vertical");
                if (sb == null) sb = purchasedItemsScrollRect.transform.Find("Vertical Scrollbar");
                if (sb == null && purchasedItemsScrollRect.viewport != null)
                {
                    sb = purchasedItemsScrollRect.viewport.parent != null
                        ? purchasedItemsScrollRect.viewport.parent.Find("Scrollbar Vertical")
                        : null;
                }

                if (sb != null)
                {
                    Scrollbar scrollbar = sb.GetComponent<Scrollbar>();
                    if (scrollbar != null) purchasedItemsScrollRect.verticalScrollbar = scrollbar;
                }
            }
        }

        private void ConfigurePurchasedItemsViewportClipping()
        {
            if (purchasedItemsScrollRect == null) return;
            ResolvePurchasedItemsReferences();

            purchasedItemsScrollRect.horizontal = false;
            purchasedItemsScrollRect.vertical = true;
            purchasedItemsScrollRect.movementType = ScrollRect.MovementType.Clamped;
            purchasedItemsScrollRect.inertia = false;
            purchasedItemsScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            purchasedItemsScrollRect.scrollSensitivity = 20f;

            if (purchasedItemsScrollRect.verticalScrollbar != null)
            {
                purchasedItemsScrollRect.verticalScrollbar.gameObject.SetActive(true);
                purchasedItemsScrollRect.verticalScrollbar.interactable = true;
                if (purchasedItemsScrollRect.verticalScrollbar.targetGraphic != null)
                {
                    purchasedItemsScrollRect.verticalScrollbar.targetGraphic.raycastTarget = true;
                }
                if (purchasedItemsScrollRect.verticalScrollbar.handleRect != null)
                {
                    purchasedItemsScrollRect.verticalScrollbar.handleRect.gameObject.SetActive(true);
                    Image handleImg = purchasedItemsScrollRect.verticalScrollbar.handleRect.GetComponent<Image>();
                    if (handleImg != null) handleImg.enabled = true;
                    if (handleImg != null) handleImg.raycastTarget = true;
                }
            }

            RectTransform viewport = purchasedItemsScrollRect.viewport;
            if (viewport != null)
            {
                EnsureViewportRect(viewport);
                EnsureViewportMask(viewport);
            }
        }

        private void EnsurePurchasedItemsLayout()
        {
            if (purchasedItemsContent == null) return;

            ContentSizeFitter csf = purchasedItemsContent.GetComponent<ContentSizeFitter>();
            if (csf == null) csf = purchasedItemsContent.gameObject.AddComponent<ContentSizeFitter>();
            if (csf != null)
            {
                csf.enabled = true;
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            VerticalLayoutGroup vlg = purchasedItemsContent.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.enabled = true;
                vlg.childControlWidth = false;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = false;
                vlg.childForceExpandHeight = false;
                vlg.childAlignment = TextAnchor.UpperLeft;
            }

            purchasedItemsContent.anchorMin = new Vector2(0f, 1f);
            purchasedItemsContent.anchorMax = new Vector2(1f, 1f);
            purchasedItemsContent.pivot = new Vector2(0f, 1f);
            Vector2 pos = purchasedItemsContent.anchoredPosition;
            pos.x = 0f;
            purchasedItemsContent.anchoredPosition = pos;
            Vector2 size = purchasedItemsContent.sizeDelta;
            size.x = 0f;
            purchasedItemsContent.sizeDelta = size;
        }

        private void ResolveNotPurchasedItemsReferences()
        {
            if (notPurchasedItemsScrollRect == null) return;

            if (notPurchasedItemsScrollRect.viewport == null)
            {
                Transform vt = notPurchasedItemsScrollRect.transform.Find("Viewport");
                if (vt != null)
                {
                    RectTransform vtr = vt as RectTransform;
                    if (vtr != null) notPurchasedItemsScrollRect.viewport = vtr;
                }
            }

            if (notPurchasedItemsScrollRect.content == null)
            {
                if (notPurchasedItemsContent != null)
                {
                    notPurchasedItemsScrollRect.content = notPurchasedItemsContent;
                }
                else
                {
                    Transform root = notPurchasedItemsScrollRect.viewport != null ? notPurchasedItemsScrollRect.viewport : notPurchasedItemsScrollRect.transform;
                    Transform ct = root.Find("Content");
                    if (ct == null && notPurchasedItemsScrollRect.viewport != null)
                    {
                        ct = notPurchasedItemsScrollRect.transform.Find("Viewport/Content");
                    }

                    RectTransform ctr = ct as RectTransform;
                    if (ctr != null) notPurchasedItemsScrollRect.content = ctr;
                }
            }

            if (notPurchasedItemsScrollRect.content != null)
            {
                notPurchasedItemsContent = notPurchasedItemsScrollRect.content;
            }

            if (notPurchasedItemsScrollRect.verticalScrollbar == null)
            {
                Transform sb = notPurchasedItemsScrollRect.transform.Find("Scrollbar Vertical");
                if (sb == null) sb = notPurchasedItemsScrollRect.transform.Find("Vertical Scrollbar");
                if (sb == null && notPurchasedItemsScrollRect.viewport != null)
                {
                    sb = notPurchasedItemsScrollRect.viewport.parent != null
                        ? notPurchasedItemsScrollRect.viewport.parent.Find("Scrollbar Vertical")
                        : null;
                }

                if (sb != null)
                {
                    Scrollbar scrollbar = sb.GetComponent<Scrollbar>();
                    if (scrollbar != null) notPurchasedItemsScrollRect.verticalScrollbar = scrollbar;
                }
            }
        }

        private void ConfigureNotPurchasedItemsViewportClipping()
        {
            if (notPurchasedItemsScrollRect == null) return;
            ResolveNotPurchasedItemsReferences();

            notPurchasedItemsScrollRect.horizontal = false;
            notPurchasedItemsScrollRect.vertical = true;
            notPurchasedItemsScrollRect.movementType = ScrollRect.MovementType.Clamped;
            notPurchasedItemsScrollRect.inertia = false;
            notPurchasedItemsScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            notPurchasedItemsScrollRect.scrollSensitivity = 20f;

            if (notPurchasedItemsScrollRect.verticalScrollbar != null)
            {
                notPurchasedItemsScrollRect.verticalScrollbar.gameObject.SetActive(true);
                notPurchasedItemsScrollRect.verticalScrollbar.interactable = true;
                if (notPurchasedItemsScrollRect.verticalScrollbar.targetGraphic != null)
                {
                    notPurchasedItemsScrollRect.verticalScrollbar.targetGraphic.raycastTarget = true;
                }
                if (notPurchasedItemsScrollRect.verticalScrollbar.handleRect != null)
                {
                    notPurchasedItemsScrollRect.verticalScrollbar.handleRect.gameObject.SetActive(true);
                    Image handleImg = notPurchasedItemsScrollRect.verticalScrollbar.handleRect.GetComponent<Image>();
                    if (handleImg != null) handleImg.enabled = true;
                    if (handleImg != null) handleImg.raycastTarget = true;
                }
            }

            RectTransform viewport = notPurchasedItemsScrollRect.viewport;
            if (viewport != null)
            {
                EnsureViewportRect(viewport);
                EnsureViewportMask(viewport);
            }
        }

        private void EnsureNotPurchasedItemsLayout()
        {
            if (notPurchasedItemsContent == null) return;

            ContentSizeFitter csf = notPurchasedItemsContent.GetComponent<ContentSizeFitter>();
            if (csf == null) csf = notPurchasedItemsContent.gameObject.AddComponent<ContentSizeFitter>();
            if (csf != null)
            {
                csf.enabled = true;
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            VerticalLayoutGroup vlg = notPurchasedItemsContent.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.enabled = true;
                vlg.childControlWidth = false;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = false;
                vlg.childForceExpandHeight = false;
                vlg.childAlignment = TextAnchor.UpperLeft;
            }

            notPurchasedItemsContent.anchorMin = new Vector2(0f, 1f);
            notPurchasedItemsContent.anchorMax = new Vector2(1f, 1f);
            notPurchasedItemsContent.pivot = new Vector2(0f, 1f);
            Vector2 pos = notPurchasedItemsContent.anchoredPosition;
            pos.x = 0f;
            notPurchasedItemsContent.anchoredPosition = pos;
            Vector2 size = notPurchasedItemsContent.sizeDelta;
            size.x = 0f;
            notPurchasedItemsContent.sizeDelta = size;
        }

        private static void EnsureTemplateLayoutSizing(Button template)
        {
            if (template == null) return;
            RectTransform rt = template.GetComponent<RectTransform>();
            if (rt == null) return;

            LayoutElement le = template.GetComponent<LayoutElement>();
            if (le == null) le = template.gameObject.AddComponent<LayoutElement>();

            Vector2 rectSize = rt.rect.size;
            Vector2 deltaSize = new Vector2(Mathf.Abs(rt.sizeDelta.x), Mathf.Abs(rt.sizeDelta.y));
            float w = rectSize.x > 0.001f ? rectSize.x : (deltaSize.x > 0.001f ? deltaSize.x : 120f);
            float h = rectSize.y > 0.001f ? rectSize.y : (deltaSize.y > 0.001f ? deltaSize.y : 120f);

            float sx = Mathf.Abs(rt.localScale.x);
            float sy = Mathf.Abs(rt.localScale.y);
            if (sx <= 0.001f) sx = 1f;
            if (sy <= 0.001f) sy = 1f;
            float scaledW = w * sx;
            float scaledH = h * sy;

            if (le.preferredWidth <= 0.001f) le.preferredWidth = scaledW;
            if (le.preferredHeight <= 0.001f) le.preferredHeight = scaledH;
            if (le.minWidth <= 0.001f) le.minWidth = le.preferredWidth;
            if (le.minHeight <= 0.001f) le.minHeight = le.preferredHeight;

            if (le.flexibleWidth < 0.001f) le.flexibleWidth = 0f;
            if (le.flexibleHeight < 0.001f) le.flexibleHeight = 0f;
        }

        private void ConfigureLogViewportClipping()
        {
            if (customerLogScrollRect == null) return;

            RectTransform viewport = customerLogScrollRect.viewport;
            if (viewport != null)
            {
                EnsureViewportRect(viewport);
                EnsureViewportMask(viewport);
            }

            if (customerLogContent != null)
            {
                ContentSizeFitter csf = customerLogContent.GetComponent<ContentSizeFitter>();
                if (csf != null)
                {
                    csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                VerticalLayoutGroup vlg = customerLogContent.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlg.childControlWidth = true;
                    vlg.childForceExpandWidth = true;
                    vlg.childControlHeight = true;
                    vlg.childForceExpandHeight = false;
                }

                customerLogContent.anchorMin = new Vector2(0f, 1f);
                customerLogContent.anchorMax = new Vector2(1f, 1f);
                customerLogContent.pivot = new Vector2(0.5f, 1f);
                Vector2 pos = customerLogContent.anchoredPosition;
                pos.x = 0f;
                customerLogContent.anchoredPosition = pos;
                Vector2 size = customerLogContent.sizeDelta;
                size.x = 0f;
                customerLogContent.sizeDelta = size;
            }

            if (customerLogRowTemplate != null)
            {
                customerLogRowTemplate.enableWordWrapping = true;
                customerLogRowTemplate.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private static void EnsureViewportRect(RectTransform viewport)
        {
            if (viewport == null) return;
            viewport.anchorMin = new Vector2(0f, 0f);
            viewport.anchorMax = new Vector2(1f, 1f);
            viewport.pivot = new Vector2(0.5f, 0.5f);
            viewport.anchoredPosition = Vector2.zero;
            viewport.sizeDelta = Vector2.zero;
        }

        private static void EnsureViewportMask(RectTransform viewport)
        {
            if (viewport == null) return;

            Mask m = viewport.GetComponent<Mask>();
            RectMask2D rm = viewport.GetComponent<RectMask2D>();
            if (m != null) return;
            if (rm != null) return;

            viewport.gameObject.AddComponent<RectMask2D>();
        }

        private void RefreshPurchasedItemIconLayoutsIfDirty()
        {
            if (!Application.isPlaying) return;
            if (!uiVisible) return;
            if (Time.unscaledTime < nextIconConfigPollTime) return;
#if UNITY_EDITOR
            nextIconConfigPollTime = Time.unscaledTime + 0.1f;
#else
            nextIconConfigPollTime = Time.unscaledTime + 0.25f;
            int sig = ComputeIconConfigSignature();
            if (sig == lastIconConfigSignature && appliedIconConfigDirtyCounter == iconConfigDirtyCounter) return;
            lastIconConfigSignature = sig;
            appliedIconConfigDirtyCounter = iconConfigDirtyCounter;
#endif

            if (purchasedItemButtons != null && purchasedItemButtons.Count > 0)
            {
                for (int i = 0; i < purchasedItemButtons.Count; i++)
                {
                    Button btn = purchasedItemButtons[i];
                    if (btn == null) continue;
                    if (!purchasedItemButtonNames.TryGetValue(btn, out string productName)) continue;
                    if (string.IsNullOrWhiteSpace(productName)) continue;
                    productName = productName.Trim();

                    ProductIcon cfg = FindIconConfig(productName);
                    if (cfg == null) continue;

                    Image icon = FindButtonIconImage(btn);
                    if (icon == null) continue;

                    ApplyIcon(btn, icon, cfg.Sprite, cfg.FillArea, cfg.Padding, cfg.Scale);
                }
            }

            if (notPurchasedItemButtons != null && notPurchasedItemButtons.Count > 0)
            {
                for (int i = 0; i < notPurchasedItemButtons.Count; i++)
                {
                    Button btn = notPurchasedItemButtons[i];
                    if (btn == null) continue;
                    if (!notPurchasedItemButtonNames.TryGetValue(btn, out string productName)) continue;
                    if (string.IsNullOrWhiteSpace(productName)) continue;
                    productName = productName.Trim();

                    ProductIcon cfg = FindIconConfig(productName);
                    if (cfg == null) continue;

                    Image icon = FindButtonIconImage(btn);
                    if (icon == null) continue;

                    ApplyIcon(btn, icon, cfg.Sprite, cfg.FillArea, cfg.Padding, cfg.Scale);
                }
            }
        }

        private int ComputeIconConfigSignature()
        {
            unchecked
            {
                int h = 17;
                if (shelfProductIcons == null) return h;
                for (int i = 0; i < shelfProductIcons.Count; i++)
                {
                    ProductIcon e = shelfProductIcons[i];
                    if (e == null) continue;
                    h = (h * 31) + (e.ProductName != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(e.ProductName) : 0);
                    h = (h * 31) + (e.Sprite != null ? e.Sprite.GetInstanceID() : 0);
                    h = (h * 31) + (e.FillArea ? 1 : 0);
                    Vector4 p = e.Padding;
                    h = (h * 31) + Mathf.RoundToInt(p.x * 100f);
                    h = (h * 31) + Mathf.RoundToInt(p.y * 100f);
                    h = (h * 31) + Mathf.RoundToInt(p.z * 100f);
                    h = (h * 31) + Mathf.RoundToInt(p.w * 100f);
                    Vector2 s = e.Scale;
                    h = (h * 31) + Mathf.RoundToInt(s.x * 1000f);
                    h = (h * 31) + Mathf.RoundToInt(s.y * 1000f);
                }
                return h;
            }
        }
        
        private void Update()
        {
            CheckPlayerProximity();
            HandleInput();
            RefreshPurchasedItemIconLayoutsIfDirty();
            UpdateActionButtonsInteractivity();
            UpdateExtraInfoTexts();
            UpdateCameraView();

            if (currentCustomer != null && currentCustomer.IsRobberActive)
            {
                UpdateRobberyUI();
            }

            if (isSkillCheckActive)
            {
                UpdateSkillCheck();
            }
        }

        private void UpdateActionButtonsInteractivity()
        {
            bool isRobbery = currentCustomer != null && currentCustomer.IsRobberActive;
            bool can = paymentCanvas != null && paymentCanvas.enabled && uiVisible && CanInteractWithCurrentCustomer() && !isRobbery;
            if (checkoutButton != null) checkoutButton.interactable = can;
            if (cancelButton != null) cancelButton.interactable = can;

            bool canItemAction = can && selectedPurchasedIndex >= 0 && currentCustomer != null &&
                                  currentCustomer.InventoryRequests != null &&
                                  selectedPurchasedIndex < currentCustomer.InventoryRequests.Count;
            if (giftItemButton != null) giftItemButton.interactable = canItemAction;
            if (forfeitItemButton != null) forfeitItemButton.interactable = canItemAction;
        }

        private bool CanInteractWithCurrentCustomer()
        {
            if (currentCustomer == null) return false;
            if (checkoutQueue == null) return false;

            MarketCustomerAgent slot0 = checkoutQueue.GetCustomerAtSlot(0);
            if (slot0 != currentCustomer) return false;

            Vector3 slotPos = checkoutQueue.GetSlotPosition(0);
            float dist = Vector3.Distance(currentCustomer.transform.position, slotPos);
            return dist <= Mathf.Max(0.05f, customerAtCheckoutDistance);
        }
        
        private void CheckPlayerProximity()
        {
            // Eğer aktif bir soygun varsa, oyuncu uzaklaşsa bile UI'ı kapatma!
            if (currentCustomer != null && currentCustomer.IsRobberActive)
            {
                isPlayerNear = true;
                return;
            }

            // Oyuncu tespiti
            var player = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
            if (player == null) return;
            
            // EĞER SAHNEDE SEAT OBJESİ VARSA MESAFEYİ ONA GÖRE ÖLÇ, YOKSA KENDİ POZİSYONUNU KULLAN
            Vector3 targetPosition = (emptyObject != null) ? emptyObject.position : transform.position;
            
            float distance = Vector3.Distance(targetPosition, player.transform.position);
            isPlayerNear = distance <= interactionDistance;
            
            // Oyuncu yaklaştığında veya uzaklaştığında UI'yı kontrol et
            if (isPlayerNear)
            {
                ShowPaymentUI();
            }
            else
            {
                HidePaymentUI();
            }
        }
        
        private void HandleInput()
        {
            if (!isPlayerNear) return;
            
            // Eğer soygun aktifse, manuel kapatmaya (F tuşuna) izin verme!
            if (currentCustomer != null && currentCustomer.IsRobberActive) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            
            // F tuşu ile manuel aç/kapa kontrolü
            if (keyboard.fKey.wasPressedThisFrame)
            {
                if (paymentCanvas != null)
                {
                    if (paymentCanvas.enabled)
                    {
                        HidePaymentUI();
                    }
                    else
                    {
                        ShowPaymentUI();
                    }
                }
            }
        }
        
        private void ShowPaymentUI()
        {
            if (paymentCanvas == null) return;
            
            MarketCustomerAgent newCustomer = null;
            if (checkoutQueue != null)
            {
                newCustomer = checkoutQueue.GetFirstCustomerInQueue();
            }

            if (lastCustomer != newCustomer)
            {
                actionAuditLines.Clear();
            }

            if (uiVisible && paymentCanvas.enabled && lastCustomer == newCustomer)
            {
                return;
            }

            currentCustomer = newCustomer;
            lastCustomer = newCustomer;
            
            // Canvas'ı göster
            paymentCanvas.enabled = true;
            uiVisible = true;
            
            // Ödeme bilgilerini güncelle
            UpdatePaymentInfo();
            RebuildPurchasedItemButtons(currentCustomer);
            RebuildCustomerLog(currentCustomer);
            UpdateActionButtonsInteractivity();
            
            // Kamerayı aktif et
            if (paymentCamera != null)
            {
                paymentCamera.enabled = true;
                
                // Plane üzerine render et
                if (paymentPlane != null && renderTexture != null)
                {
                    Renderer planeRenderer = paymentPlane.GetComponent<Renderer>();
                    if (planeRenderer != null)
                    {
                        Material renderMaterial = new Material(Shader.Find("Unlit/Texture"));
                        renderMaterial.mainTexture = renderTexture;
                        planeRenderer.material = renderMaterial;
                    }
                }
            }
            
            Debug.Log("<Color=Green><b>[ÖDEME SİSTEMİ]</b></Color> Ödeme UI açıldı");
        }
        
        private void HidePaymentUI()
        {
            if (paymentCanvas != null)
                paymentCanvas.enabled = false;
                
            // Kamerayı kapat
            if (paymentCamera != null)
                paymentCamera.enabled = false;
                
            currentCustomer = null;
            lastCustomer = null;
            uiVisible = false;
            UpdateActionButtonsInteractivity();
            ClearPurchasedItemButtons();
            ClearNotPurchasedItemButtons();
            ClearLogRows();
            actionAuditLines.Clear();
            HideRobberyUI();
            
            Debug.Log("<Color=Red><b>[ÖDEME SİSTEMİ]</b></Color> Ödeme UI kapatıldı");
        }

        public void ForceShowRobbery(MarketCustomerAgent robber)
        {
            if (paymentCanvas == null) return;

            currentCustomer = robber;
            lastCustomer = robber;
            isPlayerNear = true;

            // Canvas ve kamerayı aç
            paymentCanvas.enabled = true;
            uiVisible = true;
            if (paymentCamera != null)
            {
                paymentCamera.enabled = true;
                if (paymentPlane != null && renderTexture != null)
                {
                    Renderer planeRenderer = paymentPlane.GetComponent<Renderer>();
                    if (planeRenderer != null)
                    {
                        Material renderMaterial = new Material(Shader.Find("Unlit/Texture"));
                        renderMaterial.mainTexture = renderTexture;
                        planeRenderer.material = renderMaterial;
                    }
                }
            }

            UpdatePaymentInfo();
            UpdateRobberyUI();
        }
        
        private void UpdateCameraView()
        {
            // Kamera görüntüsünü sürekli güncelle
            if (paymentCamera != null && displayImage != null && renderTexture != null)
            {
                if (Time.time % cameraViewRefreshRate < Time.deltaTime)
                {
                    paymentCamera.Render();
                    displayImage.texture = renderTexture;
                }
            }
        }
        
        private void UpdatePaymentInfo()
        {
            if (currentCustomer == null)
            {
                if (totalAmountText != null)
                    totalAmountText.text = "No Customer";
                    
                if (itemCountText != null)
                    itemCountText.text = "0 Items";

                RebuildPurchasedItemButtons(null);
                RebuildNotPurchasedItemButtons(null);
                RebuildCustomerLog(null);
                UpdateActionButtonsInteractivity();
                UpdateExtraInfoTexts();
                HideRobberyUI();
                return;
            }
            
            float totalAmount = currentCustomer.TotalOwed;
            int itemCount = currentCustomer.TotalPurchasedCount;

            if (totalAmountText != null)
                totalAmountText.text = $"Total: {totalAmount:F2} USD";
                
            if (itemCountText != null)
                itemCountText.text = $"{itemCount} Items";

            RebuildPurchasedItemButtons(currentCustomer);
            RebuildNotPurchasedItemButtons(currentCustomer);
            RebuildCustomerLog(currentCustomer);
            UpdateActionButtonsInteractivity();
            UpdateExtraInfoTexts();

            // Handle robbery check
            if (currentCustomer.IsRobberActive)
            {
                UpdateRobberyUI();
            }
            else
            {
                HideRobberyUI();
            }
        }

        private void ClearPurchasedItemButtons()
        {
            for (int i = 0; i < purchasedItemButtons.Count; i++)
            {
                if (purchasedItemButtons[i] != null)
                {
                    Destroy(purchasedItemButtons[i].gameObject);
                }
            }
            purchasedItemButtons.Clear();
            purchasedItemButtonNames.Clear();
            selectedPurchasedIndex = -1;
            selectedPurchasedProductName = null;
            HideItemActionUI();
        }

        private void ClearNotPurchasedItemButtons()
        {
            for (int i = 0; i < notPurchasedItemButtons.Count; i++)
            {
                if (notPurchasedItemButtons[i] != null)
                {
                    Destroy(notPurchasedItemButtons[i].gameObject);
                }
            }
            notPurchasedItemButtons.Clear();
            notPurchasedItemButtonNames.Clear();
        }

        private void ClearLogRows()
        {
            for (int i = 0; i < logRows.Count; i++)
            {
                if (logRows[i] != null)
                {
                    Destroy(logRows[i].gameObject);
                }
            }
            logRows.Clear();
        }

        private void CheckCustomerMovement()
        {
            if (currentCustomer == null) return;
            
            // Müşterinin mevcut durumunu kontrol et
            var customerType = currentCustomer.GetType();
            var stateField = customerType.GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            
            if (stateField != null)
            {
                var currentState = stateField.GetValue(currentCustomer);
                
                // Müşterinin pozisyonunu kontrol et
                Vector3 customerPos = currentCustomer.transform.position;
                Vector3 exitPos = checkoutQueue.ExitPoint != null ? checkoutQueue.ExitPoint.position : Vector3.zero;
                float distance = Vector3.Distance(customerPos, exitPos);
                
                // Eğer müşteri hala kilitliyse zorla yönlendir
                if (distance > 2f && currentState.ToString().Contains("Exit"))
                {
                    currentCustomer.transform.position = checkoutQueue.ExitPoint.position;
                }
            }
        }
        
        private void FindSeatObjects()
        {
            // Sahnede "Seat" tag'ine sahip objeyi bulur
            GameObject[] seatObjects = GameObject.FindGameObjectsWithTag(emptyObjectTag);
            
            if (seatObjects != null && seatObjects.Length > 0)
            {
                emptyObject = seatObjects[0].transform;
            }
        }
        
        private void OnDestroy()
        {
            if (renderTexture != null)
            {
                renderTexture.Release();
            }
            
            if (checkoutButton != null)
                checkoutButton.onClick.RemoveListener(HandleCheckout);
                
            if (cancelButton != null)
                cancelButton.onClick.RemoveListener(HandleCancel);
        }
        
        private void EnsureRobberyDialogueUI()
        {
            // Expose via serialized fields instead of instantiating dynamically
        }

        private void SetupButtonColors(Button btn, Color normal, Color highlighted)
        {
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = normal;
            cb.highlightedColor = highlighted;
            cb.pressedColor = normal * 0.7f;
            cb.selectedColor = highlighted;
            cb.disabledColor = normal * 0.5f;
            btn.colors = cb;
        }

        private void OnDrawGizmosSelected()
        {
            // Editörde algılama alanını Seat objesinin (veya scriptin) merkezinde daire olarak çizer
            Vector3 centerPosition = (emptyObject != null) ? emptyObject.position : transform.position;
            
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(centerPosition, interactionDistance);
            
            if (paymentPlane != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireCube(paymentPlane.position, paymentPlane.localScale);
            }
        }
    }
}
