#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LeosDreamHome
{
    public static class SolitaireGuideRegression
    {
        [MenuItem("Jay Jays/Run Solitaire Win and Recovery Tests")]
        public static void Run()
        {
            try
            {
                for (int deal = 0; deal < EmojiSolitaireDeals.Count; deal++)
                {
                    var guide = new SolitaireGuide(deal);
                    var game = new EmojiSolitaireGame();
                    game.NewGame(EmojiSolitaireDeals.Get(deal));
                    string initial = game.PositionKey();

                    // More actions than the old 120-state history cap. Undo all.
                    for (int i = 0; i < 180; i++)
                        Require(game.Draw(out _), "Draw/recycle failed.");
                    for (int i = 0; i < 180; i++)
                        Require(game.Undo(out _), "Undo history truncated.");
                    Require(game.Moves == 0 && game.PositionKey() == initial, "Undo lost initial state.");

                    // A stock draw deviates from the starting witness on these deals.
                    Require(game.Draw(out _), "First deviation failed.");
                    string beforeHint = game.PositionKey();
                    int beforeMoves = game.Moves;
                    guide.TrySuggest(game, out _);
                    Require(game.PositionKey() == beforeHint && game.Moves == beforeMoves,
                        "Asking for a hint mutated the actual deal.");
                    guide.RewindToCheckpoint(game);
                    Require(guide.IsCheckpoint(game), "Cannot recover a proven board.");

                    int max = guide.WitnessLength + 2;
                    int steps = 0;
                    while (!game.IsWon && steps < max)
                    {
                        string before = game.PositionKey();
                        Require(guide.TrySuggest(game, out SolitaireStep step), "No solution hint on a proven board.");
                        Require(game.PositionKey() == before, "Hint changed state.");
                        Require(step.Apply(game, out string reason), "Illegal guided action: " + reason);
                        steps++;
                        AssertCards(game);
                    }
                    Require(game.IsWon && game.FoundationCount == 52, "Guide did not finish deal.");
                    Require(!game.Draw(out _) && !game.Undo(out _) && !guide.TrySuggest(game, out _),
                        "Won board accepts an extra action.");
                    Debug.Log("[Solitaire Guide] Deal " + (deal + 1) +
                        " PASS: all 52 cards; " + steps + " guided actions from recovered position.");
                }
                Debug.Log("[Solitaire Guide] PASS: all five full deals, verified recovery, complete undo, no hint mutation, no extra action after victory.");
            }
            catch (Exception error)
            {
                Debug.LogError("[Solitaire Guide] FAIL: " + error);
                throw;
            }
        }

        private static void AssertCards(EmojiSolitaireGame game)
        {
            var seen = new HashSet<int>();
            for (int p = 0; p <= 12; p++)
                foreach (var card in game.Pile(p))
                    Require(card.Id >= 1 && card.Id <= 52 && seen.Add(card.Id), "Duplicate/lost card.");
            Require(seen.Count == 52, "Card conservation failed.");
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
    }
}
#endif
