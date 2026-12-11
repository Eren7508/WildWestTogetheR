using UnityEngine;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Market
{
    public sealed class MarketGodMode : MonoBehaviour
    {
        private bool showMenu;
        private Rect windowRect = new Rect(20, 20, 480, 520);
        private Vector2 scrollPosition;
        
        // Temporary GUI fields
        private string cashInput = "10000";
        
        // Cache GUI styles to keep it premium
        private GUIStyle windowStyle;
        private GUIStyle titleStyle;
        private GUIStyle sectionHeaderStyle;
        private GUIStyle labelStyle;
        private GUIStyle buttonStyle;
        private GUIStyle textInputStyle;
        private GUIStyle statusStyleEnemy;
        private GUIStyle statusStyleNeutral;
        private GUIStyle statusStyleAlly;
        private Texture2D darkBgTex;
        private Texture2D buttonNormalTex;
        private Texture2D buttonHoverTex;
        private Texture2D buttonActiveTex;
        private bool stylesInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            // Create the God Mode controller automatically
            GameObject go = new GameObject("MarketGodMode");
            go.AddComponent<MarketGodMode>();
            DontDestroyOnLoad(go);
            Debug.Log("[MarketGodMode] God Mode initialized. Press F1 or ~ to toggle.");
        }
        
        private void Awake()
        {
            // Ensure only one exists
            MarketGodMode[] others = FindObjectsOfType<MarketGodMode>();
            foreach (var other in others)
            {
                if (other != this)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }
        
        private void Update()
        {
            bool togglePressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && (kb.f1Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame))
            {
                togglePressed = true;
            }
#endif
            try
            {
                if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote))
                {
                    togglePressed = true;
                }
            }
            catch {}

            if (togglePressed)
            {
                showMenu = !showMenu;
            }

            if (showMenu)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void InitializeStyles()
        {
            if (stylesInitialized) return;
            
            // Base window texture (semi-transparent dark gray)
            darkBgTex = CreateColorTexture(new Color(0.12f, 0.12f, 0.16f, 0.95f));
            
            // Button textures
            buttonNormalTex = CreateColorTexture(new Color(0.24f, 0.24f, 0.28f, 1f));
            buttonHoverTex = CreateColorTexture(new Color(0.32f, 0.32f, 0.38f, 1f));
            buttonActiveTex = CreateColorTexture(new Color(0.4f, 0.4f, 0.48f, 1f));

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.normal.background = darkBgTex;
            windowStyle.normal.textColor = Color.white;
            windowStyle.padding = new RectOffset(15, 15, 15, 15);

            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 18;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = new Color(0.9f, 0.7f, 0.2f); // Gold/yellow color
            titleStyle.margin = new RectOffset(0, 0, 0, 15);

            sectionHeaderStyle = new GUIStyle(GUI.skin.label);
            sectionHeaderStyle.fontSize = 13;
            sectionHeaderStyle.fontStyle = FontStyle.Bold;
            sectionHeaderStyle.normal.textColor = new Color(0.4f, 0.8f, 1f); // Cyan
            sectionHeaderStyle.margin = new RectOffset(0, 0, 10, 5);

            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 12;
            labelStyle.normal.textColor = Color.white;

            buttonStyle = new GUIStyle(GUI.skin.button);
            buttonStyle.normal.background = buttonNormalTex;
            buttonStyle.normal.textColor = Color.white;
            buttonStyle.hover.background = buttonHoverTex;
            buttonStyle.hover.textColor = Color.white;
            buttonStyle.active.background = buttonActiveTex;
            buttonStyle.active.textColor = Color.white;
            buttonStyle.fontStyle = FontStyle.Bold;
            buttonStyle.fontSize = 11;
            buttonStyle.padding = new RectOffset(8, 8, 4, 4);

            textInputStyle = new GUIStyle(GUI.skin.textField);
            textInputStyle.normal.background = CreateColorTexture(new Color(0.08f, 0.08f, 0.1f, 1f));
            textInputStyle.normal.textColor = Color.white;
            textInputStyle.alignment = TextAnchor.MiddleLeft;
            textInputStyle.padding = new RectOffset(5, 5, 2, 2);

            statusStyleEnemy = new GUIStyle(labelStyle);
            statusStyleEnemy.normal.textColor = new Color(1f, 0.3f, 0.3f); // Red
            statusStyleEnemy.fontStyle = FontStyle.Bold;

            statusStyleNeutral = new GUIStyle(labelStyle);
            statusStyleNeutral.normal.textColor = new Color(0.7f, 0.7f, 0.7f); // Gray
            statusStyleNeutral.fontStyle = FontStyle.Bold;

            statusStyleAlly = new GUIStyle(labelStyle);
            statusStyleAlly.normal.textColor = new Color(0.3f, 1f, 0.3f); // Green
            statusStyleAlly.fontStyle = FontStyle.Bold;

            stylesInitialized = true;
        }

        private Texture2D CreateColorTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (!showMenu)
            {
                // Show a tiny hint label at the bottom-right corner when hidden
                GUIStyle hintStyle = new GUIStyle();
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.35f);
                hintStyle.fontSize = 11;
                hintStyle.alignment = TextAnchor.LowerRight;
                
                Rect hintRect = new Rect(Screen.width - 200, Screen.height - 25, 190, 20);
                GUI.Label(hintRect, "Geliştirici Menüsü: [F1] veya [~]", hintStyle);
                return;
            }

            InitializeStyles();

            windowRect = GUI.Window(9999, windowRect, DrawWindow, "🤠 WILD WEST - GOD MODE 🤠", windowStyle);
        }

        private void DrawWindow(int windowId)
        {
            // Drag the window by its title bar
            GUI.DragWindow(new Rect(0, 0, 10000, 25));

            GUILayout.BeginVertical();

            scrollPosition = GUILayout.BeginScrollView(scrollPosition, false, true, GUILayout.Height(430));

            // --- SECTION 1: ECONOMY & TIME SCALE ---
            GUILayout.Label("EKONOMİ & OYUN HIZI", sectionHeaderStyle);
            
            // Cash info
            float currentCash = MarketPaymentUI.CashUsd;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Mevcut Para: ${currentCash:F2}", labelStyle);
            GUILayout.EndHorizontal();

            // Modify Cash Row
            GUILayout.BeginHorizontal();
            GUILayout.Label("Miktar:", labelStyle, GUILayout.Width(50));
            cashInput = GUILayout.TextField(cashInput, textInputStyle, GUILayout.Width(100));
            
            // Filter digits
            cashInput = System.Text.RegularExpressions.Regex.Replace(cashInput, @"[^0-9.]", "");

            if (GUILayout.Button("Parayı Ayarla", buttonStyle))
            {
                if (float.TryParse(cashInput, out float cashVal))
                {
                    MarketPaymentUI.SetCashUsd(cashVal);
                }
            }
            GUILayout.EndHorizontal();

            // Preset Money Buttons
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+$1,000", buttonStyle)) MarketPaymentUI.AddCashUsd(1000f);
            if (GUILayout.Button("+$10,000", buttonStyle)) MarketPaymentUI.AddCashUsd(10000f);
            if (GUILayout.Button("+$50,000", buttonStyle)) MarketPaymentUI.AddCashUsd(50000f);
            if (GUILayout.Button("Sıfırla ($0)", buttonStyle)) MarketPaymentUI.SetCashUsd(0f);
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // Time Scale (Game Speed)
            float currentTimeScale = Time.timeScale;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Oyun Hızı (Time Scale): {currentTimeScale:F1}x", labelStyle);
            GUILayout.EndHorizontal();
            
            float newTimeScale = GUILayout.HorizontalSlider(currentTimeScale, 0.1f, 5.0f);
            if (Mathf.Abs(newTimeScale - currentTimeScale) > 0.01f)
            {
                Time.timeScale = newTimeScale;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Normale Dön (1.0x)", buttonStyle)) Time.timeScale = 1.0f;
            if (GUILayout.Button("Durdur (0.0x)", buttonStyle)) Time.timeScale = 0f;
            if (GUILayout.Button("Hızlı (2.0x)", buttonStyle)) Time.timeScale = 2.0f;
            if (GUILayout.Button("Çok Hızlı (5.0x)", buttonStyle)) Time.timeScale = 5.0f;
            GUILayout.EndHorizontal();

            GUILayout.Space(12);

            // --- SECTION 2: PLAYER SETTINGS ---
            GUILayout.Label("OYUNCU AYARLARI", sectionHeaderStyle);
            
            // Get player speeds
            var players = FindObjectsOfType<Market.Networking.NetworkPlayerController>();
            float speedToShow = 4.5f;
            if (players != null && players.Length > 0 && players[0] != null)
            {
                speedToShow = players[0].MoveSpeed;
            }
            
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Oyuncu Yürüme Hızı: {speedToShow:F1}", labelStyle);
            GUILayout.EndHorizontal();

            float newSpeed = GUILayout.HorizontalSlider(speedToShow, 1.0f, 25.0f);
            if (Mathf.Abs(newSpeed - speedToShow) > 0.05f)
            {
                foreach (var p in players)
                {
                    if (p != null) p.MoveSpeed = newSpeed;
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Varsayılan (4.5)", buttonStyle))
            {
                foreach (var p in players)
                {
                    if (p != null) p.MoveSpeed = 4.5f;
                }
            }
            if (GUILayout.Button("Yavaş (2.0)", buttonStyle))
            {
                foreach (var p in players)
                {
                    if (p != null) p.MoveSpeed = 2.0f;
                }
            }
            if (GUILayout.Button("Hızlı (10.0)", buttonStyle))
            {
                foreach (var p in players)
                {
                    if (p != null) p.MoveSpeed = 10.0f;
                }
            }
            if (GUILayout.Button("Işık Hızı (20.0)", buttonStyle))
            {
                foreach (var p in players)
                {
                    if (p != null) p.MoveSpeed = 20.0f;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(12);

            // --- SECTION 2B: PLAYER PARAMETERS ---
            GUILayout.Label("OYUNCU PARAMETRELERİ (STATS)", sectionHeaderStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Saygınlık (Respect): {PlayerStats.Sayginlik:F0}", labelStyle);
            GUILayout.EndHorizontal();
            PlayerStats.Sayginlik = Mathf.Round(GUILayout.HorizontalSlider(PlayerStats.Sayginlik, 0f, 100f));

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Güç (Power): {PlayerStats.Guc:F0}", labelStyle);
            GUILayout.EndHorizontal();
            PlayerStats.Guc = Mathf.Round(GUILayout.HorizontalSlider(PlayerStats.Guc, 0f, 100f));

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Karizma (Charisma): {PlayerStats.Karizma:F0}", labelStyle);
            GUILayout.EndHorizontal();
            PlayerStats.Karizma = Mathf.Round(GUILayout.HorizontalSlider(PlayerStats.Karizma, 0f, 100f));

            GUILayout.Space(12);

            // --- SECTION 3: GANG RELATIONS ---
            GUILayout.Label("ÇETE İLİŞKİLERİ", sectionHeaderStyle);

            MarketReputationManager rep = MarketReputationManager.Instance;
            if (rep == null) rep = FindObjectOfType<MarketReputationManager>();

            if (rep != null)
            {
                MarketGang[] gangs = (MarketGang[])System.Enum.GetValues(typeof(MarketGang));
                for (int i = 0; i < gangs.Length; i++)
                {
                    MarketGang g = gangs[i];
                    int score = rep.GetScore(g);
                    
                    GUIStyle gangStyle = statusStyleNeutral;
                    string relationName = "NÖTR";
                    if (score < 30)
                    {
                        gangStyle = statusStyleEnemy;
                        relationName = "DÜŞMAN (TEHLİKELİ)";
                    }
                    else if (score < 50)
                    {
                        gangStyle = statusStyleEnemy;
                        relationName = "GERGİN (SOYGUN RİSKİ)";
                    }
                    else if (score >= 80)
                    {
                        gangStyle = statusStyleAlly;
                        relationName = "DOST/MÜTTEFİK";
                    }
                    else if (score >= 50)
                    {
                        gangStyle = statusStyleAlly;
                        relationName = "İYİ";
                    }

                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"Grup {g}: {score} ({relationName})", gangStyle);
                    GUILayout.EndHorizontal();

                    int newScore = Mathf.RoundToInt(GUILayout.HorizontalSlider(score, -100f, 100f));
                    if (newScore != score)
                    {
                        rep.SetScore(g, newScore);
                    }

                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Düşman (-100)", buttonStyle)) rep.SetScore(g, -100);
                    if (GUILayout.Button("Nötr (50)", buttonStyle)) rep.SetScore(g, 50);
                    if (GUILayout.Button("Dost (100)", buttonStyle)) rep.SetScore(g, 100);
                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                }
            }
            else
            {
                GUILayout.Label("MarketReputationManager bulunamadı.", labelStyle);
            }

            GUILayout.Space(8);

            // --- SECTION 4: ENVIRONMENT & TIME ---
            GUILayout.Label("ZAMAN & ÇEVRE AYARLARI", sectionHeaderStyle);

            DayNightCycle timeCycle = DayNightCycle.Instance;
            if (timeCycle == null) timeCycle = FindObjectOfType<DayNightCycle>();

            if (timeCycle != null)
            {
                float timeVal = timeCycle.NormalizedTime;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Saat (Zaman Dilimi): {timeVal:F2} ({timeCycle.CurrentPhase})", labelStyle);
                GUILayout.EndHorizontal();

                float newTime = GUILayout.HorizontalSlider(timeVal, 0.0f, 0.999f);
                if (Mathf.Abs(newTime - timeVal) > 0.005f)
                {
                    timeCycle.NormalizedTime = newTime;
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Sabah (0.0)", buttonStyle)) timeCycle.NormalizedTime = 0.0f;
                if (GUILayout.Button("Öğle (0.25)", buttonStyle)) timeCycle.NormalizedTime = 0.25f;
                if (GUILayout.Button("Akşam Üstü (0.5)", buttonStyle)) timeCycle.NormalizedTime = 0.5f;
                if (GUILayout.Button("Gece (0.75)", buttonStyle)) timeCycle.NormalizedTime = 0.75f;
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("DayNightCycle bulunamadı.", labelStyle);
            }

            GUILayout.Space(12);

            // --- SECTION 5: FORCED EVENTS ---
            GUILayout.Label("OLAY TETİKLEYİCİLER (EVENT TRIGGER)", sectionHeaderStyle);

            MarketEventManager evm = MarketEventManager.Instance;
            if (evm == null) evm = FindObjectOfType<MarketEventManager>();

            if (evm != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(evm.IsRobberPending 
                    ? $"[AKTİF OLAY] Sıradaki {evm.PendingRobberGang} müşterisi soyguncu olacak!" 
                    : "Hazırda bekleyen soygun olayı yok.", 
                    evm.IsRobberPending ? statusStyleEnemy : labelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                MarketGang[] gangs = (MarketGang[])System.Enum.GetValues(typeof(MarketGang));
                for (int i = 0; i < gangs.Length; i++)
                {
                    MarketGang g = gangs[i];
                    if (GUILayout.Button($"{g} Soyguncusu", buttonStyle))
                    {
                        evm.ForceTriggerRobbery(g);
                    }
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("MarketEventManager bulunamadı.", labelStyle);
            }

            GUILayout.Space(12);

            // --- SECTION 6: CUSTOMER SPAWNER ---
            GUILayout.Label("MÜŞTERİ YARATMA (SPAWN CUSTOMER)", sectionHeaderStyle);

            MarketCustomerSpawner spawner = FindObjectOfType<MarketCustomerSpawner>();
            if (spawner != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Normal:", labelStyle, GUILayout.Width(60));
                MarketGang[] gangs = (MarketGang[])System.Enum.GetValues(typeof(MarketGang));
                for (int i = 0; i < gangs.Length; i++)
                {
                    MarketGang g = gangs[i];
                    if (GUILayout.Button($"Spawn {g}", buttonStyle))
                    {
                        spawner.SpawnCustom(forceRobber: false, forceGang: g);
                    }
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Soyguncu:", labelStyle, GUILayout.Width(60));
                for (int i = 0; i < gangs.Length; i++)
                {
                    MarketGang g = gangs[i];
                    if (GUILayout.Button($"Spawn {g}", buttonStyle))
                    {
                        spawner.SpawnCustom(forceRobber: true, forceGang: g);
                    }
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("MarketCustomerSpawner bulunamadı.", labelStyle);
            }

            GUILayout.EndScrollView();

            GUILayout.Space(10);
            
            // Footer/Close button
            if (GUILayout.Button("Menüyü Kapat [F1]", buttonStyle))
            {
                showMenu = false;
            }

            GUILayout.EndVertical();
        }

        private void OnDestroy()
        {
            if (darkBgTex != null) Destroy(darkBgTex);
            if (buttonNormalTex != null) Destroy(buttonNormalTex);
            if (buttonHoverTex != null) Destroy(buttonHoverTex);
            if (buttonActiveTex != null) Destroy(buttonActiveTex);
        }
    }
}
