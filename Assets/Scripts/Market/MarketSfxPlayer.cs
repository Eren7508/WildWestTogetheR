using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Market
{
    /// <summary>
    /// Lightweight, fault-tolerant SFX helper that loads clips from Resources/Sounds
    /// and plays 2D or 3D one-shots without requiring manual Inspector wiring.
    /// </summary>
    public static class MarketSfxPlayer
    {
        private static readonly Dictionary<string, AudioClip[]> FolderCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, float> LastPlayedTime = new(StringComparer.OrdinalIgnoreCase);
        private static AudioSource shared2DSource;
        private static AudioMixer cachedMixer;
        private static bool mixerLookupAttempted;

        public static AudioMixerGroup GetMixerGroup(string groupName)
        {
            if (string.IsNullOrWhiteSpace(groupName)) return null;
            if (!mixerLookupAttempted)
            {
                mixerLookupAttempted = true;
                cachedMixer = Resources.Load<AudioMixer>("Audio/GameAudioMixer");
            }
            if (cachedMixer == null) return null;

            AudioMixerGroup[] groups = cachedMixer.FindMatchingGroups(groupName);
            return (groups != null && groups.Length > 0) ? groups[0] : null;
        }

        public static AudioClip[] LoadFolder(string folderName)
        {
            if (string.IsNullOrWhiteSpace(folderName)) return Array.Empty<AudioClip>();
            if (FolderCache.TryGetValue(folderName, out AudioClip[] cached) && cached != null)
            {
                return cached;
            }

            AudioClip[] loaded = Resources.LoadAll<AudioClip>($"Sounds/{folderName}");
            if (loaded == null) loaded = Array.Empty<AudioClip>();
            FolderCache[folderName] = loaded;
            return loaded;
        }

        public static AudioClip GetRandomClip(string folderName, string nameContains = null)
        {
            AudioClip[] clips = LoadFolder(folderName);
            if (clips == null || clips.Length == 0) return null;

            if (string.IsNullOrWhiteSpace(nameContains))
            {
                return clips[UnityEngine.Random.Range(0, clips.Length)];
            }

            List<AudioClip> matches = new();
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip c = clips[i];
                if (c != null && c.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matches.Add(c);
                }
            }

            if (matches.Count == 0) return null;
            return matches[UnityEngine.Random.Range(0, matches.Count)];
        }

        public static bool CanPlayWithCooldown(string cooldownKey, float cooldownSeconds)
        {
            if (string.IsNullOrWhiteSpace(cooldownKey) || cooldownSeconds <= 0f) return true;
            float now = Time.unscaledTime;
            if (LastPlayedTime.TryGetValue(cooldownKey, out float last) && (now - last) < cooldownSeconds)
            {
                return false;
            }
            LastPlayedTime[cooldownKey] = now;
            return true;
        }

        public static void Play2D(
            string folderName,
            string nameContains = null,
            float volume = 0.85f,
            float minPitch = 0.96f,
            float maxPitch = 1.04f,
            string cooldownKey = null,
            float cooldownSeconds = 0f)
        {
            AudioClip clip = GetRandomClip(folderName, nameContains);
            if (clip == null) return;
            if (!CanPlayWithCooldown(cooldownKey, cooldownSeconds)) return;

            AudioSource src = Ensure2DSource();
            if (src == null) return;

            src.pitch = UnityEngine.Random.Range(minPitch, maxPitch);
            if (src.outputAudioMixerGroup == null)
            {
                src.outputAudioMixerGroup = GetMixerGroup("SFX");
            }
            src.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public static void PlayAtPoint(
            Vector3 position,
            string folderName,
            string nameContains = null,
            float volume = 0.85f,
            float minDistance = 6f,
            float maxDistance = 35f,
            float minPitch = 0.95f,
            float maxPitch = 1.05f,
            string cooldownKey = null,
            float cooldownSeconds = 0f)
        {
            AudioClip clip = GetRandomClip(folderName, nameContains);
            if (clip == null) return;
            if (!CanPlayWithCooldown(cooldownKey, cooldownSeconds)) return;

            GameObject go = new($"SFX_{clip.name}");
            go.transform.position = position;
            AudioSource src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0.65f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = Mathf.Max(0.1f, minDistance);
            src.maxDistance = Mathf.Max(src.minDistance + 1f, maxDistance);
            src.volume = Mathf.Clamp01(volume);
            src.pitch = UnityEngine.Random.Range(minPitch, maxPitch);
            src.playOnAwake = false;
            src.outputAudioMixerGroup = GetMixerGroup("SFX");
            src.clip = clip;
            src.Play();

            float life = clip.length / Mathf.Max(0.1f, Mathf.Abs(src.pitch));
            UnityEngine.Object.Destroy(go, life + 0.1f);
        }

        private static AudioSource Ensure2DSource()
        {
            if (shared2DSource != null) return shared2DSource;

            GameObject go = new("MarketSfx2D");
            UnityEngine.Object.DontDestroyOnLoad(go);
            shared2DSource = go.AddComponent<AudioSource>();
            shared2DSource.spatialBlend = 0f;
            shared2DSource.playOnAwake = false;
            shared2DSource.loop = false;
            shared2DSource.outputAudioMixerGroup = GetMixerGroup("SFX");
            return shared2DSource;
        }
    }
}
