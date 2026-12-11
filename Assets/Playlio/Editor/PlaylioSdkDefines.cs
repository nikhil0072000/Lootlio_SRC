using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

namespace Playlio.EditorTools
{
    /// <summary>
    /// Keeps the FACEBOOK_SDK scripting define in step with the Facebook SDK for Unity:
    /// added for Android, iOS and Standalone when the Facebook.Unity.FB type exists, removed when it does not.
    /// This lets the code compile before and after the SDK is imported (Assets > Import Package).
    /// </summary>
    [InitializeOnLoad]
    public static class PlaylioSdkDefines
    {
        public const string FacebookSymbol = "FACEBOOK_SDK";

        private static readonly NamedBuildTarget[] Targets =
        {
            NamedBuildTarget.Android,
            NamedBuildTarget.iOS,
            NamedBuildTarget.Standalone
        };

        static PlaylioSdkDefines()
        {
            EditorApplication.delayCall += Sync;
        }

        [MenuItem("Playlio/Refresh SDK Defines")]
        public static void Sync()
        {
            bool present = FacebookSdkPresent();
            foreach (NamedBuildTarget target in Targets)
            {
                string current = PlayerSettings.GetScriptingDefineSymbols(target);
                string updated = UpdateDefines(current, FacebookSymbol, present);
                if (!string.Equals(current, updated, StringComparison.Ordinal))
                    PlayerSettings.SetScriptingDefineSymbols(target, updated);
            }
        }

        public static bool FacebookSdkPresent()
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetType("Facebook.Unity.FB", false) != null)
                    return true;
            }
            return false;
        }

        /// <summary>Adds or removes one symbol in a ';'-separated define list; keeps the others in order.</summary>
        public static string UpdateDefines(string current, string symbol, bool present)
        {
            var symbols = new List<string>();
            foreach (string raw in (current ?? string.Empty).Split(';'))
            {
                string item = raw.Trim();
                if (item.Length == 0 || symbols.Contains(item))
                    continue;
                if (item == symbol && !present)
                    continue;
                symbols.Add(item);
            }
            if (present && !symbols.Contains(symbol))
                symbols.Add(symbol);
            return string.Join(";", symbols);
        }
    }
}
