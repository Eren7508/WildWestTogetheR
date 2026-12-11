using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace Market
{
    public sealed class MarketMainMenuController : MonoBehaviour
    {
        [Header("Scenes")]
        [SerializeField] private string gameSceneName = "SampleScene";

        [Header("Panels")]
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private GameObject modeSelectPanel;
        [SerializeField] private GameObject lobbySelectPanel;
        [SerializeField] private GameObject lobbyCreatePanel;
        [SerializeField] private GameObject lobbyJoinPanel;

        [Header("Lobby Create")]
        [SerializeField] private TMP_InputField createLobbyName;
        [SerializeField] private TMP_InputField createPassword;
        [SerializeField] private TMP_InputField createPlayerLimit;

        [Header("Lobby Join")]
        [SerializeField] private TMP_InputField joinLobbyName;
        [SerializeField] private TMP_InputField joinPassword;

        private void Awake()
        {
            ShowRoot();
        }

        public void ShowRoot()
        {
            SetActivePanel(rootPanel);
        }

        public void ShowModeSelect()
        {
            SetActivePanel(modeSelectPanel);
        }

        public void ShowLobbySelect()
        {
            SetActivePanel(lobbySelectPanel);
        }

        public void ShowLobbyCreate()
        {
            SetActivePanel(lobbyCreatePanel);
        }

        public void ShowLobbyJoin()
        {
            SetActivePanel(lobbyJoinPanel);
        }

        public void StartSolo()
        {
            MarketStartupContext.HasValue = true;
            MarketStartupContext.Mode = MarketStartupMode.Solo;
            MarketStartupContext.ShowNetworkUI = false;
            MarketStartupContext.IsLobbyFlow = false;
            MarketStartupContext.LobbyName = null;
            MarketStartupContext.LobbyPassword = null;
            MarketStartupContext.LobbyPlayerLimit = 0;
            LoadGameScene();
        }

        public void StartLan()
        {
            MarketStartupContext.HasValue = true;
            MarketStartupContext.Mode = MarketStartupMode.Lan;
            MarketStartupContext.ShowNetworkUI = true;
            MarketStartupContext.IsLobbyFlow = false;
            MarketStartupContext.LobbyName = null;
            MarketStartupContext.LobbyPassword = null;
            MarketStartupContext.LobbyPlayerLimit = 0;
            LoadGameScene();
        }

        public void CreateLobbySubmit()
        {
            string name = createLobbyName != null ? createLobbyName.text : string.Empty;
            string password = createPassword != null ? createPassword.text : string.Empty;

            int limit = 0;
            if (createPlayerLimit != null)
            {
                int.TryParse(createPlayerLimit.text, out limit);
            }

            MarketStartupContext.HasValue = true;
            MarketStartupContext.Mode = MarketStartupMode.Lobby;
            MarketStartupContext.ShowNetworkUI = true;
            MarketStartupContext.IsLobbyFlow = true;
            MarketStartupContext.LobbyName = name;
            MarketStartupContext.LobbyPassword = password;
            MarketStartupContext.LobbyPlayerLimit = Mathf.Clamp(limit, 1, 32);
            LoadGameScene();
        }

        public void JoinLobbySubmit()
        {
            string name = joinLobbyName != null ? joinLobbyName.text : string.Empty;
            string password = joinPassword != null ? joinPassword.text : string.Empty;

            MarketStartupContext.HasValue = true;
            MarketStartupContext.Mode = MarketStartupMode.Lobby;
            MarketStartupContext.ShowNetworkUI = true;
            MarketStartupContext.IsLobbyFlow = true;
            MarketStartupContext.LobbyName = name;
            MarketStartupContext.LobbyPassword = password;
            MarketStartupContext.LobbyPlayerLimit = 0;
            LoadGameScene();
        }

        public void QuitGame()
        {
            Application.Quit();
        }

        private void LoadGameScene()
        {
            if (string.IsNullOrWhiteSpace(gameSceneName)) return;
            SceneManager.LoadScene(gameSceneName);
        }

        private void SetActivePanel(GameObject active)
        {
            if (rootPanel != null) rootPanel.SetActive(active == rootPanel);
            if (modeSelectPanel != null) modeSelectPanel.SetActive(active == modeSelectPanel);
            if (lobbySelectPanel != null) lobbySelectPanel.SetActive(active == lobbySelectPanel);
            if (lobbyCreatePanel != null) lobbyCreatePanel.SetActive(active == lobbyCreatePanel);
            if (lobbyJoinPanel != null) lobbyJoinPanel.SetActive(active == lobbyJoinPanel);
        }
    }
}
