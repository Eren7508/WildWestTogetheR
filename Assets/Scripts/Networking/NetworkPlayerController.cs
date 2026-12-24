using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Netcode.Components;

namespace Market.Networking
{
    public sealed class NetworkPlayerController : NetworkBehaviour
    {
        private const float MenuLobbyScale = 400f;
        private const float MenuLobbyYaw = 90f;

        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float lookSensitivity = 0.15f;
        [SerializeField] private bool enableMouseLook = true;
        [SerializeField] private bool moveRelativeToView = true;
        [SerializeField] private Transform viewTransform;
        [SerializeField] private bool rotateToMoveDirection = true;
        [SerializeField] private float rotateToMoveDegreesPerSecond = 540f;
        [SerializeField] private bool forceYawInMenu = true;
        [SerializeField] private Transform characterPresetRoot;
        [SerializeField] private string characterPresetContainerName = "CharacterPreset";
        [SerializeField] private GameObject[] characterPresetPrefabs;
        [SerializeField] private Animator animator;
        [SerializeField] private string animatorSpeedFloatParam = "Speed";
        [SerializeField] private string animatorIsRunningBoolParam = "IsRunning";
        [SerializeField] private float runSpeedThreshold = 0.05f;

        public NetworkVariable<bool> Ready { get; } = new(false);
        public NetworkVariable<bool> GameStarted { get; } = new(false);
        public NetworkVariable<float> SpawnScale { get; } = new(1f);
        public NetworkVariable<int> CharacterPreset { get; } = new(0);
        public NetworkVariable<float> NetSpeed { get; } = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> NetRunning { get; } = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = value;
        }

        private Transform resolvedCharacterPresetContainer;
        private int lastAppliedCharacterPreset = int.MinValue;
        private bool animPosInitialized;
        private Vector3 lastAnimPos;
        private bool animatorResolved;
        private bool hasAnimatorSpeedParam;
        private bool hasAnimatorRunningParam;
        private int animatorSpeedHash;
        private int animatorRunningHash;

        public override void OnNetworkSpawn()
        {
            SpawnScale.OnValueChanged += OnSpawnScaleChanged;
            ApplySpawnScale(SpawnScale.Value);
            SceneManager.sceneLoaded += OnSceneLoaded;
            CharacterPreset.OnValueChanged += OnCharacterPresetChanged;
            ApplyCharacterPreset(CharacterPreset.Value);
            ResolveAnimatorIfNeeded(force: true);
            ResetAnimationTracking();

            // Set Rigidbody to kinematic on non-owners to prevent physics conflicts with NetworkTransform
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = !IsOwner;
            }

            if (IsServer && IsInMenuScene() && forceYawInMenu)
            {
                transform.rotation = Quaternion.Euler(0f, MenuLobbyYaw, 0f);
            }

            if (IsOwner && IsClient && !IsServer)
            {
                TryBindCameraToOwner();
            }

            if (IsOwner)
            {
                int selected = Market.MenuCharacterPreview.GetSelectedPresetIndex();
                SubmitCharacterPresetServerRpc(selected);
            }

            if (IsServer)
            {
                if (IsInMenuScene())
                {
                    SpawnScale.Value = MenuLobbyScale;
                }

                NetworkPlayerSpawnManager spawner = NetworkPlayerSpawnManager.FindForActiveScene();
                if (spawner != null)
                {
                    spawner.TryPlacePlayer(NetworkObject);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            SpawnScale.OnValueChanged -= OnSpawnScaleChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            CharacterPreset.OnValueChanged -= OnCharacterPresetChanged;
        }

        private void OnSpawnScaleChanged(float previous, float next)
        {
            ApplySpawnScale(next);
        }

        private void ApplySpawnScale(float value)
        {
            float s = Mathf.Max(0.0001f, value);
            transform.localScale = Vector3.one * s;
        }

        [ClientRpc]
        public void TeleportToSpawnClientRpc(Vector3 position, Quaternion rotation, float scale, ClientRpcParams rpcParams = default)
        {
            if (!IsOwner) return;

            float s = Mathf.Max(0.0001f, scale);
            ApplySpawnScale(s);
            Quaternion desiredRotation = (forceYawInMenu && IsInMenuScene()) ? Quaternion.Euler(0f, MenuLobbyYaw, 0f) : rotation;
            transform.SetPositionAndRotation(position, desiredRotation);
            ResetAnimationTracking();

            NetworkTransform nt = GetComponent<NetworkTransform>();
            if (nt != null)
            {
                nt.Teleport(position, desiredRotation, Vector3.one * s);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsServer)
            {
                if (IsInMenuScene())
                {
                    SpawnScale.Value = MenuLobbyScale;
                    return;
                }

                SpawnScale.Value = GetPrefabUniformScale();
            }
            ApplyCharacterPreset(CharacterPreset.Value);
            ResolveAnimatorIfNeeded(force: false);
            ResetAnimationTracking();

            // Enforce kinematic state on scene load
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = !IsOwner;
            }

            if (IsOwner && IsClient && !IsServer)
            {
                TryBindCameraToOwner();
            }

            if (IsOwner && IsClient && !IsServer && !IsInMenuScene())
            {
                RequestSpawnPlacementServerRpc();
            }
        }

