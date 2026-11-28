using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Ensures the persistent StorySystems prefab is instantiated before any scene loads,
    /// allowing any Assignment 3 scene (Menu or Levels 1-3) to be started directly in the Editor.
    /// </summary>
    public static class StoryBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureStorySystems()
        {
            if (StoryStateManager.Instance != null) return;

            GameObject prefab = Resources.Load<GameObject>("StorySystems");
            if (prefab != null)
            {
                GameObject instance = Object.Instantiate(prefab);
                instance.name = "StorySystems";
                Object.DontDestroyOnLoad(instance);
            }
            else
            {
                Debug.LogWarning("[StoryBootstrap] Resources/StorySystems.prefab not found. Run 'Wildlock > Build Assignment 3 Scenes'.");
            }
        }
    }
}
