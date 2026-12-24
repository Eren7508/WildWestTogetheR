using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market
{
    public enum DayPhase
    {
        Morning,
        Sunset,
        Night,
    }

    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField] private float fullDaySeconds = 30f;

        [Header("Sun")]
        [SerializeField] private Light sun;
        [SerializeField] private Vector3 sunEulerAtMorning = new(25f, 30f, 0f);
        [SerializeField] private Vector3 sunEulerAtSunset = new(2f, 200f, 0f);
        [SerializeField] private Vector3 sunEulerAtNight = new(-35f, 330f, 0f);

        [Header("Lighting")]
        [SerializeField] private Gradient sunColorOverDay = DefaultSunGradient();
        [SerializeField] private AnimationCurve sunIntensityOverDay = DefaultIntensityCurve();
        [SerializeField] private Gradient ambientColorOverDay = DefaultAmbientGradient();
        [SerializeField] private AnimationCurve ambientIntensityOverDay = DefaultAmbientIntensityCurve();

        [Header("Night Lights")]
        [SerializeField] private List<Light> nightLights = new();
        [SerializeField] private float minNightLightDelaySeconds = 2f;
        [SerializeField] private float maxNightLightDelaySeconds = 8f;
        [SerializeField] private float minFlickerDuration = 1f;
        [SerializeField] private float maxFlickerDuration = 3f;
        [SerializeField] private float minFlickerSpeed = 0.05f;
        [SerializeField] private float maxFlickerSpeed = 0.15f;
        [SerializeField, Range(0f, 1f)] private float instantActivationChance = 0.5f;

        [Header("Time")]
        [SerializeField] private bool playOnStart = true;
        [SerializeField, Range(0f, 1f)] private float normalizedTime;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip morningLoop;
        [SerializeField] private AudioClip nightLoop;
        [Range(0f, 1f)]
        [SerializeField] private float morningLoopVolume = 0.45f;
        [Range(0f, 1f)]
        [SerializeField] private float nightLoopVolume = 0.65f;
        [SerializeField] private float randomIntervalSeconds = 10f;
        [Range(0f, 1f)]
        [SerializeField] private float morningRandomChance = 0.2f;
        [SerializeField] private List<AudioClip> morningRandomClips = new();
        [Range(0f, 1f)]
        [SerializeField] private float nightRandomChance = 0.06f;
        [SerializeField] private List<AudioClip> nightRandomClips = new();
        [Range(0f, 1f)]
        [SerializeField] private float randomClipVolumeScale = 0.25f;
        [SerializeField] private float nightRandomCooldownSeconds = 35f;

        [Header("Day End Report")]
        [SerializeField] private bool showDayEndReport = true;
        [SerializeField] private float rentUsd = 1000f;
        [SerializeField] private AudioClip dayEndClip;

        private bool playing;
        private DayPhase lastPhase;
        private float nextRandomTime;
        private float lastNightRandomPlayTime = -999f;
        private float nightStartTime;
        private Dictionary<Light, LightController> lightControllers = new();
        private bool dayEndReportVisible;
        private Rect dayEndWindowRect = new(0f, 0f, 520f, 240f);
        private MarketPaymentUI.DayEndReport lastDayEndReport;

        [System.Serializable]
        private class LightController
        {
            public Light light;
            public float originalIntensity;
            public float activationDelay;
            public float flickerDuration;
            public float flickerSpeed;
            public bool shouldFlicker;
            public bool isActivated;
            public float activationStartTime;
            public float flickerStartTime;
        }

        public static DayNightCycle Instance { get; private set; }

        public float NormalizedTime
        {
            get => normalizedTime;
            set => normalizedTime = Mathf.Repeat(value, 1f);
        }

        public DayPhase CurrentPhase
        {
            get
            {
                if (normalizedTime < 1f / 3f) return DayPhase.Morning;
                if (normalizedTime < 2f / 3f) return DayPhase.Sunset;
                return DayPhase.Night;
            }
        }

        private void Awake()
        {
            Instance = this;

            if (sun == null)
            {
                sun = RenderSettings.sun;
            }

            if (sun == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l != null && l.type == LightType.Directional)
                    {
                        sun = l;
                        break;
                    }
                }
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
            if (audioSource != null && audioSource.outputAudioMixerGroup == null)
            {
                audioSource.outputAudioMixerGroup = MarketSfxPlayer.GetMixerGroup("Ambience");
            }

            playing = playOnStart;
            lastPhase = CurrentPhase;
            ApplyPhaseAudio(lastPhase, true);
            nextRandomTime = Time.time + Mathf.Max(0.1f, randomIntervalSeconds);
            
            // Initialize individual light controllers
            lightControllers.Clear();
            foreach (Light nightLight in nightLights)
            {
                if (nightLight != null)
                {
                    var controller = new LightController
                    {
                        light = nightLight,
                        originalIntensity = nightLight.intensity,
                        activationDelay = Random.Range(minNightLightDelaySeconds, maxNightLightDelaySeconds),
                        flickerDuration = Random.Range(minFlickerDuration, maxFlickerDuration),
                        flickerSpeed = Random.Range(minFlickerSpeed, maxFlickerSpeed),
                        shouldFlicker = Random.value > instantActivationChance,
                        isActivated = false,
                        activationStartTime = 0,
                        flickerStartTime = 0
                    };
                    lightControllers[nightLight] = controller;
                    nightLight.enabled = false;
                }
            }
            
            Apply();
        }

        private void Update()
        {
            if (!playing) return;
            if (fullDaySeconds <= 0.01f) return;

            normalizedTime = Mathf.Repeat(normalizedTime + (Time.deltaTime / fullDaySeconds), 1f);
            Apply();

            DayPhase phase = CurrentPhase;
            if (phase != lastPhase)
            {
                lastPhase = phase;
                ApplyPhaseAudio(phase, false);

                if (showDayEndReport && phase == DayPhase.Night)
                {
                    lastDayEndReport = MarketPaymentUI.FinalizeDayEndReport(rentUsd);
                    dayEndReportVisible = true;
                    PlayDayEndSound();
                }
                
                // Handle night light activation
                if (phase == DayPhase.Night)
                {
                    nightStartTime = Time.time;
                    // Reset all light controllers for new night
                    foreach (var controller in lightControllers.Values)
                    {
                        controller.isActivated = false;
                        controller.activationStartTime = 0;
                        controller.flickerStartTime = 0;
                        controller.shouldFlicker = Random.value > instantActivationChance;
                        controller.activationDelay = Random.Range(minNightLightDelaySeconds, maxNightLightDelaySeconds);
                        controller.flickerDuration = Random.Range(minFlickerDuration, maxFlickerDuration);
                        controller.flickerSpeed = Random.Range(minFlickerSpeed, maxFlickerSpeed);
                    }
                }
                else
                {
                    // Deactivate all lights when night ends
                    foreach (var controller in lightControllers.Values)
                    {
                        if (controller.light != null)
                        {
                            controller.light.enabled = false;
                        }
                        controller.isActivated = false;
                    }
                }
            }

            if (Time.time >= nextRandomTime)
            {
                nextRandomTime = Time.time + Mathf.Max(0.1f, randomIntervalSeconds);
                TryPlayRandomClip(phase);
            }

            if (dayEndReportVisible)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    dayEndReportVisible = false;
                }
            }
        }

        private void OnGUI()
        {
            if (!dayEndReportVisible) return;

            if (MarketMenuFlow.Instance != null &&
                !string.IsNullOrWhiteSpace(MarketMenuFlow.Instance.MenuSceneName) &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MarketMenuFlow.Instance.MenuSceneName)
            {
                return;
            }

            float w = dayEndWindowRect.width;
            float h = dayEndWindowRect.height;
            dayEndWindowRect.x = (Screen.width - w) * 0.5f;
            dayEndWindowRect.y = (Screen.height - h) * 0.5f;
            dayEndWindowRect = GUI.Window(991823, dayEndWindowRect, DrawDayEndWindow, "Gün Sonu");
        }

        private void DrawDayEndWindow(int id)
        {
            GUILayout.BeginVertical();
            GUILayout.Label($"Gün içinde kasaya giren: {lastDayEndReport.IncomeUsd:0.##} USD");
            GUILayout.Space(6);
            GUILayout.Label("Giderler");
            GUILayout.Label($"- Üretim masası: {lastDayEndReport.ProductionSpendUsd:0.##} USD");
            GUILayout.Label($"- Kira: {lastDayEndReport.RentUsd:0.##} USD");
            GUILayout.Space(10);
            GUILayout.Label($"Gün sonu toplam para: {lastDayEndReport.CashAfterRentUsd:0.##} USD");
            GUILayout.Space(10);
            GUILayout.Label("E: Kapat");
            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        public void Play()
        {
            playing = true;
        }

        public void Pause()
        {
            playing = false;
        }

        
        private void Apply()
        {
            float t = normalizedTime;

            if (sun != null)
            {
                sun.color = sunColorOverDay.Evaluate(t);
                sun.intensity = Mathf.Max(0f, sunIntensityOverDay.Evaluate(t));
                sun.transform.rotation = GetSunRotation(t);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColorOverDay.Evaluate(t);
            RenderSettings.ambientIntensity = Mathf.Max(0f, ambientIntensityOverDay.Evaluate(t));

            // Handle individual night lights activation with delay and flicker
            if (CurrentPhase == DayPhase.Night)
            {
                float timeSinceNightStart = Time.time - nightStartTime;
                
                foreach (var controller in lightControllers.Values)
                {
                    if (controller.light == null || controller.isActivated) continue;
                    
                    if (timeSinceNightStart >= controller.activationDelay)
                    {
                        if (!controller.shouldFlicker)
                        {
                            // Instant activation
                            controller.light.enabled = true;
                            controller.light.intensity = controller.originalIntensity;
                            controller.isActivated = true;
                        }
                        else
                        {
                            // Start flickering
                            if (controller.flickerStartTime == 0)
                            {
                                controller.flickerStartTime = Time.time;
                                controller.light.enabled = true;
                            }
                            
                            // Apply flicker effect
                            float flickerTime = Time.time - controller.flickerStartTime;
                            if (flickerTime < controller.flickerDuration)
                            {
                                float flickerValue = Mathf.PingPong(flickerTime / controller.flickerSpeed, 1f);
                                controller.light.intensity = controller.originalIntensity * flickerValue;
                            }
                            else
                            {
                                // Flickering complete, set final intensity
                                controller.light.intensity = controller.originalIntensity;
                                controller.isActivated = true;
                            }
                        }
                    }
                }
            }
        }

        private void PlayDayEndSound()
        {
            if (dayEndClip != null)
            {
                if (audioSource != null)
                {
                    audioSource.PlayOneShot(dayEndClip);
                }
                return;
            }

            string clipFilter = lastDayEndReport.IncomeUsd > 0.01f
                ? "sold_western_guitar_slide"
                : "not_sold_negative_guitar_tone";

            MarketSfxPlayer.Play2D(
                "03_Satis_Sale_Feedback",
                clipFilter,
                volume: 0.8f,
                minPitch: 0.98f,
                maxPitch: 1.02f,
                cooldownKey: "day_end_sound",
                cooldownSeconds: 1.0f);
        }

        private void ApplyPhaseAudio(DayPhase phase, bool immediate)
        {
            if (audioSource == null) return;

            AudioClip clip = null;
            bool loop = true;
            float targetVolume = 1f;

            if (phase == DayPhase.Morning)
            {
                clip = morningLoop;
                targetVolume = Mathf.Clamp01(morningLoopVolume);
            }
            else if (phase == DayPhase.Night)
            {
                clip = nightLoop;
                targetVolume = Mathf.Clamp01(nightLoopVolume);
            }

            if (clip == null) return;
            audioSource.volume = targetVolume;
            if (audioSource.clip == clip && audioSource.loop == loop && audioSource.isPlaying) return;

            audioSource.clip = clip;
            audioSource.loop = loop;
            if (immediate)
            {
                audioSource.Play();
            }
            else
            {
                audioSource.Play();
            }
        }

        private void TryPlayRandomClip(DayPhase phase)
        {
            if (audioSource == null) return;
            if (!audioSource.isPlaying) return;

            List<AudioClip> list = null;
            float chance = 0f;

            if (phase == DayPhase.Morning)
            {
                list = morningRandomClips;
                chance = morningRandomChance;
            }
            else if (phase == DayPhase.Night)
            {
                if (Time.time - lastNightRandomPlayTime < Mathf.Max(0f, nightRandomCooldownSeconds)) return;
                list = nightRandomClips;
                chance = Mathf.Min(nightRandomChance, 0.08f);
            }
            else
            {
                return;
            }

            if (list == null || list.Count == 0) return;
            if (Random.value > chance) return;

            AudioClip clip = list[Random.Range(0, list.Count)];
            if (clip == null) return;

            if (phase == DayPhase.Night)
            {
                lastNightRandomPlayTime = Time.time;
            }

            audioSource.PlayOneShot(clip, Mathf.Clamp01(randomClipVolumeScale));
        }

        private Quaternion GetSunRotation(float t)
        {
            float a = 1f / 3f;
            float b = 2f / 3f;

            if (t < a)
            {
                float u = Mathf.InverseLerp(0f, a, t);
                return Quaternion.Slerp(Quaternion.Euler(sunEulerAtMorning), Quaternion.Euler(sunEulerAtSunset), u);
            }

            if (t < b)
            {
                float u = Mathf.InverseLerp(a, b, t);
                return Quaternion.Slerp(Quaternion.Euler(sunEulerAtSunset), Quaternion.Euler(sunEulerAtNight), u);
            }

            float v = Mathf.InverseLerp(b, 1f, t);
            return Quaternion.Slerp(Quaternion.Euler(sunEulerAtNight), Quaternion.Euler(sunEulerAtMorning), v);
        }

        private static Gradient DefaultSunGradient()
        {
            Gradient g = new();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.85f), 0f),
                    new GradientColorKey(new Color(1f, 0.55f, 0.25f), 1f / 3f),
                    new GradientColorKey(new Color(0.45f, 0.55f, 1f), 2f / 3f),
                    new GradientColorKey(new Color(1f, 0.95f, 0.85f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f),
                }
            );
            return g;
        }

        private static AnimationCurve DefaultIntensityCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1.15f),
                new Keyframe(1f / 3f, 0.9f),
                new Keyframe(2f / 3f, 0.2f),
                new Keyframe(1f, 1.15f)
            );
        }

        private static Gradient DefaultAmbientGradient()
        {
            Gradient g = new();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.55f, 0.6f, 0.7f), 0f),
                    new GradientColorKey(new Color(0.9f, 0.5f, 0.35f), 1f / 3f),
                    new GradientColorKey(new Color(0.12f, 0.14f, 0.22f), 2f / 3f),
                    new GradientColorKey(new Color(0.55f, 0.6f, 0.7f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f),
                }
            );
            return g;
        }

        private static AnimationCurve DefaultAmbientIntensityCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f / 3f, 0.85f),
                new Keyframe(2f / 3f, 0.35f),
                new Keyframe(1f, 1f)
            );
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
