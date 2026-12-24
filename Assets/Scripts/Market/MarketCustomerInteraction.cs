using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Market
{
    public class MarketCustomerInteraction : MonoBehaviour
    {
        public static MarketCustomerInteraction ActiveInteraction = null;

        [Header("Dialogue Config")]
        [SerializeField] private float interactDistance = 2.5f;
        [SerializeField] private Vector3 bubbleOffset = new Vector3(0f, 2.8f, 0f);

        private MarketCustomerAgent customerAgent;
        private Market.Networking.NetworkPlayerController localPlayer;
        private Market.Networking.NetworkPlayerController cachedPlayer;

        private Canvas customerCanvas;
        private TextMeshProUGUI customerText;
        private Canvas playerCanvas;
        private TextMeshProUGUI playerText;

        public bool IsTalking { get; private set; } = false;
        private bool wasAgentStopped = false;
        private float partingTimer = 0f;
        private bool inPartingState = false;
        private float interactCooldownTimer = 0f;

        private void Awake()
        {
            customerAgent = GetComponent<MarketCustomerAgent>();
        }

        private void Start()
        {
            // Programmatically create the customer's dialogue canvas as a root object
            customerCanvas = CreateFloatingCanvas(null, transform.position + bubbleOffset, "CustomerBubble", out customerText);
        }

        private Market.Networking.NetworkPlayerController GetLocalPlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var players = FindObjectsByType<Market.Networking.NetworkPlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in players)
            {
                if (p.IsOwner)
                {
                    cachedPlayer = p;
                    return p;
                }
            }
            return null;
        }

        private void StartDialogue()
        {
            if (ActiveInteraction != null) return;
            ActiveInteraction = this;
            IsTalking = true;
            inPartingState = false;

            // Pause customer
            if (customerAgent != null)
            {
                var navMeshAgent = customerAgent.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh)
                {
                    wasAgentStopped = navMeshAgent.isStopped;
                    navMeshAgent.isStopped = true;
                }
            }

            if (localPlayer == null) localPlayer = GetLocalPlayer();
            // Create player canvas dynamically as root GameObject
            if (localPlayer != null)
            {
                playerCanvas = CreateFloatingCanvas(null, localPlayer.transform.position + bubbleOffset, "PlayerBubble", out playerText);
            }

            // Get current gang score
            int score = 50;
            if (MarketReputationManager.Instance != null && customerAgent != null)
            {
                score = MarketReputationManager.Instance.GetScore(customerAgent.Gang);
            }

            // Set greeting based on score
            string greeting = GetGreetingText(score);
            customerText.text = greeting;
            customerCanvas.gameObject.SetActive(true);

            MarketSfxPlayer.PlayAtPoint(
                transform.position,
                "02_Konusma_Talking",
                "dialogue_mumble_",
                volume: 0.75f,
                minDistance: 2f,
                maxDistance: 16f,
                cooldownKey: $"dialogue_start_{GetInstanceID()}",
                cooldownSeconds: 0.35f);

            // Show options above player's head
            if (playerText != null)
            {
                playerText.text = "[1] Polite Response (+1 Relation)\n" +
                                  "[2] Rude Response (-3 Relation)\n" +
                                  "[3] Ban Customer (-5 Relation)";
                playerCanvas.gameObject.SetActive(true);
            }
            
            UpdatePositions();
        }

        private string GetGreetingText(int score)
        {
            if (score >= 50)
            {
                return "Howdy, partner! Always good to see a friend in these parts.";
            }
            else if (score >= 30)
            {
                return "Need something, shopkeeper? Keep it quick.";
            }
            else if (score >= 0)
            {
                return "Watch your step, shopkeeper. We're keeping an eye on you.";
            }
            else
            {
                return "Let's see where you'll breathe from when I close all the holes on your face, you dog!";
            }
        }

        private void GetPartingTexts(int score, int choiceIndex, out string playerLine, out string customerLine)
        {
            playerLine = "";
            customerLine = "";

            if (score >= 50)
            {
                if (choiceIndex == 1)
                {
                    playerLine = "Good to see you too! Let me know if you need anything.";
                    customerLine = "Appreciate it, friend!";
                }
                else if (choiceIndex == 2)
                {
                    playerLine = "Just buy your stuff and get out.";
                    customerLine = "Thought you were a friend. Guess I was wrong.";
                }
                else // 3 - Ban
                {
                    playerLine = "You're not welcome here anymore. Out!";
                    customerLine = "Fine, I'm leaving! You lost a good customer.";
                }
            }
            else if (score >= 30)
            {
                if (choiceIndex == 1)
                {
                    playerLine = "Take your time, let me know if you need help.";
                    customerLine = "Yeah, thanks.";
                }
                else if (choiceIndex == 2)
                {
                    playerLine = "Hurry up then, don't waste my time.";
                    customerLine = "No need to be hostile, cowboy.";
                }
                else // 3 - Ban
                {
                    playerLine = "Get out of my store, you're banned.";
                    customerLine = "Hmph. I'll take my money elsewhere.";
                }
            }
            else if (score >= 0)
            {
                if (choiceIndex == 1)
                {
                    playerLine = "We want no trouble here. Enjoy your shopping.";
                    customerLine = "Keep it that way.";
                }
                else if (choiceIndex == 2)
                {
                    playerLine = "Keep looking and you'll find trouble.";
                    customerLine = "You talk big for a shopkeeper.";
                }
                else // 3 - Ban
                {
                    playerLine = "Your kind isn't allowed here. Get out!";
                    customerLine = "You'll regret this insult.";
                }
            }
            else // score < 0
            {
                if (choiceIndex == 1)
                {
                    playerLine = "Please, just take what you need and leave peacefully.";
                    customerLine = "Smart move. Keep your mouth shut.";
                }
                else if (choiceIndex == 2)
                {
                    playerLine = "Try it and see how fast my revolver draws.";
                    customerLine = "You've just signed your death warrant.";
                }
                else // 3 - Ban
                {
                    playerLine = "Banned! Get out of my sight before I make you!";
                    customerLine = "This isn't over. My gang will tear this place down!";
                }
            }
        }

        private void SelectChoice(int choiceIndex)
        {
            if (inPartingState) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var spawner = FindAnyObjectByType<MarketCustomerSpawner>();
                if (spawner != null)
                {
                    int customerIdx = spawner.GetCustomerIndex(customerAgent);
                    var local = GetLocalPlayer();
                    if (local != null)
                    {
                        local.RequestSelectCustomerChoiceServerRpc(customerIdx, choiceIndex);
                    }
                }
            }
            else
            {
                ExecuteSelectChoiceFromNetwork(choiceIndex);
            }
        }

        public void ExecuteSelectChoiceFromNetwork(int choiceIndex)
        {
            if (inPartingState) return;

            int score = 50;
            if (MarketReputationManager.Instance != null && customerAgent != null)
            {
                score = MarketReputationManager.Instance.GetScore(customerAgent.Gang);
            }

            GetPartingTexts(score, choiceIndex, out string playerLine, out string customerLine);

            if (!IsTalking)
            {
                StartDialogue();
            }

            if (playerText != null) playerText.text = playerLine;
            if (customerText != null) customerText.text = customerLine;

            if (choiceIndex == 1)
            {
                MarketSfxPlayer.PlayAtPoint(
                    transform.position,
                    "02_Konusma_Talking",
                    "dialogue_mumble_",
                    volume: 0.75f,
                    minDistance: 2f,
                    maxDistance: 16f,
                    cooldownKey: $"dialogue_reply_{GetInstanceID()}",
                    cooldownSeconds: 0.35f);
            }
            else if (choiceIndex == 2 || choiceIndex == 3)
            {
                MarketSfxPlayer.PlayAtPoint(
                    transform.position,
                    "12_Ofkeli_Homurtu_Angry_Grunt",
                    null,
                    volume: 0.8f,
                    minDistance: 2f,
                    maxDistance: 18f,
                    cooldownKey: $"dialogue_angry_{GetInstanceID()}",
                    cooldownSeconds: 0.4f);
            }

            // Apply reputation changes
            if (MarketReputationManager.Instance != null && customerAgent != null)
            {
                int delta = 0;
                if (choiceIndex == 1) delta = 1;
                else if (choiceIndex == 2) delta = -3;
                else if (choiceIndex == 3) delta = -5;

                MarketReputationManager.Instance.AddScore(customerAgent.Gang, delta);
            }

            // If Choice 3 (Ban), trigger immediate exit
            if (choiceIndex == 3 && customerAgent != null)
            {
                customerAgent.isBanned = true;
                customerAgent.BeginExit();
            }

            inPartingState = true;
            partingTimer = 2f; // Show parting texts for 2 seconds
        }

        private void EndDialogue()
        {
            IsTalking = false;
            inPartingState = false;
            ActiveInteraction = null;
            interactCooldownTimer = 5f; // 5 seconds cooldown for this customer

            if (customerCanvas != null)
            {
                customerCanvas.gameObject.SetActive(false);
            }

            if (playerCanvas != null)
            {
                Destroy(playerCanvas.gameObject);
                playerCanvas = null;
            }

            // Restore customer agent stopped state if not exiting
            if (customerAgent != null && !customerAgent.IsExiting)
            {
                var navMeshAgent = customerAgent.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh)
                {
                    navMeshAgent.isStopped = wasAgentStopped;
                }
            }
        }

        private Canvas CreateFloatingCanvas(Transform parent, Vector3 position, string name, out TextMeshProUGUI textComp)
        {
            GameObject canvasGO = new GameObject(name);
            if (parent != null)
            {
                canvasGO.transform.SetParent(parent, false);
                canvasGO.transform.localPosition = position;
            }
            else
            {
                canvasGO.transform.position = position;
            }

            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 999;
            canvas.worldCamera = Camera.main;

            RectTransform rect = canvasGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400f, 160f);
            rect.localScale = new Vector3(0.007f, 0.007f, 0.007f);

            // Add BillboardEffect
            canvasGO.AddComponent<BillboardEffect>();

            // Background Panel
            GameObject bgGO = new GameObject("Background");
            bgGO.transform.SetParent(canvasGO.transform, false);

            RectTransform bgRect = bgGO.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            Image bgImage = bgGO.AddComponent<Image>();
            bgImage.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);

            // Text
            GameObject textGO = new GameObject("Text");
            textGO.transform.SetParent(bgGO.transform, false);

            RectTransform textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = new Vector2(-20f, -20f); // padding

            textComp = textGO.AddComponent<TextMeshProUGUI>();
            textComp.fontSize = 18f;
            textComp.alignment = TextAlignmentOptions.Center;
            textComp.color = Color.white;
            textComp.enableWordWrapping = true;
            textComp.overflowMode = TextOverflowModes.Ellipsis;

            canvasGO.SetActive(false);
            return canvas;
        }

        private bool GetKeyT()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                return kb.tKey.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.T);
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

        private bool GetKey3()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
            }
            return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
        }

        private void UpdatePositions()
        {
            if (customerCanvas != null && customerCanvas.gameObject.activeSelf)
            {
                customerCanvas.transform.position = transform.position + bubbleOffset;
            }
            if (playerCanvas != null && playerCanvas.gameObject.activeSelf && localPlayer != null)
            {
                playerCanvas.transform.position = localPlayer.transform.position + bubbleOffset;
            }
        }

        private void Update()
        {
            UpdatePositions();

            if (customerAgent != null && (customerAgent.IsRobberActive || customerAgent.IsExternalOverride))
            {
                if (customerCanvas != null && customerCanvas.gameObject.activeSelf)
                {
                    customerCanvas.gameObject.SetActive(false);
                }
                return;
            }

            if (interactCooldownTimer > 0f)
            {
                interactCooldownTimer -= Time.deltaTime;
            }

            localPlayer = GetLocalPlayer();
            if (localPlayer == null) return;

            if (IsTalking)
            {
                if (inPartingState)
                {
                    partingTimer -= Time.deltaTime;
                    if (partingTimer <= 0f)
                    {
                        EndDialogue();
                    }
                }
                else
                {
                    if (GetKey1())
                    {
                        SelectChoice(1);
                    }
                    else if (GetKey2())
                    {
                        SelectChoice(2);
                    }
                    else if (GetKey3())
                    {
                        SelectChoice(3);
                    }
                }
                return;
            }

            float dist = Vector3.Distance(transform.position, localPlayer.transform.position);
            bool isClose = dist <= interactDistance;

            if (isClose && ActiveInteraction == null && interactCooldownTimer <= 0f)
            {
                if (!customerCanvas.gameObject.activeSelf)
                {
                    customerText.text = "Press [T] to Talk";
                    customerCanvas.gameObject.SetActive(true);
                }

                if (GetKeyT())
                {
                    StartDialogue();
                }
            }
            else
            {
                if (customerCanvas != null && customerCanvas.gameObject.activeSelf)
                {
                    customerCanvas.gameObject.SetActive(false);
                }
            }
        }

        private void LateUpdate()
        {
            UpdatePositions();
        }

        private void OnDisable()
        {
            if (ActiveInteraction == this)
            {
                EndDialogue();
            }

            if (customerCanvas != null)
            {
                Destroy(customerCanvas.gameObject);
            }
            if (playerCanvas != null)
            {
                Destroy(playerCanvas.gameObject);
            }
        }

        private void OnDestroy()
        {
            if (customerCanvas != null)
            {
                Destroy(customerCanvas.gameObject);
            }
            if (playerCanvas != null)
            {
                Destroy(playerCanvas.gameObject);
            }
        }
    }

    public class BillboardEffect : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (Camera.main != null)
            {
                Vector3 targetPosition = new Vector3(Camera.main.transform.position.x, 
                                                      transform.position.y, 
                                                      Camera.main.transform.position.z);
                transform.LookAt(targetPosition);
                transform.Rotate(0, 180, 0); // Flip 180 degrees so text reads left-to-right
            }
        }
    }
}
