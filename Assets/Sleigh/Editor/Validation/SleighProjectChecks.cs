#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sleigh.Editor
{
    public static class SleighProjectChecks
    {
        [MenuItem("Sleigh/Verify Project Integrity")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before verifying scene assets.");
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Save scene changes before verifying scene assets, or run in an isolated batch project.");
            var previousActive = SceneManager.GetActiveScene();
            var opened = new List<Scene>();
            var buildScenes = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            int objects = 0, scenes = 0, prefabs = 0;
            try
            {
                foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    string absoluteScene = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
                    if (!File.Exists(absoluteScene)) throw new InvalidOperationException("Missing scene: " + path);
                    var scene = SceneManager.GetSceneByPath(path);
                    if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene); }
                    foreach (var root in scene.GetRootGameObjects()) objects += VerifyHierarchy(root);
                    if (buildScenes.Contains(path))
                    {
                        var stage = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SleighStage>(true)).Single();
                        Require(stage.canvas && stage.audioPlayer && stage.viewport, "baked stage bindings");
                        Require(stage.views.All(v => v.background && v.world && v.ui), "all baked screen layers");
                        VerifyTitlePreview(stage);
                        Require(stage.audioPlayer.musicSources.Length == 4 && stage.audioPlayer.musicSources.All(s => s), "prebuilt music channels");
                        var pool = stage.audioPlayer.effectVoices;
                        Require(pool.Length >= SleighAudio.MaxEffects && pool.All(s => s && !s.playOnAwake)
                            && pool.Distinct().Count() == pool.Length, "distinct prebuilt effect voices");
                    }
                    scenes++;
                }
                foreach (string key in new[] { "Sleigh/Prefabs/GameRoot", "Sleigh/Prefabs/ActorView", "Sleigh/Prefabs/GiftView" })
                {
                    var prefab = Resources.Load<GameObject>(key);
                    Require(prefab, "prefab resource " + key);
                    if (key == "Sleigh/Prefabs/GameRoot") VerifyTitlePreview(prefab.GetComponentInChildren<SleighStage>(true));
                    objects += VerifyHierarchy(prefab); prefabs++;
                }
                var bank = Resources.Load<SleighAudioBank>("Sleigh/Audio/AudioBank");
                Require(bank && bank.version == SleighSoundBaker.Version, "audio bank version");
                Require(bank.effects.All(e => e.clips.Length > 0 && e.clips.All(c => c)), "all sound effect references");
                Require(bank.music.All(s => s.loop && s.loop.loadType == AudioClipLoadType.CompressedInMemory)
                    && new HashSet<string>(bank.music.Select(s => s.id)).SetEquals(new[] { "menu", "calm", "battle", "boss", "end" }),
                    "five compressed music masters");
                var cues = bank.effects.ToDictionary(e => e.id);
                foreach (var key in "cardHover pick draw seat discard burn shuffle grab play spend hit crit blockHit shatter hurt heal buff death coin relic rare win lose bossRise bossLand bossFall".Split(' '))
                    Require(cues.ContainsKey(key) && cues[key].clips.All(c => c.samples > 0 && c.preloadAudioData),
                        "preloaded cue " + key);
                foreach (var key in "pick draw discard shuffle hit crit hurt shatter death".Split(' '))
                    Require(cues[key].clips.Distinct().Count() >= 3, "distinct takes for " + key);
                Debug.Log($"AUDIO_BANK_PASS: {bank.music.Length} tracks, {cues.Count} cues, {bank.effects.Sum(e => e.clips.Length)} samples.");
                Require(buildScenes.All(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path)), "all enabled build scenes exist");
                Debug.Log($"Project integrity passed: {scenes} scene(s), {buildScenes.Count} enabled build scene(s), {prefabs} resource prefabs, {objects} objects, audio bindings and no missing scripts/references.");
            }
            finally
            {
                if (!previousActive.IsValid() || !previousActive.isLoaded)
                    previousActive = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(previousActive);
                foreach (var scene in opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Check the saved composition before ShowTitle can repair a stale preview.
        static void VerifyTitlePreview(SleighStage stage)
        {
            var title = stage.views.Single(v => v.name == "Title");
            var street = title.background.Find("FestivalLanternStreet");
            var sparks = title.background.GetComponentInChildren<SpringFestivalMenu>(true);
            Require(street && street.gameObject.activeSelf && street.GetComponent<UnityEngine.UI.Image>().sprite &&
                sparks && street.GetSiblingIndex() < sparks.transform.GetSiblingIndex(), "title street behind embers");
            var actors = title.world.GetComponentsInChildren<PixelActorImage>(true).Where(a => a.gameObject.activeSelf).ToArray();
            Require(actors.Length == 2, "two visible title actors");
            foreach (var actor in actors)
                using (var serialized = new SerializedObject(actor))
                    Require(!string.IsNullOrEmpty(serialized.FindProperty("actor").stringValue), "saved title actor key");
            var buttons = title.ui.GetComponentsInChildren<FirecrackerButtonBackground>(true)
                .Where(b => b.transform.parent.gameObject.activeSelf).OrderBy(b => b.tier).ToArray();
            Require(buttons.Select(b => b.tier).SequenceEqual(new[] { 0, 1, 2, 3, 4 }), "saved title button styles");
            Require(buttons[0].rectTransform.rect.width > buttons[1].rectTransform.rect.width &&
                buttons.Skip(2).All(b => b.rectTransform.rect.width < buttons[1].rectTransform.rect.width),
                "saved title button sizes");
        }

        static int VerifyHierarchy(GameObject root)
        {
            int count = 0;
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                count++;
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "missing script on " + transform.name);
                foreach (var component in transform.GetComponents<Component>())
                {
                    if (!component) continue;
                    using (var serialized = new SerializedObject(component))
                    {
                        var property = serialized.GetIterator();
                        while (property.Next(true))
                            if (property.propertyType == SerializedPropertyType.ObjectReference &&
                                property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                                throw new InvalidOperationException("Missing reference: " + transform.name + "/" + property.propertyPath);
                    }
                }
            }
            return count;
        }

        static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("Project integrity: " + message); }

        static void VerifyRuntimeMaterialOwnership()
        {
            var owner = new GameObject("Material ownership verification");
            owner.hideFlags = HideFlags.HideAndDontSave;
            var source = new Material(Shader.Find("Sleigh/UI Pixel Flash"));
            try
            {
                source.SetFloat("_Flash", .25f);
                var root = owner.AddComponent<GameRoot>();
                var method = typeof(GameRoot).GetMethod("ActorMaterial", BindingFlags.Instance | BindingFlags.NonPublic);
                var owned = (Material)method.Invoke(root, new object[] { source });
                Require(owned != source, "runtime material is an instance");
                Require((Material)method.Invoke(root, new object[] { source }) == owned, "material instance reused");
                Require((Material)method.Invoke(root, new object[] { owned }) == owned, "pooled material does not get cloned repeatedly");
                owned.SetFloat("_Flash", .75f);
                Require(source.GetFloat("_Flash") == .25f, "runtime flash does not change the asset");
                // Ordinary MonoBehaviour lifecycle callbacks do not run in Edit Mode.
                typeof(GameRoot).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(root, null);
                Require(!owned, "owned runtime material released on root destruction");
                UnityEngine.Object.DestroyImmediate(owner);
                Debug.Log("Runtime material ownership checks passed: reuse, source isolation and destruction cleanup.");
            }
            finally
            {
                if (owner) UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        // Run against a copied workspace to keep active scenes and PlayerPrefs undisturbed.
        public static void ValidateBatch()
        {
            try
            {
                Verify();
                VerifyRuntimeMaterialOwnership();
                SleighRuleChecks.VerifyTheme();
                SleighRuleChecks.Verify();
                SleighFestivalChecks.Verify();
                SleighActorChecks.Verify();
                SleighViewportChecks.Check();
                SleighTransitionChecks.Check();
                SleighPolishChecks.Verify();
                SleighBattleEffectsChecks.Verify();
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    SleighCardSurfaceChecks.Verify();
                string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs"));
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "ProjectValidationResult.txt"), "PASS: integrity, material ownership, rules, theme, presentation, viewport and transitions.");
                Debug.Log("PROJECT_VALIDATION_PASS");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
                throw;
            }
        }
    }
}
#endif
