using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market
{
    [RequireComponent(typeof(AudioSource))]
    public class MarketMusicPlayer : MonoBehaviour
    {
        [Header("Music Settings")]
        [SerializeField] private List<AudioClip> musicPlaylist = new();
        [SerializeField] private float interactionDistance = 3f;
        [SerializeField] private bool loopPlaylist = true;
        [SerializeField] private bool shufflePlaylist = false;
        
        [Header("Visual Feedback")]
        [SerializeField] private GameObject visualIndicator;
        [SerializeField] private Color activeColor = Color.green;
        [SerializeField] private Color inactiveColor = Color.red;
        
        [Header("UI")]
        [SerializeField] private GameObject interactionPrompt;
        
        private AudioSource audioSource;
        private bool isPlaying = false;
        private bool playerInRange = false;
        private Renderer indicatorRenderer;
        private int currentSongIndex = 0;
        private List<int> shuffledIndices = new();
        private int currentShuffleIndex = 0;
        
        // Dinamik Oyuncu Takip Referansı
        private Market.Networking.NetworkPlayerController cachedPlayer;
        private float searchTimer = 0f;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            
            audioSource.loop = false; 
            audioSource.playOnAwake = false;
            if (audioSource.outputAudioMixerGroup == null)
            {
                audioSource.outputAudioMixerGroup = MarketSfxPlayer.GetMixerGroup("Music");
            }
            
            InitializePlaylist();
            
            if (visualIndicator != null)
            {
                indicatorRenderer = visualIndicator.GetComponent<Renderer>();
                if (indicatorRenderer != null) indicatorRenderer.material.color = inactiveColor;
            }
            
            if (interactionPrompt != null) interactionPrompt.SetActive(false);
        }
        
        private void Update()
        {
            // SİGORTA 1: Eğer sahnede oyuncu henüz yoksa veya silindiyse, her 1 saniyede bir otomatik ara
            if (cachedPlayer == null)
            {
                searchTimer += Time.deltaTime;
                if (searchTimer >= 1f)
                {
                    searchTimer = 0f;
                    FindLocalPlayerDynamic();
                }
                
                // Oyuncu yoksa kontrolleri kapat ve update'i durdur
                if (playerInRange) ResetInteraction();
                return; 
            }

            // SAF MATEMATİKSEL MESAFE KONTROLÜ (Fizik motoruna ihtiyaç duymaz)
            float actualDistance = Vector3.Distance(transform.position, cachedPlayer.transform.position);

            if (actualDistance <= interactionDistance)
            {
                // Oyuncu çemberin içine girdi
                if (!playerInRange)
                {
                    playerInRange = true;
                    if (interactionPrompt != null) interactionPrompt.SetActive(true);
                    Debug.Log($"<Color=Green><b>[MÜZİK KUTUSU]</b></Color> Oyuncu menzile girdi. Mesafe: {actualDistance:F1}m");
                }
            }
            else
            {
                // Oyuncu çemberin dışına çıktı
                if (playerInRange)
                {
                    ResetInteraction();
                    Debug.Log($"<Color=Red><b>[MÜZİK KUTUSU]</b></Color> Oyuncu menzilden çıktı. Mesafe: {actualDistance:F1}m");
                }
            }

            // Tuş girdilerini dinle
            HandleInput();
            
            // Şarkı bittiyse otomatik sonrakine geç
            if (isPlaying && !audioSource.isPlaying && musicPlaylist.Count > 0)
            {
                PlayNextSong();
            }
        }
        
        private void FindLocalPlayerDynamic()
        {
            // Sahnede doğan tüm oyuncuları bul
            var allPlayers = FindObjectsOfType<Market.Networking.NetworkPlayerController>();
            
            foreach (var p in allPlayers)
            {
                // Eğer projedeki network sisteminde (Netcode/Mirror vb.) local oyuncu ayrımı varsa:
                // if (p.IsLocalPlayer) { cachedPlayer = p; break; }
                
                // Şimdilik sahnede bulduğu ilk geçerli oyuncu referansını bağlar
                if (p != null)
                {
                    cachedPlayer = p;
                    Debug.Log($"<Color=Cyan><b>[MÜZİK KUTUSU]</b></Color> Dinamik oyuncu referansı başarıyla bağlandı: {p.gameObject.name}");
                    break;
                }
            }
        }

        private void ResetInteraction()
        {
            playerInRange = false;
            if (interactionPrompt != null) interactionPrompt.SetActive(false);
        }
        
        private void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            
            if (playerInRange)
            {
                if (keyboard.fKey.wasPressedThisFrame)
                {
                    ToggleMusic();
                }
                
                if (keyboard.nKey.wasPressedThisFrame)
                {
                    PlayNextSong();
                }
            }
        }
        
        private void InitializePlaylist() { if (musicPlaylist.Count == 0) return; if (shufflePlaylist) CreateShuffledPlaylist(); else currentSongIndex = 0; }
        private void CreateShuffledPlaylist() { shuffledIndices.Clear(); for (int i = 0; i < musicPlaylist.Count; i++) shuffledIndices.Add(i); for (int i = 0; i < shuffledIndices.Count; i++) { int rand = Random.Range(i, shuffledIndices.Count); int tmp = shuffledIndices[i]; shuffledIndices[i] = shuffledIndices[rand]; shuffledIndices[rand] = tmp; } currentShuffleIndex = 0; }
        private void ToggleMusic() { if (isPlaying) StopMusic(); else PlayMusic(); }
        private void PlayMusic() { if (musicPlaylist.Count == 0) return; AudioClip clip = GetCurrentSong(); if (audioSource != null && clip != null) { audioSource.clip = clip; audioSource.Play(); isPlaying = true; UpdateVisualFeedback(); } }
        private void StopMusic() { if (audioSource != null) { audioSource.Stop(); isPlaying = false; UpdateVisualFeedback(); } }
        private void PlayNextSong() { if (musicPlaylist.Count == 0) return; if (shufflePlaylist) currentShuffleIndex = (currentShuffleIndex + 1) % shuffledIndices.Count; else currentSongIndex = (currentSongIndex + 1) % musicPlaylist.Count; if (isPlaying) PlayMusic(); }
        private AudioClip GetCurrentSong() { if (musicPlaylist.Count == 0) return null; if (shufflePlaylist && currentShuffleIndex < shuffledIndices.Count) return musicPlaylist[shuffledIndices[currentShuffleIndex]]; if (!shufflePlaylist && currentSongIndex < musicPlaylist.Count) return musicPlaylist[currentSongIndex]; return null; }
        private void UpdateVisualFeedback() { if (indicatorRenderer != null) indicatorRenderer.material.color = isPlaying ? activeColor : inactiveColor; }
        
        private void OnDrawGizmosSelected() 
        { 
            Gizmos.color = Color.yellow; 
            Gizmos.DrawWireSphere(transform.position, interactionDistance); 
        }

        // Public metotlar...
        public void AddSongToPlaylist(AudioClip song) { if (song != null && !musicPlaylist.Contains(song)) { musicPlaylist.Add(song); InitializePlaylist(); } }
        public void RemoveSongFromPlaylist(AudioClip song) { if (musicPlaylist.Contains(song)) { musicPlaylist.Remove(song); InitializePlaylist(); } }
        public void SetPlaylist(List<AudioClip> newPlaylist) { musicPlaylist = newPlaylist; InitializePlaylist(); }
        public bool IsMusicPlaying() => isPlaying;
    }
}