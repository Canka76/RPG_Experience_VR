using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Small helpers shared by the play mode smoke tests: loading scenes without the build scene list,
    /// creating and unloading throw-away scenes, waiting frames and finding components (inactive ones included).
    /// <para>
    /// Scenes are loaded <b>additively</b> and made active instead of with <c>LoadSceneMode.Single</c>: the test
    /// runner's own (empty) bootstrap scene stays loaded, so a test can always unload exactly the scene it created
    /// and never has to unload the scene that hosts the test runner.
    /// </para>
    /// </summary>
    public static class PlayModeTestUtility
    {
        static int s_FreshSceneCount;

        /// <summary>Yields <paramref name="frameCount"/> frames (lets Awake/Start/Update/LateUpdate run).</summary>
        public static IEnumerator WaitFrames(int frameCount)
        {
            for (var i = 0; i < frameCount; i++)
                yield return null;
        }

        /// <summary>Yields until <paramref name="condition"/> is true or <paramref name="timeoutSeconds"/> (scaled time) have passed.</summary>
        public static IEnumerator WaitUntilOrTimeout(Func<bool> condition, float timeoutSeconds)
        {
            var deadline = Time.time + timeoutSeconds;
            while (!condition() && Time.time < deadline)
                yield return null;
        }

        /// <summary>Creates an empty scene, makes it the active scene (new GameObjects go there) and returns it.</summary>
        public static Scene CreateFreshScene(string label)
        {
            var scene = SceneManager.CreateScene($"K12.6 {label} {++s_FreshSceneCount}");
            SceneManager.SetActiveScene(scene);
            return scene;
        }

        /// <summary>
        /// Loads the scene asset at <paramref name="assetPath"/> additively in play mode without it being in the
        /// build scene list, then makes it the active scene. Ignores the test outside the Editor or when the asset is missing.
        /// </summary>
        public static IEnumerator LoadSceneAdditive(string assetPath)
        {
#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(assetPath) == null)
                Assert.Ignore($"Scene '{assetPath}' does not exist. Create it with 'LightSouls/Setup/Create Interaction Test Scene'.");

            var loading = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                assetPath, new LoadSceneParameters(LoadSceneMode.Additive));
            Assert.IsNotNull(loading, $"Loading '{assetPath}' did not start.");

            while (!loading.isDone)
                yield return null;

            var scene = SceneManager.GetSceneByPath(assetPath);
            Assert.IsTrue(scene.IsValid() && scene.isLoaded, $"'{assetPath}' was not loaded.");
            SceneManager.SetActiveScene(scene);
#else
            Assert.Ignore("Loading scenes by asset path needs the Unity Editor.");
            yield break;
#endif
        }

        /// <summary>Unloads <paramref name="scene"/> if it is loaded and waits until Unity has finished (OnDestroy has run).</summary>
        public static IEnumerator UnloadScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                yield break;

            var unloading = SceneManager.UnloadSceneAsync(scene);
            while (unloading != null && !unloading.isDone)
                yield return null;
        }

        /// <summary>All components of type <typeparamref name="T"/> in <paramref name="scene"/>, inactive ones included.</summary>
        public static List<T> FindAllInScene<T>(Scene scene) where T : Component
        {
            var found = new List<T>();
            if (!scene.IsValid() || !scene.isLoaded)
                return found;

            foreach (var root in scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<T>(true));

            return found;
        }

        /// <summary>All components of type <typeparamref name="T"/> in every loaded scene (DontDestroyOnLoad included), inactive ones included.</summary>
        public static T[] FindAllLoaded<T>() where T : Object =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        /// <summary>Loads an asset in the Editor; ignores the test when it is missing (e.g. not generated yet) or outside the Editor.</summary>
        public static T LoadAssetOrIgnore<T>(string assetPath, string howToCreate) where T : Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
                Assert.Ignore($"'{assetPath}' does not exist. {howToCreate}");

            return asset;
#else
            Assert.Ignore($"Loading '{assetPath}' needs the Unity Editor.");
            return null;
#endif
        }

        /// <summary>Destroys every live object of type <typeparamref name="T"/> (e.g. DontDestroyOnLoad leftovers of a failed test).</summary>
        public static void DestroyAllLoaded<T>() where T : Component
        {
            foreach (var component in FindAllLoaded<T>())
                Object.Destroy(component.gameObject);
        }
    }
}
