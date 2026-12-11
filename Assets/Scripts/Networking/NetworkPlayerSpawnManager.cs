using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Market.Networking
{
    public sealed class NetworkPlayerSpawnManager : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private List<Transform> spawnPoints = new();
        [SerializeField] private float playerWorldScale = 400f;

        private readonly Dictionary<ulong, int> spawnIndexByClientId = new();

        public static NetworkPlayerSpawnManager FindForActiveScene()
        {
            string menuScene = global::Market.MarketMenuFlow.Instance != null ? global::Market.MarketMenuFlow.Instance.MenuSceneName : null;
            Scene active = SceneManager.GetActiveScene();
            NetworkPlayerSpawnManager[] all = FindObjectsByType<NetworkPlayerSpawnManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            if (!string.IsNullOrWhiteSpace(menuScene))
            {
                for (int i = 0; i < all.Length; i++)
                {
                    NetworkPlayerSpawnManager s = all[i];
                    if (s == null) continue;
                    if (!s.gameObject.scene.IsValid() || !s.gameObject.scene.isLoaded) continue;
                    if (s.gameObject.scene.name == menuScene) continue;
                    if (s.gameObject.scene.name == "DontDestroyOnLoad") continue;
                    return s;
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                NetworkPlayerSpawnManager s = all[i];
                if (s == null) continue;
                if (s.gameObject.scene != active) continue;
                if (!string.IsNullOrWhiteSpace(menuScene) && s.gameObject.scene.name == menuScene) continue;
                if (s.gameObject.scene.name == "DontDestroyOnLoad") continue;
                return s;
            }

            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) return all[i];
            }

            return null;
        }

        public static NetworkPlayerSpawnManager FindGameSpawnManager()
        {
            string menuScene = global::Market.MarketMenuFlow.Instance != null ? global::Market.MarketMenuFlow.Instance.MenuSceneName : null;
            NetworkPlayerSpawnManager[] all = FindObjectsByType<NetworkPlayerSpawnManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int si = 0; si < SceneManager.sceneCount; si++)
            {
                Scene scene = SceneManager.GetSceneAt(si);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                if (scene.name == "DontDestroyOnLoad") continue;
                if (!string.IsNullOrWhiteSpace(menuScene) && scene.name == menuScene) continue;

                for (int i = 0; i < all.Length; i++)
                {
                    NetworkPlayerSpawnManager s = all[i];
                    if (s == null) continue;
                    if (s.gameObject.scene != scene) continue;
                    if (s.spawnPoints == null || s.spawnPoints.Count == 0) continue;
                    return s;
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                NetworkPlayerSpawnManager s = all[i];
                if (s == null) continue;
                if (s.gameObject.scene.name == "DontDestroyOnLoad") continue;
                if (!string.IsNullOrWhiteSpace(menuScene) && s.gameObject.scene.name == menuScene) continue;
                if (s.spawnPoints == null || s.spawnPoints.Count == 0) continue;
                return s;
            }

            return null;
        }

        private void Awake()
        {
            ResolveNetworkManager();

            if (IsInMenuScene() && Mathf.Abs(playerWorldScale - 1f) < 0.0001f)
            {
                playerWorldScale = 400f;
            }
        }

        private void OnEnable()
        {
            ResolveNetworkManager();
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            networkManager.OnServerStarted += OnServerStarted;
            SceneManager.sceneLoaded += OnSceneLoaded;

            if (networkManager.IsServer)
            {
                EnsureServerReservedSlot0();
                TryRepositionAllPlayers();
            }
        }

        private void OnDisable()
        {
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            networkManager.OnServerStarted -= OnServerStarted;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void ResolveNetworkManager()
        {
            NetworkManager singleton = NetworkManager.Singleton;
            if (singleton != null)
            {
                TryRemoveLocalDuplicateNetworkManager(singleton);
                networkManager = singleton;
                return;
            }

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<NetworkManager>();
            }
        }

        private void TryRemoveLocalDuplicateNetworkManager(NetworkManager singleton)
        {
            NetworkManager local = GetComponent<NetworkManager>();
            if (local == null) return;
            if (local == singleton) return;

            NetworkTransport transport = local.NetworkConfig != null ? local.NetworkConfig.NetworkTransport : null;
            if (transport != null && transport.gameObject == gameObject)
            {
                Destroy(transport);
            }

            Destroy(local);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (networkManager == null || !networkManager.IsServer) return;
            if (gameObject.scene != scene) return;
            EnsureServerReservedSlot0();
            TryRepositionAllPlayers();
        }

        private void TryRepositionAllPlayers()
        {
            NetworkPlayerSpawnManager active = FindForActiveScene();
            if (active != null && active != this) return;
            if (IsInMenuScene()) return;
            StartCoroutine(RepositionAllPlayersWhenReady());
        }

        private IEnumerator RepositionAllPlayersWhenReady()
        {
            float remaining = 4f;
            while (remaining > 0f)
            {
                if (networkManager == null || !networkManager.IsServer) yield break;
                if (networkManager.SpawnManager == null) yield break;

                var ids = networkManager.ConnectedClientsIds;
                if (ids == null) yield break;

                bool allReady = true;
                for (int i = 0; i < ids.Count; i++)
                {
                    NetworkObject player = networkManager.SpawnManager.GetPlayerNetworkObject(ids[i]);
                    if (player == null || !player.IsSpawned)
                    {
                        allReady = false;
                        break;
                    }
                }

                if (allReady)
                {
                    for (int i = 0; i < ids.Count; i++)
                    {
                        NetworkObject player = networkManager.SpawnManager.GetPlayerNetworkObject(ids[i]);
                        if (player == null) continue;
                        TryPlacePlayer(player);
                    }
                    yield break;
                }

                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private void OnServerStarted()
        {
            if (networkManager == null || !networkManager.IsServer) return;
            EnsureServerReservedSlot0();
        }

        private void OnClientConnected(ulong clientId)
        {
            if (networkManager == null || !networkManager.IsServer) return;
            NetworkPlayerSpawnManager active = FindForActiveScene();
            if (active != null && active != this)
            {
                active.OnClientConnected(clientId);
                return;
            }

            EnsureServerReservedSlot0();
            NetworkObject player = networkManager.SpawnManager != null
                ? networkManager.SpawnManager.GetPlayerNetworkObject(clientId)
                : null;
            if (player != null && TryPlacePlayer(player))
            {
                return;
            }

            StartCoroutine(AssignSpawnWhenReady(clientId));
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (networkManager == null || !networkManager.IsServer) return;
            spawnIndexByClientId.Remove(clientId);
        }

        private IEnumerator AssignSpawnWhenReady(ulong clientId)
        {
            float remaining = 3f;
            while (remaining > 0f)
            {
                NetworkObject player = networkManager.SpawnManager.GetPlayerNetworkObject(clientId);
                if (player != null)
                {
                    TryPlacePlayer(player);
                    yield break;
                }

                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        public bool TryPlacePlayer(NetworkObject player)
        {
            NetworkPlayerSpawnManager active = FindForActiveScene();
            if (active != null && active != this)
            {
                return active.TryPlacePlayer(player);
            }

            if (player == null) return false;
            if (networkManager == null || !networkManager.IsServer) return false;
            if (!player.IsSpawned) return false;

            EnsureServerReservedSlot0();
            ulong clientId = player.OwnerClientId;
            Transform sp = GetSpawnForClient(clientId);
            if (sp == null) return false;

            float s = GetDesiredUniformScale();
            Vector3 scale = Vector3.one * s;
            NetworkPlayerController controller = player.GetComponent<NetworkPlayerController>();
            if (controller != null)
            {
                controller.SpawnScale.Value = s;
            }
            player.transform.localScale = scale;
            Quaternion desiredRotation = GetPrefabRotation();
            player.transform.SetPositionAndRotation(sp.position, desiredRotation);

            if (clientId == NetworkManager.ServerClientId)
            {
                NetworkTransform nt = player.GetComponent<NetworkTransform>();
                if (nt != null)
                {
                    nt.Teleport(sp.position, desiredRotation, scale);
                }
            }
            else if (controller != null)
            {
                ClientRpcParams crp = new()
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { clientId }
                    }
                };
                controller.TeleportToSpawnClientRpc(sp.position, desiredRotation, s, crp);
            }

            return true;
        }

        public bool TryGetSpawnForClient(ulong clientId, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            Transform sp = GetSpawnForClient(clientId);
            if (sp == null) return false;
            position = sp.position;
            rotation = GetPrefabRotation();
            return true;
        }

        private float GetDesiredUniformScale()
        {
            if (IsInMenuScene())
            {
                return Mathf.Max(0.0001f, playerWorldScale);
            }

            return GetPrefabUniformScale();
        }

        private float GetPrefabUniformScale()
        {
            Vector3 prefabScale = Vector3.one;
            if (networkManager != null && networkManager.NetworkConfig != null && networkManager.NetworkConfig.PlayerPrefab != null)
            {
                prefabScale = networkManager.NetworkConfig.PlayerPrefab.transform.localScale;
            }

            float s = Mathf.Max(Mathf.Abs(prefabScale.x), Mathf.Abs(prefabScale.y));
            s = Mathf.Max(s, Mathf.Abs(prefabScale.z));
            return Mathf.Max(0.0001f, s);
        }

        private Quaternion GetPrefabRotation()
        {
            if (networkManager != null && networkManager.NetworkConfig != null && networkManager.NetworkConfig.PlayerPrefab != null)
            {
                return networkManager.NetworkConfig.PlayerPrefab.transform.rotation;
            }

            return Quaternion.identity;
        }

        private bool IsInMenuScene()
        {
            var flow = global::Market.MarketMenuFlow.Instance;
            if (flow == null) return false;
            string menuScene = flow.MenuSceneName;
            if (string.IsNullOrWhiteSpace(menuScene)) return false;
            return gameObject.scene.IsValid() && gameObject.scene.name == menuScene;
        }

        private void EnsureServerReservedSlot0()
        {
            if (networkManager == null || !networkManager.IsServer) return;
            if (spawnPoints == null || spawnPoints.Count == 0) return;
            if (spawnPoints[0] == null) return;

            ulong serverId = NetworkManager.ServerClientId;
            if (spawnIndexByClientId.TryGetValue(serverId, out int serverIdx) && serverIdx == 0) return;

            ulong occupantClientId = ulong.MaxValue;
            foreach (var kvp in spawnIndexByClientId)
            {
                if (kvp.Key == serverId) continue;
                if (kvp.Value != 0) continue;
                occupantClientId = kvp.Key;
                break;
            }

            if (occupantClientId != ulong.MaxValue)
            {
                spawnIndexByClientId.Remove(occupantClientId);
                int reassigned = AllocateNextFreeIndex(1);
                if (reassigned >= 1)
                {
                    spawnIndexByClientId[occupantClientId] = reassigned;
                    NetworkObject occupantPlayer = networkManager.SpawnManager != null
                        ? networkManager.SpawnManager.GetPlayerNetworkObject(occupantClientId)
                        : null;
                    if (occupantPlayer != null)
                    {
                        TryPlacePlayer(occupantPlayer);
                    }
                }
            }

            spawnIndexByClientId[serverId] = 0;
        }

        private Transform GetSpawnForClient(ulong clientId)
        {
            if (spawnPoints == null || spawnPoints.Count == 0) return null;

            if (!spawnIndexByClientId.TryGetValue(clientId, out int idx))
            {
                if (clientId == NetworkManager.ServerClientId)
                {
                    idx = spawnPoints[0] != null ? 0 : AllocateNextFreeIndex(0);
                }
                else
                {
                    idx = AllocateNextFreeIndex(1);
                }
                if (idx >= 0)
                {
                    spawnIndexByClientId[clientId] = idx;
                }
            }

            if (idx >= 0 && idx < spawnPoints.Count)
            {
                Transform t = spawnPoints[idx];
                if (t != null) return t;
            }

            int fallback = clientId == NetworkManager.ServerClientId ? AllocateNextFreeIndex(0) : AllocateNextFreeIndex(1);
            if (fallback >= 0)
            {
                spawnIndexByClientId[clientId] = fallback;
                return spawnPoints[fallback];
            }

            return null;
        }

        private int AllocateNextFreeIndex(int startIndex)
        {
            if (spawnPoints == null || spawnPoints.Count == 0) return -1;
            startIndex = Mathf.Clamp(startIndex, 0, spawnPoints.Count - 1);

            var used = new HashSet<int>();
            foreach (var kvp in spawnIndexByClientId)
            {
                used.Add(kvp.Value);
            }

            for (int i = startIndex; i < spawnPoints.Count; i++)
            {
                if (used.Contains(i)) continue;
                if (spawnPoints[i] == null) continue;
                return i;
            }

            return -1;
        }
    }
}
