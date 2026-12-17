using System;
using System.Collections.Generic;

namespace LeosDreamHome
{
    // One ordinary, legal solitaire action. No action skips or awards a level.
    public struct SolitaireStep
    {
        public readonly int From, Index, To;
        public bool IsDraw => From == EmojiSolitaireGame.StockPile;
        public SolitaireStep(int from, int index, int to)
        { From = from; Index = index; To = to; }
        public bool Apply(EmojiSolitaireGame game, out string feedback)
        {
            return IsDraw ? game.Draw(out feedback) : game.TryMove(From, Index, To, out feedback);
        }
    }

    // Replays an independently solved witness for each existing 52-card deal
    // into exact-position checkpoints. A hint can rejoin the path if one legal
    // move reaches a checkpoint. Otherwise, recovery rewinds the player's own
    // undo history; a different path is not presumed impossible.
    public sealed class SolitaireGuide
    {
        private readonly Dictionary<string, SolitaireStep> checkpoints = new Dictionary<string, SolitaireStep>();
        public int WitnessLength { get; private set; }

        public SolitaireGuide(int dealIndex)
        {
            if (dealIndex < 0 || dealIndex >= Witnesses.Length || Witnesses.Length != EmojiSolitaireDeals.Count)
                throw new ArgumentOutOfRangeException(nameof(dealIndex));

            var replay = new EmojiSolitaireGame();
            replay.NewGame(EmojiSolitaireDeals.Get(dealIndex));
            string[] tokens = Witnesses[dealIndex].Split(' ');
            foreach (string token in tokens)
            {
                string[] parts = token.Split(',');
                var step = new SolitaireStep(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]));
                checkpoints[replay.PositionKey()] = step;
                if (!step.Apply(replay, out string reason))
                    throw new InvalidOperationException("Solitaire witness rejected: " + token + " / " + reason);
            }
            if (!replay.IsWon || replay.FoundationCount != 52)
                throw new InvalidOperationException("Solitaire witness did not finish all 52 cards.");
            WitnessLength = tokens.Length;
        }

        public bool IsCheckpoint(EmojiSolitaireGame game)
        {
            return game.IsWon || checkpoints.ContainsKey(game.PositionKey());
        }

        public bool TrySuggest(EmojiSolitaireGame game, out SolitaireStep step)
        {
            step = default;
            if (game.IsWon) return false;
            if (checkpoints.TryGetValue(game.PositionKey(), out step)) return true;

            // Cheap one-move reconnection search on an isolated copy. Prefer
            // ordinary card moves; drawing/recycling is also tested.
            var trial = game.CopyForGuide();
            for (int from = 0; from < EmojiSolitaireGame.StockPile; from++)
            {
                var pile = game.Pile(from);
                for (int index = 0; index < pile.Count; index++)
                {
                    if (!game.CanSelect(from, index)) continue;
                    for (int to = 0; to < EmojiSolitaireGame.StockPile; to++)
                    {
                        if (!game.CanMove(from, index, to, out _)) continue;
                        var candidate = new SolitaireStep(from, index, to);
                        if (Rejoins(trial, candidate)) { step = candidate; return true; }
                    }
                }
            }
            var draw = new SolitaireStep(EmojiSolitaireGame.StockPile, 0, 0);
            if (Rejoins(trial, draw)) { step = draw; return true; }
            return false;
        }

        private bool Rejoins(EmojiSolitaireGame trial, SolitaireStep candidate)
        {
            if (!candidate.Apply(trial, out _)) return false;
            if (trial.IsWon) return true;
            bool found = checkpoints.ContainsKey(trial.PositionKey());
            trial.Undo(out _);
            return found;
        }

        public int RewindToCheckpoint(EmojiSolitaireGame game)
        {
            int count = 0;
            while (!IsCheckpoint(game) && game.CanUndo)
            {
                if (!game.Undo(out _)) break;
                count++;
            }
            return count;
        }

        private static readonly string[] Witnesses =
        {
            "3,3,9 1,1,3 2,2,5 4,4,6 5,5,1 4,3,5 2,1,4 5,4,4 5,3,0 5,2,2 1,0,5 3,2,1 6,6,3 6,5,9 2,0,1 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,5,4 12,0,0 12,0,0 7,6,4 12,0,0 12,0,0 7,7,0 12,0,0 7,7,4 12,0,0 7,7,6 12,0,0 7,7,1 12,0,0 12,0,0 12,0,0 12,0,0 7,10,10 3,3,10 12,0,0 12,0,0 12,0,0 7,12,4 3,1,4 12,0,0 12,0,0 7,13,6 7,12,6 12,0,0 12,0,0 7,13,9 12,0,0 12,0,0 12,0,0 7,1,1 5,1,1 6,4,5 6,3,8 6,2,11 6,1,8 0,2,11 0,1,10 4,11,11 1,9,11 4,10,9 1,8,9 12,0,0 7,1,3 12,0,0 12,0,0 12,0,0 7,3,5 3,0,5 12,0,0 7,3,1 0,0,1 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,7,6 12,0,0 7,7,10 12,0,0 12,0,0 12,0,0 12,0,0 7,2,6 4,9,6 4,8,9 12,0,0 12,0,0 12,0,0 12,0,0 7,5,0 4,2,0 4,1,8 4,0,11 1,9,8 1,8,10 5,7,11 0,6,11 5,6,9 0,5,9 6,3,8 1,7,8 6,2,10 1,6,10 1,5,11 0,4,11 6,1,8 6,0,10 1,4,10 0,3,10 1,3,11 5,5,8 5,4,9 7,4,9 1,2,9 7,3,9 7,2,8 7,1,11 1,1,11 5,3,8 0,2,8 5,2,10 0,1,10 0,0,11 1,0,10 5,1,8 5,0,9 7,0,8",
            "1,1,5 6,6,4 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,5,0 12,0,0 12,0,0 12,0,0 12,0,0 7,8,4 12,0,0 12,0,0 7,9,2 12,0,0 7,9,4 12,0,0 12,0,0 7,10,1 4,4,1 4,3,3 12,0,0 7,10,2 5,5,2 12,0,0 12,0,0 12,0,0 7,12,10 12,0,0 7,12,6 12,0,0 12,0,0 12,0,0 12,0,0 7,15,9 12,0,0 12,0,0 12,0,0 12,0,0 7,2,3 12,0,0 12,0,0 7,3,1 3,3,1 3,2,5 12,0,0 7,3,4 6,5,4 6,4,4 6,3,10 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,11,6 3,1,6 6,2,3 4,2,6 4,1,8 0,1,8 1,9,8 7,10,8 4,0,2 2,2,4 2,1,5 6,1,2 7,9,4 3,3,0 3,2,10 0,0,3 5,4,0 2,6,1 2,5,10 1,8,2 1,7,8 12,0,0 12,0,0 7,0,4 3,0,4 12,0,0 12,0,0 7,1,8 12,0,0 12,0,0 7,2,0 12,0,0 12,0,0 7,3,6 12,0,0 7,3,5 2,0,5 12,0,0 12,0,0 12,0,0 7,0,0 6,0,0 12,0,0 12,0,0 12,0,0 7,2,2 12,0,0 12,0,0 7,0,2 5,3,2 5,2,11 4,11,11 2,10,11 5,1,3 5,0,9 4,10,9 2,9,9 4,9,11 2,8,11 4,8,10 2,7,10 0,6,10 4,7,11 2,6,11 1,0,3 3,6,2 3,5,10 4,6,0 4,5,11 3,4,11 4,4,10 3,3,10 0,4,4 0,3,11 2,3,3 2,2,11 4,3,0 4,2,10 0,2,4 0,1,11 3,2,2 3,1,10 2,1,3 2,0,11 4,1,0 4,0,10 12,0,0 7,0,9 3,7,9 0,6,9 3,6,8 0,5,8 3,5,9 0,4,9 3,4,8 0,3,8 3,3,9 0,2,9 3,2,8 0,1,8 3,1,9 0,0,9 3,0,8",
            "3,3,0 12,0,0 12,0,0 7,1,3 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,5,3 4,4,3 4,3,2 3,2,4 2,2,3 4,2,1 4,1,5 0,0,3 2,1,0 4,0,5 7,4,2 3,1,2 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,9,9 1,6,9 12,0,0 12,0,0 12,0,0 12,0,0 7,12,0 12,0,0 12,0,0 12,0,0 12,0,0 7,15,3 2,0,3 12,0,0 7,15,11 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,3,1 12,0,0 12,0,0 12,0,0 7,5,11 12,0,0 12,0,0 7,6,0 6,6,0 6,5,11 1,1,6 6,4,5 6,3,10 6,2,8 3,8,8 3,7,9 5,14,10 5,13,8 3,6,8 12,0,0 12,0,0 7,7,6 5,12,6 5,11,8 12,0,0 7,7,11 12,0,0 7,7,10 6,3,10 3,5,10 3,4,8 6,2,11 6,1,10 3,3,10 1,0,3 12,0,0 12,0,0 7,8,9 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,1,11 12,0,0 7,1,11 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,5,1 12,0,0 12,0,0 7,6,1 5,5,1 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,3,2 5,4,2 5,3,9 1,7,9 1,6,8 3,3,9 1,5,9 3,2,11 1,4,11 0,3,11 3,1,9 5,2,2 5,1,3 5,0,10 3,1,10 1,3,10 0,2,10 1,2,11 0,1,11 1,1,10 1,0,11 3,0,2 2,1,0 2,0,10 12,0,0 7,3,8 6,0,8 0,3,8 12,0,0 7,3,9 0,2,9 12,0,0 12,0,0 7,0,9 12,0,0 7,0,8 0,1,8 0,0,9 12,0,0 7,0,8",
            "4,4,1 6,6,3 6,5,9 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,4,9 12,0,0 7,4,1 12,0,0 7,4,5 12,0,0 12,0,0 12,0,0 7,6,5 7,5,5 12,0,0 12,0,0 7,6,9 12,0,0 12,0,0 12,0,0 12,0,0 7,9,6 1,1,6 1,0,0 12,0,0 7,9,6 4,3,6 12,0,0 7,9,3 5,5,3 12,0,0 12,0,0 12,0,0 7,11,11 12,0,0 7,11,3 12,0,0 12,0,0 7,12,2 12,0,0 12,0,0 12,0,0 12,0,0 7,2,3 2,2,3 2,1,9 12,0,0 7,2,5 4,2,5 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,7,11 12,0,0 12,0,0 7,8,2 7,7,1 0,0,1 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,3,0 12,0,0 7,3,0 12,0,0 7,3,0 5,4,0 5,3,0 5,2,10 3,13,10 3,3,5 2,0,0 5,1,2 5,0,1 12,0,0 12,0,0 12,0,0 7,0,1 6,4,1 6,3,11 3,2,11 0,8,11 3,1,4 3,0,8 1,11,8 1,10,10 2,10,8 1,9,8 1,8,9 2,9,10 2,8,8 1,7,8 2,7,9 6,2,9 6,1,3 6,0,4 0,7,2 0,6,8 0,5,9 4,3,9 12,0,0 7,0,3 4,1,3 4,0,10 2,7,10 1,6,10 12,0,0 7,0,11 2,6,11 1,5,11 2,5,10 1,4,10 2,4,11 1,3,11 2,3,9 0,3,2 0,2,11 3,3,1 3,2,9 0,1,9 1,2,3 1,1,11 0,0,11 3,1,1 3,0,9 12,0,0 7,0,8 2,4,8 1,3,8 2,3,10 1,2,10 2,2,8 1,1,8 2,1,10 1,0,10 2,0,8",
            "6,6,3 3,3,6 12,0,0 12,0,0 7,1,4 12,0,0 12,0,0 12,0,0 12,0,0 7,4,6 12,0,0 7,4,2 12,0,0 12,0,0 7,5,0 12,0,0 12,0,0 12,0,0 12,0,0 7,8,6 0,0,6 1,1,0 1,0,3 6,5,1 12,0,0 12,0,0 7,9,0 5,5,0 5,4,4 5,3,4 12,0,0 12,0,0 7,10,5 4,4,5 4,3,2 4,2,9 7,9,9 5,7,9 7,8,9 4,1,6 12,0,0 7,8,8 12,0,0 12,0,0 12,0,0 12,0,0 7,11,1 2,2,1 12,0,0 7,11,11 12,0,0 7,11,9 12,0,0 12,0,0 7,0,2 12,0,0 12,0,0 7,1,3 5,2,3 5,1,10 5,0,10 2,2,10 12,0,0 12,0,0 12,0,0 7,3,4 12,0,0 7,3,6 12,0,0 12,0,0 12,0,0 7,5,11 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 12,0,0 7,3,5 12,0,0 7,3,5 3,2,5 3,1,4 6,4,3 6,3,0 6,2,9 3,0,0 4,0,6 12,0,0 12,0,0 12,0,0 12,0,0 7,1,3 12,0,0 7,1,3 12,0,0 7,1,3 6,1,3 6,0,8 1,10,8 2,1,8 2,0,11 1,9,10 1,8,8 5,9,11 7,0,11 0,7,11 5,8,10 1,7,10 0,6,10 1,6,11 5,7,8 3,6,8 0,5,8 3,5,10 0,4,10 5,6,9 1,5,9 1,4,8 5,5,11 3,4,11 0,3,11 3,3,10 0,2,10 5,4,9 1,3,9 1,2,11 0,1,11 1,1,10 1,0,11 5,3,8 3,2,8 5,2,9 3,1,9 0,0,9 5,1,8 3,0,8 5,0,10",
        };
    }
}
