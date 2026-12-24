using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    /// <summary>
    /// Automatically wires the Main Menu "Settings" button to an audio settings panel
    /// (master volume slider + mute toggle) and persists settings via PlayerPrefs.
    /// Also hides the "Characters" button in the Main Menu.
    /// </summary>
    public sealed class MarketAudioSettingsUI : MonoBehaviour
    {
        private const string PrefVolumeKey = "Market.Audio.MasterVolume";
        private const string PrefMutedKey = "Market.Audio.Muted";

        private static float masterVolume = 1f;
        private static bool isMuted;
        private static bool initialized;

        private Canvas settingsCanvas;
        private Slider volumeSlider;
        private TMP_Text volumeValueText;
        private Button muteButton;
        private TMP_Text muteButtonText;
        private Image muteButtonImage;
        private Button hookedSettingsButton;
        private readonly System.Collections.Generic.HashSet<Button> hookedClickButtons = new();
        private float nextScanTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitAudioOnStartup()
        {
            LoadAndApply();
        }

        private void Awake()
        {
            LoadAndApply();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextScanTime) return;
            nextScanTime = Time.unscaledTime + 0.5f;

            if (!IsInMenuScene())
            {
                CloseSettings();
                return;
            }

            TryHookMainMenuButtons();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            hookedSettingsButton = null;
            hookedClickButtons.Clear();
            nextScanTime = 0f;
            if (!IsInMenuScene())
            {
                CloseSettings();
            }
            ApplyAudioSettings();
        }

        private static bool IsInMenuScene()
        {
            if (MarketMenuFlow.Instance == null) return false;
            string menuName = MarketMenuFlow.Instance.MenuSceneName;
            if (string.IsNullOrWhiteSpace(menuName)) return false;
            return string.Equals(SceneManager.GetActiveScene().name, menuName, StringComparison.Ordinal);
        }

        private void TryHookMainMenuButtons()
        {
            Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (buttons == null || buttons.Length == 0) return;

            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b == null) continue;

                string goName = b.gameObject.name;
                TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
                string labelText = label != null ? label.text?.Trim() : string.Empty;

                if (string.Equals(goName, "characterCustomizeButton", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(goName, "Characters", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(labelText, "Characters", StringComparison.OrdinalIgnoreCase))
                {
                    if (b.gameObject.activeSelf)
                    {
                        b.gameObject.SetActive(false);
                    }
                    continue;
                }

                if (hookedSettingsButton == null &&
                    (string.Equals(goName, "Settings", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(labelText, "Settings", StringComparison.OrdinalIgnoreCase)))
                {
                    hookedSettingsButton = b;
                    b.onClick.RemoveListener(OpenSettings);
                    b.onClick.AddListener(OpenSettings);
                }

                if (!hookedClickButtons.Contains(b))
                {
                    hookedClickButtons.Add(b);
                    b.onClick.AddListener(PlayMenuButtonClick);
                }
            }
        }

        private static void PlayMenuButtonClick()
        {
            MarketSfxPlayer.Play2D(
                "15_UI_SFX",
                "01_button_click",
                volume: 0.75f,
                minPitch: 0.97f,
                maxPitch: 1.03f,
                cooldownKey: "ui_btn_click",
                cooldownSeconds: 0.05f);
        }

        public void OpenSettings()
        {
            EnsureSettingsUI();
            if (settingsCanvas == null) return;

            RefreshUIFromState();
            settingsCanvas.gameObject.SetActive(true);
            MarketSfxPlayer.Play2D("15_UI_SFX", "07_menu_open", volume: 0.75f);
        }

        public void CloseSettings()
        {
            if (settingsCanvas != null && settingsCanvas.gameObject.activeSelf)
            {
                settingsCanvas.gameObject.SetActive(false);
                MarketSfxPlayer.Play2D("15_UI_SFX", "08_menu_close", volume: 0.75f);
            }
        }

        private static void LoadAndApply()
        {
            if (!initialized)
            {
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefVolumeKey, 1f));
                isMuted = PlayerPrefs.GetInt(PrefMutedKey, 0) == 1;
                initialized = true;
            }
            ApplyAudioSettings();
        }

        private static void SaveAndApply()
        {
            PlayerPrefs.SetFloat(PrefVolumeKey, masterVolume);
            PlayerPrefs.SetInt(PrefMutedKey, isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyAudioSettings();
        }

        private static void ApplyAudioSettings()
        {
            AudioListener.volume = isMuted ? 0f : Mathf.Clamp01(masterVolume);
        }

        private void OnSliderChanged(float value)
        {
            masterVolume = Mathf.Clamp01(value);
            if (masterVolume > 0.001f && isMuted)
            {
                isMuted = false;
            }
            SaveAndApply();
            RefreshUIFromState();
            MarketSfxPlayer.Play2D("15_UI_SFX", "11_slider_tick", volume: 0.5f, cooldownKey: "ui_slider_tick", cooldownSeconds: 0.08f);
        }

        private void OnMuteClicked()
        {
            isMuted = !isMuted;
            SaveAndApply();
            RefreshUIFromState();
            if (!isMuted)
            {
                MarketSfxPlayer.Play2D("15_UI_SFX", "09_toggle_on", volume: 0.75f);
            }
        }

        private void RefreshUIFromState()
        {
            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(masterVolume);
            }

            if (volumeValueText != null)
            {
                int pct = Mathf.RoundToInt((isMuted ? 0f : masterVolume) * 100f);
                volumeValueText.text = $"{pct}%";
            }

            if (muteButtonText != null)
            {
                muteButtonText.text = isMuted ? "Sound: MUTED (Click to Unmute)" : "Sound: ON (Click to Mute)";
            }

            if (muteButtonImage != null)
            {
                muteButtonImage.color = isMuted
                    ? new Color(0.55f, 0.18f, 0.16f, 1f)
                    : new Color(0.22f, 0.45f, 0.24f, 1f);
            }
        }

        private void EnsureSettingsUI()
        {
            if (settingsCanvas != null) return;

            GameObject canvasGo = new("AudioSettingsCanvas");
            DontDestroyOnLoad(canvasGo);

            settingsCanvas = canvasGo.AddComponent<Canvas>();
            settingsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            settingsCanvas.sortingOrder = 250;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Dimmed backdrop
            GameObject backdrop = CreateUIObject("Backdrop", canvasGo.transform);
            StretchFull(backdrop.GetComponent<RectTransform>());
            Image backdropImg = backdrop.AddComponent<Image>();
            backdropImg.color = new Color(0f, 0f, 0f, 0.6f);

            // Center panel
            GameObject panel = CreateUIObject("Panel", backdrop.transform);
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(560f, 360f);
            Image panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0.14f, 0.10f, 0.08f, 0.97f);

            // Title
            TMP_Text title = CreateText("Title", panel.transform, "AUDIO SETTINGS", 32, FontStyles.Bold, new Color(0.95f, 0.85f, 0.65f, 1f));
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -26f);
            titleRt.sizeDelta = new Vector2(480f, 48f);
            title.alignment = TextAlignmentOptions.Center;

            // Volume Label
            TMP_Text volLabel = CreateText("VolumeLabel", panel.transform, "Master Volume", 22, FontStyles.Normal, Color.white);
            RectTransform volLabelRt = volLabel.rectTransform;
            volLabelRt.anchorMin = new Vector2(0f, 1f);
            volLabelRt.anchorMax = new Vector2(0f, 1f);
            volLabelRt.pivot = new Vector2(0f, 1f);
            volLabelRt.anchoredPosition = new Vector2(45f, -100f);
            volLabelRt.sizeDelta = new Vector2(260f, 36f);
            volLabel.alignment = TextAlignmentOptions.Left;

            // Volume Percentage
            volumeValueText = CreateText("VolumeValue", panel.transform, "100%", 22, FontStyles.Bold, new Color(0.95f, 0.85f, 0.65f, 1f));
            RectTransform volValRt = volumeValueText.rectTransform;
            volValRt.anchorMin = new Vector2(1f, 1f);
            volValRt.anchorMax = new Vector2(1f, 1f);
            volValRt.pivot = new Vector2(1f, 1f);
            volValRt.anchoredPosition = new Vector2(-45f, -100f);
            volValRt.sizeDelta = new Vector2(120f, 36f);
            volumeValueText.alignment = TextAlignmentOptions.Right;

            // Slider
            volumeSlider = CreateSlider(panel.transform, new Vector2(0f, 20f), new Vector2(470f, 34f));
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 1f;
            volumeSlider.onValueChanged.AddListener(OnSliderChanged);

            // Mute button
            muteButton = CreateButton(panel.transform, "MuteButton", "Sound: ON (Click to Mute)", new Vector2(0f, -55f), new Vector2(470f, 52f), out muteButtonText, out muteButtonImage);
            muteButton.onClick.AddListener(OnMuteClicked);

            // Close button
            Button closeBtn = CreateButton(panel.transform, "CloseButton", "Close", new Vector2(0f, -125f), new Vector2(220f, 48f), out _, out Image closeImg);
            closeImg.color = new Color(0.32f, 0.24f, 0.18f, 1f);
            closeBtn.onClick.AddListener(CloseSettings);

            settingsCanvas.gameObject.SetActive(false);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, Color color)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, out TMP_Text textComp, out Image bgImage)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            bgImage = go.AddComponent<Image>();
            bgImage.color = new Color(0.25f, 0.20f, 0.16f, 1f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImage;

            textComp = CreateText("Label", go.transform, label, 20, FontStyles.Bold, Color.white);
            StretchFull(textComp.rectTransform);
            textComp.alignment = TextAlignmentOptions.Center;

            return btn;
        }

        private static Slider CreateSlider(Transform parent, Vector2 anchoredPos, Vector2 size)
        {
            GameObject root = CreateUIObject("VolumeSlider", parent);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = anchoredPos;
            rootRt.sizeDelta = size;

            Slider slider = root.AddComponent<Slider>();

            // Background
            GameObject bg = CreateUIObject("Background", root.transform);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.28f, 0.22f, 0.18f, 1f);

            // Fill Area
            GameObject fillArea = CreateUIObject("Fill Area", root.transform);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(5f, 0f);
            fillAreaRt.offsetMax = new Vector2(-5f, 0f);

            GameObject fill = CreateUIObject("Fill", fillArea.transform);
            RectTransform fillRt = fill.GetComponent<RectTransform>();
            StretchFull(fillRt);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.82f, 0.62f, 0.28f, 1f);

            // Handle Slide Area
            GameObject handleArea = CreateUIObject("Handle Slide Area", root.transform);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            StretchFull(handleAreaRt);
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            GameObject handle = CreateUIObject("Handle", handleArea.transform);
            RectTransform handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(24f, 34f);
            Image handleImg = handle.AddComponent<Image>();
            handleImg.color = new Color(0.96f, 0.88f, 0.72f, 1f);

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;

            return slider;
        }
    }
}
