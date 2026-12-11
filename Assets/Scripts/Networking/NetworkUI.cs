using Market;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market.Networking
{
    public sealed class NetworkUI : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private MonoBehaviour transportConfiguratorComponent;
        [SerializeField] private string address = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private bool show = true;

        private Rect windowRect = new(10f, 10f, 320f, 280f);
        private string portText;
        private string lastEvent;

        private INetworkTransportConfigurator TransportConfigurator => transportConfiguratorComponent as INetworkTransportConfigurator;

        private void Awake()
        {
            if (MarketMenuFlow.Instance != null)
            {
                Destroy(this);
                return;
            }

            portText = port.ToString();

            if (networkManager == null)
            {
                networkManager = NetworkManager.Singleton != null ? NetworkManager.Singleton : FindAnyObjectByType<NetworkManager>();
            }

            MarketStartupMode mode = MarketStartupMode.None;
            if (MarketStartupContext.HasValue)
            {
                show = MarketStartupContext.ShowNetworkUI;
                mode = MarketStartupContext.Mode;
            }

            ResolveTransportConfigurator();
            SubscribeEvents();
            ApplyTransport();

            if (mode == MarketStartupMode.Solo && networkManager != null && !networkManager.IsListening)
            {
                if (string.IsNullOrWhiteSpace(address) || address == "0.0.0.0")
                {
                    address = "127.0.0.1";
                }
                ApplyTransport();
                networkManager.StartHost();
            }

            if (MarketStartupContext.HasValue)
            {
                MarketStartupContext.Clear();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            networkManager.OnTransportFailure += OnTransportFailure;
        }

        private void UnsubscribeEvents()
        {
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            networkManager.OnTransportFailure -= OnTransportFailure;
        }

        private void OnClientConnected(ulong clientId)
        {
            lastEvent = $"ClientConnected: {clientId}";
        }

        private void OnClientDisconnected(ulong clientId)
        {
            lastEvent = $"ClientDisconnected: {clientId}";
        }

        private void OnTransportFailure()
        {
            lastEvent = "TransportFailure";
        }

        private void ResolveTransportConfigurator()
        {
            if (TransportConfigurator != null) return;

            transportConfiguratorComponent = FindConfiguratorComponent(gameObject);
            if (TransportConfigurator != null) return;

            if (networkManager != null)
            {
                transportConfiguratorComponent = FindConfiguratorComponent(networkManager.gameObject);
            }
        }

        private static MonoBehaviour FindConfiguratorComponent(GameObject go)
        {
            if (go == null) return null;

            MonoBehaviour[] all = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour b = all[i];
                if (b == null) continue;
                if (b is INetworkTransportConfigurator) return b;
            }

            return null;
        }

        private void ApplyTransport()
        {
            if (networkManager == null) return;

            if (TransportConfigurator != null)
            {
                TransportConfigurator.Apply(networkManager, address, port);
                return;
            }

            UnityTransport utp = networkManager.NetworkConfig.NetworkTransport as UnityTransport;
            if (utp != null)
            {
                utp.ConnectionData.Address = address;
                utp.ConnectionData.Port = port;
                utp.ConnectionData.ServerListenAddress = "0.0.0.0";
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
            {
                show = !show;
            }
        }

        private void OnGUI()
        {
            if (!show) return;
            windowRect = GUI.Window(984231, windowRect, DrawWindow, "Network");
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginVertical();

            GUILayout.Label(networkManager != null
                ? $"Mode: {(networkManager.IsHost ? "Host" : networkManager.IsServer ? "Server" : networkManager.IsClient ? "Client" : "Offline")}"
                : "NetworkManager: None");
            if (!string.IsNullOrWhiteSpace(lastEvent))
            {
                GUILayout.Label($"Last: {lastEvent}");
            }
            GUILayout.Label($"Configurator: {(TransportConfigurator != null ? "OK" : "None")}");

            UnityTransport utp = networkManager != null ? networkManager.NetworkConfig.NetworkTransport as UnityTransport : null;
            if (utp != null)
            {
                GUILayout.Label($"Utp Address: {utp.ConnectionData.Address}");
                GUILayout.Label($"Utp Listen: {utp.ConnectionData.ServerListenAddress}");
                GUILayout.Label($"Utp Port: {utp.ConnectionData.Port}");
            }

            GUILayout.Space(6);
            GUILayout.Label("Address");
            address = GUILayout.TextField(address ?? string.Empty);

            GUILayout.Label("Port");
            portText = GUILayout.TextField(portText ?? string.Empty);
            if (ushort.TryParse(portText, out ushort parsed))
            {
                port = parsed;
            }

            GUILayout.Space(8);

            bool canStart = networkManager != null && !networkManager.IsListening;
            bool canStop = networkManager != null && networkManager.IsListening;

            GUI.enabled = canStart;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start Host"))
            {
                ResolveTransportConfigurator();
                if (string.IsNullOrWhiteSpace(address) || address == "0.0.0.0")
                {
                    address = "127.0.0.1";
                }
                ApplyTransport();
                networkManager.StartHost();
            }
            if (GUILayout.Button("Start Client"))
            {
                ResolveTransportConfigurator();
                ApplyTransport();
                networkManager.StartClient();
            }
            GUILayout.EndHorizontal();
            GUI.enabled = canStop;

            if (GUILayout.Button("Stop"))
            {
                networkManager.Shutdown();
            }

            GUI.enabled = true;
            GUILayout.EndVertical();
            GUI.DragWindow();
        }
    }
}
