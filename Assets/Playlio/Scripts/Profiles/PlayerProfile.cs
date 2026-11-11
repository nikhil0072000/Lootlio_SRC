using System;
using System.Collections.Generic;
using UnityEngine;

namespace Playlio.Profiles
{
    /// <summary>One player profile inside an account ("Who's watching?").</summary>
    [Serializable]
    public class PlayerProfile
    {
        public string id;
        public string name;
        public int colorIndex;
        public bool isKids;

        public PlayerProfile Copy()
        {
            return new PlayerProfile { id = id, name = name, colorIndex = colorIndex, isKids = isKids };
        }
    }

    /// <summary>Server/mock reply for the profile list: { "players": [ ... ] }.</summary>
    [Serializable]
    public class PlayerProfileList
    {
        public List<PlayerProfile> players = new List<PlayerProfile>();
    }

    /// <summary>Server/mock reply for one profile: { "player": { ... } }.</summary>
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
