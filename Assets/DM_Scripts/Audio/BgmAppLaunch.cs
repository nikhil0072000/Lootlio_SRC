using System.Collections;
using UnityEngine;

namespace DMScripts.Audio
{
    /// <summary>
    /// Starts the game BGM at app launch (during the Loading scene), not only when the Lobby opens.
    /// No scene setup: a tiny temporary host waits for SoundManager to exist, starts the "BGM"
    /// connection once (only if nothing is playing), then destroys itself. Music turned off in
    /// Settings stays off because SoundManager ignores PlayConnection while offTheBGM is set.
    /// </summary>
    public sealed class BgmAppLaunch : MonoBehaviour
    {
        private const float MaxWaitSeconds = 10f;
        private const float SettleSeconds = 0.25f;

        private static bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAppLaunch()
        {
            if (started)
                return;
            started = true;

            var host = new GameObject("BgmAppLaunch");
            DontDestroyOnLoad(host);
            host.AddComponent<BgmAppLaunch>();
        }

        private IEnumerator Start()
        {
            float waited = 0f;
            while (SoundManager.Instance == null && waited < MaxWaitSeconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (SoundManager.Instance != null)
            {
                // Let SoundManager finish its own scene-load handling first, so it does not fade us out.
                yield return new WaitForSecondsRealtime(SettleSeconds);
                GameMain.EnsureBgmPlaying();
            }
            else
            {
                Debug.LogWarning("[BGM] SoundManager was not found at launch - the music will start in the Lobby.");
            }

            Destroy(gameObject);
        }
    }
}
