#if UNITY_IOS
using System.IO;
using Playlio.Auth;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace Playlio.EditorTools
{
    /// <summary>
    /// iOS build step for native Google sign-in: adds GIDClientID, GIDServerClientID and the reversed
    /// iOS client ID URL scheme to Info.plist, from Resources/Playlio/auth_config.json "social".
    /// </summary>
    public static class PlaylioIosSignInPostBuild
    {
        [PostProcessBuild(200)]
        public static void OnPostprocessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS)
                return;

            PlaylioAuthConfig config = PlaylioAuthConfig.Load();
            string iosClientId = config.social != null ? config.social.googleIosClientId : string.Empty;
            string webClientId = config.social != null ? config.social.googleWebClientId : string.Empty;
            if (string.IsNullOrEmpty(iosClientId))
            {
                Debug.LogWarning("[Playlio] auth_config.json social.googleIosClientId is empty - Google sign-in "
                    + "will not work in this iOS build.");
                return;
            }

            string plistPath = Path.Combine(pathToBuiltProject, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            PlistElementDict root = plist.root;

            root.SetString("GIDClientID", iosClientId);
            if (!string.IsNullOrEmpty(webClientId))
                root.SetString("GIDServerClientID", webClientId);

            string scheme = ReversedClientId(iosClientId);
            PlistElementArray urlTypes = root["CFBundleURLTypes"] as PlistElementArray ?? root.CreateArray("CFBundleURLTypes");
            if (!HasScheme(urlTypes, scheme))
            {
                PlistElementDict entry = urlTypes.AddDict();
                entry.SetString("CFBundleURLName", "google-sign-in");
                entry.CreateArray("CFBundleURLSchemes").AddString(scheme);
            }

            plist.WriteToFile(plistPath);
        }

        /// <summary>"123-abc.apps.googleusercontent.com" -> "com.googleusercontent.apps.123-abc".</summary>
        public static string ReversedClientId(string clientId)
        {
            string[] parts = (clientId ?? string.Empty).Trim().Split('.');
            System.Array.Reverse(parts);
            return string.Join(".", parts);
        }

        private static bool HasScheme(PlistElementArray urlTypes, string scheme)
        {
            foreach (PlistElement item in urlTypes.values)
            {
                PlistElementDict dict = item as PlistElementDict;
                PlistElementArray schemes = dict != null ? dict["CFBundleURLSchemes"] as PlistElementArray : null;
                if (schemes == null)
                    continue;
                foreach (PlistElement value in schemes.values)
                {
                    if (value is PlistElementString text && text.value == scheme)
                        return true;
                }
            }
            return false;
        }
    }
}
#endif
