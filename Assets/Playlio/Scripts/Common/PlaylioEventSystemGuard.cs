using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Playlio.Common
{
    /// <summary>
    /// Keeps exactly one EventSystem for the code-built Playlio screens.
    /// The game switches its own EventSystem (Loading scene) OFF on purpose during scene changes
    /// and the coin effect to block taps - a disabled one still counts, so no second one is added.
    /// Only when there is no EventSystem at all, one fallback is created; it removes itself as soon
    /// as a loaded scene brings its own. Event-driven (sceneLoaded), never polled.
    /// </summary>
    public sealed class PlaylioEventSystemGuard : MonoBehaviour
    {
        private const string FallbackName = "EventSystem (Playlio)";

        /// <summary>Call when a Playlio screen opens.</summary>
        public static void EnsureExists()
        {
            if (EventSystem.current != null || AnyEventSystem(null))
                return;

            var go = new GameObject(FallbackName);
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();   // legacy Input Manager
            go.AddComponent<PlaylioEventSystemGuard>();
            DontDestroyOnLoad(go);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // a real scene EventSystem arrived: the fallback steps aside
            if (AnyEventSystem(gameObject))
                Destroy(gameObject);
        }

        /// <summary>
        /// True if an EventSystem exists on an active object - its component may be switched off
        /// (the game blocking taps). Leftovers on inactive objects (Game.unity) do not count.
        /// The one on <paramref name="except"/> is ignored.
        /// </summary>
        private static bool AnyEventSystem(GameObject except)
        {
            EventSystem[] all = FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject != except)
                    return true;
            }
            return false;
        }
    }
}
