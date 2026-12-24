using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    /// <summary>
    /// Provides an in-game ESC button/key pause menu allowing players to
    /// open Audio Settings or return to the Main Menu.
    /// </summary>
    public sealed class MarketPauseMenuUI : MonoBehaviour
    {
        private Canvas hudEscCanvas;
        private Canvas pauseCanvas;
        private bool isPauseOpen;
        private CursorLockMode prevLockMode = CursorLockMode.None;
        private bool prevCursorVisible = true;

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClosePauseMenu(restoreCursor: false);
            UpdateHudEscVisibility();
        }

        private void Update()
        {
            if (IsInMenuScene())
            {
                if (isPauseOpen) ClosePauseMenu(restoreCursor: false);
                if (hudEscCanvas != null && hudEscCanvas.gameObject.activeSelf)
                {
                    hudEscCanvas.gameObject.SetActive(false);
                }
                return;
            }

            EnsureHudEscButton();
            if (hudEscCanvas != null && !hudEscCanvas.gameObject.activeSelf)
            {
                hudEscCanvas.gameObject.SetActive(true);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (isPauseOpen)
                {
                    MarketAudioSettingsUI audioUi = GetComponent<MarketAudioSettingsUI>();
                    if (audioUi != null) audioUi.CloseSettings();
                    ClosePauseMenu(restoreCursor: true);
                }
                else if (!IsAnotherSubPanelOpen())
                {
                    OpenPauseMenu();
                }
            }
        }

        private static bool IsInMenuScene()
        {
            if (MarketMenuFlow.Instance == null) return true;
            string menuName = MarketMenuFlow.Instance.MenuSceneName;
            if (string.IsNullOrWhiteSpace(menuName)) return false;
            return string.Equals(SceneManager.GetActiveScene().name, menuName, StringComparison.Ordinal);
        }

        private static bool IsAnotherSubPanelOpen()
        {
            MarketProductionUI prodUi = FindAnyObjectByType<MarketProductionUI>();
            if (prodUi != null && prodUi.IsOpen) return true;
            return false;
        }

        private void UpdateHudEscVisibility()
        {
            bool inGameplay = !IsInMenuScene();
            if (inGameplay) EnsureHudEscButton();
            if (hudEscCanvas != null)
            {
                hudEscCanvas.gameObject.SetActive(inGameplay);
            }
        }

        public void OpenPauseMenu()
        {
            EnsurePauseCanvas();
            if (pauseCanvas == null) return;

            prevLockMode = Cursor.lockState;
            prevCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            isPauseOpen = true;
            pauseCanvas.gameObject.SetActive(true);
            MarketSfxPlayer.Play2D("15_UI_SFX", "07_menu_open", volume: 0.75f);
        }

        public void ClosePauseMenu(bool restoreCursor)
        {
            if (pauseCanvas != null && pauseCanvas.gameObject.activeSelf)
            {
                pauseCanvas.gameObject.SetActive(false);
                if (isPauseOpen)
                {
                    MarketSfxPlayer.Play2D("15_UI_SFX", "08_menu_close", volume: 0.75f);
                }
            }

            if (isPauseOpen && restoreCursor)
            {
                Cursor.lockState = prevLockMode;
                Cursor.visible = prevCursorVisible;
            }
            isPauseOpen = false;
        }

        private void OnOpenSettingsClicked()
        {
            MarketSfxPlayer.Play2D("15_UI_SFX", "01_button_click", volume: 0.75f);
            MarketAudioSettingsUI audioUi = GetComponent<MarketAudioSettingsUI>();
            if (audioUi != null)
            {
                audioUi.OpenSettings();
            }
        }

        private void OnReturnToMenuClicked()
        {
            MarketSfxPlayer.Play2D("15_UI_SFX", "04_back_cancel", volume: 0.8f);
            ClosePauseMenu(restoreCursor: false);
            if (MarketMenuFlow.Instance != null)
            {
                MarketMenuFlow.Instance.ReturnToMenuFromGameplay();
            }
        }

        private void EnsureHudEscButton()
        {
            if (hudEscCanvas != null) return;

            GameObject go = new("GameplayEscButtonCanvas");
            DontDestroyOnLoad(go);

            hudEscCanvas = go.AddComponent<Canvas>();
            hudEscCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudEscCanvas.sortingOrder = 120;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            GameObject btnGo = new("EscMenuButton", typeof(RectTransform));
            btnGo.transform.SetParent(go.transform, false);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -20f);
            rt.sizeDelta = new Vector2(140f, 44f);

            Image bg = btnGo.AddComponent<Image>();
            bg.color = new Color(0.14f, 0.10f, 0.08f, 0.85f);

            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                if (isPauseOpen) ClosePauseMenu(restoreCursor: true);
                else OpenPauseMenu();
            });

            GameObject txtGo = new("Label", typeof(RectTransform));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "ESC | Menu";
            tmp.fontSize = 18;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.95f, 0.85f, 0.65f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
        }

        private void EnsurePauseCanvas()
        {
            if (pauseCanvas != null) return;

            GameObject canvasGo = new("GameplayPauseCanvas");
            DontDestroyOnLoad(canvasGo);

            pauseCanvas = canvasGo.AddComponent<Canvas>();
            pauseCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            pauseCanvas.sortingOrder = 220;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject backdrop = CreateUIObject("Backdrop", canvasGo.transform);
            StretchFull(backdrop.GetComponent<RectTransform>());
            Image backdropImg = backdrop.AddComponent<Image>();
            backdropImg.color = new Color(0f, 0f, 0f, 0.55f);

            GameObject panel = CreateUIObject("Panel", backdrop.transform);
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(460f, 340f);
            Image panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0.14f, 0.10f, 0.08f, 0.97f);

            GameObject titleGo = CreateUIObject("Title", panel.transform);
            TextMeshProUGUI title = titleGo.AddComponent<TextMeshProUGUI>();
            title.text = "PAUSED";
            title.fontSize = 32;
            title.fontStyle = FontStyles.Bold;
            title.color = new Color(0.95f, 0.85f, 0.65f, 1f);
            title.alignment = TextAlignmentOptions.Center;
            title.raycastTarget = false;
            RectTransform titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -26f);
            titleRt.sizeDelta = new Vector2(380f, 46f);

            Button resumeBtn = CreateButton(panel.transform, "ResumeButton", "Resume", new Vector2(0f, 35f), new Vector2(340f, 52f), new Color(0.22f, 0.42f, 0.24f, 1f));
            resumeBtn.onClick.AddListener(() => ClosePauseMenu(restoreCursor: true));

            Button settingsBtn = CreateButton(panel.transform, "AudioSettingsButton", "Audio Settings", new Vector2(0f, -35f), new Vector2(340f, 52f), new Color(0.28f, 0.22f, 0.18f, 1f));
            settingsBtn.onClick.AddListener(OnOpenSettingsClicked);

            Button menuBtn = CreateButton(panel.transform, "MainMenuButton", "Return to Main Menu", new Vector2(0f, -105f), new Vector2(340f, 52f), new Color(0.52f, 0.18f, 0.16f, 1f));
            menuBtn.onClick.AddListener(OnReturnToMenuClicked);

            pauseCanvas.gameObject.SetActive(false);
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

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Color bgColor)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;

            GameObject txtGo = CreateUIObject("Label", go.transform);
            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 20;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            StretchFull(tmp.rectTransform);

            return btn;
        }
    }
}