        private void LateUpdate()
        {
            if (!IsServer) return;
            if (!IsSpawned) return;
            if (!IsInMenuScene()) return;
            if (Mathf.Abs(SpawnScale.Value - MenuLobbyScale) > 0.01f)
            {
                SpawnScale.Value = MenuLobbyScale;
            }

            if (forceYawInMenu)
            {
                transform.rotation = Quaternion.Euler(0f, MenuLobbyYaw, 0f);
            }
        }

        private float GetPrefabUniformScale()
        {
            Vector3 prefabScale = Vector3.one;
            if (NetworkManager != null && NetworkManager.NetworkConfig != null && NetworkManager.NetworkConfig.PlayerPrefab != null)
            {
                prefabScale = NetworkManager.NetworkConfig.PlayerPrefab.transform.localScale;
            }

            float s = Mathf.Max(Mathf.Abs(prefabScale.x), Mathf.Abs(prefabScale.y));
            s = Mathf.Max(s, Mathf.Abs(prefabScale.z));
            return Mathf.Max(0.0001f, s);
        }

        [ServerRpc(RequireOwnership = true)]
        private void RequestSpawnPlacementServerRpc(ServerRpcParams rpcParams = default)
        {
            if (NetworkManager == null || !NetworkManager.IsServer) return;

            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId) return;

            NetworkPlayerSpawnManager spawner = NetworkPlayerSpawnManager.FindGameSpawnManager();
            if (spawner == null) return;
            if (!spawner.TryGetSpawnForClient(sender, out Vector3 pos, out Quaternion rot)) return;

            float scale = GetPrefabUniformScale();
            SpawnScale.Value = scale;

            // Set the position and rotation on the Server, so the Server's copy of the player spawns correctly
            transform.SetPositionAndRotation(pos, rot);

