using System;
using System.Collections.Generic;
using System.Text;

namespace LeosDreamHome
{
    // Pure C# rules, separate from Unity UI and campaign progress.
    // Pile IDs: 0..6 tableau, 7 waste, 8..11 suit foundations, 12 stock.
    public sealed class EmojiSolitaireGame
    {
        public const int WastePile = 7;
        public const int FirstFoundation = 8;
        public const int StockPile = 12;
        public const int CardCount = 52;

        public struct Card
        {
            public readonly int Id;
            public readonly bool FaceUp;
            public int Suit => (Id - 1) / 13;
            public int Rank => (Id - 1) % 13 + 1;
            // Same grouping as the original pasted script.
            public bool IsRed => Suit == 1 || Suit == 2;
            public Card(int id, bool faceUp) { Id = id; FaceUp = faceUp; }
            public Card Reveal() => new Card(Id, true);
        }

        private readonly List<Card>[] piles = new List<Card>[13];
        private readonly List<Snapshot> history = new List<Snapshot>();
        private sealed class Snapshot
        {
            public Card[][] Piles;
            public int Moves;
        }

        public int Moves { get; private set; }
        public int FoundationCount => piles[8].Count + piles[9].Count + piles[10].Count + piles[11].Count;
        public bool IsWon => FoundationCount == CardCount;
        public bool CanUndo => history.Count > 0 && !IsWon;
        public EmojiSolitaireGame()
        {
            for (int i = 0; i < piles.Length; i++) piles[i] = new List<Card>();
        }

        public IReadOnlyList<Card> Pile(int pile)
        {
            if (pile < 0 || pile >= piles.Length) throw new ArgumentOutOfRangeException(nameof(pile));
            return piles[pile].AsReadOnly();
        }

        // IDs 1..52, one of each. The end of the deck is dealt/drawn first,
        // matching NewGame and DrawCard in the supplied EmojiSolitaire script.
        public void NewGame(int[] deck)
        {
            if (deck == null || deck.Length != CardCount)
                throw new ArgumentException("A deal must contain 52 unique cards.");
            var seen = new HashSet<int>();
            foreach (int id in deck)
                if (id < 1 || id > CardCount || !seen.Add(id))
                    throw new ArgumentException("A deal must contain each card exactly once.");

            foreach (var p in piles) p.Clear();
            history.Clear();
            Moves = 0;
            int at = deck.Length - 1;
            for (int col = 0; col < 7; col++)
                for (int row = 0; row <= col; row++)
                    piles[col].Add(new Card(deck[at--], row == col));
            for (int i = 0; i <= at; i++) piles[StockPile].Add(new Card(deck[i], false));
        }

        public bool Draw(out string feedback)
        {
            if (IsWon) { feedback = "This deal is complete."; return false; }
            var stock = piles[StockPile];
            var waste = piles[WastePile];
            if (stock.Count == 0 && waste.Count == 0)
            { feedback = "No cards left in the stock."; return false; }

            Remember();
            if (stock.Count > 0)
            {
                var c = stock[stock.Count - 1];
                stock.RemoveAt(stock.Count - 1);
                waste.Add(c.Reveal());
                feedback = "Card drawn. Select it or draw again.";
            }
            else
            {
                for (int i = waste.Count - 1; i >= 0; i--)
                    stock.Add(new Card(waste[i].Id, false));
                waste.Clear();
                feedback = "Stock recycled. Select it to draw.";
            }
            Moves++;
            return true;
        }

        public bool CanSelect(int pile, int index)
        {
            if (IsWon || pile < 0 || pile >= StockPile || index < 0) return false;
            var source = piles[pile];
            if (index >= source.Count || !source[index].FaceUp) return false;
            if (pile >= WastePile) return index == source.Count - 1;
            // Only a complete, visible, descending alternate-color run can be selected.
            for (int i = index + 1; i < source.Count; i++)
                if (!source[i].FaceUp || !CanStack(source[i], source[i - 1])) return false;
            return true;
        }

        private static bool CanStack(Card moving, Card target)
        {
            return moving.FaceUp && target.FaceUp && target.Rank == moving.Rank + 1
                && target.IsRed != moving.IsRed;
        }

        public bool CanMove(int from, int index, int to, out string feedback)
        {
            if (!CanSelect(from, index))
            { feedback = "Select an exposed card or a valid face-up run."; return false; }
            if (to < 0 || to >= StockPile || to == WastePile || from == to)
            { feedback = "Choose a different tableau or foundation pile."; return false; }

            var source = piles[from];
            var target = piles[to];
            var card = source[index];

            if (to < WastePile)
            {
                if (target.Count == 0 && card.Rank != 13)
                { feedback = "Only a King can start an empty column."; return false; }
                if (target.Count != 0 && !CanStack(card, target[target.Count - 1]))
                { feedback = "Tableau: one rank lower, opposite color (red/dark)."; return false; }
            }
            else
            {
                if (source.Count - index != 1)
                { feedback = "Foundations accept one card at a time."; return false; }
                if (card.Suit != to - FirstFoundation || card.Rank != target.Count + 1)
                { feedback = "Foundation: same emoji, in order from Ace to King."; return false; }
            }
            feedback = "Valid move.";
            return true;
        }

        public bool TryMove(int from, int index, int to, out string feedback)
        {
            if (!CanMove(from, index, to, out feedback)) return false;
            Remember();
            var source = piles[from];
            var target = piles[to];
            target.AddRange(source.GetRange(index, source.Count - index));
            source.RemoveRange(index, source.Count - index);
            if (from < WastePile && source.Count > 0)
                source[source.Count - 1] = source[source.Count - 1].Reveal();
            Moves++;
            feedback = IsWon ? "All 52 cards collected!" : "Good move.";
            return true;
        }

        public bool Undo(out string feedback)
        {
            if (!CanUndo) { feedback = "No move to undo."; return false; }
            var snap = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            for (int i = 0; i < piles.Length; i++)
            {
                piles[i].Clear();
                piles[i].AddRange(snap.Piles[i]);
            }
            Moves = snap.Moves;
            feedback = "Last move undone.";
            return true;
        }

        // Complete position identity: all card IDs, face states, pile boundaries
        // and stock order. Move count is intentionally excluded so a repeated
        // position can rejoin the shortest known continuation.
        public string PositionKey()
        {
            var key = new StringBuilder(240);
            foreach (var pile in piles)
            {
                key.Append('|');
                foreach (var card in pile)
                    key.Append(card.FaceUp ? '+' : '-').Append(card.Id).Append(',');
            }
            return key.ToString();
        }

        // The guide may explore a single legal move without mutating the real
        // deal, its undo history or its campaign state.
        public EmojiSolitaireGame CopyForGuide()
        {
            var copy = new EmojiSolitaireGame();
            for (int i = 0; i < piles.Length; i++) copy.piles[i].AddRange(piles[i]);
            copy.Moves = Moves;
            return copy;
        }

        private void Remember()
        {
            var snap = new Snapshot { Piles = new Card[piles.Length][], Moves = Moves };
            for (int i = 0; i < piles.Length; i++) snap.Piles[i] = piles[i].ToArray();
            history.Add(snap);
        }
    }
}
