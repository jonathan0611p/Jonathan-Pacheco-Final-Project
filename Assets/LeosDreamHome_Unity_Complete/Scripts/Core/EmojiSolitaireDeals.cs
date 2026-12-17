using System;

namespace LeosDreamHome
{
    // Each shuffled deal has a verified 52-card solution (see Editor regression tests).
    public static class EmojiSolitaireDeals
    {
        private static readonly int[][] Decks =
        {
            new[] { 16, 30, 10, 22, 5, 7, 52, 27, 23, 25, 9, 35, 37, 19, 41, 31, 46, 8, 21, 32, 50, 45, 47, 13, 42, 15, 12, 1, 40, 2, 34, 18, 36, 29, 49, 33, 26, 28, 48, 38, 3, 44, 14, 39, 17, 20, 43, 11, 24, 51, 6, 4 },
            new[] { 14, 29, 4, 20, 30, 27, 52, 23, 37, 11, 33, 7, 12, 18, 34, 49, 25, 32, 2, 19, 6, 3, 22, 45, 48, 44, 42, 28, 43, 21, 8, 10, 26, 50, 40, 13, 15, 36, 17, 46, 1, 47, 5, 51, 41, 31, 39, 24, 9, 35, 38, 16 },
            new[] { 38, 23, 40, 22, 17, 52, 29, 51, 43, 44, 8, 14, 37, 39, 41, 13, 11, 3, 33, 28, 46, 45, 30, 25, 49, 42, 21, 27, 1, 32, 9, 50, 12, 18, 24, 35, 34, 15, 4, 19, 36, 48, 2, 5, 6, 10, 31, 26, 47, 7, 20, 16 },
            new[] { 28, 44, 5, 40, 39, 41, 23, 29, 33, 8, 50, 25, 16, 52, 46, 19, 45, 34, 4, 15, 9, 30, 12, 35, 11, 14, 47, 42, 20, 26, 22, 48, 36, 7, 27, 13, 49, 18, 2, 21, 24, 31, 38, 43, 10, 1, 3, 17, 32, 6, 37, 51 },
            new[] { 18, 40, 32, 11, 41, 12, 1, 20, 15, 51, 17, 9, 39, 45, 34, 46, 25, 30, 23, 13, 22, 44, 31, 29, 50, 52, 8, 49, 19, 36, 2, 37, 43, 16, 47, 27, 28, 6, 3, 14, 33, 48, 38, 24, 7, 35, 5, 4, 42, 26, 10, 21 },
        };

        public static int Count => Decks.Length;
        public static bool IsSolitaireLevel(int level) => level > 0 && MinigameRotation.ForLevel(level) == CampaignMinigame.Solitaire;
        public static int DealIndex(int level, int retry)
        {
            int slot = Math.Max(0, (Math.Max(1, level) - 1) / 3);
            return (slot % Count + Math.Max(0, retry) % Count) % Count;
        }
        public static int[] Get(int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return (int[])Decks[index].Clone();
        }
        public static int Reward(int level) => 140 + (Math.Max(1, level) - 1) * 45;
    }
}
