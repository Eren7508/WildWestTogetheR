using System;
using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public enum MarketGang
    {
        Alpha,
        Bravo,
        Charlie,
    }

    public enum MarketGangRelation
    {
        Enemy,
        Neutral,
        Ally,
    }

    public sealed class MarketReputationManager : MonoBehaviour
    {
        [Serializable]
        private sealed class GangReputation
        {
            public MarketGang gang;
            public int score = 55;
        }

        [Serializable]
        private sealed class GangRelation
        {
            public MarketGang a;
            public MarketGang b;
            public MarketGangRelation relation = MarketGangRelation.Neutral;
        }

        [SerializeField] private int defaultScore = 55;
        [SerializeField] private List<GangReputation> reputations = new();
        [SerializeField] private float relationShuffleSeconds = 60f;
        [SerializeField] private List<GangRelation> relations = new();

        private readonly Dictionary<MarketGang, GangReputation> repByGang = new();
        private readonly Dictionary<int, GangRelation> relationByKey = new();
        private float nextRelationShuffleTime;

        public static MarketReputationManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            RebuildIndex();
            nextRelationShuffleTime = Time.time + Mathf.Max(1f, relationShuffleSeconds);
        }

        private void OnValidate()
        {
            RebuildIndex();
        }

        private void Update()
        {
            if (relationShuffleSeconds <= 0f) return;
            if (Time.time < nextRelationShuffleTime) return;
            nextRelationShuffleTime = Time.time + relationShuffleSeconds;
            ShuffleRelations();
        }

        private void RebuildIndex()
        {
            repByGang.Clear();
            if (reputations == null) reputations = new List<GangReputation>();

            for (int i = reputations.Count - 1; i >= 0; i--)
            {
                GangReputation e = reputations[i];
                if (e == null)
                {
                    reputations.RemoveAt(i);
                    continue;
                }

                e.score = Mathf.Clamp(e.score, -100, 100);
                repByGang[e.gang] = e;
            }

            MarketGang[] gangs = (MarketGang[])Enum.GetValues(typeof(MarketGang));
            for (int i = 0; i < gangs.Length; i++)
            {
                MarketGang g = gangs[i];
                if (repByGang.ContainsKey(g)) continue;

                var entry = new GangReputation { gang = g, score = Mathf.Clamp(defaultScore, -100, 100) };
                reputations.Add(entry);
                repByGang[g] = entry;
            }

            RebuildRelations();
        }

        private void RebuildRelations()
        {
            relationByKey.Clear();
            if (relations == null) relations = new List<GangRelation>();

            for (int i = relations.Count - 1; i >= 0; i--)
            {
                GangRelation r = relations[i];
                if (r == null)
                {
                    relations.RemoveAt(i);
                    continue;
                }

                if (r.a == r.b)
                {
                    relations.RemoveAt(i);
                    continue;
                }

                int key = BuildPairKey(r.a, r.b, out MarketGang min, out MarketGang max);
                r.a = min;
                r.b = max;
                relationByKey[key] = r;
            }

            MarketGang[] gangs = (MarketGang[])Enum.GetValues(typeof(MarketGang));
            for (int i = 0; i < gangs.Length; i++)
            {
                for (int j = i + 1; j < gangs.Length; j++)
                {
                    MarketGang a = gangs[i];
                    MarketGang b = gangs[j];
                    int key = BuildPairKey(a, b, out _, out _);
                    if (relationByKey.ContainsKey(key)) continue;
                    var rel = new GangRelation { a = a, b = b, relation = MarketGangRelation.Neutral };
                    relations.Add(rel);
                    relationByKey[key] = rel;
                }
            }
        }

        private static int BuildPairKey(MarketGang a, MarketGang b, out MarketGang min, out MarketGang max)
        {
            if ((int)a <= (int)b)
            {
                min = a;
                max = b;
            }
            else
            {
                min = b;
                max = a;
            }

            return ((int)min << 16) | (int)max;
        }

        public int GetScore(MarketGang gang)
        {
            if (!repByGang.TryGetValue(gang, out GangReputation entry) || entry == null)
            {
                return Mathf.Clamp(defaultScore, -100, 100);
            }

            return Mathf.Clamp(entry.score, -100, 100);
        }

        public void AddScore(MarketGang gang, int delta)
        {
            if (!repByGang.TryGetValue(gang, out GangReputation entry) || entry == null)
            {
                RebuildIndex();
                repByGang.TryGetValue(gang, out entry);
            }

            if (entry == null) return;
            entry.score = Mathf.Clamp(entry.score + delta, -100, 100);
        }

        public void SetScore(MarketGang gang, int score)
        {
            if (!repByGang.TryGetValue(gang, out GangReputation entry) || entry == null)
            {
                RebuildIndex();
                repByGang.TryGetValue(gang, out entry);
            }

            if (entry != null)
            {
                entry.score = Mathf.Clamp(score, -100, 100);
            }
        }

        public MarketGangRelation GetRelation(MarketGang a, MarketGang b)
        {
            if (a == b) return MarketGangRelation.Neutral;

            int key = BuildPairKey(a, b, out _, out _);
            if (relationByKey.TryGetValue(key, out GangRelation rel) && rel != null)
            {
                return rel.relation;
            }

            RebuildRelations();
            if (relationByKey.TryGetValue(key, out rel) && rel != null)
            {
                return rel.relation;
            }

            return MarketGangRelation.Neutral;
        }

        public void ShuffleRelations()
        {
            RebuildRelations();

            for (int i = 0; i < relations.Count; i++)
            {
                GangRelation r = relations[i];
                if (r == null) continue;
                r.relation = (MarketGangRelation)UnityEngine.Random.Range(0, 3);
            }
        }

        public void ApplySaleInfluence(MarketGang buyerGang)
        {
            ApplySaleInfluence(buyerGang, soldCount: 1, notSoldCount: 0, giftedCount: 0, forfeitedCount: 0);
        }

        public int GetSaleInfluenceDelta(
            MarketGang otherGang,
            MarketGang buyerGang,
            int soldCount,
            int notSoldCount,
            int giftedCount,
            int forfeitedCount)
        {
            if (otherGang == buyerGang) return 0;
            if (soldCount < 0) soldCount = 0;
            if (notSoldCount < 0) notSoldCount = 0;
            if (giftedCount < 0) giftedCount = 0;
            if (forfeitedCount < 0) forfeitedCount = 0;

            MarketGangRelation rel = GetRelation(otherGang, buyerGang);
            if (rel == MarketGangRelation.Ally)
            {
                return (soldCount * 1) + (notSoldCount * -1) + (forfeitedCount * -2) + (giftedCount * 1);
            }

            if (rel == MarketGangRelation.Enemy)
            {
                return (soldCount * -1) + (forfeitedCount * 2) + (giftedCount * -3);
            }

            return 0;
        }

        public void ApplySaleInfluence(MarketGang buyerGang, int soldCount, int notSoldCount, int giftedCount, int forfeitedCount)
        {
            MarketGang[] gangs = (MarketGang[])Enum.GetValues(typeof(MarketGang));
            for (int i = 0; i < gangs.Length; i++)
            {
                MarketGang other = gangs[i];
                if (other == buyerGang) continue;
                int delta = GetSaleInfluenceDelta(other, buyerGang, soldCount, notSoldCount, giftedCount, forfeitedCount);
                if (delta == 0) continue;
                AddScore(other, delta);
            }
        }

        public float GetChanceMultiplier(MarketGang gang)
        {
            int score = GetScore(gang);

            if (score >= 90) return 1.4f;
            if (score >= 80) return 1.3f;
            if (score >= 70) return 1.2f;
            if (score >= 60) return 1.1f;
            if (score >= 50) return 1.0f;
            if (score >= 40) return 0.9f;
            if (score >= 30) return 0.8f;
            if (score >= 20) return 0.7f;
            if (score >= 10) return 0.6f;
            return 0.5f;
        }

        public float GetSpawnMultiplier(MarketGang gang)
        {
            int score = GetScore(gang);
            if (score >= 50) return 1f;
            if (score >= 40) return 0.9f;
            if (score >= 30) return 0.8f;
            if (score >= 20) return 0.7f;
            if (score >= 10) return 0.6f;
            return 0.5f;
        }
    }
}
