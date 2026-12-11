using System.Collections;
using UnityEngine;

namespace Lootlio.Api
{
    /// <summary>
    /// One persistent coroutine host for the plain C# Lootlio services (score sync, shop, payments...).
    /// Created on first use; survives scene loads. Also raises app pause/resume for the score queue.
    /// </summary>
    public sealed class LootlioRunner : MonoBehaviour
    {
        private static LootlioRunner instance;

        public static event System.Action Resumed;

        public static LootlioRunner Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("LootlioRunner");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<LootlioRunner>();
                }
                return instance;
            }
        }

        public static Coroutine Run(IEnumerator routine)
        {
            return routine == null ? null : Instance.StartCoroutine(routine);
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
                Resumed?.Invoke();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
