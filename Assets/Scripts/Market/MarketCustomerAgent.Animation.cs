using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketCustomerAgent
    {
        private void PlayRandomAnimation(List<string> statesList)
        {
            if (animator == null || statesList == null || statesList.Count == 0) return;

            List<string> validStates = new List<string>();
            for (int i = 0; i < statesList.Count; i++)
            {
                string stateName = statesList[i];
                if (!string.IsNullOrWhiteSpace(stateName))
                {
                    if (animator.HasState(0, Animator.StringToHash(stateName)))
                    {
                        validStates.Add(stateName);
                    }
                }
            }

            string selectedState = null;
            if (validStates.Count > 0)
            {
                selectedState = validStates[Random.Range(0, validStates.Count)];
            }
            else
            {
                List<string> nonNullStates = new List<string>();
                for (int i = 0; i < statesList.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(statesList[i]))
                    {
                        nonNullStates.Add(statesList[i]);
                    }
                }
                if (nonNullStates.Count > 0)
                {
                    selectedState = nonNullStates[Random.Range(0, nonNullStates.Count)];
                }
            }

            if (!string.IsNullOrWhiteSpace(selectedState))
            {
                animator.CrossFade(selectedState, animationCrossFadeTime);
            }
        }

        public void PlayHittingAnimation()
        {
            string selectedState = "Head|Hit";
            bool hasHeadHit = animator != null && animator.HasState(0, Animator.StringToHash("Head|Hit"));
            
            if (!hasHeadHit)
            {
                List<string> validStates = new List<string>();
                for (int i = 0; i < hittingAnimationStates.Count; i++)
                {
                    string stateName = hittingAnimationStates[i];
                    if (!string.IsNullOrWhiteSpace(stateName))
                    {
                        if (animator.HasState(0, Animator.StringToHash(stateName)))
                        {
                            validStates.Add(stateName);
                        }
                    }
                }
                if (validStates.Count > 0)
                {
                    selectedState = validStates[Random.Range(0, validStates.Count)];
                }
            }

            if (animator != null && animator.HasState(0, Animator.StringToHash(selectedState)))
            {
                animator.CrossFade(selectedState, animationCrossFadeTime);
                isPingPongingAnimation = true;
                activePingPongStateName = selectedState;
                pingPongSpeed = 1f;
                animator.speed = 1f;
                pingPongTime = 0f;
            }

            MarketSfxPlayer.PlayAtPoint(
                transform.position,
                "06_Sopa_Vurma_Stick_Hit",
                null,
                volume: 1.0f,
                minDistance: 8f,
                maxDistance: 35f,
                cooldownKey: $"stick_hit_{GetInstanceID()}",
                cooldownSeconds: 0.65f);
        }

        public void PlayHittingAnimationOnce()
        {
            string selectedState = "Head|Hit";
            bool hasHeadHit = animator != null && animator.HasState(0, Animator.StringToHash("Head|Hit"));
            
            if (!hasHeadHit)
            {
                List<string> validStates = new List<string>();
                for (int i = 0; i < hittingAnimationStates.Count; i++)
                {
                    string stateName = hittingAnimationStates[i];
                    if (!string.IsNullOrWhiteSpace(stateName))
                    {
                        if (animator.HasState(0, Animator.StringToHash(stateName)))
                        {
                            validStates.Add(stateName);
                        }
                    }
                }
                if (validStates.Count > 0)
                {
                    selectedState = validStates[Random.Range(0, validStates.Count)];
                }
            }

            if (animator != null && animator.HasState(0, Animator.StringToHash(selectedState)))
            {
                animator.CrossFade(selectedState, animationCrossFadeTime);
                isPingPongingAnimation = false; // Do not loop/pingpong!
                animator.speed = 1f;
                isPlayingOnceAnimation = true;
                activeOnceStateName = selectedState;
                onceAnimationTimer = GetHittingClipLength(selectedState, 1.2f);
                animator.SetFloat(speedParamHash, 0f);
            }

            MarketSfxPlayer.PlayAtPoint(
                transform.position,
                "06_Sopa_Vurma_Stick_Hit",
                "wood_hard_hit",
                volume: 1.0f,
                minDistance: 8f,
                maxDistance: 35f,
                cooldownKey: $"stick_hit_{GetInstanceID()}",
                cooldownSeconds: 0.55f);

            MarketSfxPlayer.PlayAtPoint(
                transform.position,
                "12_Ofkeli_Homurtu_Angry_Grunt",
                null,
                volume: 0.8f,
                minDistance: 6f,
                maxDistance: 28f,
                cooldownKey: $"hit_grunt_{GetInstanceID()}",
                cooldownSeconds: 1.5f);
        }

        private float GetHittingClipLength(string selectedState, float fallback)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return fallback;
            var clips = animator.runtimeAnimatorController.animationClips;
            if (clips == null) return fallback;

            string keyword = selectedState;
            if (keyword.Contains("|"))
            {
                var parts = keyword.Split('|');
                keyword = parts[parts.Length - 1];
            }

            // 1. Try matching the resolved keyword
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.ToLower().Contains(keyword.ToLower()))
                {
                    return clips[i].length;
                }
            }

            // 2. Try matching any of the common hitting keywords
            string[] searchTerms = { "hit", "punch", "attack" };
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                string clipNameLower = clips[i].name.ToLower();
                for (int t = 0; t < searchTerms.Length; t++)
                {
                    if (clipNameLower.Contains(searchTerms[t]))
                    {
                        return clips[i].length;
                    }
                }
            }

            return fallback;
        }

        public float GetHittingAnimationDuration()
        {
            string selectedState = "Head|Hit";
            bool hasHeadHit = animator != null && animator.HasState(0, Animator.StringToHash("Head|Hit"));
            
            if (!hasHeadHit)
            {
                List<string> validStates = new List<string>();
                for (int i = 0; i < hittingAnimationStates.Count; i++)
                {
                    string stateName = hittingAnimationStates[i];
                    if (!string.IsNullOrWhiteSpace(stateName))
                    {
                        if (animator.HasState(0, Animator.StringToHash(stateName)))
                        {
                            validStates.Add(stateName);
                        }
                    }
                }
                if (validStates.Count > 0)
                {
                    selectedState = validStates[Random.Range(0, validStates.Count)];
                }
            }

            return GetHittingClipLength(selectedState, 1.2f);
        }

        public void StopHittingAnimation()
        {
            isPingPongingAnimation = false;
            isPlayingOnceAnimation = false;
            pingPongSpeed = 1f;
            if (animator != null)
            {
                animator.speed = 1f;
                string idleState = ResolveStateName(new List<string> { "Head|Idle", "Idle", "Idle_001 (1)", "Head|Idle (1)" });
                if (!string.IsNullOrEmpty(idleState))
                {
                    animator.CrossFade(idleState, animationCrossFadeTime);
                }
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
            }
        }

        private void UpdatePingPongAnimation()
        {
            if (isPingPongingAnimation && animator != null)
            {
                if (animator.IsInTransition(0))
                {
                    animator.speed = 1f;
                    return;
                }

                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.IsName(activePingPongStateName))
                {
                    animator.speed = 0f;

                    string keyword = activePingPongStateName;
                    if (keyword.Contains("|"))
                    {
                        var parts = keyword.Split('|');
                        keyword = parts[parts.Length - 1];
                    }

                    float duration = GetClipLength(keyword, 1f);
                    float speedFactor = duration > 0.001f ? (1f / duration) : 1f;

                    pingPongTime += Time.deltaTime * speedFactor * pingPongSpeed;

                    if (pingPongSpeed > 0f && pingPongTime >= 1.0f)
                    {
                        pingPongTime = 1.0f;
                        pingPongSpeed = -1f;
                    }
                    else if (pingPongSpeed < 0f && pingPongTime <= 0f)
                    {
                        pingPongTime = 0f;
                        pingPongSpeed = 1f;
                    }

                    animator.Play(activePingPongStateName, 0, pingPongTime);
                    animator.Update(0f);
                }
            }
        }

        private void UpdateOnceAnimation()
        {
            if (isPlayingOnceAnimation && animator != null)
            {
                onceAnimationTimer -= Time.deltaTime;
                if (onceAnimationTimer <= 0f)
                {
                    isPlayingOnceAnimation = false;
                    string idleState = ResolveStateName(new List<string> { "Head|Idle", "Idle", "Idle_001 (1)", "Head|Idle (1)" });
                    if (!string.IsNullOrEmpty(idleState))
                    {
                        animator.CrossFade(idleState, animationCrossFadeTime);
                    }
                    else
                    {
                        animator.speed = 0f;
                    }
                }
            }
        }

        private float GetClipLength(string nameKeyword, float fallback)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return fallback;
            var clips = animator.runtimeAnimatorController.animationClips;
            if (clips == null) return fallback;
            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;
                string n = clip.name.ToLower();
                if (n.Contains(nameKeyword.ToLower()))
                {
                    return clip.length;
                }
            }
            return fallback;
        }

        private string ResolveStateName(List<string> statesList)
        {
            if (animator == null || statesList == null || statesList.Count == 0) return null;
            for (int i = 0; i < statesList.Count; i++)
            {
                string stateName = statesList[i];
                if (!string.IsNullOrWhiteSpace(stateName))
                {
                    if (animator.HasState(0, Animator.StringToHash(stateName)))
                    {
                        return stateName;
                    }
                }
            }
            for (int i = 0; i < statesList.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(statesList[i])) return statesList[i];
            }
            return null;
        }
    }
}
