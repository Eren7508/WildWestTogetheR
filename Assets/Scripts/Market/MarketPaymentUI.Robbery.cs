using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Market
{
    public partial class MarketPaymentUI
    {
        private string stage2ThreatQuote1 = "";
        private string stage2ThreatQuote2 = "";

        private static readonly string[] PlayerThreatQuotes = new string[]
        {
            "I'll sit you on that revolver of yours and pull the trigger.",
            "Did they send a trembling novice who can't even hold a gun with one hand to scare me?",
            "If you keep shaking like that, you couldn't even shoot a standing bison, let alone me.",
            "This is how we know how bad the {Gang} gang's situation really is."
        };

        private static readonly string[] RobberCounterThreatQuotes = new string[]
        {
            "My hand won't tremble when I put a bullet between your eyes, old man!",
            "Maybe I can't shoot a bison, but at this range, I won't miss your chest!",
            "Let's see if you'll think the same after I shoot you. Oh, sorry, you won't have a head to think with!"
        };

        private static readonly string[] PlayerStage2ThreatQuotes = new string[]
        {
            "I've spent the last six hours dealing with broken wagons and bad coffee. Don't make me add cleaning your blood to my to-do list.",
            "I am too damn tired for this routine. Put the gun down, or I'll put you down. Your choice.",
            "Do you know how many times I've heard this speech this week? I'm exhausted. Lower the gun before I shoot you just to get some quiet.",
            "Honestly, I don't have the patience to argue today. Make your move or get out of my face before my trigger finger slips.",
            "I'm running on three hours of sleep and no patience. If you don't lower that gun in three seconds, I'm going to make this very messy.",
            "I will wash this place with your blood. Put your gun down right now."
        };

        private static readonly string[] PlayerPersuadeQuotes = new string[]
        {
            "Look around, you don't have to do this. We can settle this peacefully.",
            "The law will be here soon. Walk away now and nobody gets hurt.",
            "I know the {Gang} gang is better than this. Put the gun down.",
            "Is this really how you want to make a name for yourself?"
        };

        private static readonly string[] RobberFailureQuotes = new string[]
        {
            "You leave me no choice.",
            "I didn't want to do this.",
            "You only cross us once.",
            "Do you think I'm a fool?"
        };

        private static readonly string[] RobberMockQuotes = new string[]
        {
            "Hand it over, coward! I knew you didn't have the guts.",
            "Smart choice. If you value your life, this is how you behave.",
            "It wasn't worth dying for anyway. Wise decision.",
            "Well done. I like doing business with people who value their lives."
        };

        private static readonly string[] RobberPersuadeSuccessQuotes = new string[]
        {
            "I will spare your life this time.",
            "If you cross us again, it will end badly.",
            "Today is your lucky day."
        };

        private static readonly string[] RobberTrembleQuotes = new string[]
        {
            "P-please, don't shoot! I have a family!",
            "Don't kill me! I yield!",
            "O-okay, you win! Just don't pull that trigger!",
            "I surrender! Please don't shoot!"
        };

        private static readonly string[] RobberReliefQuotes = new string[]
        {
            "Thank you! You won't regret this.",
            "Bless you! I'm leaving my gang lifestyle behind.",
            "I'm going straight, I swear!",
            "Thank you for showing mercy."
        };

        private System.Collections.IEnumerator TypeTextCoroutine(TMP_Text textComponent, string fullText, float delayBetweenLetters, Action onComplete)
        {
            if (textComponent == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            textComponent.text = "";
            int i = 0;
            string currentText = "";
            while (i < fullText.Length)
            {
                if (fullText[i] == '<')
                {
                    int closingIndex = fullText.IndexOf('>', i);
                    if (closingIndex != -1)
                    {
                        currentText += fullText.Substring(i, closingIndex - i + 1);
                        i = closingIndex + 1;
                        continue;
                    }
                }
                currentText += fullText[i];
                textComponent.text = currentText;
                i++;
                yield return new WaitForSeconds(delayBetweenLetters);
            }

            textComponent.text = fullText;
            onComplete?.Invoke();
        }

        private void UpdateRobberyUI()
        {
            if (currentCustomer == null || !currentCustomer.IsRobberActive)
            {
                return;
            }

            if (currentCustomer.IsRobberReadyForDialogue)
            {
                EnsureRobberyDialogueUI();

                if (robberQuoteText != null)
                {
                    if (!robberQuoteText.gameObject.activeSelf)
                    {
                        robberQuoteText.gameObject.SetActive(true);
                    }
                    
                    if (!currentCustomer.HasSaidEntryThreat && !currentCustomer.IsRobberTrembling && !hasSelectedDialogueOption && !isWaitingForDialogueResolution && !isTypingRobberQuote && robberQuoteText.text != currentCustomer.RobberQuote)
                    {
                        currentCustomer.HasSaidEntryThreat = true;
                        if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);
                        isTypingRobberQuote = true;
                        
                        if (dialogueThreatenButton != null) dialogueThreatenButton.interactable = false;
                        if (dialoguePersuadeButton != null) dialoguePersuadeButton.interactable = false;
                        
                        typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, currentCustomer.RobberQuote, 0.03f, () =>
                        {
                            isTypingRobberQuote = false;
                            if (dialogueThreatenButton != null) dialogueThreatenButton.interactable = true;
                            if (dialoguePersuadeButton != null) dialoguePersuadeButton.interactable = true;
                        }));
                    }
                }

                if (!isWaitingForDialogueResolution)
                {
                    if (playerResponseText != null && playerResponseText.gameObject.activeSelf)
                    {
                        playerResponseText.gameObject.SetActive(false);
                    }
                }

                bool showButtons = !isSkillCheckActive && !isWaitingForDialogueResolution;

                if (currentCustomer.IsRobberTrembling)
                {
                    if (!isShowingTrembleChoices)
                    {
                        isShowingTrembleChoices = true;
                        isWaitingForDialogueResolution = false; // Reset to allow choices interaction

                        if (dialogueThreatenButton != null)
                        {
                            dialogueThreatenButton.onClick.RemoveAllListeners();
                            dialogueThreatenButton.onClick.AddListener(HandleExecute);
                            TMP_Text t = dialogueThreatenButton.GetComponentInChildren<TMP_Text>(true);
                            if (t != null) t.text = "Execute (Relation -30)";
                            dialogueThreatenButton.gameObject.SetActive(true);
                        }

                        if (dialoguePersuadeButton != null)
                        {
                            dialoguePersuadeButton.onClick.RemoveAllListeners();
                            dialoguePersuadeButton.onClick.AddListener(HandleSpare);
                            TMP_Text t = dialoguePersuadeButton.GetComponentInChildren<TMP_Text>(true);
                            if (t != null) t.text = "Spare (Relation +10)";
                            dialoguePersuadeButton.gameObject.SetActive(true);
                        }

                        if (dialogueSubmitButton != null)
                        {
                            dialogueSubmitButton.gameObject.SetActive(false);
                        }

                        if (playerResponseText != null)
                        {
                            playerResponseText.text = "";
                            playerResponseText.gameObject.SetActive(false);
                        }

                        if (robberQuoteText != null)
                        {
                            if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);
                            robberQuoteText.text = "";
                            string trembleQuote = RobberTrembleQuotes[UnityEngine.Random.Range(0, RobberTrembleQuotes.Length)];
                            isTypingRobberQuote = true;

                            if (dialogueThreatenButton != null) dialogueThreatenButton.interactable = false;
                            if (dialoguePersuadeButton != null) dialoguePersuadeButton.interactable = false;

                            typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, trembleQuote, 0.03f, () =>
                            {
                                isTypingRobberQuote = false;
                                if (dialogueThreatenButton != null) dialogueThreatenButton.interactable = true;
                                if (dialoguePersuadeButton != null) dialoguePersuadeButton.interactable = true;
                            }));
                        }
                    }

                    bool showBtn = !isWaitingForDialogueResolution;
                    if (dialogueThreatenButton != null)
                    {
                        dialogueThreatenButton.gameObject.SetActive(showBtn);
                        dialogueThreatenButton.interactable = showBtn && !isTypingRobberQuote;
                    }
                    if (dialoguePersuadeButton != null)
                    {
                        dialoguePersuadeButton.gameObject.SetActive(showBtn);
                        dialoguePersuadeButton.interactable = showBtn && !isTypingRobberQuote;
                    }
                    if (dialogueSubmitButton != null)
                    {
                        dialogueSubmitButton.gameObject.SetActive(false);
                    }
                    return;
                }

                if (dialogueThreatenButton != null && dialogueThreatenButton.gameObject.activeSelf != showButtons)
                {
                    dialogueThreatenButton.gameObject.SetActive(showButtons);
                }

                if (dialoguePersuadeButton != null && dialoguePersuadeButton.gameObject.activeSelf != showButtons)
                {
                    dialoguePersuadeButton.gameObject.SetActive(showButtons);
                }

                if (dialogueSubmitButton != null && dialogueSubmitButton.gameObject.activeSelf != showButtons)
                {
                    dialogueSubmitButton.gameObject.SetActive(showButtons);
                }

                if (dialogueThreatenButton != null)
                {
                    dialogueThreatenButton.interactable = showButtons && !isTypingRobberQuote;
                }
                if (dialoguePersuadeButton != null)
                {
                    dialoguePersuadeButton.interactable = showButtons && !isTypingRobberQuote;
                }
                if (dialogueSubmitButton != null)
                {
                    dialogueSubmitButton.interactable = showButtons && !isTypingRobberQuote;
                }

                if (showButtons)
                {
                    float threatenChance = 20f + (PlayerStats.Guc * 0.5f);
                    float persuadeChance = 20f + (PlayerStats.Sayginlik * 0.5f);

                    if (currentThreatStage == ThreatStage.Stage1)
                    {
                        if (dialogueThreatenButton != null)
                        {
                            TMP_Text t = dialogueThreatenButton.GetComponentInChildren<TMP_Text>(true);
                            if (t != null)
                            {
                                t.text = $"Threaten ({Mathf.RoundToInt(threatenChance)}%) (Relation -10)";
                            }
                        }
                        if (dialoguePersuadeButton != null)
                        {
                            TMP_Text t = dialoguePersuadeButton.GetComponentInChildren<TMP_Text>(true);
                            if (t != null)
                            {
                                t.text = $"Persuade ({Mathf.RoundToInt(persuadeChance)}%) (Relation +5)";
                            }
                        }
                    }
                    if (dialogueSubmitButton != null)
                    {
                        TMP_Text t = dialogueSubmitButton.GetComponentInChildren<TMP_Text>(true);
                        if (t != null)
                        {
                            float demand = currentCustomer != null ? currentCustomer.RobberyDemandAmount : 0f;
                            t.text = $"Submit (${demand:F0})";
                        }
                    }
                }
            }
            else
            {
                HideRobberyUI();
            }
        }

        private int GetDeterministicRandomRange(int min, int max, int offset = 0)
        {
            if (currentCustomer == null) return min;
            int seed = Mathf.RoundToInt(currentCustomer.transform.position.x * 100f + currentCustomer.transform.position.z * 100f) + offset;
            long lcg = (seed * 1103515245L + 12345L) & 0x7fffffffL;
            return min + (int)(lcg % (max - min));
        }

        public void ExecuteResolveDialogueFromNetwork(bool success, bool isThreaten)
        {
            precalculatedSuccessValue = success;
            hasPrecalculatedSuccess = true;

            if (currentThreatStage == ThreatStage.Stage2Choice)
            {
                string chosenQuote = isThreaten ? stage2ThreatQuote1 : stage2ThreatQuote2;
                ExecuteDialogueStage2FromNetwork(chosenQuote);
            }
            else
            {
                if (isThreaten)
                {
                    ExecuteDialogueThreatenFromNetwork();
                }
                else
                {
                    ExecuteDialoguePersuadeFromNetwork();
                }
            }
        }

        private void ExecuteDialogueThreatenFromNetwork()
        {
            if (currentCustomer == null) return;
            
            hasSelectedDialogueOption = true;
            isWaitingForDialogueResolution = true;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            int quoteIndex = GetDeterministicRandomRange(0, PlayerThreatQuotes.Length, 1);
            string rawQuote = PlayerThreatQuotes[quoteIndex];
            string chosenQuote = rawQuote.Replace("{Gang}", currentCustomer.Gang.ToString());
            string fullResponseText = $"<color=#5DADE2>You:</color> \"{chosenQuote}\"";

            float chance = 20f + (PlayerStats.Guc * 0.5f);

            if (playerResponseText != null)
            {
                playerResponseText.gameObject.SetActive(true);
                if (playerResponseCoroutine != null) StopCoroutine(playerResponseCoroutine);
                playerResponseCoroutine = StartCoroutine(TypeTextCoroutine(playerResponseText, fullResponseText, 0.03f, () =>
                {
                    if (quoteIndex == 0)
                    {
                        StartCoroutine(DelayedResolveDialogue(chance, isThreaten: true));
                    }
                    else
                    {
                        StartCoroutine(DelayedRobberCounterThreat(quoteIndex));
                    }
                }));
            }
            else
            {
                if (quoteIndex == 0)
                {
                    StartCoroutine(DelayedResolveDialogue(chance, isThreaten: true));
                }
                else
                {
                    StartCoroutine(DelayedRobberCounterThreat(quoteIndex));
                }
            }
        }

        private void ExecuteDialoguePersuadeFromNetwork()
        {
            if (currentCustomer == null) return;

            hasSelectedDialogueOption = true;
            isWaitingForDialogueResolution = true;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            int quoteIdx = GetDeterministicRandomRange(0, PlayerPersuadeQuotes.Length, 4);
            string rawQuote = PlayerPersuadeQuotes[quoteIdx];
            string chosenQuote = rawQuote.Replace("{Gang}", currentCustomer.Gang.ToString());
            string fullResponseText = $"<color=#5DADE2>You:</color> \"{chosenQuote}\"";

            float chance = 20f + (PlayerStats.Sayginlik * 0.5f);

            if (playerResponseText != null)
            {
                playerResponseText.gameObject.SetActive(true);
                if (playerResponseCoroutine != null) StopCoroutine(playerResponseCoroutine);
                playerResponseCoroutine = StartCoroutine(TypeTextCoroutine(playerResponseText, fullResponseText, 0.03f, () =>
                {
                    StartCoroutine(DelayedResolveDialogue(chance, isThreaten: false));
                }));
            }
            else
            {
                StartCoroutine(DelayedResolveDialogue(chance, isThreaten: false));
            }
        }

        private void ExecuteDialogueStage2FromNetwork(string selectedQuote)
        {
            if (currentCustomer == null) return;

            hasSelectedDialogueOption = true;
            isWaitingForDialogueResolution = true;
            currentThreatStage = ThreatStage.WaitingForStage2Resolution;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            string fullResponseText = $"<color=#5DADE2>You:</color> \"{selectedQuote}\"";
            float chance = 20f + (PlayerStats.Guc * 0.5f);

            if (playerResponseText != null)
            {
                playerResponseText.gameObject.SetActive(true);
                if (playerResponseCoroutine != null) StopCoroutine(playerResponseCoroutine);
                playerResponseCoroutine = StartCoroutine(TypeTextCoroutine(playerResponseText, fullResponseText, 0.03f, () =>
                {
                    StartCoroutine(DelayedResolveDialogue(chance, isThreaten: true));
                }));
            }
            else
            {
                StartCoroutine(DelayedResolveDialogue(chance, isThreaten: true));
            }
        }

        private void HandleDialogueThreaten()
        {
            if (currentCustomer == null) return;

            float chance = 20f + (PlayerStats.Guc * 0.5f);
            bool success = UnityEngine.Random.Range(0f, 100f) <= chance;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveDialogueServerRpc(success, isThreaten: true);
                }
            }
            else
            {
                ExecuteResolveDialogueFromNetwork(success, isThreaten: true);
            }
        }

        private System.Collections.IEnumerator DelayedRobberCounterThreat(int playerQuoteIndex)
        {
            yield return new WaitForSeconds(2.5f);

            if (playerResponseText != null) playerResponseText.gameObject.SetActive(false);

            if (currentCustomer != null && robberQuoteText != null)
            {
                robberQuoteText.text = "";
                robberQuoteText.gameObject.SetActive(true);

                int counterIndex = Mathf.Clamp(playerQuoteIndex - 1, 0, RobberCounterThreatQuotes.Length - 1);
                string rawCounter = RobberCounterThreatQuotes[counterIndex];
                string counterQuote = rawCounter.Replace("{Gang}", currentCustomer.Gang.ToString());

                isTypingRobberQuote = true;
                if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, counterQuote, 0.03f, () =>
                {
                    isTypingRobberQuote = false;
                    StartCoroutine(DelayedShowStage2Choices());
                }));
            }
            else
            {
                StartCoroutine(DelayedShowStage2Choices());
            }
        }

        private System.Collections.IEnumerator DelayedShowStage2Choices()
        {
            yield return new WaitForSeconds(1.5f);
            ShowStage2Choices();
        }

        private void ShowStage2Choices()
        {
            if (currentCustomer == null) return;

            int idx1 = GetDeterministicRandomRange(0, PlayerStage2ThreatQuotes.Length, 2);
            int idx2 = GetDeterministicRandomRange(0, PlayerStage2ThreatQuotes.Length, 3);
            while (idx2 == idx1)
            {
                idx2 = (idx2 + 1) % PlayerStage2ThreatQuotes.Length;
            }

            stage2ThreatQuote1 = PlayerStage2ThreatQuotes[idx1];
            stage2ThreatQuote2 = PlayerStage2ThreatQuotes[idx2];

            currentThreatStage = ThreatStage.Stage2Choice;
            isWaitingForDialogueResolution = false;
            hasSelectedDialogueOption = false;

            if (dialogueThreatenButton != null)
            {
                dialogueThreatenButton.onClick.RemoveAllListeners();
                dialogueThreatenButton.onClick.AddListener(HandleDialogueStage2Threat1);
                TMP_Text t = dialogueThreatenButton.GetComponentInChildren<TMP_Text>(true);
                if (t != null)
                {
                    t.text = stage2ThreatQuote1;
                }
                dialogueThreatenButton.gameObject.SetActive(true);
                dialogueThreatenButton.interactable = true;
            }

            if (dialoguePersuadeButton != null)
            {
                dialoguePersuadeButton.onClick.RemoveAllListeners();
                dialoguePersuadeButton.onClick.AddListener(HandleDialogueStage2Threat2);
                TMP_Text t = dialoguePersuadeButton.GetComponentInChildren<TMP_Text>(true);
                if (t != null)
                {
                    t.text = stage2ThreatQuote2;
                }
                dialoguePersuadeButton.gameObject.SetActive(true);
                dialoguePersuadeButton.interactable = true;
            }

            if (dialogueSubmitButton != null)
            {
                dialogueSubmitButton.onClick.RemoveAllListeners();
                dialogueSubmitButton.onClick.AddListener(HandleDialogueSubmit);
                TMP_Text t = dialogueSubmitButton.GetComponentInChildren<TMP_Text>(true);
                if (t != null)
                {
                    float demand = currentCustomer != null ? currentCustomer.RobberyDemandAmount : 0f;
                    t.text = $"Submit (${demand:F0})";
                }
                dialogueSubmitButton.gameObject.SetActive(true);
                dialogueSubmitButton.interactable = true;
            }
        }

        private void HandleDialogueStage2Threat1()
        {
            if (currentCustomer == null) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveDialogueServerRpc(precalculatedSuccessValue, isThreaten: true);
                }
            }
            else
            {
                ExecuteResolveDialogueFromNetwork(precalculatedSuccessValue, isThreaten: true);
            }
        }

        private void HandleDialogueStage2Threat2()
        {
            if (currentCustomer == null) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveDialogueServerRpc(precalculatedSuccessValue, isThreaten: false);
                }
            }
            else
            {
                ExecuteResolveDialogueFromNetwork(precalculatedSuccessValue, isThreaten: false);
            }
        }

        private void HandleDialogueStage2Threat(string selectedQuote)
        {
            // Unused in network flow as it is now routed via HandleDialogueStage2Threat1 and HandleDialogueStage2Threat2, but kept for signature safety
        }

        private void HandleDialoguePersuade()
        {
            if (currentCustomer == null) return;

            float chance = 20f + (PlayerStats.Sayginlik * 0.5f);
            bool success = UnityEngine.Random.Range(0f, 100f) <= chance;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveDialogueServerRpc(success, isThreaten: false);
                }
            }
            else
            {
                ExecuteResolveDialogueFromNetwork(success, isThreaten: false);
            }
        }

        private void HandleDialogueSubmit()
        {
            if (currentCustomer == null) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveRobberySubmitServerRpc();
                }
            }
            else
            {
                ExecuteRobberySubmitFromNetwork();
            }
        }

        public void ExecuteRobberySubmitFromNetwork()
        {
            if (currentCustomer == null) return;

            hasSelectedDialogueOption = true;
            isWaitingForDialogueResolution = true;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            if (playerResponseText != null) playerResponseText.gameObject.SetActive(false);

            int mockQuoteIdx = GetDeterministicRandomRange(0, RobberMockQuotes.Length, 6);
            string mockQuote = RobberMockQuotes[mockQuoteIdx];
            
            if (robberQuoteText != null)
            {
                robberQuoteText.text = "";
                isTypingRobberQuote = true;
                typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, mockQuote, 0.03f, () =>
                {
                    isTypingRobberQuote = false;
                    StartCoroutine(DelayedResolveSubmit());
                }));
            }
            else
            {
                StartCoroutine(DelayedResolveSubmit());
            }
        }

        private System.Collections.IEnumerator DelayedResolveSubmit()
        {
            // Wait 2 seconds before resolving submit
            yield return new WaitForSeconds(2.0f);

            if (currentCustomer != null)
            {
                currentCustomer.ResolveRobberySubmit();
            }
            HideRobberyUI();
            HidePaymentUI();
        }

        private System.Collections.IEnumerator DelayedResolveDialogue(float chance, bool isThreaten)
        {
            yield return new WaitForSeconds(2.5f);

            bool success = UnityEngine.Random.Range(0f, 100f) <= chance;
            if (success)
            {
                if (currentCustomer != null)
                {
                    MarketReputationManager rep = MarketReputationManager.Instance != null
                        ? MarketReputationManager.Instance
                        : FindObjectOfType<MarketReputationManager>();
                    
                    if (isThreaten)
                    {
                        if (rep != null) rep.AddScore(currentCustomer.Gang, -10);
                        currentCustomer.ResolveRobberyThreatenSuccess();
                    }
                    else
                    {
                        if (rep != null) rep.AddScore(currentCustomer.Gang, 5);
                        StartPersuadeSuccessQuoteFlow();
                    }
                }
            }
            else
            {
                // Play robber failure reaction quote
                if (playerResponseText != null) playerResponseText.gameObject.SetActive(false);
                if (robberQuoteText != null)
                {
                    robberQuoteText.text = "";
                    string failQuote = RobberFailureQuotes[UnityEngine.Random.Range(0, RobberFailureQuotes.Length)];
                    
                    isTypingRobberQuote = true;
                    typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, failQuote, 0.03f, () =>
                    {
                        isTypingRobberQuote = false;
                        StartCoroutine(DelayedStartSkillCheck());
                    }));
                }
                else
                {
                    StartSkillCheck();
                }
            }
        }

        private void StartPersuadeSuccessQuoteFlow()
        {
            if (currentCustomer == null) return;

            isWaitingForDialogueResolution = true;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            if (playerResponseText != null) playerResponseText.gameObject.SetActive(false);

            string successQuote = RobberPersuadeSuccessQuotes[UnityEngine.Random.Range(0, RobberPersuadeSuccessQuotes.Length)];

            if (robberQuoteText != null)
            {
                robberQuoteText.text = "";
                isTypingRobberQuote = true;
                typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, successQuote, 0.03f, () =>
                {
                    isTypingRobberQuote = false;
                    StartCoroutine(DelayedResolvePersuadeSuccess());
                }));
            }
            else
            {
                StartCoroutine(DelayedResolvePersuadeSuccess());
            }
        }

        private System.Collections.IEnumerator DelayedResolvePersuadeSuccess()
        {
            yield return new WaitForSeconds(2.0f);

            if (currentCustomer != null)
            {
                currentCustomer.ResolveRobberyRegret(backToNormal: true);
            }
            HideRobberyUI();
            HidePaymentUI();
        }

        private void HandleExecute()
        {
            if (currentCustomer == null) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveRobberyExecuteServerRpc();
                }
            }
            else
            {
                ExecuteRobberyExecuteFromNetwork();
            }
        }

        public void ExecuteRobberyExecuteFromNetwork()
        {
            if (currentCustomer == null) return;

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            if (rep != null) rep.AddScore(currentCustomer.Gang, -30);

            currentCustomer.ResolveRobberyExecute();

            HideRobberyUI();
            HidePaymentUI();
        }

        private void HandleSpare()
        {
            if (currentCustomer == null) return;

            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveRobberySpareServerRpc();
                }
            }
            else
            {
                ExecuteRobberySpareFromNetwork();
            }
        }

        public void ExecuteRobberySpareFromNetwork()
        {
            if (currentCustomer == null) return;

            MarketReputationManager rep = MarketReputationManager.Instance != null
                ? MarketReputationManager.Instance
                : FindObjectOfType<MarketReputationManager>();
            if (rep != null) rep.AddScore(currentCustomer.Gang, 10);

            isWaitingForDialogueResolution = true;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            if (playerResponseText != null) playerResponseText.gameObject.SetActive(false);

            int reliefQuoteIdx = GetDeterministicRandomRange(0, RobberReliefQuotes.Length, 7);
            string reliefQuote = RobberReliefQuotes[reliefQuoteIdx];

            if (robberQuoteText != null)
            {
                robberQuoteText.text = "";
                isTypingRobberQuote = true;
                typewriterCoroutine = StartCoroutine(TypeTextCoroutine(robberQuoteText, reliefQuote, 0.03f, () =>
                {
                    isTypingRobberQuote = false;
                    StartCoroutine(DelayedResolveSpare());
                }));
            }
            else
            {
                StartCoroutine(DelayedResolveSpare());
            }
        }

        private System.Collections.IEnumerator DelayedResolveSpare()
        {
            yield return new WaitForSeconds(2.0f);

            if (currentCustomer != null)
            {
                currentCustomer.ResolveRobberyRegret(backToNormal: true);
            }
            HideRobberyUI();
            HidePaymentUI();
        }

        private System.Collections.IEnumerator DelayedStartSkillCheck()
        {
            yield return new WaitForSeconds(1.5f);
            StartSkillCheck();
        }

        private void StartSkillCheck()
        {
            isSkillCheckActive = true;
            isWaitingForDialogueResolution = false;

            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);

            skillCheckTimer = 4.0f;
            skillCheckValue = 0f;
            skillCheckDirection = 1;
            
            skillCheckTargetMin = UnityEngine.Random.Range(0.2f, 0.6f);
            skillCheckTargetMax = skillCheckTargetMin + UnityEngine.Random.Range(0.15f, 0.25f);

            if (skillCheckZoneRect != null)
            {
                skillCheckZoneRect.gameObject.SetActive(true);
                skillCheckZoneRect.anchorMin = new Vector2(skillCheckTargetMin, 0f);
                skillCheckZoneRect.anchorMax = new Vector2(skillCheckTargetMax, 1f);
            }

            if (skillCheckMarkerRect != null)
            {
                skillCheckMarkerRect.gameObject.SetActive(true);
            }

            if (skillCheckInstructionText != null)
            {
                skillCheckInstructionText.gameObject.SetActive(true);
            }
        }

        private void UpdateSkillCheck()
        {
            skillCheckTimer -= Time.deltaTime;
            if (skillCheckTimer <= 0f)
            {
                ResolveSkillCheckResult(false);
                return;
            }

            skillCheckValue += skillCheckDirection * skillCheckSpeed * Time.deltaTime;
            if (skillCheckValue >= 1f)
            {
                skillCheckValue = 1f;
                skillCheckDirection = -1;
            }
            else if (skillCheckValue <= 0f)
            {
                skillCheckValue = 0f;
                skillCheckDirection = 1;
            }

            if (skillCheckMarkerRect != null)
            {
                skillCheckMarkerRect.anchorMin = new Vector2(skillCheckValue - 0.015f, -0.2f);
                skillCheckMarkerRect.anchorMax = new Vector2(skillCheckValue + 0.015f, 1.2f);
            }

            if (skillCheckInstructionText != null)
            {
                skillCheckInstructionText.text = $"SKILL CHECK: SPACE tuşuna yeşil bölgedeyken bas! (Kalan Süre: {skillCheckTimer:F1}sn)";
            }

            bool spacePressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                spacePressed = true;
            }
