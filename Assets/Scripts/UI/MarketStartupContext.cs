namespace Market
{
    public enum MarketStartupMode
    {
        None,
        Solo,
        Lan,
        Lobby,
    }

    public static class MarketStartupContext
    {
        public static bool HasValue { get; set; }
        public static MarketStartupMode Mode { get; set; }
        public static bool ShowNetworkUI { get; set; }
        public static string LobbyName { get; set; }
        public static string LobbyPassword { get; set; }
        public static int LobbyPlayerLimit { get; set; }
        public static bool IsLobbyFlow { get; set; }

        public static void Clear()
        {
            HasValue = false;
            Mode = MarketStartupMode.None;
            ShowNetworkUI = false;
            LobbyName = null;
            LobbyPassword = null;
            LobbyPlayerLimit = 0;
            IsLobbyFlow = false;
        }
    }
}
