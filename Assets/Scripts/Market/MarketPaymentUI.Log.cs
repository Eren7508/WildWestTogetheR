using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    public partial class MarketPaymentUI
    {
        private void RebuildCustomerLog(MarketCustomerAgent customer)
        {
            if (customerLogContent == null) return;
            if (customerLogRowTemplate == null) return;

            ClearLogRows();
            ConfigureLogViewportClipping();

            if (customer == null)
            {
                TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                row.gameObject.SetActive(true);
                row.text = "No customer";
                ConfigureLogRowRect(row);
                logRows.Add(row);
                if (customerLogScrollRect != null) customerLogScrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            float repMult = rep != null ? rep.GetChanceMultiplier(customer.Gang) : 1f;
            float repEffectPct = (repMult - 1f) * 100f;

            TMP_Text header = Instantiate(customerLogRowTemplate, customerLogContent);
            header.gameObject.SetActive(true);
            header.text = $"Requested: {customer.TotalRequestedCount} | Bought: {customer.TotalPurchasedCount}";
            ConfigureLogRowRect(header);
            logRows.Add(header);

            IReadOnlyList<MarketCustomerAgent.PurchasedEntry> bought = customer.InventoryRequests;
            int boughtCount = bought != null ? bought.Count : 0;
            if (boughtCount > 0)
            {
                TMP_Text section = Instantiate(customerLogRowTemplate, customerLogContent);
                section.gameObject.SetActive(true);
                section.text = "<color=#2ECC71>Purchased</color>";
                section.richText = true;
                ConfigureLogRowRect(section);
                logRows.Add(section);

                for (int i = 0; i < boughtCount; i++)
                {
                    var e = bought[i];
                    string n = string.IsNullOrWhiteSpace(e.Request.ProductName) ? "Item" : e.Request.ProductName;
                    float gangEffectPct = (e.ReputationMultiplier - 1f) * 100f;
                    float baseChancePct = e.PriceChance * 100f;
                    float finalChancePct = e.FinalChance * 100f;

                    TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                    row.gameObject.SetActive(true);
                    row.text = $"<color=#3498DB>{n}</color> | {e.UnitPrice:0.##} USD | Chance: {baseChancePct:0}% -> {finalChancePct:0}% | Gang effect: {gangEffectPct:+0;-0;0}%";
                    row.richText = true;
                    ConfigureLogRowRect(row);
                    logRows.Add(row);

                    TMP_Text spacer = Instantiate(customerLogRowTemplate, customerLogContent);
                    spacer.gameObject.SetActive(true);
                    spacer.text = "";
                    ConfigureLogRowRect(spacer);
                    logRows.Add(spacer);
                }
            }
            else
            {
                TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                row.gameObject.SetActive(true);
                row.text = "Purchased: none";
                ConfigureLogRowRect(row);
                logRows.Add(row);
            }

            IReadOnlyList<MarketCustomerAgent.NotPurchasedEntry> missing = customer.NotPurchased;
            int missingCount = missing != null ? missing.Count : 0;
            if (missingCount > 0)
            {
                TMP_Text section = Instantiate(customerLogRowTemplate, customerLogContent);
                section.gameObject.SetActive(true);
                section.text = "<color=#E74C3C>Not Purchased</color>";
                section.richText = true;
                ConfigureLogRowRect(section);
                logRows.Add(section);

                for (int i = 0; i < missingCount; i++)
                {
                    var e = missing[i];
                    string n = string.IsNullOrWhiteSpace(e.Request.ProductName) ? "Item" : e.Request.ProductName;
                    string reason = e.Reason == MarketCustomerAgent.NotPurchasedReason.OutOfStock
                        ? "out of stock"
                        : (e.Reason == MarketCustomerAgent.NotPurchasedReason.Forfeited ? "forfeited" : "too expensive");
                    string priceText = TryGetRequestedProductPriceUsd(e.Request, out float price) ? $"{price:0.##} USD" : "? USD";

                    TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                    row.gameObject.SetActive(true);
                    row.text = $"{n} | {priceText} | Gang effect: {repEffectPct:+0;-0;0}% | Reason: {reason}";
                    ConfigureLogRowRect(row);
                    logRows.Add(row);

                    TMP_Text spacer = Instantiate(customerLogRowTemplate, customerLogContent);
                    spacer.gameObject.SetActive(true);
                    spacer.text = "";
                    ConfigureLogRowRect(spacer);
                    logRows.Add(spacer);
                }
            }
            else
            {
                TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                row.gameObject.SetActive(true);
                row.text = "Not Purchased: none";
                ConfigureLogRowRect(row);
                logRows.Add(row);
            }

            if (actionAuditLines != null && actionAuditLines.Count > 0)
            {
                TMP_Text section = Instantiate(customerLogRowTemplate, customerLogContent);
                section.gameObject.SetActive(true);
                section.text = "<color=#95A5A6>Actions</color>";
                section.richText = true;
                ConfigureLogRowRect(section);
                logRows.Add(section);

                for (int i = 0; i < actionAuditLines.Count; i++)
                {
                    string line = actionAuditLines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    TMP_Text row = Instantiate(customerLogRowTemplate, customerLogContent);
                    row.gameObject.SetActive(true);
                    row.text = line;
                    row.richText = true;
                    ConfigureLogRowRect(row);
                    logRows.Add(row);
                }
            }

            if (customerLogScrollRect != null) customerLogScrollRect.verticalNormalizedPosition = 1f;
        }

        private static bool TryGetRequestedProductPriceUsd(MarketCustomerAgent.ProductRequest request, out float price)
        {
            price = 0f;
            MarketShelfPoint shelf = request.Shelf;
            if (shelf == null) return false;

            IReadOnlyList<MarketShelfPoint.ProductEntry> products = shelf.Products;
            if (products == null) return false;

            int idx = request.ProductIndex;
            if (idx < 0 || idx >= products.Count) return false;

            MarketShelfPoint.ProductEntry entry = products[idx];
            if (entry == null) return false;

            price = Mathf.Max(0f, entry.CurrentPrice);
            return true;
        }

        private static void ConfigureLogRowRect(TMP_Text row)
        {
            if (row == null) return;
            row.enableWordWrapping = true;
            row.overflowMode = TextOverflowModes.Overflow;

            RectTransform rt = row.rectTransform;
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            Vector2 size = rt.sizeDelta;
            size.x = 0f;
            rt.sizeDelta = size;

            LayoutElement le = row.GetComponent<LayoutElement>();
            if (le == null) le = row.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 0f;
            le.flexibleWidth = 1f;
        }
    }
}
