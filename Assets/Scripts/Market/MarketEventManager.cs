using UnityEngine;
using System.Collections.Generic;

namespace Market
{
    public sealed class MarketEventManager : MonoBehaviour
    {
        public static MarketEventManager Instance { get; private set; }

        [SerializeField] private float eventIntervalSeconds = 60f;
        [SerializeField, Range(0f, 1f)] private float robberyChance = 0.30f;

        private float nextEventCheckTime;
        private bool pendingRobber;
        private MarketGang pendingGang;

        public bool IsRobberPending => pendingRobber;
        public MarketGang PendingRobberGang => pendingGang;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            nextEventCheckTime = Time.time + eventIntervalSeconds;
        }

        private void Update()
        {
            if (Time.time < nextEventCheckTime) return;
            nextEventCheckTime = Time.time + eventIntervalSeconds;

            if (pendingRobber) return; // Already have a pending robber

            // Find all gangs with relation score < 50
            MarketReputationManager rep = MarketReputationManager.Instance;
            if (rep == null) rep = FindObjectOfType<MarketReputationManager>();
            if (rep == null) return;

            List<MarketGang> badRelationGangs = new List<MarketGang>();
            MarketGang[] gangs = (MarketGang[])System.Enum.GetValues(typeof(MarketGang));
            for (int i = 0; i < gangs.Length; i++)
            {
                if (rep.GetScore(gangs[i]) < 50)
                {
                    badRelationGangs.Add(gangs[i]);
                }
            }

            if (badRelationGangs.Count == 0) return;

            // Roll 30% chance
            if (Random.value <= robberyChance)
            {
                // Choose a random gang from the bad relation list
                pendingGang = badRelationGangs[Random.Range(0, badRelationGangs.Count)];
                pendingRobber = true;
                Debug.Log($"[MarketEventManager] Robbery event triggered! Next customer from {pendingGang} will be a robber.");
            }
        }

        public void ConsumePendingRobber()
        {
            pendingRobber = false;
        }

        public void ForceTriggerRobbery(MarketGang gang)
        {
            pendingGang = gang;
            pendingRobber = true;
            Debug.Log($"[MarketEventManager] God Mode: Robbery event forced! Next customer from {pendingGang} will be a robber.");
        }
    }
}