            ClientRpcParams crp = new()
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { sender }
                }
            };
            TeleportToSpawnClientRpc(pos, rot, scale, crp);
        }

        private void Update()
        {
            ResolveAnimatorIfNeeded(force: false);

            if (!animPosInitialized)
            {
                lastAnimPos = transform.position;
                animPosInitialized = true;
            }

            if (IsOwner && !IsInMenuScene())
            {
                Vector2 moveInput = ReadMove();
                Vector3 move = GetMoveWorldDirection(moveInput);
                transform.position += move * (moveSpeed * Time.deltaTime);

                if (move.sqrMagnitude > 0.01f && Random.value < 0.04f)
                {
                    MarketSfxPlayer.PlayAtPoint(
                        transform.position,
                        "04_Tahta_Gicirti_Wood_Creak",
                        null,
                        volume: 0.3f,
                        minDistance: 1.5f,
                        maxDistance: 12f,
                        cooldownKey: "player_wood_creak",
                        cooldownSeconds: 4.5f);
                }

                float yawDelta = 0f;
                if (enableMouseLook)
                {
                    yawDelta = ReadYawDelta();
                    if (Mathf.Abs(yawDelta) > 0.0001f)
                    {
                        transform.rotation = Quaternion.Euler(0f, transform.rotation.eulerAngles.y + yawDelta, 0f);
                    }
                }

                if (rotateToMoveDirection && move.sqrMagnitude > 0.0001f && Mathf.Abs(yawDelta) <= 0.0001f)
                {
                    Quaternion target = Quaternion.LookRotation(move, Vector3.up);
                    float maxStep = Mathf.Max(0f, rotateToMoveDegreesPerSecond) * Time.deltaTime;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, target, maxStep);
                }
            }

            UpdateAnimatorFromMotion();
        }

        private void UpdateAnimatorFromMotion()
        {
            if (animator == null) return;

            float speed;
            bool running;

            if (IsOwner)
            {
                Vector3 current = transform.position;
                float dt = Mathf.Max(0.0001f, Time.deltaTime);
                speed = (current - lastAnimPos).magnitude / dt;
                lastAnimPos = current;

                running = speed > Mathf.Max(0f, runSpeedThreshold);

                if (IsSpawned)
                {
                    NetSpeed.Value = speed;
                    NetRunning.Value = running;
                }
            }
            else
            {
                speed = NetSpeed.Value;
                running = NetRunning.Value;
            }

            if (hasAnimatorSpeedParam)
            {
                animator.SetFloat(animatorSpeedHash, speed);
            }

            if (hasAnimatorRunningParam)
            {
                animator.SetBool(animatorRunningHash, running);
            }
        }

        private void ResetAnimationTracking()
        {
            animPosInitialized = false;
        }

        private bool IsInMenuScene()
        {
            MarketMenuFlow flow = MarketMenuFlow.Instance;
            if (flow == null) return false;
            string menuScene = flow.MenuSceneName;
            if (string.IsNullOrWhiteSpace(menuScene)) return false;
            return SceneManager.GetActiveScene().name == menuScene;
        }

        private void TryBindCameraToOwner()
        {
            if (IsInMenuScene()) return;
            var camFollow = FindAnyObjectByType<Market.MinimalCameraFollowClamp>();
            if (camFollow == null) return;
            camFollow.SetTarget(transform, disableAutoFind: true, resetOffsetCache: true);
        }

        private void OnCharacterPresetChanged(int previous, int next)
        {
            ApplyCharacterPreset(next);
        }

        public void SubmitLocalCharacterPreset(int presetIndex)
        {
            if (!IsSpawned) return;
            if (!IsOwner) return;
            if (!IsClient) return;
            SubmitCharacterPresetServerRpc(presetIndex);
        }

        [ServerRpc(RequireOwnership = true)]
        private void SubmitCharacterPresetServerRpc(int presetIndex, ServerRpcParams rpcParams = default)
        {
            if (!IsServer) return;
            CharacterPreset.Value = NormalizePresetIndex(presetIndex);
        }

        private int NormalizePresetIndex(int presetIndex)
        {
            if (characterPresetPrefabs == null || characterPresetPrefabs.Length == 0) return 0;
            return Mathf.Clamp(presetIndex, 0, characterPresetPrefabs.Length - 1);
        }

        private void ApplyCharacterPreset(int presetIndex)
        {
            if (characterPresetPrefabs == null || characterPresetPrefabs.Length == 0) return;

            int idx = NormalizePresetIndex(presetIndex);
            if (idx == lastAppliedCharacterPreset && resolvedCharacterPresetContainer != null && resolvedCharacterPresetContainer.childCount > 0)
            {
                return;
            }

            GameObject prefab = characterPresetPrefabs[idx];
            if (prefab == null) return;

            Transform root = characterPresetRoot != null ? characterPresetRoot : transform;
            Transform container = ResolveOrCreateContainer(root);
            if (container == null) return;

            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Transform child = container.GetChild(i);
                if (child != null) Destroy(child.gameObject);
            }

            GameObject inst = Instantiate(prefab, container, worldPositionStays: false);
            DisableNetworking(inst);

            resolvedCharacterPresetContainer = container;
            lastAppliedCharacterPreset = idx;
            ResolveAnimatorIfNeeded(force: true);
            ResetAnimationTracking();
        }

        private void ResolveAnimatorIfNeeded(bool force)
        {
            if (!force && animatorResolved && animator != null) return;

            Animator resolved = animator;

            if (resolved == null)
            {
                Transform root = characterPresetRoot != null ? characterPresetRoot : transform;
                Transform container = resolvedCharacterPresetContainer != null ? resolvedCharacterPresetContainer : root.Find(characterPresetContainerName);
                if (container != null)
                {
                    resolved = container.GetComponentInChildren<Animator>(true);
                }
            }

            if (resolved == null)
            {
                resolved = GetComponentInChildren<Animator>(true);
            }

            animator = resolved;
            animatorResolved = true;

            if (animator != null)
            {
                animator.applyRootMotion = false;
            }

            hasAnimatorSpeedParam = false;
            hasAnimatorRunningParam = false;
            animatorSpeedHash = Animator.StringToHash(string.IsNullOrWhiteSpace(animatorSpeedFloatParam) ? "Speed" : animatorSpeedFloatParam);
            animatorRunningHash = Animator.StringToHash(string.IsNullOrWhiteSpace(animatorIsRunningBoolParam) ? "IsRunning" : animatorIsRunningBoolParam);

            if (animator == null) return;

            AnimatorControllerParameter[] ps = animator.parameters;
            if (ps == null) return;

            for (int i = 0; i < ps.Length; i++)
            {
                AnimatorControllerParameter p = ps[i];
                if (p == null) continue;
                if (p.nameHash == animatorSpeedHash && p.type == AnimatorControllerParameterType.Float) hasAnimatorSpeedParam = true;
                if (p.nameHash == animatorRunningHash && p.type == AnimatorControllerParameterType.Bool) hasAnimatorRunningParam = true;
            }
        }

        private Transform ResolveOrCreateContainer(Transform root)
        {
            if (root == null) return null;

            string nameToUse = string.IsNullOrWhiteSpace(characterPresetContainerName) ? "CharacterPreset" : characterPresetContainerName;
            Transform existing = root.Find(nameToUse);
            if (existing != null) return existing;

            GameObject go = new(nameToUse);
            Transform t = go.transform;
            t.SetParent(root, worldPositionStays: false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            return t;
        }

        private static void DisableNetworking(GameObject root)
        {
            if (root == null) return;

            NetworkObject no = root.GetComponent<NetworkObject>();
            if (no != null) no.enabled = false;

            NetworkBehaviour[] nbs = root.GetComponentsInChildren<NetworkBehaviour>(true);
            if (nbs == null) return;
            for (int i = 0; i < nbs.Length; i++)
            {
                if (nbs[i] != null) nbs[i].enabled = false;
            }
        }

        [ServerRpc(RequireOwnership = true)]
        public void SetReadyServerRpc(bool value, ServerRpcParams rpcParams = default)
        {
            Ready.Value = value;
        }

        [ServerRpc(RequireOwnership = true)]
        public void RequestStartGameServerRpc(ServerRpcParams rpcParams = default)
        {
            if (NetworkManager == null || !NetworkManager.IsServer) return;

            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != NetworkManager.ServerClientId) return;

            var players = FindObjectsByType<NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!p.IsSpawned) continue;
                if (p.OwnerClientId == NetworkManager.ServerClientId) continue;
                if (!p.Ready.Value) return;
            }

            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!p.IsSpawned) continue;
                p.GameStarted.Value = true;
            }
        }

        [ServerRpc(RequireOwnership = true)]
        public void RequestKickFirstClientServerRpc(ServerRpcParams rpcParams = default)
        {
            if (NetworkManager == null || !NetworkManager.IsServer) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != NetworkManager.ServerClientId) return;

            var ids = NetworkManager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                ulong id = ids[i];
                if (id == NetworkManager.ServerClientId) continue;
                NetworkManager.DisconnectClient(id);
                return;
            }
        }

        private Vector3 GetMoveWorldDirection(Vector2 moveInput)
        {
            Vector3 move = new(moveInput.x, 0f, moveInput.y);
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (move == Vector3.zero) return Vector3.zero;

            if (!moveRelativeToView)
            {
                return transform.TransformDirection(move);
            }

            Transform view = viewTransform != null ? viewTransform : (Camera.main != null ? Camera.main.transform : null);
            if (view == null)
            {
                return transform.TransformDirection(move);
            }

            Vector3 forward = view.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

            Vector3 right = view.right;
            right.y = 0f;
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            Vector3 world = (right * move.x) + (forward * move.z);
            if (world.sqrMagnitude > 1f) world.Normalize();
            return world;
        }

        private static Vector2 ReadMove()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;

            if (kb.aKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed) x += 1f;
            if (kb.sKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed) y += 1f;

            return new Vector2(x, y);
        }

        private float ReadYawDelta()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return 0f;
            return mouse.delta.ReadValue().x * lookSensitivity;
        }

        public static NetworkPlayerController LocalOwnerInstance
        {
            get
            {
                var controllers = FindObjectsByType<NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var c in controllers)
                {
                    if (c != null && c.IsOwner) return c;
                }
                return null;
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestInvasionServerRpc(int leaderGangIndex, ulong offenderNetworkObjectId)
        {
            TriggerInvasionClientRpc(leaderGangIndex, offenderNetworkObjectId);
        }

        [ClientRpc]
        private void TriggerInvasionClientRpc(int leaderGangIndex, ulong offenderNetworkObjectId)
        {
            var manager = MarketGangInvasionManager.Instance;
            if (manager == null) manager = FindAnyObjectByType<MarketGangInvasionManager>();
            if (manager != null)
            {
                manager.StartInvasionFromNetwork(leaderGangIndex, offenderNetworkObjectId);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestBystanderChoiceServerRpc(bool accept)
        {
            BystanderChoiceClientRpc(accept);
        }

        [ClientRpc]
        private void BystanderChoiceClientRpc(bool accept)
        {
            var manager = MarketGangInvasionManager.Instance;
            if (manager == null) manager = FindAnyObjectByType<MarketGangInvasionManager>();
            if (manager != null)
            {
                manager.ExecuteBystanderChoiceFromNetwork(accept);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestCheckoutServerRpc()
        {
            CheckoutClientRpc();
        }

        [ClientRpc]
        private void CheckoutClientRpc()
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteCheckoutFromNetwork();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestSpawnCustomerServerRpc(int seed, int forcedStartId, bool isRobber, int gangIndex)
        {
            SpawnCustomerClientRpc(seed, forcedStartId, isRobber, gangIndex);
        }

        [ClientRpc]
        private void SpawnCustomerClientRpc(int seed, int forcedStartId, bool isRobber, int gangIndex)
        {
            if (!IsServer)
            {
                var spawner = FindAnyObjectByType<MarketCustomerSpawner>();
                if (spawner != null)
                {
                    spawner.SpawnOneWithSeed(seed, forcedStartId, isRobber, gangIndex);
                }
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestGiftItemServerRpc(int itemIndex)
        {
            GiftItemClientRpc(itemIndex);
        }

        [ClientRpc]
        private void GiftItemClientRpc(int itemIndex)
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteGiftFromNetwork(itemIndex);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestForfeitItemServerRpc(int itemIndex)
        {
            ForfeitItemClientRpc(itemIndex);
        }

        [ClientRpc]
        private void ForfeitItemClientRpc(int itemIndex)
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteForfeitFromNetwork(itemIndex);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestResolveDialogueServerRpc(bool success, bool isThreaten)
        {
            ResolveDialogueClientRpc(success, isThreaten);
        }

        [ClientRpc]
        private void ResolveDialogueClientRpc(bool success, bool isThreaten)
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteResolveDialogueFromNetwork(success, isThreaten);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestResolveRobberySubmitServerRpc()
        {
            ResolveRobberySubmitClientRpc();
        }

        [ClientRpc]
        private void ResolveRobberySubmitClientRpc()
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteRobberySubmitFromNetwork();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestResolveRobberyExecuteServerRpc()
        {
            ResolveRobberyExecuteClientRpc();
        }

        [ClientRpc]
        private void ResolveRobberyExecuteClientRpc()
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteRobberyExecuteFromNetwork();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestResolveRobberySpareServerRpc()
        {
            ResolveRobberySpareClientRpc();
        }

        [ClientRpc]
        private void ResolveRobberySpareClientRpc()
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteRobberySpareFromNetwork();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestResolveRobberySkillCheckServerRpc(bool success)
        {
            ResolveRobberySkillCheckClientRpc(success);
        }

        [ClientRpc]
        private void ResolveRobberySkillCheckClientRpc(bool success)
        {
            var paymentUI = FindAnyObjectByType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ExecuteRobberySkillCheckFromNetwork(success);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        public void RequestSelectCustomerChoiceServerRpc(int customerIndex, int choiceIndex)
        {
            SelectCustomerChoiceClientRpc(customerIndex, choiceIndex);
        }

        [ClientRpc]
        private void SelectCustomerChoiceClientRpc(int customerIndex, int choiceIndex)
        {
            var spawner = FindAnyObjectByType<MarketCustomerSpawner>();
            if (spawner != null)
            {
                var customer = spawner.GetCustomerByIndex(customerIndex);
                if (customer != null)
                {
                    var interaction = customer.GetComponent<MarketCustomerInteraction>();
                    if (interaction != null)
                    {
                        interaction.ExecuteSelectChoiceFromNetwork(choiceIndex);
                    }
                }
            }
        }
    }
}
