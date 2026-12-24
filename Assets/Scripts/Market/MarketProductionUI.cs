using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Market
{
    public sealed class MarketProductionUI : MonoBehaviour
    {
        [Serializable]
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

        [Header("Root")]
        [SerializeField] private Canvas canvas;

        [Header("Weapon List UI")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform content;
        [SerializeField] private Button weaponButtonTemplate;

        [Header("Selection UI")]
        [SerializeField] private TMP_Text selectedWeaponNameText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button buyReadyButton;
        [SerializeField] private Button buyPartsButton;
        [SerializeField] private Button craftButton;
        [SerializeField] private TMP_Text buyReadyLabel;
        [SerializeField] private TMP_Text buyPartsLabel;
        [SerializeField] private TMP_Text craftLabel;
        [SerializeField] private TMP_Text courierOrdersText;
        [SerializeField] private TMP_Text orderPriceText;
        [SerializeField] private TMP_Text totalCashText;

        [Header("Preview UI")]
        [SerializeField] private Camera previewCamera;
        [SerializeField] private RawImage previewImage;
        [SerializeField] private Transform previewSpawnPoint;
        [SerializeField] private float previewSpinDegreesPerSecond = 45f;
        [SerializeField] private int previewTextureSize = 512;

        [Header("Product Icons")]
        [SerializeField] private List<ProductIcon> weaponIcons = new();

        [Header("Selection Highlight")]
        [SerializeField] private Color selectedButtonTint = new(1f, 0.95f, 0.65f, 1f);
        [SerializeField, Range(0f, 1f)] private float selectedButtonTintStrength = 0.55f;

        private readonly List<Button> buttons = new();
        private readonly Dictionary<Button, string> buttonProductNames = new();
        private readonly Dictionary<Button, MarketProductionStation.WeaponOffer> buttonOffers = new();
        private readonly Dictionary<Button, int> buttonIconSignatures = new();
        private readonly Dictionary<Button, ColorBlock> buttonBaseColors = new();
        private readonly Dictionary<Button, Color> buttonBaseGraphicColors = new();
        private MarketProductionStation station;
        private string selectedProductName;
        private RenderTexture previewTexture;
        private GameObject previewInstance;
        private string previewProductKey;
        private Transform previewSpinPivot;
        private float nextIconPollTime;
        private Scrollbar hookedScrollbar;
        private bool isOpen;

        public bool IsOpen => isOpen;
        public MarketProductionStation Station => station;

        private void Awake()
        {
            if (canvas != null) canvas.enabled = false;
            EnsureUiEventSystem();
            EnsureCanvasRaycaster();
            ResolveSelectionUiReferencesIfNeeded();
            EnsureSelectionButtonListeners();

            EnsurePreviewRenderTexture();
            SetPreviewActive(false);
        }

        public void Open(MarketProductionStation targetStation)
        {
            if (isOpen && ReferenceEquals(station, targetStation)) return;
            station = targetStation;
            isOpen = station != null;
            if (canvas != null) canvas.enabled = station != null;
            EnsureUiEventSystem();
            EnsureCanvasRaycaster();
            ResolveSelectionUiReferencesIfNeeded();
            EnsureSelectionButtonListeners();
            EnsureWeaponListScrollLayout();
            RebuildList();
            SelectFirstIfNeeded();
            RefreshButtonSelectionVisuals();
            RefreshSelectionUI();
            SetPreviewActive(IsOpen);
            RefreshPreview();
            if (isOpen)
            {
                MarketSfxPlayer.Play2D("16_Own_Recordings", "foley_drawer_open_01", volume: 0.85f, cooldownKey: "drawer_open", cooldownSeconds: 0.2f);
            }
        }

        public void Close()
        {
            bool wasOpen = isOpen;
            station = null;
            selectedProductName = null;
            isOpen = false;
            if (canvas != null) canvas.enabled = false;
            if (wasOpen)
            {
                MarketSfxPlayer.Play2D("16_Own_Recordings", "foley_drawer_close_01", volume: 0.85f, cooldownKey: "drawer_close", cooldownSeconds: 0.2f);
            }
            ClearButtons();
            RefreshSelectionUI();
            ClearPreview();
            SetPreviewActive(false);
        }

        public void Tick()
        {
            if (!IsOpen) return;
            RefreshSelectionUI();
            RefreshWeaponButtonIconsIfDirty();
            HandleMouseWheelScroll();
            TickPreviewSpin();
        }

        private void RebuildList()
        {
            ClearButtons();
            if (station == null) return;
            if (content == null) return;
            if (weaponButtonTemplate == null) return;

            EnsureWeaponListScrollLayout();

            IReadOnlyList<MarketProductionStation.WeaponOffer> offers = station.Offers;
            if (offers == null) return;

            RectTransform templateRt = weaponButtonTemplate.GetComponent<RectTransform>();
            LayoutElement templateLe = weaponButtonTemplate.GetComponent<LayoutElement>();

            for (int i = 0; i < offers.Count; i++)
            {
                MarketProductionStation.WeaponOffer o = offers[i];
                if (o == null) continue;
                if (string.IsNullOrWhiteSpace(o.ProductName)) continue;

                string productName = o.ProductName.Trim();
                Button btn = Instantiate(weaponButtonTemplate, content);
                btn.gameObject.SetActive(true);
                btn.transform.localScale = weaponButtonTemplate.transform.localScale;
                btn.onClick.AddListener(() => OnSelect(productName));
                TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = productName;
                ApplyButtonSizing(templateRt, templateLe, btn);

                Image icon = FindButtonIconImage(btn);
                ProductIcon cfg = FindIconConfig(productName);
                Sprite effSprite = cfg != null ? cfg.Sprite : o.ButtonIconSprite;
                bool effFillArea = cfg != null ? cfg.FillArea : o.ButtonIconFillArea;
                Vector4 effPadding = cfg != null ? cfg.Padding : o.ButtonIconPadding;
                Vector2 effScale = cfg != null ? cfg.Scale : o.ButtonIconScale;
                ApplyIcon(btn, icon, effSprite, effFillArea, effPadding, effScale);

                buttons.Add(btn);
                buttonProductNames[btn] = productName;
                buttonOffers[btn] = o;
                buttonIconSignatures[btn] = ComputeIconSignature(effSprite, effFillArea, effPadding, effScale);
                buttonBaseColors[btn] = btn.colors;
                Graphic bg = FindButtonBackgroundGraphic(btn, icon);
                if (bg != null) buttonBaseGraphicColors[btn] = bg.color;
            }

            Canvas.ForceUpdateCanvases();
            if (content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            if (content != null) content.anchoredPosition = Vector2.zero;
            if (scrollRect != null)
            {
                scrollRect.velocity = Vector2.zero;
                scrollRect.normalizedPosition = new Vector2(0f, 1f);
                scrollRect.verticalNormalizedPosition = 1f;
            }

            EnsureWeaponListScrollLayout();
        }

        private ProductIcon FindIconConfig(string productName)
        {
            if (weaponIcons == null || weaponIcons.Count == 0) return null;
            if (string.IsNullOrWhiteSpace(productName)) return null;

            string key = productName.Trim();
            for (int i = 0; i < weaponIcons.Count; i++)
            {
                ProductIcon cfg = weaponIcons[i];
                if (cfg == null) continue;
                if (string.IsNullOrWhiteSpace(cfg.ProductName)) continue;
                if (!string.Equals(cfg.ProductName.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                return cfg;
            }

            return null;
        }

        private void OnSelect(string productName)
        {
            selectedProductName = productName;
            RefreshButtonSelectionVisuals();
            RefreshSelectionUI();
            RefreshPreview();
        }

        private void RefreshButtonSelectionVisuals()
        {
            if (buttons == null || buttons.Count == 0) return;

            string selected = string.IsNullOrWhiteSpace(selectedProductName) ? null : selectedProductName.Trim();
            for (int i = 0; i < buttons.Count; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (!buttonBaseColors.TryGetValue(btn, out ColorBlock baseColors))
                {
                    baseColors = btn.colors;
                    buttonBaseColors[btn] = baseColors;
                }

                string productName = null;
                if (buttonProductNames.TryGetValue(btn, out string n)) productName = n;
                bool isSelected = !string.IsNullOrWhiteSpace(selected) &&
                                  !string.IsNullOrWhiteSpace(productName) &&
                                  string.Equals(productName.Trim(), selected, StringComparison.OrdinalIgnoreCase);

                if (!isSelected)
                {
                    btn.colors = baseColors;
                    Graphic bg = FindButtonBackgroundGraphic(btn, FindButtonIconImage(btn));
                    if (bg != null)
                    {
                        if (!buttonBaseGraphicColors.TryGetValue(btn, out Color baseGraphicColor))
                        {
                            baseGraphicColor = bg.color;
                            buttonBaseGraphicColors[btn] = baseGraphicColor;
                        }
                        bg.color = baseGraphicColor;
                    }
                    continue;
                }

                ColorBlock cb = baseColors;
                cb.normalColor = MultiplyRgbPreserveAlpha(cb.normalColor, selectedButtonTint);
                cb.highlightedColor = MultiplyRgbPreserveAlpha(cb.highlightedColor, selectedButtonTint);
                cb.pressedColor = MultiplyRgbPreserveAlpha(cb.pressedColor, selectedButtonTint);
                cb.selectedColor = MultiplyRgbPreserveAlpha(cb.selectedColor, selectedButtonTint);
                btn.colors = cb;

                Graphic selectedBg = FindButtonBackgroundGraphic(btn, FindButtonIconImage(btn));
                if (selectedBg != null)
                {
                    if (!buttonBaseGraphicColors.TryGetValue(btn, out Color baseGraphicColor))
                    {
                        baseGraphicColor = selectedBg.color;
                        buttonBaseGraphicColors[btn] = baseGraphicColor;
                    }
                    selectedBg.color = LerpRgbPreserveAlpha(baseGraphicColor, selectedButtonTint, selectedButtonTintStrength);
                }
            }
        }

        private static Color MultiplyRgbPreserveAlpha(Color a, Color b)
        {
            return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
        }

        private static Color LerpRgbPreserveAlpha(Color from, Color to, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(
                Mathf.Lerp(from.r, to.r, t),
                Mathf.Lerp(from.g, to.g, t),
                Mathf.Lerp(from.b, to.b, t),
                from.a);
        }

        private static Graphic FindButtonBackgroundGraphic(Button btn, Image icon)
        {
            if (btn == null) return null;
            Graphic tg = btn.targetGraphic;
            if (tg != null && (icon == null || !ReferenceEquals(tg, icon)))
            {
                if (!string.Equals(tg.gameObject.name, "Icon", StringComparison.OrdinalIgnoreCase))
                {
                    return tg;
                }
            }

            Image rootImg = btn.GetComponent<Image>();
            if (rootImg != null && (icon == null || !ReferenceEquals(rootImg, icon)))
            {
                return rootImg;
            }

            Image[] images = btn.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                if (icon != null && ReferenceEquals(img, icon)) continue;
                if (string.Equals(img.gameObject.name, "Icon", StringComparison.OrdinalIgnoreCase)) continue;
                return img;
            }

            return null;
        }

        private void SelectFirstIfNeeded()
        {
            if (station == null) return;
            if (!string.IsNullOrWhiteSpace(selectedProductName)) return;
            IReadOnlyList<MarketProductionStation.WeaponOffer> offers = station.Offers;
            if (offers == null || offers.Count == 0) return;
            MarketProductionStation.WeaponOffer first = offers[0];
            if (first == null || string.IsNullOrWhiteSpace(first.ProductName)) return;
            selectedProductName = first.ProductName.Trim();
        }

        private void RefreshSelectionUI()
        {
            if (selectedWeaponNameText != null)
            {
                selectedWeaponNameText.text = string.IsNullOrWhiteSpace(selectedProductName) ? "-" : selectedProductName;
                selectedWeaponNameText.raycastTarget = false;
            }

            if (statusText != null) statusText.raycastTarget = false;
            if (buyReadyLabel != null) buyReadyLabel.raycastTarget = false;
            if (buyPartsLabel != null) buyPartsLabel.raycastTarget = false;
            if (craftLabel != null) craftLabel.raycastTarget = false;
            if (courierOrdersText != null) courierOrdersText.raycastTarget = false;
            if (orderPriceText != null) orderPriceText.raycastTarget = false;
            if (totalCashText != null) totalCashText.raycastTarget = false;

            if (station == null || string.IsNullOrWhiteSpace(selectedProductName))
            {
                SetInteractable(false);
                if (buyReadyLabel != null) buyReadyLabel.text = "Buy Ready";
                if (buyPartsLabel != null) buyPartsLabel.text = "Buy Parts";
                if (craftLabel != null) craftLabel.text = "Craft";
                if (courierOrdersText != null) courierOrdersText.text = "";
                if (orderPriceText != null) orderPriceText.text = "";
                if (totalCashText != null) totalCashText.text = "";
                ClearPreview();
                return;
            }

            MarketProductionStation.WeaponOffer offer = null;
            IReadOnlyList<MarketProductionStation.WeaponOffer> offers = station.Offers;
            for (int i = 0; i < offers.Count; i++)
            {
                MarketProductionStation.WeaponOffer o = offers[i];
                if (o == null) continue;
                if (string.IsNullOrWhiteSpace(o.ProductName)) continue;
                if (!string.Equals(o.ProductName.Trim(), selectedProductName, System.StringComparison.OrdinalIgnoreCase)) continue;
                offer = o;
                break;
            }

            bool canCraft = station.CanCraft(selectedProductName);
            SetInteractable(true);
            if (craftButton != null) craftButton.interactable = canCraft;

            if (buyReadyLabel != null && offer != null) buyReadyLabel.text = $"Buy Ready ({offer.BuyReadyCostUsd:0.##} USD)";
            if (buyPartsLabel != null && offer != null) buyPartsLabel.text = $"Buy Parts ({offer.BuyPartsCostUsd:0.##} USD)";
            if (craftLabel != null && offer != null)
            {
                int parts = station.GetPartsCount(selectedProductName);
                craftLabel.text = $"Craft ({parts}/{offer.AmountPerOrder} parts, {offer.CraftSuccessChance * 100f:0}% )";
            }

            if (orderPriceText != null)
            {
                orderPriceText.text = offer != null ? $"Price: {offer.BuyReadyCostUsd:0.##} USD" : "";
            }

            if (totalCashText != null)
            {
                totalCashText.text = $"Cash: {MarketPaymentUI.CashUsd:0.##} USD";
            }

            RefreshCourierOrdersUI();
        }

        private void RefreshCourierOrdersUI()
        {
            if (courierOrdersText == null) return;
            if (station == null)
            {
                courierOrdersText.text = "";
                return;
            }

            List<string> lines = null;
            if (!station.TryGetCourierOrdersStatusLines(out lines) || lines == null || lines.Count == 0)
            {
                courierOrdersText.text = "";
                return;
            }

            courierOrdersText.text = string.Join("\n", lines);
        }

        private void SetInteractable(bool value)
        {
            if (buyReadyButton != null) buyReadyButton.interactable = value;
            if (buyPartsButton != null) buyPartsButton.interactable = value;
            if (craftButton != null) craftButton.interactable = value;
        }

        private void OnBuyReady()
        {
            if (station == null) return;
            if (string.IsNullOrWhiteSpace(selectedProductName)) return;
            bool ok = station.TryOrderReady(selectedProductName, out string msg);
            if (statusText != null) statusText.text = msg;
            Debug.Log($"[MarketProductionUI] Buy Ready: {(ok ? "OK" : "FAIL")} - {msg}");
            RefreshCourierOrdersUI();
        }

        private void OnBuyParts()
        {
            if (station == null) return;
            if (string.IsNullOrWhiteSpace(selectedProductName)) return;
            bool ok = station.TryOrderParts(selectedProductName, out string msg);
            if (statusText != null) statusText.text = msg;
            Debug.Log($"[MarketProductionUI] Buy Parts: {(ok ? "OK" : "FAIL")} - {msg}");
        }

        private void OnCraft()
        {
            if (station == null) return;
            if (string.IsNullOrWhiteSpace(selectedProductName)) return;
            bool ok = station.TryCraft(selectedProductName, out bool success, out string msg);
            if (statusText != null) statusText.text = msg;
            Debug.Log($"[MarketProductionUI] Craft: {(ok ? "OK" : "FAIL")} - {msg}");
            if (success) RefreshSelectionUI();
        }

        private void EnsureSelectionButtonListeners()
        {
            if (buyReadyButton != null)
            {
                buyReadyButton.onClick.RemoveListener(OnBuyReady);
                buyReadyButton.onClick.AddListener(OnBuyReady);
            }
            if (buyPartsButton != null)
            {
                buyPartsButton.onClick.RemoveListener(OnBuyParts);
                buyPartsButton.onClick.AddListener(OnBuyParts);
            }
            if (craftButton != null)
            {
                craftButton.onClick.RemoveListener(OnCraft);
                craftButton.onClick.AddListener(OnCraft);
            }
        }

        private void ResolveSelectionUiReferencesIfNeeded()
        {
            if (buyReadyButton != null && buyPartsButton != null && craftButton != null) return;

            Button[] all = GetComponentsInChildren<Button>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Button b = all[i];
                if (b == null) continue;

                TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
                string label = t != null ? t.text : null;

                if (buyReadyButton == null && LooksLikeBuyReady(label, b.name))
                {
                    buyReadyButton = b;
                    continue;
                }
                if (buyPartsButton == null && LooksLikeBuyParts(label, b.name))
                {
                    buyPartsButton = b;
                    continue;
                }
                if (craftButton == null && LooksLikeCraft(label, b.name))
                {
                    craftButton = b;
                    continue;
                }
            }
        }

        private static bool LooksLikeBuyReady(string label, string name)
        {
            if (!string.IsNullOrWhiteSpace(label) && label.IndexOf("buy ready", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrWhiteSpace(name) && name.IndexOf("ready", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool LooksLikeBuyParts(string label, string name)
        {
            if (!string.IsNullOrWhiteSpace(label) && label.IndexOf("buy parts", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrWhiteSpace(name) && name.IndexOf("parts", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool LooksLikeCraft(string label, string name)
        {
            if (!string.IsNullOrWhiteSpace(label) && label.IndexOf("craft", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrWhiteSpace(name) && name.IndexOf("craft", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private void HandleMouseWheelScroll()
        {
            if (!Application.isPlaying) return;
            if (scrollRect == null) return;
            if (!scrollRect.vertical) return;
            if (content == null) return;

            Mouse m = Mouse.current;
            if (m == null) return;
            float wheelY = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheelY) < 0.01f) return;

            if (!TryGetScrollMaxY(out float maxY)) return;
            if (maxY <= 0.001f) return;

            float sens = Mathf.Max(10f, scrollRect.scrollSensitivity);
            float deltaY = (-wheelY) * Mathf.Clamp(sens * 0.1f, 1.5f, 25f);
            Vector2 pos = content.anchoredPosition;
            pos.y = Mathf.Clamp(pos.y + deltaY, 0f, maxY);
            content.anchoredPosition = pos;
            SyncScrollbarToContent(maxY);
        }

        private static void EnsureUiEventSystem()
        {
            if (EventSystem.current != null) return;

            GameObject go = new("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            EventSystem es = go.GetComponent<EventSystem>();
            if (es != null) es.sendNavigationEvents = true;
        }

        private void EnsureCanvasRaycaster()
        {
            if (canvas == null) return;
            GraphicRaycaster gr = canvas.GetComponent<GraphicRaycaster>();
            if (gr == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        private void ClearButtons()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i] != null) Destroy(buttons[i].gameObject);
            }
            buttons.Clear();
            buttonProductNames.Clear();
            buttonOffers.Clear();
            buttonIconSignatures.Clear();
            buttonBaseColors.Clear();
            buttonBaseGraphicColors.Clear();
        }

        private void RefreshWeaponButtonIconsIfDirty()
        {
            if (!Application.isPlaying) return;
            if (station == null) return;
            if (buttons == null || buttons.Count == 0) return;
            if (Time.unscaledTime < nextIconPollTime) return;
            nextIconPollTime = Time.unscaledTime + 0.1f;

            for (int i = 0; i < buttons.Count; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (!buttonOffers.TryGetValue(btn, out MarketProductionStation.WeaponOffer offer)) continue;
                if (offer == null) continue;

                Image icon = FindButtonIconImage(btn);
                if (icon == null) continue;

                string productName = null;
                if (buttonProductNames.TryGetValue(btn, out string n)) productName = n;
                if (string.IsNullOrWhiteSpace(productName)) productName = offer.ProductName;

                ProductIcon cfg = FindIconConfig(productName);
                Sprite effSprite = cfg != null ? cfg.Sprite : offer.ButtonIconSprite;
                bool effFillArea = cfg != null ? cfg.FillArea : offer.ButtonIconFillArea;
                Vector4 effPadding = cfg != null ? cfg.Padding : offer.ButtonIconPadding;
                Vector2 effScale = cfg != null ? cfg.Scale : offer.ButtonIconScale;

                int sig = ComputeIconSignature(effSprite, effFillArea, effPadding, effScale);
                if (buttonIconSignatures.TryGetValue(btn, out int last) && last == sig) continue;
                buttonIconSignatures[btn] = sig;

                ApplyIcon(btn, icon, effSprite, effFillArea, effPadding, effScale);
            }
        }

        private static int ComputeIconSignature(Sprite sprite, bool fillArea, Vector4 padding, Vector2 scale)
        {
            unchecked
            {
                int h = 17;
                h = (h * 31) ^ (sprite != null ? sprite.GetInstanceID() : 0);
                h = (h * 31) ^ (fillArea ? 1 : 0);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(padding.x);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(padding.y);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(padding.z);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(padding.w);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(scale.x);
                h = (h * 31) ^ BitConverter.SingleToInt32Bits(scale.y);
                return h;
            }
        }

        private void EnsurePreviewRenderTexture()
        {
            if (previewCamera == null) return;
            if (previewImage == null) return;

            int s = Mathf.Clamp(previewTextureSize, 128, 2048);
            if (previewTexture == null || previewTexture.width != s || previewTexture.height != s)
            {
                if (previewTexture != null)
                {
                    previewTexture.Release();
                    Destroy(previewTexture);
                }

                previewTexture = new RenderTexture(s, s, 24);
            }

            previewCamera.targetTexture = previewTexture;
            previewImage.texture = previewTexture;
        }

        private void SetPreviewActive(bool value)
        {
            if (previewCamera != null) previewCamera.enabled = value;
            if (previewImage != null) previewImage.enabled = value;
        }

        private void RefreshPreview()
        {
            if (!IsOpen) return;
            if (station == null) return;
            if (string.IsNullOrWhiteSpace(selectedProductName))
            {
                ClearPreview();
                return;
            }

            MarketProductionStation.WeaponOffer offer = null;
            IReadOnlyList<MarketProductionStation.WeaponOffer> offers = station.Offers;
            for (int i = 0; i < offers.Count; i++)
            {
                MarketProductionStation.WeaponOffer o = offers[i];
                if (o == null) continue;
                if (string.IsNullOrWhiteSpace(o.ProductName)) continue;
                if (!string.Equals(o.ProductName.Trim(), selectedProductName, System.StringComparison.OrdinalIgnoreCase)) continue;
                offer = o;
                break;
            }

            string key = selectedProductName.Trim();
            GameObject prefab = offer != null ? offer.PreviewPrefab : null;
            if (prefab == null || previewSpawnPoint == null)
            {
                ClearPreview();
                return;
            }

            if (previewInstance != null && string.Equals(previewProductKey, key, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ClearPreview();
            previewProductKey = key;
            if (previewSpinPivot == null)
            {
                GameObject go = new("PreviewSpinPivot");
                previewSpinPivot = go.transform;
            }

            previewSpinPivot.SetParent(previewSpawnPoint, worldPositionStays: false);
            previewSpinPivot.localPosition = Vector3.zero;
            previewSpinPivot.localRotation = Quaternion.identity;
            previewSpinPivot.localScale = Vector3.one;

            previewInstance = Instantiate(prefab, previewSpinPivot, worldPositionStays: false);
            previewInstance.transform.localPosition = Vector3.zero;
            float yaw = offer != null ? offer.PreviewYawOffsetDegrees : 0f;
            previewInstance.transform.localRotation = prefab.transform.localRotation * Quaternion.Euler(0f, yaw, 0f);
            previewInstance.transform.localScale = prefab.transform.localScale;
        }

        private void TickPreviewSpin()
        {
            if (previewInstance == null) return;
            if (previewSpinPivot == null) return;
            float speed = previewSpinDegreesPerSecond;
            if (Mathf.Abs(speed) < 0.001f) return;
            previewSpinPivot.Rotate(Vector3.up, speed * Time.unscaledDeltaTime, Space.World);
        }

        private void ClearPreview()
        {
            previewProductKey = null;
            if (previewInstance != null)
            {
                Destroy(previewInstance);
                previewInstance = null;
            }

            if (previewSpinPivot != null)
            {
                previewSpinPivot.localRotation = Quaternion.identity;
            }
        }

        private void EnsureWeaponListScrollLayout()
        {
            if (scrollRect == null) return;

            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = Mathf.Max(10f, scrollRect.scrollSensitivity);
            scrollRect.inertia = true;

            if (scrollRect.viewport == null)
            {
                Transform t = scrollRect.transform.Find("Viewport");
                if (t != null) scrollRect.viewport = t as RectTransform;
            }

            if (scrollRect.content == null && content != null)
            {
                scrollRect.content = content;
            }

            RectTransform viewport = scrollRect.viewport;
            if (viewport != null)
            {
                viewport.anchorMin = Vector2.zero;
                viewport.anchorMax = Vector2.one;
                viewport.pivot = new Vector2(0.5f, 0.5f);
                viewport.anchoredPosition = Vector2.zero;
                viewport.sizeDelta = Vector2.zero;

                if (viewport.GetComponent<Mask>() == null && viewport.GetComponent<RectMask2D>() == null)
                {
                    viewport.gameObject.AddComponent<RectMask2D>();
                }

                Graphic g = viewport.GetComponent<Graphic>();
                if (g == null)
                {
                    Image img = viewport.gameObject.AddComponent<Image>();
                    img.color = new Color(0f, 0f, 0f, 0f);
                    img.raycastTarget = true;
                }
                else
                {
                    g.raycastTarget = true;
                }
            }

            EnsureVerticalScrollbar();

            if (content == null) return;

            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            Vector2 s = content.sizeDelta;
            s.x = 0f;
            content.sizeDelta = s;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            if (vlg == null) vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            if (csf == null) csf = content.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.enabled = false;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            ComputeAndApplyContentHeight();
        }

        private void ComputeAndApplyContentHeight()
        {
            if (content == null) return;
            float h = ComputeContentHeight(content);
            Vector2 sd = content.sizeDelta;
            sd.y = Mathf.Max(0f, h);
            content.sizeDelta = sd;
            if (TryGetScrollMaxY(out float maxY))
            {
                SyncScrollbarToContent(maxY);
            }
        }

        private static float ComputeContentHeight(RectTransform content)
        {
            if (content == null) return 0f;

            float total = 0f;
            int activeCount = 0;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            float spacing = vlg != null ? Mathf.Max(0f, vlg.spacing) : 0f;
            float padTop = vlg != null ? Mathf.Max(0f, vlg.padding.top) : 0f;
            float padBottom = vlg != null ? Mathf.Max(0f, vlg.padding.bottom) : 0f;
            total += padTop + padBottom;

            for (int i = 0; i < content.childCount; i++)
            {
                Transform c = content.GetChild(i);
                if (c == null) continue;
                GameObject go = c.gameObject;
                if (go == null || !go.activeSelf) continue;
                RectTransform rt = c as RectTransform;
                if (rt == null) continue;

                float h = 0f;
                LayoutElement le = rt.GetComponent<LayoutElement>();
                if (le != null && !le.ignoreLayout && le.preferredHeight > 0.01f)
                {
                    h = le.preferredHeight;
                }
                else
                {
                    h = rt.rect.height;
                    if (h <= 0.01f) h = Mathf.Abs(rt.sizeDelta.y);
                }

                total += Mathf.Max(0f, h);
                activeCount++;
            }

            if (activeCount > 1)
            {
                total += spacing * (activeCount - 1);
            }

            return total;
        }

        private void EnsureVerticalScrollbar()
        {
            if (scrollRect == null) return;

            Scrollbar sb = scrollRect.verticalScrollbar;
            if (sb == null)
            {
                Scrollbar[] all = scrollRect.GetComponentsInChildren<Scrollbar>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Scrollbar c = all[i];
                    if (c == null) continue;
                    string n = c.gameObject.name;
                    if (!string.IsNullOrWhiteSpace(n) && n.IndexOf("vertical", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sb = c;
                        break;
                    }
                    if (sb == null) sb = c;
                }
            }

            if (sb == null) return;

            scrollRect.verticalScrollbar = sb;
            if (!sb.gameObject.activeSelf) sb.gameObject.SetActive(true);

            if (sb.handleRect == null)
            {
                Transform h = sb.transform.Find("Sliding Area/Handle");
                if (h == null) h = sb.transform.Find("Handle");
                if (h != null) sb.handleRect = h as RectTransform;
            }

            sb.direction = Scrollbar.Direction.BottomToTop;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scrollRect.verticalScrollbarSpacing = 0f;

            sb.interactable = true;
            EnsureScrollbarRaycast(sb);
            HookScrollbarToScrollRect(sb);
            if (TryGetScrollMaxY(out float maxY))
            {
                SyncScrollbarToContent(maxY);
            }
        }

        private void HookScrollbarToScrollRect(Scrollbar sb)
        {
            if (sb == null || scrollRect == null) return;

            if (hookedScrollbar != null && hookedScrollbar != sb)
            {
                hookedScrollbar.onValueChanged.RemoveListener(OnVerticalScrollbarValueChanged);
                scrollRect.onValueChanged.RemoveListener(OnScrollRectValueChanged);
            }

            hookedScrollbar = sb;
            sb.onValueChanged.RemoveListener(OnVerticalScrollbarValueChanged);
            sb.onValueChanged.AddListener(OnVerticalScrollbarValueChanged);

            scrollRect.onValueChanged.RemoveListener(OnScrollRectValueChanged);
            scrollRect.onValueChanged.AddListener(OnScrollRectValueChanged);
        }

        private void OnVerticalScrollbarValueChanged(float value)
        {
            if (content == null) return;
            if (!TryGetScrollMaxY(out float maxY)) return;
            if (maxY <= 0.001f) return;

            float normalized = Mathf.Clamp01(value);
            Vector2 pos = content.anchoredPosition;
            pos.y = (1f - normalized) * maxY;
            content.anchoredPosition = pos;
        }

        private void OnScrollRectValueChanged(Vector2 value)
        {
            if (hookedScrollbar == null) return;
            if (!TryGetScrollMaxY(out float maxY)) return;
            SyncScrollbarToContent(maxY);
        }

        private static void EnsureScrollbarRaycast(Scrollbar sb)
        {
            if (sb == null) return;

            Graphic root = sb.GetComponent<Graphic>();
            if (root == null)
            {
                Image img = sb.gameObject.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;
            }
            else
            {
                root.raycastTarget = true;
            }

            if (sb.handleRect != null)
            {
                Graphic hg = sb.handleRect.GetComponent<Graphic>();
                if (hg != null) hg.raycastTarget = true;
            }

            Transform sliding = sb.transform.Find("Sliding Area");
            if (sliding != null)
            {
                Graphic sg = sliding.GetComponent<Graphic>();
                if (sg != null) sg.raycastTarget = true;
            }
        }

        private bool TryGetScrollMaxY(out float maxY)
        {
            maxY = 0f;
            if (scrollRect == null) return false;
            if (content == null) return false;

            RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.GetComponent<RectTransform>();
            if (viewport == null) return false;

            float viewportH = viewport.rect.height;
            if (viewportH <= 0.001f) viewportH = Mathf.Abs(viewport.sizeDelta.y);
            if (viewportH <= 0.001f) return false;

            float contentH = Mathf.Max(content.rect.height, Mathf.Abs(content.sizeDelta.y));
            if (contentH <= 0.001f) contentH = Mathf.Abs(content.sizeDelta.y);
            if (contentH <= 0.001f) return false;

            maxY = Mathf.Max(0f, contentH - viewportH);
            return true;
        }

        private void SyncScrollbarToContent(float maxY)
        {
            if (hookedScrollbar == null) return;
            if (content == null) return;
            if (maxY <= 0.001f)
            {
                hookedScrollbar.SetValueWithoutNotify(1f);
                hookedScrollbar.size = 1f;
                hookedScrollbar.interactable = false;
                return;
            }

            float y = Mathf.Clamp(content.anchoredPosition.y, 0f, maxY);
            float normalized = 1f - (y / maxY);
            hookedScrollbar.SetValueWithoutNotify(normalized);

            RectTransform viewport = scrollRect != null ? scrollRect.viewport : null;
            float viewportH = viewport != null ? viewport.rect.height : 0f;
            if (viewportH <= 0.001f && viewport != null) viewportH = Mathf.Abs(viewport.sizeDelta.y);
            float contentH = Mathf.Max(content.rect.height, Mathf.Abs(content.sizeDelta.y));
            float size = contentH > 0.001f ? Mathf.Clamp01(viewportH / contentH) : 1f;
            hookedScrollbar.size = size;
            hookedScrollbar.interactable = size < 0.999f;
        }

        private static void ApplyButtonSizing(RectTransform templateRt, LayoutElement templateLe, Button btn)
        {
            if (btn == null) return;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt == null) return;

            rt.localRotation = Quaternion.identity;

            float h = 0f;
            if (templateLe != null && templateLe.preferredHeight > 0.01f)
            {
                h = templateLe.preferredHeight;
            }
            else if (templateRt != null && templateRt.rect.height > 0.01f)
            {
                h = templateRt.rect.height;
            }
            else if (rt.sizeDelta.y > 0.01f)
            {
                h = rt.sizeDelta.y;
            }
            else
            {
                h = 48f;
            }

            LayoutElement le = btn.GetComponent<LayoutElement>();
            if (le == null) le = btn.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = false;
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleHeight = 0f;

            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            Vector2 size = rt.sizeDelta;
            size.x = 0f;
            size.y = h;
            rt.sizeDelta = size;
        }

        private static Image FindButtonIconImage(Button btn)
        {
            if (btn == null) return null;

            Transform t = btn.transform;
            if (t == null) return null;

            var stack = new Stack<Transform>(32);
            stack.Push(t);
            while (stack.Count > 0)
            {
                Transform cur = stack.Pop();
                if (cur != null && cur.gameObject != null)
                {
                    string n = cur.gameObject.name;
                    if (!string.IsNullOrWhiteSpace(n) &&
                        string.Equals(n, "Icon", StringComparison.OrdinalIgnoreCase))
                    {
                        return cur.GetComponent<Image>();
                    }
                }

                if (cur == null) continue;
                for (int i = 0; i < cur.childCount; i++)
                {
                    Transform c = cur.GetChild(i);
                    if (c != null) stack.Push(c);
                }
            }

            Graphic target = btn.targetGraphic;
            Image[] images = btn.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null) continue;
                if (target != null && ReferenceEquals(img, target)) continue;
                return img;
            }

            Image created = CreateIconImage(btn);
            if (created != null) return created;

            return btn.GetComponent<Image>();
        }

        private static Image CreateIconImage(Button btn)
        {
            if (btn == null) return null;

            GameObject container = new("IconContainer", typeof(RectTransform), typeof(RectMask2D));
            RectTransform ctr = container.GetComponent<RectTransform>();
            ctr.SetParent(btn.transform, false);
            ctr.anchorMin = new Vector2(0f, 0f);
            ctr.anchorMax = new Vector2(1f, 1f);
            ctr.pivot = new Vector2(0.5f, 0.5f);
            ctr.anchoredPosition = Vector2.zero;
            ctr.sizeDelta = Vector2.zero;

            GameObject go = new("Icon", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(container.transform, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            Image img = go.GetComponent<Image>();
            img.enabled = false;
            img.raycastTarget = false;
            img.preserveAspect = true;

            return img;
        }

        private static void ApplyIcon(Button btn, Image icon, Sprite sprite, bool fillArea, Vector4 padding, Vector2 scale)
        {
            if (btn == null) return;
            if (icon == null) return;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.type = Image.Type.Simple;
            icon.raycastTarget = false;

            EnsureIconContainer(btn, icon);
            ApplyIconPadding(icon, padding);
            RectTransform iconRt = icon.rectTransform;
            if (iconRt != null)
            {
                float sx = Mathf.Max(0.001f, scale.x);
                float sy = Mathf.Max(0.001f, scale.y);
                iconRt.localScale = new Vector3(sx, sy, 1f);
            }

            AspectRatioFitter arf = icon.GetComponent<AspectRatioFitter>();
            if (arf == null) arf = icon.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = fillArea ? AspectRatioFitter.AspectMode.EnvelopeParent : AspectRatioFitter.AspectMode.FitInParent;
            if (sprite != null && sprite.rect.height > 0.0001f)
            {
                arf.aspectRatio = sprite.rect.width / sprite.rect.height;
            }
        }

        private static void EnsureIconContainer(Button btn, Image icon)
        {
            if (btn == null) return;
            if (icon == null) return;

            Transform parent = icon.transform.parent;
            if (parent != null && string.Equals(parent.name, "IconContainer", StringComparison.OrdinalIgnoreCase))
            {
                RectMask2D rm = parent.GetComponent<RectMask2D>();
                if (rm == null) parent.gameObject.AddComponent<RectMask2D>();
                return;
            }

            Transform existing = btn.transform.Find("IconContainer");
            RectTransform containerRt;
            if (existing != null)
            {
                containerRt = existing as RectTransform;
            }
            else
            {
                GameObject container = new("IconContainer", typeof(RectTransform), typeof(RectMask2D));
                containerRt = container.GetComponent<RectTransform>();
                containerRt.SetParent(btn.transform, false);
                containerRt.anchorMin = new Vector2(0f, 0f);
                containerRt.anchorMax = new Vector2(1f, 1f);
                containerRt.pivot = new Vector2(0.5f, 0.5f);
                containerRt.anchoredPosition = Vector2.zero;
                containerRt.sizeDelta = Vector2.zero;
            }

            RectTransform iconRt = icon.rectTransform;
            iconRt.SetParent(containerRt, false);
            iconRt.anchorMin = new Vector2(0f, 0f);
            iconRt.anchorMax = new Vector2(1f, 1f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void ApplyIconPadding(Image icon, Vector4 padding)
        {
            if (icon == null) return;
            RectTransform rt = icon.rectTransform;
            if (rt == null) return;

            float left = padding.x;
            float top = padding.y;
            float right = padding.z;
            float bottom = padding.w;

            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
