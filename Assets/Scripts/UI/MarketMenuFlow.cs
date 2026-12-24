using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;

namespace Market
{
    public sealed class MarketMenuFlow : MonoBehaviour
    {
        public static MarketMenuFlow Instance { get; private set; }

        [Header("Scenes")]
        [SerializeField] private string gameSceneName = "SampleScene";

        [Header("Canvases")]
        [SerializeField] private GameObject playCanvas;
        [SerializeField] private GameObject gameModeCanvas;
        [SerializeField] private GameObject onlineCanvas;
        [SerializeField] private GameObject lanCanvas;
        [SerializeField] private GameObject createLobbyCanvas;
        [SerializeField] private GameObject joinLobbyCanvas;
        [SerializeField] private GameObject lobbyCanvas;

        [Header("LAN Fields")]
        [SerializeField] private TMP_InputField ipAddressField;
        [SerializeField] private TMP_InputField portField;

        [Header("Lobby Buttons")]
        [SerializeField] private Button hostStartButton;
        [SerializeField] private Button clientReadyButton;
        [SerializeField] private GameObject hostOnlyRoot;
        [SerializeField] private GameObject clientOnlyRoot;
        [SerializeField] private bool startNetworkInMenuScene = true;

        private enum LanRole
        {
            None,
            Host,
            Client,
        }

        private enum PendingStart
        {
            None,
            Solo,
            LanHost,
            LanClient,
        }

        private PendingStart pendingStart;
        private LanRole currentLanRole;
        private string pendingAddress = "127.0.0.1";
        private ushort pendingPort = 7777;
        private string menuSceneName;
        private NetworkManager subscribedNetworkManager;
        private bool hostStartHasOriginalColors;
        private ColorBlock hostStartOriginalColors;
        private readonly Dictionary<ulong, bool> readyByClientId = new();
        private bool localReady;
        private bool serverHandlersRegistered;
        private Canvas[] menuCanvases;
        private GraphicRaycaster[] menuRaycasters;
        private CanvasScaler[] menuScalers;
        private bool hasMenuUiState;
        private bool lastMenuUiActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            menuSceneName = SceneManager.GetActiveScene().name;
            CacheMenuRootUiComponents();
            DontDestroyOnLoad(gameObject);
            if (GetComponent<MarketAudioSettingsUI>() == null)
            {
                gameObject.AddComponent<MarketAudioSettingsUI>();
            }
            if (GetComponent<MarketPauseMenuUI>() == null)
            {
                gameObject.AddComponent<MarketPauseMenuUI>();
            }
            ShowPlay();
            SceneManager.sceneLoaded += OnSceneLoaded;
            TrySubscribeNetworkEvents();

            if (hostStartButton != null)
            {
                hostStartOriginalColors = hostStartButton.colors;
                hostStartHasOriginalColors = true;
            }
        }

        public string MenuSceneName => menuSceneName;

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnsubscribeNetworkEvents();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            TrySubscribeNetworkEvents();

            if (!string.IsNullOrWhiteSpace(menuSceneName))
            {
                bool inMenu = SceneManager.GetActiveScene().name == menuSceneName;
                if (!hasMenuUiState || lastMenuUiActive != inMenu)
                {
                    SetMenuRootUiActive(inMenu);
                    if (!inMenu)
                    {
                        HideMenuCanvases();
                    }
                    else if (pendingStart == PendingStart.None && currentLanRole == LanRole.None)
                    {
                        ShowPlay();
                    }

                    hasMenuUiState = true;
                    lastMenuUiActive = inMenu;
                }
            }

            var localPlayer = FindLocalPlayer();
            NetworkManager nm = NetworkManager.Singleton;
            bool isHost = nm != null && nm.IsHost;
            bool isClient = nm != null && nm.IsClient;

            if (hostOnlyRoot != null) hostOnlyRoot.SetActive(isHost || currentLanRole == LanRole.Host);
            if (clientOnlyRoot != null) clientOnlyRoot.SetActive((isClient && !isHost) || currentLanRole == LanRole.Client);

