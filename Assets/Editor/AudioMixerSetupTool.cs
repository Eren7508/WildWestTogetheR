using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace Market.EditorTools
{
    public static class AudioMixerSetupTool
    {
        private const string MixerFolder = "Assets/Resources/Audio";
        private const string MixerAssetPath = "Assets/Resources/Audio/GameAudioMixer.mixer";

        [MenuItem("Tools/WildWest/Setup Audio Mixer")]
        public static void SetupAudioMixer()
        {
            if (!Directory.Exists(MixerFolder))
            {
                Directory.CreateDirectory(MixerFolder);
                AssetDatabase.Refresh();
            }

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath);
            if (mixer == null)
            {
                mixer = CreateMixerViaReflection(MixerAssetPath);
            }

            if (mixer == null)
            {
                EditorUtility.DisplayDialog(
                    "AudioMixer Setup",
                    "Could not auto-create GameAudioMixer.mixer via internal API.\n\n" +
                    "Please right-click in Project -> Assets/Resources/Audio -> Create -> Audio Mixer, " +
                    "name it 'GameAudioMixer', add 'Music', 'SFX', and 'Ambience' groups, then run this menu item again.",
                    "OK");
                return;
            }

            EnsureGroupsExist(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int routedCount = RouteSceneAudioSources(mixer);
            EditorSceneManager.MarkAllScenesDirty();

            Debug.Log($"[AudioMixerSetupTool] GameAudioMixer ready at '{MixerAssetPath}'. Routed {routedCount} AudioSource(s) in open scenes.");
            EditorUtility.DisplayDialog(
                "AudioMixer Setup Complete",
                $"GameAudioMixer is ready at:\n{MixerAssetPath}\n\n" +
                $"Groups: Master -> Music, SFX, Ambience\n" +
                $"Routed {routedCount} AudioSource(s) in open scene(s).\n\n" +
                "Don't forget to Save Scene (Ctrl+S)!",
                "OK");
        }

        private static AudioMixer CreateMixerViaReflection(string assetPath)
        {
            Type controllerType = FindType("UnityEditor.Audio.AudioMixerController");
            if (controllerType == null) return null;

            MethodInfo createMethod = controllerType.GetMethod(
                "CreateMixerControllerAtPath",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            if (createMethod != null)
            {
                object created = createMethod.Invoke(null, new object[] { assetPath });
                return created as AudioMixer;
            }

            return null;
        }

        private static void EnsureGroupsExist(AudioMixer mixer)
        {
            Type controllerType = mixer.GetType();
            PropertyInfo masterProp = controllerType.GetProperty("masterGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object masterGroup = masterProp != null ? masterProp.GetValue(mixer) : null;
            if (masterGroup == null) return;

            MethodInfo createGroupMethod = controllerType.GetMethod("CreateNewGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            MethodInfo addChildMethod = controllerType.GetMethod("AddChildToParent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (createGroupMethod == null || addChildMethod == null) return;

            string[] requiredGroups = { "Music", "SFX", "Ambience" };
            foreach (string groupName in requiredGroups)
            {
                AudioMixerGroup[] existing = mixer.FindMatchingGroups(groupName);
                if (existing != null && existing.Length > 0) continue;

                object newGroup = createGroupMethod.Invoke(mixer, new object[] { groupName, false });
                if (newGroup != null)
                {
                    addChildMethod.Invoke(mixer, new object[] { newGroup, masterGroup });
                }
            }
        }

        private static int RouteSceneAudioSources(AudioMixer mixer)
        {
            AudioMixerGroup musicGroup = FindGroup(mixer, "Music");
            AudioMixerGroup sfxGroup = FindGroup(mixer, "SFX");
            AudioMixerGroup ambienceGroup = FindGroup(mixer, "Ambience");

            AudioSource[] sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;

            foreach (AudioSource src in sources)
            {
                if (src == null) continue;

                AudioMixerGroup target = sfxGroup;
                if (src.GetComponent<MarketMusicPlayer>() != null && musicGroup != null)
                {
                    target = musicGroup;
                }
                else if (src.GetComponent<DayNightCycle>() != null && ambienceGroup != null)
                {
                    target = ambienceGroup;
                }

                if (target != null && src.outputAudioMixerGroup != target)
                {
                    Undo.RecordObject(src, "Route AudioSource to Mixer Group");
                    src.outputAudioMixerGroup = target;
                    EditorUtility.SetDirty(src);
                    count++;
                }
            }

            return count;
        }

        private static AudioMixerGroup FindGroup(AudioMixer mixer, string name)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups(name);
            return (groups != null && groups.Length > 0) ? groups[0] : null;
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName);
                if (t != null) return t;
            }
            return null;
        }
    }
}
