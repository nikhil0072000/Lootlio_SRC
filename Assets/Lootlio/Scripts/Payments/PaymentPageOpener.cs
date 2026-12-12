using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Collections;
using System.Runtime.InteropServices;
using Lootlio.Api;
#endif

namespace Lootlio.Payments
{
    /// <summary>
    /// Opens the payment page (https only). WebGL shows a real HTML link above the game, because a browser
    /// blocks a new tab that is not opened by a click; other platforms use the system browser.
    /// </summary>
    public static class PaymentPageOpener
    {
        public static bool IsSafe(string url)
        {
            Uri parsed;
            return !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out parsed)
                && parsed.Scheme == Uri.UriSchemeHttps;
        }

        /// <summary>done(true) when the page was opened; done(false) when the link is not safe or the player cancels.</summary>
        public static void Open(string url, Action<bool> done)
        {
            if (!IsSafe(url))
            {
                Debug.LogWarning("[Lootlio] payment page is not https - not opened.");
                done?.Invoke(false);
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            PlaylioWeb_PaymentStart(url);
            LootlioRunner.Run(WaitForClick(done));
#else
            Application.OpenURL(url);
            done?.Invoke(true);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private const int StateWaiting = 0;
        private const int StateOpened = 1;

        private static IEnumerator WaitForClick(Action<bool> done)
        {
            int state;
            while ((state = PlaylioWeb_PaymentState()) == StateWaiting)
                yield return null;
            done?.Invoke(state == StateOpened);
        }

        [DllImport("__Internal")]
        private static extern void PlaylioWeb_PaymentStart(string url);

        [DllImport("__Internal")]
        private static extern int PlaylioWeb_PaymentState();
#endif
    }
}