            if (hostStartButton != null)
            {
                bool hasAnyClient = false;
                bool allReady = false;
                GetClientReadyStatus(out hasAnyClient, out allReady);

                bool canStart;
                bool blockedByUnready;

                if (currentLanRole == LanRole.Host)
                {
                    if (nm == null || !nm.IsListening)
                    {
                        canStart = true;
                        blockedByUnready = false;
                    }
                    else
                    {
                        canStart = nm.IsServer && (!hasAnyClient || allReady);
                        blockedByUnready = nm.IsServer && hasAnyClient && !allReady;
                    }
                }
                else
                {
                    canStart = isHost && (!hasAnyClient || allReady);
                    blockedByUnready = isHost && hasAnyClient && !allReady;
                }

                hostStartButton.interactable = canStart;
                ApplyHostStartColors(blockedByUnready);
            }

            if (clientReadyButton != null)
            {
                bool ready = localPlayer != null ? localPlayer.Ready.Value : localReady;
                clientReadyButton.interactable = isClient && !isHost && !ready;
            }

            if (localPlayer != null && localPlayer.GameStarted.Value)
            {
                if (lobbyCanvas != null) lobbyCanvas.SetActive(false);
            }
        }

        public void OnPlayClicked()
        {
            ShowGameMode();
        }

        public void OnSoloClicked()
        {
            pendingStart = PendingStart.Solo;
            HideMenuCanvases();
            LoadGameScene();
        }

        public void OnOnlineClicked()
        {
            ShowOnline();
        }

        public void OnLanClicked()
        {
            ShowLan();
        }

        public void OnCreateLobbyClicked()
        {
            ShowCreateLobby();
        }

        public void OnJoinLobbyClicked()
        {
            ShowJoinLobby();
        }

        public void OnBackToPlay()
        {
            ShowPlay();
        }

        public void OnBackToGameMode()
        {
            ShowGameMode();
        }

        public void OnBackToOnline()
        {
            ShowOnline();
        }

        public void OnLanHostClicked()
        {
            ReadLanFields();
            currentLanRole = LanRole.Host;
            ShowLobbyOnly();

            if (!startNetworkInMenuScene) 
            {
                pendingStart = PendingStart.LanHost;
                ShowInGameHostLobby();
                LoadGameScene();
                return;
            }

            TryStartHostInCurrentScene();
        }

        public void OnLanClientClicked()
        {
            ReadLanFields();
            currentLanRole = LanRole.Client;
            ShowLobbyOnly();

            if (!startNetworkInMenuScene)
            {
                pendingStart = PendingStart.LanClient;
                ShowInGameClientReady();
                LoadGameScene();
                return;
            }

            TryStartClientInCurrentScene();
        }

        public void OnHostStartClicked()
        {
            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm == null)
            {
                pendingStart = PendingStart.LanHost;
                LoadGameScene();
                return;
            }

            if (!nm.IsListening)
            {
                UnityTransport utp = nm.NetworkConfig.NetworkTransport as UnityTransport;
                if (utp != null)
                {
                    utp.ConnectionData.Address = pendingAddress;
                    utp.ConnectionData.Port = pendingPort;
                    utp.ConnectionData.ServerListenAddress = "0.0.0.0";
                }

                if (!nm.StartHost()) return;
            }

            if (!nm.IsServer) return;

            GetClientReadyStatus(out bool hasAnyClient, out bool allReady);
            if (hasAnyClient && !allReady) 
            {
                Debug.LogWarning("Host: Tüm client'lar ready olmadan start verilemez!");
                return;
            }
            
            if (nm.SceneManager == null) return;
            if (string.IsNullOrWhiteSpace(gameSceneName)) return;

            Debug.Log($"Host: Tüm oyuncular ready, {gameSceneName} sahnesine geçiliyor...");
            nm.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
        }

        public void OnHostKickClicked()
        {
            var localPlayer = FindLocalPlayer();
            if (localPlayer == null) return;
            localPlayer.RequestKickFirstClientServerRpc();
        }

        public void OnClientReadyClicked()
        {
            var localPlayer = FindLocalPlayer();
            localReady = true;
            if (localPlayer != null)
            {
                localPlayer.SetReadyServerRpc(true);
                return;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;
            if (!nm.IsClient || nm.IsHost) return;
            if (nm.CustomMessagingManager == null) return;

            using var w = new FastBufferWriter(sizeof(bool), Allocator.Temp);
            w.WriteValueSafe(true);
            nm.CustomMessagingManager.SendNamedMessage("Market.LobbyReady", NetworkManager.ServerClientId, w);
        }

        public void OnLeaveClicked()
        {
            pendingStart = PendingStart.None;
            currentLanRole = LanRole.None;

            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }

            ReturnToMenu();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (menuSceneName == null)
            {
                menuSceneName = SceneManager.GetActiveScene().name;
            }

            SetMenuRootUiActive(scene.name == menuSceneName);

            if (!string.IsNullOrWhiteSpace(menuSceneName) && scene.name == menuSceneName &&
                pendingStart == PendingStart.None && currentLanRole == LanRole.None)
            {
                ShowPlay();
            }

            if (!string.IsNullOrWhiteSpace(menuSceneName) && scene.name != menuSceneName)
            {
                HideMenuCanvases();
            }

            CleanupExtraNetworkManagersInScene(scene);

            if (pendingStart == PendingStart.None) return;
            if (!string.Equals(scene.name, gameSceneName)) return;

            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm == null) return;

            TrySubscribeNetworkEvents();

            if (!nm.IsListening)
            {
                UnityTransport utp = nm.NetworkConfig.NetworkTransport as UnityTransport;
                if (utp != null)
                {
                    utp.ConnectionData.Address = pendingAddress;
                    utp.ConnectionData.Port = pendingPort;
                    utp.ConnectionData.ServerListenAddress = "0.0.0.0";
                }

                if (pendingStart == PendingStart.Solo || pendingStart == PendingStart.LanHost)
                {
                    Debug.Log($"<Color=Green><b>[SOLO MODE]</b></Color> Host başlatılıyor. pendingStart: {pendingStart}");
                    
                    if (nm.StartHost())
                    {
                        Debug.Log("<Color=Green><b>[SOLO MODE]</b></Color> Host başarıyla başlatıldı");
                        ShowInGameHostLobby();
                        
                        // Solo modunda direkt oyunu başlat
                        if (pendingStart == PendingStart.Solo)
                        {
                            Debug.Log("<Color=Green><b>[SOLO MODE]</b></Color> Solo mod tespit edildi, oyun başlatılıyor");
                            StartCoroutine(DelayedSoloSceneLoad(nm));
                        }
                    }
                    else
                    {
                        Debug.LogError("<Color=Red><b>[SOLO MODE]</b></Color> Host başlatılamadı!");
                    }
                }
                else if (pendingStart == PendingStart.LanClient)
                {
                    nm.StartClient();
                    ShowInGameClientReady();
                }
            }

            // Solo modunda pendingStart'i sıfırlama
            if (pendingStart != PendingStart.Solo)
            {
                pendingStart = PendingStart.None;
            }
        }

        private IEnumerator DelayedSoloSceneLoad(NetworkManager nm)
        {
            Debug.Log("<Color=Green><b>[SOLO MODE]</b></Color> Coroutine başlatıldı, 1 saniye bekleniyor");
            yield return new WaitForSeconds(1f);
            
            Debug.Log("<Color=Green><b>[SOLO MODE]</b></Color> Bekleme süresi bitti, scene yükleniyor");
            
            if (nm != null && nm.SceneManager != null && !string.IsNullOrWhiteSpace(gameSceneName))
            {
                Debug.Log($"<Color=Green><b>[SOLO MODE]</b></Color> SceneManager mevcut, gameSceneName: {gameSceneName}");
                
                try
                {
                    nm.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
                    Debug.Log("<Color=Green><b>[SOLO MODE]</b></Color> Game scene başarıyla yüklendi");
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"<Color=Red><b>[SOLO MODE]</b></Color> Scene yüklenirken hata: {e.Message}");
                }
            }
            else
            {
                Debug.LogError("<Color=Red><b>[SOLO MODE]</b></Color> SceneManager veya gameSceneName eksik!");
            }
            
            pendingStart = PendingStart.None;
        }
        
        private void CacheMenuRootUiComponents()
        {
            menuCanvases = GetComponentsInChildren<Canvas>(true);
            menuRaycasters = GetComponentsInChildren<GraphicRaycaster>(true);
            menuScalers = GetComponentsInChildren<CanvasScaler>(true);
        }

        private void SetMenuRootUiActive(bool active)
        {
            if (menuCanvases == null || menuRaycasters == null || menuScalers == null)
            {
                CacheMenuRootUiComponents();
            }

            if (menuCanvases != null)
            {
                for (int i = 0; i < menuCanvases.Length; i++)
                {
                    Canvas c = menuCanvases[i];
                    if (c != null) c.enabled = active;
                }
            }

            if (menuRaycasters != null)
            {
                for (int i = 0; i < menuRaycasters.Length; i++)
                {
                    GraphicRaycaster r = menuRaycasters[i];
                    if (r != null) r.enabled = active;
                }
            }

            if (menuScalers != null)
            {
                for (int i = 0; i < menuScalers.Length; i++)
                {
                    CanvasScaler s = menuScalers[i];
                    if (s != null) s.enabled = active;
                }
            }
        }

        private void HideMenuCanvases()
        {
            if (playCanvas != null) playCanvas.SetActive(false);
            if (gameModeCanvas != null) gameModeCanvas.SetActive(false);
            if (onlineCanvas != null) onlineCanvas.SetActive(false);
            if (lanCanvas != null) lanCanvas.SetActive(false);
            if (createLobbyCanvas != null) createLobbyCanvas.SetActive(false);
            if (joinLobbyCanvas != null) joinLobbyCanvas.SetActive(false);
            if (lobbyCanvas != null) lobbyCanvas.SetActive(false);
            if (hostOnlyRoot != null) hostOnlyRoot.SetActive(false);
            if (clientOnlyRoot != null) clientOnlyRoot.SetActive(false);
        }

        private static void CleanupExtraNetworkManagersInScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;

            NetworkManager singleton = NetworkManager.Singleton;
            if (singleton == null) return;

            NetworkManager[] managers = Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < managers.Length; i++)
            {
                NetworkManager nm = managers[i];
                if (nm == null) continue;
                if (nm == singleton) continue;
                if (nm.gameObject.scene != scene) continue;

                NetworkTransport transport = nm.NetworkConfig != null ? nm.NetworkConfig.NetworkTransport : null;
                if (transport != null && transport.gameObject == nm.gameObject)
                {
                    Object.Destroy(transport);
                }

                Object.Destroy(nm);
            }
        }

        private void LoadGameScene()
        {
            if (string.IsNullOrWhiteSpace(gameSceneName)) return;
            SceneManager.LoadScene(gameSceneName);
        }

        private void ReadLanFields()
        {
            string addr = ipAddressField != null ? ipAddressField.text : string.Empty;
            if (!string.IsNullOrWhiteSpace(addr))
            {
                pendingAddress = addr.Trim();
            }
            else
            {
                pendingAddress = "127.0.0.1";
            }

            string pt = portField != null ? portField.text : string.Empty;
            if (ushort.TryParse(pt, out ushort parsed))
            {
                pendingPort = parsed;
            }
            else
            {
                pendingPort = 7777;
            }
        }

        private void SetCanvases(
            bool play,
            bool gameMode,
            bool online,
            bool lan,
            bool createLobby,
            bool joinLobby,
            bool hostLobby,
            bool clientReady)
        {
            if (playCanvas != null) playCanvas.SetActive(play);
            if (gameModeCanvas != null) gameModeCanvas.SetActive(gameMode);
            if (onlineCanvas != null) onlineCanvas.SetActive(online);
            if (lanCanvas != null) lanCanvas.SetActive(lan);
            if (createLobbyCanvas != null) createLobbyCanvas.SetActive(createLobby);
            if (joinLobbyCanvas != null) joinLobbyCanvas.SetActive(joinLobby);
            if (lobbyCanvas != null) lobbyCanvas.SetActive(hostLobby || clientReady);
        }

        private void ShowPlay()
        {
            SetCanvases(
                play: true,
                gameMode: false,
                online: false,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowGameMode()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: false,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowOnline()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowLan()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: true,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowLanHostLobby()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: true,
                createLobby: false,
                joinLobby: false,
                hostLobby: true,
                clientReady: false);
        }

        private void ShowLanClientReady()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: true,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: true);
        }

        private void ShowCreateLobby()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: false,
                createLobby: true,
                joinLobby: false,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowJoinLobby()
        {
            SetCanvases(
                play: true,
                gameMode: true,
                online: true,
                lan: false,
                createLobby: false,
                joinLobby: true,
                hostLobby: false,
                clientReady: false);
        }

        private void ShowInGameHostLobby()
        {
            SetCanvases(
                play: false,
                gameMode: false,
                online: false,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: true,
                clientReady: false);
        }

        private void ShowInGameClientReady()
        {
            SetCanvases(
                play: false,
                gameMode: false,
                online: false,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: false,
                clientReady: true);
        }

        private void ShowLobbyOnly()
        {
            SetCanvases(
                play: false,
                gameMode: false,
                online: false,
                lan: false,
                createLobby: false,
                joinLobby: false,
                hostLobby: true,
                clientReady: true);

            if (playCanvas != null) playCanvas.SetActive(false);
        }

        private static Market.Networking.NetworkPlayerController FindLocalPlayer()
        {
            var players = Object.FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p != null && p.IsOwner) return p;
            }
            return null;
        }

        private static void GetClientReadyStatus(out bool hasAnyClient, out bool allReady)
        {
            NetworkManager nm = NetworkManager.Singleton;
            hasAnyClient = false;
            allReady = false;
            if (nm == null || !nm.IsServer) return;

            var flow = Instance;
            if (flow == null) return;

            int connectedCount = nm.ConnectedClientsIds != null ? nm.ConnectedClientsIds.Count : 0;
            hasAnyClient = connectedCount > 1;
            if (!hasAnyClient)
            {
                allReady = true;
                return;
            }

            for (int i = 0; i < nm.ConnectedClientsIds.Count; i++)
            {
                ulong id = nm.ConnectedClientsIds[i];
                if (id == NetworkManager.ServerClientId) continue;
                bool ready = false;
                if (nm.SpawnManager != null)
                {
                    NetworkObject playerObj = nm.SpawnManager.GetPlayerNetworkObject(id);
                    if (playerObj != null)
                    {
                        var controller = playerObj.GetComponent<Market.Networking.NetworkPlayerController>();
                        if (controller != null)
                        {
                            ready = controller.Ready.Value;
                        }
                    }
                }

                if (!ready)
                {
                    flow.readyByClientId.TryGetValue(id, out ready);
                }

                if (!ready)
                {
                    allReady = false;
                    return;
                }
            }

            allReady = true;
        }

        private void ApplyHostStartColors(bool blockedByUnready)
        {
            if (hostStartButton == null) return;
            if (!hostStartHasOriginalColors) return;

            if (!blockedByUnready)
            {
                if (hostStartButton.colors.normalColor != hostStartOriginalColors.normalColor ||
                    hostStartButton.colors.disabledColor != hostStartOriginalColors.disabledColor)
                {
                    hostStartButton.colors = hostStartOriginalColors;
                }
                return;
            }

            ColorBlock cb = hostStartButton.colors;
            Color black = Color.black;
            cb.normalColor = black;
            cb.highlightedColor = black;
            cb.pressedColor = black;
            cb.selectedColor = black;
            cb.disabledColor = black;
            hostStartButton.colors = cb;
        }

        public void ReturnToMenuFromGameplay()
        {
            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm != null && nm.IsListening)
            {
                nm.Shutdown();
            }

            pendingStart = PendingStart.None;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ReturnToMenu();
        }

        private void ReturnToMenu()
        {
            ShowPlay();
            currentLanRole = LanRole.None;
            localReady = false;
            readyByClientId.Clear();
            if (!string.IsNullOrWhiteSpace(menuSceneName) && SceneManager.GetActiveScene().name != menuSceneName)
            {
                SceneManager.LoadScene(menuSceneName);
            }
        }

        private bool TryStartHostInCurrentScene()
        {
            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm == null) return false;
            if (nm.IsListening) return true;

            if (nm.NetworkConfig == null || nm.NetworkConfig.NetworkTransport == null)
            {
                Debug.LogError("NetworkManager has no NetworkTransport assigned. Assign UnityTransport in the Menu scene NetworkManager.", nm);
                return false;
            }

            if (nm.NetworkConfig.PlayerPrefab == null)
            {
                Debug.LogError("NetworkManager has no PlayerPrefab assigned. Assign your Player prefab in NetworkManager -> NetworkConfig -> Player Prefab.", nm);
                return false;
            }

            UnityTransport utp = nm.NetworkConfig.NetworkTransport as UnityTransport;
            if (utp != null)
            {
                utp.ConnectionData.Address = pendingAddress;
                utp.ConnectionData.Port = pendingPort;
                utp.ConnectionData.ServerListenAddress = "0.0.0.0";
            }

            return nm.StartHost();
        }

        private bool TryStartClientInCurrentScene()
        {
            NetworkManager nm = NetworkManager.Singleton != null ? NetworkManager.Singleton : Object.FindAnyObjectByType<NetworkManager>();
            if (nm == null) return false;
            if (nm.IsListening) return true;

            if (nm.NetworkConfig == null || nm.NetworkConfig.NetworkTransport == null)
            {
                Debug.LogError("NetworkManager has no NetworkTransport assigned. Assign UnityTransport in the Menu scene NetworkManager.", nm);
                return false;
            }

            if (nm.NetworkConfig.PlayerPrefab == null)
            {
                Debug.LogError("NetworkManager has no PlayerPrefab assigned. Assign your Player prefab in NetworkManager -> NetworkConfig -> Player Prefab.", nm);
                return false;
            }

            UnityTransport utp = nm.NetworkConfig.NetworkTransport as UnityTransport;
            if (utp != null)
            {
                utp.ConnectionData.Address = pendingAddress;
                utp.ConnectionData.Port = pendingPort;
                utp.ConnectionData.ServerListenAddress = "0.0.0.0";
            }

            return nm.StartClient();
        }

        private void TrySubscribeNetworkEvents()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;
            if (subscribedNetworkManager == nm) return;

            UnsubscribeNetworkEvents();
            subscribedNetworkManager = nm;
            subscribedNetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            subscribedNetworkManager.OnClientConnectedCallback += OnClientConnected;
            subscribedNetworkManager.OnServerStarted += OnServerStarted;

            RegisterMessagingHandlers(nm);
        }

        private void UnsubscribeNetworkEvents()
        {
            if (subscribedNetworkManager == null) return;
            subscribedNetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            subscribedNetworkManager.OnClientConnectedCallback -= OnClientConnected;
            subscribedNetworkManager.OnServerStarted -= OnServerStarted;
            UnregisterMessagingHandlers(subscribedNetworkManager);
            subscribedNetworkManager = null;
        }

        private void OnClientDisconnected(ulong clientId)
        {
            NetworkManager nm = subscribedNetworkManager;
            if (nm == null) return;

            if (nm.IsServer)
            {
                readyByClientId.Remove(clientId);
            }

            if (clientId != nm.LocalClientId) return;
            ReturnToMenu();
        }

        private void OnClientConnected(ulong clientId)
        {
            NetworkManager nm = subscribedNetworkManager;
            if (nm == null) return;
            if (!nm.IsServer) return;
            if (clientId == NetworkManager.ServerClientId) return;
            readyByClientId[clientId] = false;
        }

        private void OnServerStarted()
        {
            readyByClientId.Clear();
            NetworkManager nm = subscribedNetworkManager;
            if (nm == null) return;
            if (nm.ConnectedClientsIds == null) return;
            for (int i = 0; i < nm.ConnectedClientsIds.Count; i++)
            {
                ulong id = nm.ConnectedClientsIds[i];
                if (id == NetworkManager.ServerClientId) continue;
                readyByClientId[id] = false;
            }
        }

        private void RegisterMessagingHandlers(NetworkManager nm)
        {
            if (nm == null || nm.CustomMessagingManager == null) return;

            if (!serverHandlersRegistered)
            {
                nm.CustomMessagingManager.RegisterNamedMessageHandler("Market.LobbyReady", OnLobbyReadyMessage);
                serverHandlersRegistered = true;
            }
        }

        private void UnregisterMessagingHandlers(NetworkManager nm)
        {
            if (nm == null || nm.CustomMessagingManager == null) return;
            if (!serverHandlersRegistered) return;
            nm.CustomMessagingManager.UnregisterNamedMessageHandler("Market.LobbyReady");
            serverHandlersRegistered = false;
        }

        private void OnLobbyReadyMessage(ulong senderClientId, FastBufferReader reader)
        {
            NetworkManager nm = subscribedNetworkManager;
            if (nm == null || !nm.IsServer) return;

            bool value = false;
            reader.ReadValueSafe(out value);
            if (senderClientId == NetworkManager.ServerClientId) return;
            readyByClientId[senderClientId] = value;
        }
    }
}
