using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    public partial class MarketGangInvasionManager
    {
        private void UpdateBystanderWarning()
        {
            if (warningState == WarningState.None || warningAgent == null || bystanderPlayer == null) return;

            int warningIdx = invaders.IndexOf(warningAgent);
            if (warningIdx < 0) return;

            // If the choice has already been made, do not proceed with the dialogue sequence
            if (bystanderAccepted || bystanderRejected)
            {
                if (warningState == WarningState.WalkingToBystander || warningState == WarningState.Speaking)
                {
                    if (bystanderAccepted)
                    {
                        warningState = WarningState.Returning;
                    }
                    else
                    {
                        warningState = WarningState.None;
                    }
                    CleanupAllDialogueBubbles();
                }
            }

            switch (warningState)
            {
                case WarningState.WalkingToBystander:
                    float dist = Vector3.Distance(warningAgent.transform.position, bystanderPlayer.transform.position);
                    if (dist <= 1.5f)
                    {
                        warningAgent.SetExternalDestination(warningAgent.transform.position);
                        invaderTargets[warningIdx] = warningAgent.transform.position;
                        warningState = WarningState.Speaking;
                        warningCanvas = CreateFloatingCanvas(warningAgent.transform, "Sen bulaşma, bu bizim aramızda!");
                        CreateBystanderDialogueUI();
                    }
                    else
                    {
                        SetInvaderDestination(warningIdx, bystanderPlayer.transform.position, 0.5f);
                    }
                    break;

                case WarningState.Speaking:
                    if (warningAgent != null && bystanderPlayer != null)
                    {
                        Vector3 dir = bystanderPlayer.transform.position - warningAgent.transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f)
                        {
                            warningAgent.transform.rotation = Quaternion.LookRotation(dir.normalized);
                        }
                    }
                    if (bystanderAccepted)
                    {
                        warningState = WarningState.Returning;
                    }
                    else if (bystanderRejected)
                    {
                        warningState = WarningState.None;
                    }
                    break;

                case WarningState.Returning:
                    float d = Vector3.Distance(warningAgent.transform.position, GetLineupPosition(warningIdx));
                    if (d <= 0.8f)
                    {
                        warningAgent.SetExternalDestination(warningAgent.transform.position);
                        invaderTargets[warningIdx] = warningAgent.transform.position;
                        warningState = WarningState.None;
                    }
                    else
                    {
                        SetInvaderDestination(warningIdx, GetLineupPosition(warningIdx));
                    }
                    break;
            }
        }

        private Canvas CreateFloatingCanvas(Transform target, string text, float duration = -1f)
        {
            GameObject canvasGO = new GameObject("InvasionBubble");
            canvasGO.transform.SetParent(target, false);
            canvasGO.transform.localPosition = bubbleOffset;

            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1000;
            canvas.worldCamera = Camera.main;

            RectTransform rect = canvasGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400f, 160f);
            rect.localScale = new Vector3(0.007f, 0.007f, 0.007f);
            canvasGO.AddComponent<BillboardEffect>();

            // Background
            GameObject bgGO = new GameObject("Background");
            bgGO.transform.SetParent(canvasGO.transform, false);
            RectTransform bgRect = bgGO.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            Image bgImage = bgGO.AddComponent<Image>();
            bgImage.color = new Color(0.15f, 0.05f, 0.05f, 0.9f); // Dark red background

            // Text
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(bgGO.transform, false);
            RectTransform textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = new Vector2(-20f, -20f);

            TextMeshProUGUI textComp = textGO.AddComponent<TextMeshProUGUI>();
            textComp.fontSize = 18f;
            textComp.alignment = TextAlignmentOptions.Center;
            textComp.color = Color.white;
            textComp.enableWordWrapping = true;
            textComp.text = text;

            if (duration > 0f)
            {
                Destroy(canvasGO, duration);
            }

            return canvas;
        }

        private void CreateBystanderDialogueUI()
        {
            if (bystanderPlayer == null) return;
            isBystanderDialogueActive = true;

            GameObject canvasGO = new GameObject("BystanderOptionsBubble");
            canvasGO.transform.SetParent(bystanderPlayer.transform, false);
            canvasGO.transform.localPosition = bubbleOffset;

            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1001;
            canvas.worldCamera = Camera.main;

            RectTransform rect = canvasGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400f, 160f);
            rect.localScale = new Vector3(0.007f, 0.007f, 0.007f);
            canvasGO.AddComponent<BillboardEffect>();

            GameObject bgGO = new GameObject("Background");
            bgGO.transform.SetParent(canvasGO.transform, false);
            RectTransform bgRect = bgGO.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            Image bgImage = bgGO.AddComponent<Image>();
            bgImage.color = new Color(0.05f, 0.15f, 0.05f, 0.9f); // Dark green

            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(bgGO.transform, false);
            RectTransform textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = new Vector2(-20f, -20f);

            bystanderOptionText = textGO.AddComponent<TextMeshProUGUI>();
            bystanderOptionText.fontSize = 18f;
            bystanderOptionText.alignment = TextAlignmentOptions.Center;
            bystanderOptionText.color = Color.white;
            bystanderOptionText.enableWordWrapping = true;
            bystanderOptionText.text = "[1] Kabul Et (Beni grablemesinler)\n[2] Reddet (Beni de kovalasınlar)";

            bystanderOptionCanvas = canvas;
            canvasGO.SetActive(true);
        }

        private void UpdateBystanderInput()
        {
            if (!isBystanderDialogueActive) return;
            if (bystanderPlayer == null || !bystanderPlayer.IsOwner) return;

            bool pressed1 = GetKey1();
            bool pressed2 = GetKey2();

            if (pressed1)
            {
                if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
                {
                    bystanderPlayer.RequestBystanderChoiceServerRpc(true);
                }
                else
                {
                    ExecuteBystanderChoiceFromNetwork(true);
                }
            }
            else if (pressed2)
            {
                if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
                {
                    bystanderPlayer.RequestBystanderChoiceServerRpc(false);
                }
                else
                {
                    ExecuteBystanderChoiceFromNetwork(false);
                }
            }
        }

        private void HandleBystanderChoice(bool accept)
        {
            isBystanderDialogueActive = false;

            if (warningCanvas != null) Destroy(warningCanvas.gameObject);
            if (bystanderOptionCanvas != null) Destroy(bystanderOptionCanvas.gameObject);

            int warningIdx = invaders.IndexOf(warningAgent);

            if (accept)
            {
                bystanderAccepted = true;
                ResetAllChaserSpeeds();
                if (warningAgent != null)
                {
                    warningCanvas = CreateFloatingCanvas(warningAgent.transform, "Akıllıca bir seçim. Karışma!", 2.0f);
                }
                
                inBystanderParting = true;
                bystanderPartingTimer = 2.0f;
            }
            else
            {
                bystanderRejected = true;
                warningState = WarningState.None; // Stop warning state machine completely
                if (warningAgent != null)
                {
                    warningCanvas = CreateFloatingCanvas(warningAgent.transform, "Siz istediniz! İkinizi de ezip geçeceğiz!", 2.0f);
                }

                inBystanderParting = true;
                bystanderPartingTimer = 2.0f;
            }
        }

        private bool GetKey1()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        }

        private bool GetKey2()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
        }

        private void CleanupAllDialogueBubbles()
        {
            if (warningCanvas != null) Destroy(warningCanvas.gameObject);
            if (bystanderOptionCanvas != null) Destroy(bystanderOptionCanvas.gameObject);
            if (leaderCanvas != null) Destroy(leaderCanvas.gameObject);
            warningCanvas = null;
            bystanderOptionCanvas = null;
            leaderCanvas = null;

            // Find all GameObjects with names and destroy them
            var allBubbles = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var go in allBubbles)
            {
                if (go != null && (go.name == "BystanderOptionsBubble" || go.name == "InvasionBubble"))
                {
                    Destroy(go);
                }
            }
        }
    }
}