#endif
            try
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    spacePressed = true;
                }
            }
            catch {}

            if (spacePressed)
            {
                bool inZone = skillCheckValue >= skillCheckTargetMin && skillCheckValue <= skillCheckTargetMax;
                ResolveSkillCheckResult(inZone);
            }
        }

        private void ResolveSkillCheckResult(bool success)
        {
            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                var local = Market.Networking.NetworkPlayerController.LocalOwnerInstance;
                if (local != null)
                {
                    local.RequestResolveRobberySkillCheckServerRpc(success);
                }
            }
            else
            {
                ExecuteRobberySkillCheckFromNetwork(success);
            }
        }

        public void ExecuteRobberySkillCheckFromNetwork(bool success)
        {
            isSkillCheckActive = false;
            
            if (skillCheckZoneRect != null) skillCheckZoneRect.gameObject.SetActive(false);
            if (skillCheckMarkerRect != null) skillCheckMarkerRect.gameObject.SetActive(false);
            if (skillCheckInstructionText != null) skillCheckInstructionText.gameObject.SetActive(false);

            if (currentCustomer != null)
            {
                currentCustomer.ResolveSkillCheck(success);
            }

            HideRobberyUI();
            HidePaymentUI();
        }

        private void HideRobberyUI()
        {
            if (typewriterCoroutine != null)
            {
                StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = null;
            }
            if (playerResponseCoroutine != null)
            {
                StopCoroutine(playerResponseCoroutine);
                playerResponseCoroutine = null;
            }

            isTypingRobberQuote = false;
            isShowingTrembleChoices = false;
            hasSelectedDialogueOption = false;
            currentThreatStage = ThreatStage.Stage1;

            if (robberQuoteText != null)
            {
                robberQuoteText.text = "";
                robberQuoteText.gameObject.SetActive(false);
            }
            if (dialogueThreatenButton != null) dialogueThreatenButton.gameObject.SetActive(false);
            if (dialoguePersuadeButton != null) dialoguePersuadeButton.gameObject.SetActive(false);
            if (dialogueSubmitButton != null) dialogueSubmitButton.gameObject.SetActive(false);
            if (playerResponseText != null)
            {
                playerResponseText.text = "";
                playerResponseText.gameObject.SetActive(false);
            }

            isSkillCheckActive = false;
            isWaitingForDialogueResolution = false;

            if (skillCheckZoneRect != null) skillCheckZoneRect.gameObject.SetActive(false);
            if (skillCheckMarkerRect != null) skillCheckMarkerRect.gameObject.SetActive(false);
            if (skillCheckInstructionText != null) skillCheckInstructionText.gameObject.SetActive(false);

            RestoreDefaultDialogueButtonListeners();
        }

        private void RestoreDefaultDialogueButtonListeners()
        {
            if (dialogueThreatenButton != null)
            {
                dialogueThreatenButton.onClick.RemoveAllListeners();
                dialogueThreatenButton.onClick.AddListener(HandleDialogueThreaten);
                TMP_Text t = dialogueThreatenButton.GetComponentInChildren<TMP_Text>(true);
                if (t != null) t.text = "Tehdit Et";
            }
            if (dialoguePersuadeButton != null)
            {
                dialoguePersuadeButton.onClick.RemoveAllListeners();
                dialoguePersuadeButton.onClick.AddListener(HandleDialoguePersuade);
                TMP_Text t = dialoguePersuadeButton.GetComponentInChildren<TMP_Text>(true);
                if (t != null) t.text = "İkna Et";
            }
            if (dialogueSubmitButton != null)
            {
                dialogueSubmitButton.onClick.RemoveAllListeners();
                dialogueSubmitButton.onClick.AddListener(HandleDialogueSubmit);
            }
        }
    }
}
