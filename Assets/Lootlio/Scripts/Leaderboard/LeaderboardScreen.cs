using Lootlio.Api;
using Lootlio.Theme;
using Playlio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lootlio.Leaderboard
{
    /// <summary>
    /// Neon leaderboard for this game: All time / Weekly / Daily tabs, My country / Global switch,
    /// a scrolling list of rows (own row highlighted) and "Your rank" at the bottom.
    /// </summary>
    public sealed class LeaderboardScreen : MonoBehaviour
    {
        private const int SortingOrder = 1100;

        private static readonly string[] Periods = { LeaderboardPeriods.AllTime, LeaderboardPeriods.Weekly, LeaderboardPeriods.Daily };
        private static readonly string[] PeriodLabels = { "All time", "Weekly", "Daily" };

        private static LeaderboardScreen open;

        private readonly Button[] periodButtons = new Button[3];
        private Button countryButton;
        private RectTransform list;
        private TextMeshProUGUI statusLabel;
        private TextMeshProUGUI myRankLabel;
        private int periodIndex;
        private bool global = true;
        private int requestVersion;

        public static LeaderboardScreen Show()
        {
            if (open != null)
                return open;
            var go = new GameObject("LeaderboardScreen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            open = go.AddComponent<LeaderboardScreen>();
            open.Build();
            open.Reload();
            return open;
        }

        private void OnDestroy()
        {
            if (open == this)
                open = null;
        }

        private void Build()
        {
            RectTransform body = NeonLayout.CreateScreen(gameObject, SortingOrder, "Leaderboard", Close);

            RectTransform tabs = NeonLayout.CreateRow(body, 100f);
            for (int i = 0; i < Periods.Length; i++)
            {
                int index = i;
                periodButtons[i] = NeonButtonStyler.Create(tabs, PeriodLabels[i], PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Violet,
                    PlaylioNeonPalette.Canvas, 100f, 38f);
                periodButtons[i].onClick.AddListener(() => { periodIndex = index; Reload(); });
            }

            countryButton = NeonButtonStyler.Create(body, string.Empty, PlaylioNeonPalette.Elevated, PlaylioNeonPalette.Raised,
                PlaylioNeonPalette.CyanSoft, 90f, 36f);
            countryButton.onClick.AddListener(() => { global = !global; Reload(); });

            statusLabel = NeonLabelStyler.Create(body, string.Empty, 36f, PlaylioNeonPalette.TextSecondary);
            NeonLayout.SetHeight(statusLabel.gameObject, 60f);

            list = NeonLayout.CreateScrollList(body, 12f);

            myRankLabel = NeonLabelStyler.Create(body, string.Empty, 40f, PlaylioNeonPalette.Lime, true);
            NeonLayout.SetHeight(myRankLabel.gameObject, 90f);
        }

        private string Country()
        {
            if (global)
                return "ALL";
            if (PlaylioAuth.Service != null && !string.IsNullOrEmpty(PlaylioAuth.Service.UserCountry))
                return PlaylioAuth.Service.UserCountry;
            return string.IsNullOrEmpty(LootlioHttp.CountryHint) ? LootlioGameConfig.Current.defaultCountry : LootlioHttp.CountryHint;
        }

        private void Reload()
        {
            for (int i = 0; i < periodButtons.Length; i++)
            {
                if (i == periodIndex)
                    NeonButtonStyler.Apply(periodButtons[i], PlaylioNeonPalette.Cyan, PlaylioNeonPalette.Violet, PlaylioNeonPalette.Canvas);
                else
                    NeonButtonStyler.ApplyFlat(periodButtons[i], PlaylioNeonPalette.TextSecondary);
            }
            string country = Country();
            NeonButtonStyler.SetLabel(countryButton, global ? "Showing: Global  (tap for my country)" : "Showing: " + country + "  (tap for global)");

            NeonLayout.DestroyChildren(list);
            myRankLabel.text = string.Empty;
            statusLabel.text = "Loading…";
            int version = ++requestVersion;
            LeaderboardService.Load(Periods[periodIndex], country, (board, error) =>
            {
                if (this == null || version != requestVersion)
                    return;   // closed, or a newer tab was chosen
                if (board == null)
                {
                    statusLabel.text = error;
                    statusLabel.color = PlaylioNeonPalette.Red;
                    return;
                }
                Fill(board);
            });
        }

        private void Fill(LeaderboardResponse board)
        {
            statusLabel.color = PlaylioNeonPalette.TextSecondary;
            statusLabel.text = board.entries.Count == 0 ? "No scores yet - play a level to get on the board!"
                : (LootlioHttp.IsLive ? string.Empty : "Mock leaderboard (no server)");

            LeaderboardEntryDto mine = board.currentUserEntry;
            foreach (LeaderboardEntryDto row in board.entries)
            {
                CreateRow(row);
                if (mine == null && row.isCurrentUser)
                    mine = row;
            }

            if (mine != null && mine.rank > 0)
                myRankLabel.text = "Your rank: #" + mine.rank + "   Best " + mine.bestScore.ToString("N0");
            else
                myRankLabel.text = LootlioHttp.HasToken || !LootlioHttp.IsLive ? "Play a level to get your rank." : "Sign in to see your rank.";
        }

        private void CreateRow(LeaderboardEntryDto row)
        {
            Color accent = row.isCurrentUser ? PlaylioNeonPalette.Lime
                : row.rank == 1 ? PlaylioNeonPalette.Orange
                : row.rank <= 3 ? PlaylioNeonPalette.Magenta
                : PlaylioNeonPalette.Cyan;

            RectTransform card = NeonLayout.CreateCard(list, accent, 110f);
            var layout = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 10, 10);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            TextMeshProUGUI rank = NeonLabelStyler.Create(card, "#" + row.rank, 40f, accent, true, TextAlignmentOptions.MidlineLeft);
            NeonLayout.SetWidth(rank.gameObject, 120f);

            string name = string.IsNullOrEmpty(row.displayName) ? row.username : row.displayName;
            string details = "Lv " + row.bestLevel + "  ·  " + (row.country ?? "--") + "  ·  " + (row.lastPlatform ?? "");
            TextMeshProUGUI who = NeonLabelStyler.Create(card, (name ?? "Player") + (row.isCurrentUser ? "  (you)" : string.Empty)
                + "\n<size=70%><color=#B7C1D6>" + details + "</color></size>", 38f, PlaylioNeonPalette.TextPrimary, false, TextAlignmentOptions.MidlineLeft);
            who.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            TextMeshProUGUI score = NeonLabelStyler.Create(card, row.bestScore.ToString("N0"), 40f, PlaylioNeonPalette.TextPrimary, true, TextAlignmentOptions.MidlineRight);
            NeonLayout.SetWidth(score.gameObject, 240f);
        }

        private void Close()
        {
            Destroy(gameObject);
        }
    }
}
