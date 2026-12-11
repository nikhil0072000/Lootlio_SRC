using System;
using System.Collections.Generic;
using System.IO;
using Lootlio.Api;
using Newtonsoft.Json;
using UnityEngine;

namespace Lootlio.Scores
{
    /// <summary>
    /// Finished runs waiting to be sent (offline, signed out, server down), kept in
    /// Application.persistentDataPath/lootlio_score_queue.json, oldest first, at most 200.
    /// </summary>
    public static class ScoreSyncQueue
    {
        public const int MaxRuns = 200;
        private const string FileName = "lootlio_score_queue.json";

        private static List<ScoreSyncRequest> runs;

        public static int Count => Runs.Count;

        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        private static List<ScoreSyncRequest> Runs
        {
            get
            {
                if (runs == null)
                    runs = Load();
                return runs;
            }
        }

        public static void Add(ScoreSyncRequest run)
        {
            if (run == null)
                return;
            List<ScoreSyncRequest> list = Runs;
            list.Add(run);
            while (list.Count > MaxRuns)
                list.RemoveAt(0);   // drop the oldest when the device has been offline for very long
            Save();
        }

        /// <summary>The oldest run, or null.</summary>
        public static ScoreSyncRequest Peek()
        {
            List<ScoreSyncRequest> list = Runs;
            return list.Count > 0 ? list[0] : null;
        }

        public static void RemoveOldest()
        {
            List<ScoreSyncRequest> list = Runs;
            if (list.Count == 0)
                return;
            list.RemoveAt(0);
            Save();
        }

        /// <summary>Saves a change made to the oldest run (for example a filled-in profile or country).</summary>
        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(Runs, Formatting.None, LootlioJson.Settings));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Lootlio] score queue could not be saved: " + ex.Message);
            }
        }

        private static List<ScoreSyncRequest> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonConvert.DeserializeObject<List<ScoreSyncRequest>>(File.ReadAllText(FilePath), LootlioJson.Settings);
                    if (loaded != null)
                        return loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Lootlio] score queue was unreadable and has been reset: " + ex.Message);
            }
            return new List<ScoreSyncRequest>();
        }
    }
}
