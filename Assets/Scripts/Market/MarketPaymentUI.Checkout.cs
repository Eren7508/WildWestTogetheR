using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    public partial class MarketPaymentUI
    {
        private void RebuildPurchasedItemButtons(MarketCustomerAgent customer)
        {
            ResolvePurchasedItemsReferences();
            if (purchasedItemsContent == null) return;
            if (purchasedItemButtonTemplate == null) return;

            ClearPurchasedItemButtons();
            ConfigurePurchasedItemsViewportClipping();
            EnsurePurchasedItemsLayout();

            IReadOnlyList<MarketCustomerAgent.PurchasedEntry> bought = customer != null ? customer.InventoryRequests : null;
            int count = bought != null ? bought.Count : 0;
            if (count <= 0)
            {
                if (purchasedItemsScrollRect != null) purchasedItemsScrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            RectTransform templateRt = purchasedItemButtonTemplate.GetComponent<RectTransform>();
            LayoutElement templateLe = purchasedItemButtonTemplate.GetComponent<LayoutElement>();
            float fallbackWidth = GetPurchasedItemsAvailableButtonWidth();

            for (int i = 0; i < count; i++)
            {
                var e = bought[i];
                string rawName = e.Request.ProductName;
                string productName = string.IsNullOrWhiteSpace(rawName) ? "Item" : rawName.Trim();

                Button btn = Instantiate(purchasedItemButtonTemplate, purchasedItemsContent);
                btn.gameObject.SetActive(true);
                btn.interactable = true;
                ApplyButtonSizing(templateRt, templateLe, btn, fallbackWidth);
                Image bg = btn.targetGraphic as Image;
                if (bg != null)
                {
                    if (e.UnitPrice <= 0.0001f)
                    {
                        bg.color = giftedButtonTint;
                    }
                    else if (hasPurchasedDefaultTint)
                    {
                        bg.color = purchasedDefaultTint;
                    }
                }
                int capturedIndex = i;
                string capturedName = productName;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => ShowItemActionUI(capturedIndex, capturedName));

                Image icon = FindButtonIconImage(btn);
                ProductIcon iconCfg = FindIconConfig(productName);
                Sprite sp = iconCfg != null ? iconCfg.Sprite : null;
                ApplyIcon(
                    btn,
                    icon,
                    sp,
                    iconCfg != null ? iconCfg.FillArea : true,
                    iconCfg != null ? iconCfg.Padding : Vector4.zero,
                    iconCfg != null ? iconCfg.Scale : Vector2.one);

                TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = productName;
                }

                purchasedItemButtons.Add(btn);
                purchasedItemButtonNames[btn] = productName;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(purchasedItemsContent);
            if (purchasedItemsScrollRect != null) purchasedItemsScrollRect.verticalNormalizedPosition = 1f;
        }

        private void ShowItemActionUI(int purchasedIndex, string productName)
        {
            if (selectedPurchasedIndex == purchasedIndex && itemActionCanvas != null && itemActionCanvas.enabled)
            {
                selectedPurchasedIndex = -1;
                selectedPurchasedProductName = null;
                HideItemActionUI();
                UpdateActionButtonsInteractivity();
                return;
            }

            selectedPurchasedIndex = purchasedIndex;
            selectedPurchasedProductName = productName;
            if (itemActionCanvas != null) itemActionCanvas.enabled = true;
            if (itemActionTitleText != null)
            {
                itemActionTitleText.text = string.IsNullOrWhiteSpace(productName) ? "Item" : productName;
            }
            UpdateActionButtonsInteractivity();
        }

        private void HideItemActionUI()
        {
            if (itemActionCanvas != null) itemActionCanvas.enabled = false;
            if (itemActionTitleText != null) itemActionTitleText.text = "";
        }

        private void HandleGiftSelectedItem()
        {
            if (!CanInteractWithCurrentCustomer()) return;
            if (currentCustomer == null) return;
            if (selectedPurchasedIndex < 0) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestGiftItemServerRpc(selectedPurchasedIndex);
                }
            }
            else
            {
                ExecuteGiftFromNetwork(selectedPurchasedIndex);
            }
        }

        public void ExecuteGiftFromNetwork(int index)
        {
            MarketCustomerAgent targetCustomer = currentCustomer;
            if (checkoutQueue != null)
            {
                var first = checkoutQueue.GetFirstCustomerInQueue();
                if (first != null) targetCustomer = first;
            }

            if (targetCustomer == null) return;

            string productName = "";
            if (targetCustomer.InventoryRequests != null && index >= 0 && index < targetCustomer.InventoryRequests.Count)
            {
                productName = targetCustomer.InventoryRequests[index].Request.ProductName;
            }

            if (targetCustomer.TryGiftPurchasedItem(index))
            {
                if (!string.IsNullOrWhiteSpace(productName))
                {
                    actionAuditLines.Add($"<color=#2ECC71>Gifted:</color> {productName}");
                }
                else
                {
                    actionAuditLines.Add("<color=#2ECC71>Gifted</color>");
                }
            }

            HideItemActionUI();
            UpdatePaymentInfo();
        }

        private void HandleForfeitSelectedItem()
        {
            if (!CanInteractWithCurrentCustomer()) return;
            if (currentCustomer == null) return;
            if (selectedPurchasedIndex < 0) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestForfeitItemServerRpc(selectedPurchasedIndex);
                }
            }
            else
            {
                ExecuteForfeitFromNetwork(selectedPurchasedIndex);
            }
        }

        public void ExecuteForfeitFromNetwork(int index)
        {
            MarketCustomerAgent targetCustomer = currentCustomer;
            if (checkoutQueue != null)
            {
                var first = checkoutQueue.GetFirstCustomerInQueue();
                if (first != null) targetCustomer = first;
            }

            if (targetCustomer == null) return;

            string productName = "";
            if (targetCustomer.InventoryRequests != null && index >= 0 && index < targetCustomer.InventoryRequests.Count)
            {
                productName = targetCustomer.InventoryRequests[index].Request.ProductName;
            }

            if (targetCustomer.TryMovePurchasedToNotPurchased(index, MarketCustomerAgent.NotPurchasedReason.Forfeited))
            {
                if (!string.IsNullOrWhiteSpace(productName))
                {
                    actionAuditLines.Add($"<color=#E67E22>Forfeited sale:</color> {productName}");
                }
                else
                {
                    actionAuditLines.Add("<color=#E67E22>Forfeited sale</color>");
                }
            }

            HideItemActionUI();
            UpdatePaymentInfo();
        }

        private void RebuildNotPurchasedItemButtons(MarketCustomerAgent customer)
        {
            ResolveNotPurchasedItemsReferences();
            if (notPurchasedItemsContent == null) return;

            Button template = notPurchasedItemButtonTemplate != null ? notPurchasedItemButtonTemplate : purchasedItemButtonTemplate;
            if (template == null) return;

            ClearNotPurchasedItemButtons();
            ConfigureNotPurchasedItemsViewportClipping();
            EnsureNotPurchasedItemsLayout();

            IReadOnlyList<MarketCustomerAgent.NotPurchasedEntry> missing = customer != null ? customer.NotPurchased : null;
            int count = missing != null ? missing.Count : 0;
            if (count <= 0)
            {
                if (notPurchasedItemsScrollRect != null) notPurchasedItemsScrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            RectTransform templateRt = template.GetComponent<RectTransform>();
            LayoutElement templateLe = template.GetComponent<LayoutElement>();
            float fallbackWidth = GetNotPurchasedItemsAvailableButtonWidth();

            for (int i = 0; i < count; i++)
            {
                var e = missing[i];
                string rawName = e.Request.ProductName;
                string productName = string.IsNullOrWhiteSpace(rawName) ? "Item" : rawName.Trim();

                Button btn = Instantiate(template, notPurchasedItemsContent);
                btn.gameObject.SetActive(true);
                btn.interactable = false;
                ApplyButtonSizing(templateRt, templateLe, btn, fallbackWidth);

                Image bg = btn.targetGraphic as Image;
                if (bg != null) bg.color = notPurchasedButtonTint;

                Image icon = FindButtonIconImage(btn);
                ProductIcon iconCfg = FindIconConfig(productName);
                Sprite sp = iconCfg != null ? iconCfg.Sprite : null;
                ApplyIcon(
                    btn,
                    icon,
                    sp,
                    iconCfg != null ? iconCfg.FillArea : true,
                    iconCfg != null ? iconCfg.Padding : Vector4.zero,
                    iconCfg != null ? iconCfg.Scale : Vector2.one);

                TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = productName;
                }

                notPurchasedItemButtons.Add(btn);
                notPurchasedItemButtonNames[btn] = productName;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(notPurchasedItemsContent);
            if (notPurchasedItemsScrollRect != null) notPurchasedItemsScrollRect.verticalNormalizedPosition = 1f;
        }

        private float GetPurchasedItemsAvailableButtonWidth()
        {
            if (purchasedItemsScrollRect == null) return 0f;
            RectTransform viewport = purchasedItemsScrollRect.viewport;
            if (viewport == null) return 0f;

            float w = viewport.rect.width;
            if (w <= 0.001f) w = Mathf.Abs(viewport.sizeDelta.x);

            if (purchasedItemsScrollRect.verticalScrollbar != null &&
                purchasedItemsScrollRect.verticalScrollbar.gameObject.activeInHierarchy)
            {
                RectTransform sbRt = purchasedItemsScrollRect.verticalScrollbar.GetComponent<RectTransform>();
                if (sbRt != null) w -= sbRt.rect.width;
            }

            return Mathf.Max(0f, w);
        }

        private float GetNotPurchasedItemsAvailableButtonWidth()
        {
            if (notPurchasedItemsScrollRect == null) return 0f;
            RectTransform viewport = notPurchasedItemsScrollRect.viewport;
            if (viewport == null) return 0f;

            float w = viewport.rect.width;
            if (w <= 0.001f) w = Mathf.Abs(viewport.sizeDelta.x);

            if (notPurchasedItemsScrollRect.verticalScrollbar != null &&
                notPurchasedItemsScrollRect.verticalScrollbar.gameObject.activeInHierarchy)
            {
                RectTransform sbRt = notPurchasedItemsScrollRect.verticalScrollbar.GetComponent<RectTransform>();
                if (sbRt != null) w -= sbRt.rect.width;
            }

            return Mathf.Max(0f, w);
        }

        private static void ApplyButtonSizing(RectTransform templateRt, LayoutElement templateLe, Button btn, float fallbackWidth)
        {
            if (btn == null) return;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt == null) return;

            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;

            LayoutElement le = btn.GetComponent<LayoutElement>();
            if (le == null) le = btn.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = false;

            float baseW = 0f;
            float baseH = 0f;
            if (templateLe != null)
            {
                baseW = templateLe.preferredWidth > 0.001f ? templateLe.preferredWidth : templateLe.minWidth;
                baseH = templateLe.preferredHeight > 0.001f ? templateLe.preferredHeight : templateLe.minHeight;
            }

            if (baseW <= 0.001f || baseH <= 0.001f)
            {
                if (templateRt != null)
                {
                    Vector2 rectSize = templateRt.rect.size;
                    Vector2 deltaSize = new Vector2(Mathf.Abs(templateRt.sizeDelta.x), Mathf.Abs(templateRt.sizeDelta.y));
                    float w = rectSize.x > 0.001f ? rectSize.x : (deltaSize.x > 0.001f ? deltaSize.x : 120f);
                    float h = rectSize.y > 0.001f ? rectSize.y : (deltaSize.y > 0.001f ? deltaSize.y : 120f);

                    baseW = w;
                    baseH = h;
                }
            }

            float targetWidth = baseW > 0.001f ? baseW : 120f;
            float targetHeight = baseH > 0.001f ? baseH : 120f;
            if (fallbackWidth > 0.001f && fallbackWidth > targetWidth + 0.5f)
            {
                targetWidth = fallbackWidth;
            }
            le.preferredWidth = targetWidth;
            le.minWidth = targetWidth;
            le.flexibleWidth = 0f;
            le.preferredHeight = targetHeight;
            le.minHeight = targetHeight;
            le.flexibleHeight = 0f;
            if (templateLe != null) le.layoutPriority = templateLe.layoutPriority;

            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(targetWidth, targetHeight);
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

            GameObject container = new GameObject("IconContainer", typeof(RectTransform), typeof(RectMask2D));
            RectTransform ctr = container.GetComponent<RectTransform>();
            ctr.SetParent(btn.transform, false);
            ctr.anchorMin = new Vector2(0f, 0f);
            ctr.anchorMax = new Vector2(1f, 1f);
            ctr.pivot = new Vector2(0.5f, 0.5f);
            ctr.anchoredPosition = Vector2.zero;
            ctr.sizeDelta = Vector2.zero;

            GameObject go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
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
                GameObject container = new GameObject("IconContainer", typeof(RectTransform), typeof(RectMask2D));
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

        private ProductIcon FindIconConfig(string productName)
        {
            if (string.IsNullOrWhiteSpace(productName)) return null;
            if (shelfProductIcons == null) return null;

            string key = productName.Trim();
            for (int i = 0; i < shelfProductIcons.Count; i++)
            {
                ProductIcon e = shelfProductIcons[i];
                if (e == null) continue;
                if (string.IsNullOrWhiteSpace(e.ProductName)) continue;
                if (!string.Equals(e.ProductName.Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                return e;
            }

            return null;
        }

        private void HandleCheckout()
        {
            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestCheckoutServerRpc();
                }
            }
            else
            {
                ExecuteCheckoutFromNetwork();
            }
        }

        public void ExecuteCheckoutFromNetwork()
        {
            MarketCustomerAgent targetCustomer = currentCustomer;
            if (checkoutQueue != null)
            {
                var first = checkoutQueue.GetFirstCustomerInQueue();
                if (first != null) targetCustomer = first;
            }

            if (checkoutQueue != null && targetCustomer != null)
            {
                checkoutQueue.ReleaseCustomer(targetCustomer);
                
                float add = targetCustomer.TotalOwed;
                if (targetCustomer.TakePayment())
                {
                    AddCashUsd(add);
                    if (add > 0.0001f)
                    {
                        MarketSfxPlayer.Play2D(
                            "03_Satis_Sale_Feedback",
                            "sold_",
                            volume: 0.8f,
                            cooldownKey: "checkout_sale",
                            cooldownSeconds: 0.25f);
                    }
                    else
                    {
                        MarketSfxPlayer.Play2D(
                            "03_Satis_Sale_Feedback",
                            "not_sold_",
                            volume: 0.7f,
                            cooldownKey: "checkout_sale",
                            cooldownSeconds: 0.25f);
                    }
                }
                else
                {
                    MarketSfxPlayer.Play2D(
                        "03_Satis_Sale_Feedback",
                        "not_sold_",
                        volume: 0.7f,
                        cooldownKey: "checkout_sale",
                        cooldownSeconds: 0.25f);
                }
            }
            
            HidePaymentUI();
        }

        private void UpdateExtraInfoTexts()
        {
            if (cashierTotalCashText != null)
            {
                cashierTotalCashText.text = $"Cash: {totalCashUsd:0.##} USD";
            }

            if (currentCustomer == null)
            {
                if (customerEarningsText != null) customerEarningsText.text = "";
                if (gangRelationScoreText != null) gangRelationScoreText.text = "";
                if (acceptReputationImpactText != null) acceptReputationImpactText.text = "";
                if (alliedGangsText != null) alliedGangsText.text = "";
                if (enemyGangsText != null) enemyGangsText.text = "";
                if (customerGangNameText != null) customerGangNameText.text = "";
                if (customerGangLogoImage != null)
                {
                    customerGangLogoImage.sprite = null;
                    customerGangLogoImage.enabled = false;
                }
                return;
            }

            if (customerEarningsText != null)
            {
                customerEarningsText.text = $"Earnings: {currentCustomer.TotalOwed:0.##} USD";
            }

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();

            if (rep != null)
            {
                MarketGang buyer = currentCustomer.Gang;
                MarketGang[] gangs = (MarketGang[])Enum.GetValues(typeof(MarketGang));
                List<string> allies = null;
                List<string> enemies = null;
                for (int i = 0; i < gangs.Length; i++)
                {
                    MarketGang other = gangs[i];
                    if (other == buyer) continue;
                    MarketGangRelation rel = rep.GetRelation(other, buyer);
                    if (rel == MarketGangRelation.Ally)
                    {
                        allies ??= new List<string>(2);
                        allies.Add(other.ToString());
                    }
                    else if (rel == MarketGangRelation.Enemy)
                    {
                        enemies ??= new List<string>(2);
                        enemies.Add(other.ToString());
                    }
                }

                if (alliedGangsText != null)
                {
                    alliedGangsText.text = allies != null && allies.Count > 0
                        ? $"<color=#2ECC71>Allies: {string.Join(", ", allies)}</color>"
                        : "<color=#2ECC71>Allies: none</color>";
                }

                if (enemyGangsText != null)
                {
                    enemyGangsText.text = enemies != null && enemies.Count > 0
                        ? $"<color=#E74C3C>Enemies: {string.Join(", ", enemies)}</color>"
                        : "<color=#E74C3C>Enemies: none</color>";
                }
            }
            else
            {
                if (alliedGangsText != null) alliedGangsText.text = "";
                if (enemyGangsText != null) enemyGangsText.text = "";
            }

            if (customerGangNameText != null)
            {
                customerGangNameText.text = currentCustomer.Gang.ToString();
            }

            if (customerGangLogoImage != null)
            {
                Sprite logo = FindGangLogoSprite(currentCustomer.Gang);
                customerGangLogoImage.sprite = logo;
                customerGangLogoImage.enabled = logo != null;
                customerGangLogoImage.preserveAspect = true;
                customerGangLogoImage.type = Image.Type.Simple;
                customerGangLogoImage.raycastTarget = false;
            }

            if (gangRelationScoreText != null)
            {
                int score = rep != null ? rep.GetScore(currentCustomer.Gang) : 0;
                gangRelationScoreText.text = $"Gang: {currentCustomer.Gang} | Relation: {score}";
            }

            if (acceptReputationImpactText != null)
            {
                if (rep == null)
                {
                    acceptReputationImpactText.text = $"{currentCustomer.Gang} impact: 0";
                }
                else
                {
                    MarketGang buyer = currentCustomer.Gang;
                    int sold = 0;
                    int gifted = 0;
                    IReadOnlyList<MarketCustomerAgent.PurchasedEntry> inv = currentCustomer.InventoryRequests;
                    if (inv != null)
                    {
                        for (int i = 0; i < inv.Count; i++)
                        {
                            if (inv[i].UnitPrice > 0.0001f) sold++;
                            else gifted++;
                        }
                    }
                    IReadOnlyList<MarketCustomerAgent.NotPurchasedEntry> missing = currentCustomer.NotPurchased;
                    int missingCount = missing != null ? missing.Count : 0;
                    int forfeited = currentCustomer.ForfeitedCount;
                    int notSold = missingCount - forfeited;
                    if (notSold < 0) notSold = 0;
                    int buyerDelta = (sold * 2) + (notSold * -1) + (gifted * 3) + (forfeited * -3);

                    MarketGang[] gangs = (MarketGang[])Enum.GetValues(typeof(MarketGang));
                    string s = $"{buyer} impact: {buyerDelta:+#;-#;0}";
                    for (int i = 0; i < gangs.Length; i++)
                    {
                        MarketGang other = gangs[i];
                        if (other == buyer) continue;
                        int delta = rep.GetSaleInfluenceDelta(other, buyer, sold, notSold, gifted, forfeited);
                        if (delta == 0) continue;

                        MarketGangRelation rel = rep.GetRelation(other, buyer);
                        if (rel == MarketGangRelation.Ally)
                        {
                            s += $"\n<color=#2ECC71>{other} {delta:+#;-#;0}</color>";
                        }
                        else if (rel == MarketGangRelation.Enemy)
                        {
                            s += $"\n<color=#E74C3C>{other} {delta:+#;-#;0}</color>";
                        }
                    }

                    acceptReputationImpactText.text = s;
                }
            }
        }

        private Sprite FindGangLogoSprite(MarketGang gang)
        {
            if (gangLogos == null) return null;
            for (int i = 0; i < gangLogos.Count; i++)
            {
                GangLogo e = gangLogos[i];
                if (e == null) continue;
                if (e.Gang != gang) continue;
                return e.Sprite;
            }
            return null;
        }

        private void HandleCancel()
        {
            HidePaymentUI();
        }
    }
}
