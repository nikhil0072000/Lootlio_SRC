using System;
using System.Collections.Generic;
using UnityEngine;

namespace Playlio.Profiles
{
    /// <summary>
    /// One player profile inside an account ("Who's watching?").
    /// Server fields (Lootlio /api/v1/player/profiles): id, displayName (kept here as "name"),
    /// username, age (4-120, 0 = not set), gender, avatarUrl, region, isActive.
    /// colorIndex and isKids are local display choices of this game.
    /// </summary>
    [Serializable]
    public class PlayerProfile
    {
        public string id;
        public string name;
        public string username;
        public int age;
        public string gender;
        public string avatarUrl;
        public string region;
        public bool isActive;
        public int colorIndex;
        public bool isKids;

        public PlayerProfile Copy()
        {
            return new PlayerProfile
            {
                id = id,
                name = name,
                username = username,
                age = age,
                gender = gender,
                avatarUrl = avatarUrl,
                region = region,
                isActive = isActive,
                colorIndex = colorIndex,
                isKids = isKids,
            };
        }

        /// <summary>"11 · Female" style summary for tiles ("" when neither is set).</summary>
        public string Summary()
        {
            string ageText = age > 0 ? age.ToString() : string.Empty;
            string genderText = ProfileGender.Label(gender);
            if (ageText.Length > 0 && genderText.Length > 0)
                return ageText + " · " + genderText;
            return ageText.Length > 0 ? ageText : genderText;
        }
    }

    /// <summary>The gender values the API accepts, with labels for the UI.</summary>
    public static class ProfileGender
    {
        public const int MinAge = 4;
        public const int MaxAge = 120;

        public static readonly string[] Values = { "female", "male", "non_binary", "other", "prefer_not_to_say" };
        public static readonly string[] Labels = { "Female", "Male", "Non-binary", "Other", "Prefer not to say" };

        public static bool IsValid(string value)
        {
            return Array.IndexOf(Values, value) >= 0;
        }

        public static string Label(string value)
        {
            int index = Array.IndexOf(Values, value);
            return index >= 0 ? Labels[index] : string.Empty;
        }

        public static bool IsValidAge(int age)
        {
            return age >= MinAge && age <= MaxAge;
        }
    }

    /// <summary>Internal reply for the profile list: { "players": [ ... ] } (the API client converts to it).</summary>
    [Serializable]
    public class PlayerProfileList
    {
        public List<PlayerProfile> players = new List<PlayerProfile>();
        public string activeProfileId;
        public int maxProfiles;
    }

    /// <summary>Internal reply for one profile: { "player": { ... } }.</summary>
    [Serializable]
    public class PlayerProfileEnvelope
    {
        public PlayerProfile player;
    }

    /// <summary>The avatar colours (blue, red, yellow, teal, violet, green) - like the Netflix tiles.</summary>
    public static class ProfileColors
    {
        public const int MaxNameLength = 20;

        private static readonly Color[] Palette =
        {
            Hex(0x3E, 0x6F, 0xE0),   // blue
            Hex(0xD3, 0x3F, 0x37),   // red
            Hex(0xE2, 0xB6, 0x3C),   // yellow
            Hex(0x24, 0x4A, 0x5E),   // teal
            Hex(0x8B, 0x5C, 0xF6),   // violet
            Hex(0x2F, 0xB3, 0x6B),   // green
        };

        public static int Count => Palette.Length;

        public static Color Get(int index)
        {
            if (index < 0 || index >= Palette.Length)
                index = 0;
            return Palette[index];
        }

        private static Color Hex(int r, int g, int b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
