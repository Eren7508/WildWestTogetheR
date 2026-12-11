using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    public sealed class MenuCharacterPreview : MonoBehaviour
    {
        private const string CharacterPresetPrefKey = "Market.CharacterPreset";

        [SerializeField] private GameObject characterPrefab;
        [SerializeField] private GameObject[] presetCharacterPrefabs;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Vector3 previewRotationEulerOffset;
        [SerializeField] private bool faceCameraYaw = true;
        [SerializeField] private bool faceAwayFromCamera;
        [SerializeField] private Transform lookAtTarget;
        [SerializeField] private Button characterCustomizeButton;
        [SerializeField] private GameObject customizationCanvasRoot;
        [SerializeField] private Button closeCustomizeButton;
        [SerializeField] private Button[] presetButtons;
        [SerializeField] private bool closeAfterSelection;
        [SerializeField] private bool autoFindCustomizeButtonByName = true;
        [SerializeField] private string autoFindCustomizeButtonName = "Characters";
        [SerializeField] private float autoFindRetrySeconds = 0.5f;

        private GameObject instance;
        private Button charactersButton;
        private bool uiHooked;
        private float nextHookAttemptTime;
        private int lastPreviewedPresetIndex = int.MinValue;
        private readonly System.Collections.Generic.HashSet<Button> hookedPresetButtons = new();
        private readonly System.Collections.Generic.Dictionary<Button, int> presetIndexByButton = new();
        private readonly System.Collections.Generic.List<Button> resolvedPresetButtons = new();

        public GameObject PreviewInstance => instance;

        public static int GetSelectedPresetIndex()
        {
            return Mathf.Max(0, PlayerPrefs.GetInt(CharacterPresetPrefKey, 0));
        }

        public static void SaveSelectedPresetIndex(int index)
        {
            PlayerPrefs.SetInt(CharacterPresetPrefKey, Mathf.Max(0, index));
            PlayerPrefs.Save();
        }

        private void Awake()
        {
            TryHookCharactersButton();
            if (customizationCanvasRoot != null) customizationCanvasRoot.SetActive(false);
            closeAfterSelection = false;
            faceCameraYaw = true;
        }

        private void OnEnable()
        {
            EnsurePreview();
            TryHookCharactersButton();
        }

        private void Update()
        {
            EnsurePreview();
            TryHookCharactersButton();
            if (instance != null && faceCameraYaw) ApplyPreviewRotation();
        }

        private void OnDisable()
        {
            DestroyPreview();
        }

        private void TryHookCharactersButton()
        {
            if (uiHooked) return;
            if (Time.unscaledTime < nextHookAttemptTime) return;
            nextHookAttemptTime = Time.unscaledTime + Mathf.Max(0.05f, autoFindRetrySeconds);

            if (characterCustomizeButton != null)
            {
                charactersButton = characterCustomizeButton;
            }

            if (charactersButton == null && autoFindCustomizeButtonByName)
            {
                Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (buttons == null || buttons.Length == 0) return;

                string targetName = string.IsNullOrWhiteSpace(autoFindCustomizeButtonName) ? "Characters" : autoFindCustomizeButtonName;
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button b = buttons[i];
                    if (b == null) continue;
                    if (!string.Equals(b.gameObject.name, targetName, System.StringComparison.Ordinal)) continue;
                    charactersButton = b;
                    break;
                }
            }

            if (charactersButton == null) return;

            charactersButton.onClick.AddListener(ToggleCustomizationCanvas);
            if (closeCustomizeButton != null) closeCustomizeButton.onClick.AddListener(CloseCustomizationCanvas);
            WirePresetButtons(forceRescan: true);
            uiHooked = true;
        }

        private void ToggleCustomizationCanvas()
        {
            if (customizationCanvasRoot == null) return;
            bool nextActive = !customizationCanvasRoot.activeSelf;
            customizationCanvasRoot.SetActive(nextActive);
            if (nextActive)
            {
                WirePresetButtons(forceRescan: true);
                EnsurePreview(forceRebuild: true);
                UpdatePresetButtonSelection(GetSelectedPresetIndex());
            }
        }

        private void CloseCustomizationCanvas()
        {
            if (customizationCanvasRoot == null) return;
            customizationCanvasRoot.SetActive(false);
        }

        private void WirePresetButtons(bool forceRescan)
        {
            if (!forceRescan && resolvedPresetButtons.Count > 0) return;

            resolvedPresetButtons.Clear();
            presetIndexByButton.Clear();

            int presetCount = presetCharacterPrefabs != null ? presetCharacterPrefabs.Length : 0;

            System.Collections.Generic.List<Button> candidates = new();
            if (presetButtons != null)
            {
                for (int i = 0; i < presetButtons.Length; i++)
                {
                    Button b = presetButtons[i];
                    if (b == null) continue;
                    candidates.Add(b);
                }
            }

            if (candidates.Count == 0 && customizationCanvasRoot != null)
            {
                Button[] all = customizationCanvasRoot.GetComponentsInChildren<Button>(true);
                if (all != null && all.Length > 0)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        Button b = all[i];
                        if (b == null) continue;
                        if (b == charactersButton) continue;
                        if (closeCustomizeButton != null && b == closeCustomizeButton) continue;
                        candidates.Add(b);
                    }
                }
            }

            if (candidates.Count == 0) return;

            candidates.Sort((a, b) =>
            {
                int ai = a != null ? a.transform.GetSiblingIndex() : 0;
                int bi = b != null ? b.transform.GetSiblingIndex() : 0;
                return ai.CompareTo(bi);
            });

            var unassigned = new System.Collections.Generic.List<Button>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                Button b = candidates[i];
                if (b == null) continue;

                int parsed = TryParsePresetIndexFromName(b.gameObject != null ? b.gameObject.name : string.Empty);
                if (parsed >= 0)
                {
                    int idx = parsed;
                    if (idx >= 0 && (presetCount <= 0 || idx < presetCount) && !presetIndexByButton.ContainsKey(b))
                    {
                        presetIndexByButton[b] = idx;
                        resolvedPresetButtons.Add(b);
                    }
                    else
                    {
                        unassigned.Add(b);
                    }
                }
                else
                {
                    unassigned.Add(b);
                }
            }

            int nextIndex = 0;
            for (int i = 0; i < unassigned.Count; i++)
            {
                while (nextIndex < 256 && PresetAlreadyMapped(nextIndex)) nextIndex++;
                if (presetCount > 0 && nextIndex >= presetCount) break;
                presetIndexByButton[unassigned[i]] = nextIndex;
                resolvedPresetButtons.Add(unassigned[i]);
                nextIndex++;
            }

            for (int i = 0; i < resolvedPresetButtons.Count; i++)
            {
                Button b = resolvedPresetButtons[i];
                if (b == null) continue;

                int idx = presetIndexByButton.TryGetValue(b, out int v) ? v : 0;
                bool canUse = presetCount <= 0 || (idx >= 0 && idx < presetCount);
                b.interactable = canUse;
                if (b.gameObject != null) b.gameObject.SetActive(canUse);

                TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = $"Karakter {idx + 1}";

                if (hookedPresetButtons.Add(b))
                {
                    int captured = idx;
                    b.onClick.AddListener(() => OnPresetClicked(captured));
                }
            }
        }

        private bool PresetAlreadyMapped(int index)
        {
            foreach (var kv in presetIndexByButton)
            {
                if (kv.Value == index) return true;
            }
            return false;
        }

        private static int TryParsePresetIndexFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return -1;

            int lastDigitPos = -1;
            for (int i = name.Length - 1; i >= 0; i--)
            {
                if (char.IsDigit(name[i]))
                {
                    lastDigitPos = i;
                    break;
                }
            }
            if (lastDigitPos < 0) return -1;

            int start = lastDigitPos;
            while (start - 1 >= 0 && char.IsDigit(name[start - 1])) start--;

            string digits = name.Substring(start, lastDigitPos - start + 1);
            if (!int.TryParse(digits, out int parsed)) return -1;

            if (parsed >= 1 && !digits.Contains('0')) return parsed - 1;
            return parsed;
        }

        private void UpdatePresetButtonSelection(int selectedIndex)
        {
            if (resolvedPresetButtons.Count == 0) return;

            for (int i = 0; i < resolvedPresetButtons.Count; i++)
            {
                Button b = resolvedPresetButtons[i];
                if (b == null) continue;

                int idx = presetIndexByButton.TryGetValue(b, out int v) ? v : 0;
                ColorBlock cb = b.colors;
                cb.normalColor = idx == selectedIndex ? Color.white : new Color(1f, 1f, 1f, 0.85f);
                cb.highlightedColor = Color.white;
                cb.pressedColor = Color.white;
                cb.selectedColor = cb.normalColor;
                cb.colorMultiplier = 1f;
                b.colors = cb;
            }
        }

        private void OnPresetClicked(int presetIndex)
        {
            SaveSelectedPresetIndex(presetIndex);
            EnsurePreview(forceRebuild: true);
            UpdatePresetButtonSelection(GetSelectedPresetIndex());
            TryApplyToLocalNetworkPlayer(presetIndex);

            if (closeAfterSelection)
            {
                CloseCustomizationCanvas();
            }
        }

        private static void TryApplyToLocalNetworkPlayer(int presetIndex)
        {
            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (players == null || players.Length == 0) return;

            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!p.IsOwner) continue;
                if (!p.IsClient) continue;
                p.SubmitLocalCharacterPreset(presetIndex);
                return;
            }
        }

        private void EnsurePreview(bool forceRebuild = false)
        {
            if (spawnPoint == null) return;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                DestroyPreview();
                return;
            }

            GameObject prefabToUse = ResolveSelectedPreviewPrefab(out int resolvedPresetIndex);
            if (prefabToUse == null) return;

            if (!forceRebuild && instance != null && resolvedPresetIndex == lastPreviewedPresetIndex)
            {
                return;
            }

            DestroyPreview();

            instance = Instantiate(prefabToUse, spawnPoint.position, spawnPoint.rotation);

            NetworkObject no = instance.GetComponent<NetworkObject>();
            if (no != null) no.enabled = false;

            NetworkBehaviour[] nbs = instance.GetComponentsInChildren<NetworkBehaviour>(true);
            for (int i = 0; i < nbs.Length; i++)
            {
                if (nbs[i] != null) nbs[i].enabled = false;
            }

            lastPreviewedPresetIndex = resolvedPresetIndex;
            ApplyPreviewRotation();
        }

        private GameObject ResolveSelectedPreviewPrefab(out int resolvedPresetIndex)
        {
            resolvedPresetIndex = -1;

            if (presetCharacterPrefabs != null && presetCharacterPrefabs.Length > 0)
            {
                int idx = Mathf.Clamp(GetSelectedPresetIndex(), 0, presetCharacterPrefabs.Length - 1);
                resolvedPresetIndex = idx;
                GameObject prefab = presetCharacterPrefabs[idx];
                return prefab != null ? prefab : characterPrefab;
            }

            return characterPrefab;
        }

        private void DestroyPreview()
        {
            if (instance == null) return;
            Destroy(instance);
            instance = null;
            lastPreviewedPresetIndex = int.MinValue;
        }

        private void ApplyPreviewRotation()
        {
            if (instance == null) return;

            Transform target = lookAtTarget != null ? lookAtTarget : (Camera.main != null ? Camera.main.transform : null);
            if (target != null)
            {
                Vector3 toCam = target.position - instance.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    Quaternion q = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                    if (faceAwayFromCamera) q = q * Quaternion.Euler(0f, 180f, 0f);
                    instance.transform.rotation = q;
                }
            }

            if (previewRotationEulerOffset != Vector3.zero)
            {
                instance.transform.rotation = instance.transform.rotation * Quaternion.Euler(previewRotationEulerOffset);
            }
        }
    }
}
