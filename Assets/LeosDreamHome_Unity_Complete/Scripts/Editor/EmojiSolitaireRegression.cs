#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LeosDreamHome
{
    public static class EmojiSolitaireRegression
    {
        private static int checks;

        [MenuItem("Jay Jays/Run Minigame Regression Tests")]
        public static void Run()
        {
            checks = 0;
            try
            {
                TestRouting();
                TestCampaignRun();
                TestDeal();
                TestStockAndUndo();
                TestInvalidAndValidMoves();
                ReplaySolvableDeals();
                Debug.Log("[Jay Jays Minigames] PASS: " + checks +
                    " assertions; three-game routing, one-time completion, cancellation, five complete solitaire deals, card conservation, move rules and undo.");
            }
            catch (Exception error)
            {
                Debug.LogError("[Jay Jays Minigames] FAIL after " + checks + " assertions: " + error);
                throw;
            }
        }

        private static void Require(bool condition, string explanation)
        {
            if (!condition) throw new InvalidOperationException(explanation);
            checks++;
        }

        private static EmojiSolitaireGame Fresh(int deck = 0)
        {
            var game = new EmojiSolitaireGame();
            game.NewGame(EmojiSolitaireDeals.Get(deck));
            return game;
        }

        private static string State(EmojiSolitaireGame game)
        {
            var parts = new List<string>();
            for (int p = 0; p <= 12; p++)
            {
                foreach (var card in game.Pile(p))
                    parts.Add(p + ":" + card.Id + ":" + card.FaceUp);
                parts.Add("|");
            }
            return string.Join(",", parts) + "/" + game.Moves;
        }

        private static void AssertIntegrity(EmojiSolitaireGame game)
        {
            var ids = new HashSet<int>();
            for (int p = 0; p <= 12; p++)
            {
                var pile = game.Pile(p);
                for (int i = 0; i < pile.Count; i++)
                {
                    var c = pile[i];
                    Require(c.Id >= 1 && c.Id <= 52 && ids.Add(c.Id), "Invalid/duplicate card");
                    if (p == 12) Require(!c.FaceUp, "Stock must be face-down");
                    if (p == 7) Require(c.FaceUp, "Waste must be face-up");
                    if (p >= 8 && p <= 11)
                        Require(c.FaceUp && c.Suit == p - 8 && c.Rank == i + 1, "Foundation order/suit");
                    if (p < 7 && i > 0 && pile[i - 1].FaceUp)
                        Require(c.FaceUp && pile[i - 1].Rank == c.Rank + 1 && pile[i - 1].IsRed != c.IsRed,
                            "Tableau run order/color");
                }
                if (p < 7 && pile.Count > 0)
                    Require(pile[pile.Count - 1].FaceUp, "Exposed tableau card should be revealed");
            }
            Require(ids.Count == 52, "Card lost or duplicated");
        }

        private static void TestRouting()
        {
            for (int level = 1; level <= 30; level++)
            {
                CampaignMinigame expected = (level % 3 == 1) ? CampaignMinigame.BlockBlast
                    : (level % 3 == 2) ? CampaignMinigame.MemoryMatch : CampaignMinigame.Solitaire;
                Require(MinigameRotation.ForLevel(level) == expected, "Three-game rotation at " + level);
                Require(EmojiSolitaireDeals.IsSolitaireLevel(level) == (level % 3 == 0), "Solitaire routing");
            }
            Require(MinigameRotation.ForLevel(0) == CampaignMinigame.BlockBlast, "Invalid level fallback");
            Require(EmojiSolitaireDeals.DealIndex(3, 0) == 0, "Level 3 starts first deal");
            Require(EmojiSolitaireDeals.DealIndex(6, 0) == 1, "Level 6 starts second deal");
            Require(EmojiSolitaireDeals.DealIndex(15, 0) == 4, "Level 15 starts fifth deal");
            Require(EmojiSolitaireDeals.DealIndex(18, 0) == 0, "Deals cycle");
            Require(EmojiSolitaireDeals.DealIndex(3, 1) == 1, "New deal rotates");
            Require(EmojiSolitaireDeals.Reward(3) == 230, "Level 3 solitaire reward");
        }

        private static void TestCampaignRun()
        {
            var run = new MinigameRun();
            int level = 1;
            int coins = 250;
            Require(!run.TryStart(0), "Cannot start an invalid level");
            Require(!run.TryComplete(CampaignMinigame.BlockBlast, level, 165), "Ignore idle callback");
            for (int i = 0; i < 6; i++)
            {
                CampaignMinigame kind = MinigameRotation.ForLevel(level);
                CampaignMinigame wrong = (CampaignMinigame)(((int)kind + 1) % 3);
                Require(run.TryStart(level) && run.Active && !run.Completed && run.Kind == kind, "Start correct minigame");
                Require(!run.TryStart(level), "No second minigame while active");
                Require(!run.TryComplete(wrong, level, 100), "Reject wrong-controller victory");
                Require(!run.TryClose(wrong), "Reject wrong-controller exit");
                Require(!run.TryComplete(kind, level - 1, 100), "Reject stale saved level");
                Require(!run.TryComplete(kind, level, -1), "Reject negative reward");

                int beforeLevel = level, beforeCoins = coins;
                // Cancel then retry the same level. A late callback must not award coins.
                Require(run.TryClose(kind), "Abandon active game");
                Require(!run.TryComplete(kind, level, 100), "Reject callback after abandon");
                Require(level == beforeLevel && coins == beforeCoins, "Abandon preserves level and coins");
                Require(run.TryStart(level), "Retry same level");
                int reward = 100 + i;
                if (run.TryComplete(kind, level, reward))
                {
                    level++;
                    coins += reward;
                }
                Require(run.Completed && run.Active, "Win locks attempt until modal closes");
                Require(level == beforeLevel + 1 && coins == beforeCoins + reward, "One advancement/reward");
                Require(!run.TryComplete(kind, beforeLevel, reward), "Reject duplicate win");
                Require(!run.TryComplete(kind, level, reward), "Reject duplicate even with next level");
                Require(!run.TryStart(level), "No opening new game during victory banner");
                Require(run.TryClose(kind) && !run.Active, "Close completed round");
                Require(!run.TryClose(kind), "Ignore duplicate close");
            }
            Require(level == 7 && coins == 865, "Six wins advance full rotation twice and award once");
        }

        private static void TestDeal()
        {
            var game = Fresh();
            Require(game.Pile(12).Count == 24 && game.Pile(7).Count == 0, "Initial stock/waste");
            for (int i = 0; i < 7; i++)
            {
                Require(game.Pile(i).Count == i + 1, "Initial tableau count");
                for (int j = 0; j <= i; j++)
                    Require(game.Pile(i)[j].FaceUp == (i == j), "Only top starts exposed");
            }
            Require(game.FoundationCount == 0 && !game.IsWon && !game.CanUndo, "Fresh deal status");
            string before = State(game);
            var invalid = EmojiSolitaireDeals.Get(0);
            invalid[0] = invalid[1];
            bool rejected = false;
            try { game.NewGame(invalid); } catch (ArgumentException) { rejected = true; }
            Require(rejected && State(game) == before, "Invalid deck rejected without changing state");
            AssertIntegrity(game);
        }

        private static void TestStockAndUndo()
        {
            var game = Fresh();
            string before = State(game);
            Require(game.Draw(out _), "Draw must succeed");
            Require(game.Pile(12).Count == 23 && game.Pile(7).Count == 1 && game.Pile(7)[0].FaceUp, "Draw transfer");
            Require(game.Undo(out _) && State(game) == before, "Undo restores exact state");
            int[] initialStock = new int[24];
            for (int i = 0; i < initialStock.Length; i++) initialStock[i] = game.Pile(12)[i].Id;
            for (int i = 0; i < 24; i++) Require(game.Draw(out _), "Draw entire stock");
            Require(game.Pile(12).Count == 0 && game.Pile(7).Count == 24, "Empty stock boundary");
            string atRecycle = State(game);
            Require(game.Draw(out _), "Recycle waste");
            Require(game.Pile(12).Count == 24 && game.Pile(7).Count == 0, "Recycle transfer");
            for (int i = 0; i < initialStock.Length; i++)
                Require(game.Pile(12)[i].Id == initialStock[i] && !game.Pile(12)[i].FaceUp, "Recycle preserves order");
            Require(game.Undo(out _) && State(game) == atRecycle, "Undo recycle");
            AssertIntegrity(game);
        }

        private static void TestInvalidAndValidMoves()
        {
            // Controlled deal: Smile King (col 0), Cat Queen over hidden Smile Ace
            // (col 1), Frog Jack (col 2), Cat Two (col 3), Frog Queen (col 4).
            var deck = EmojiSolitaireDeals.Get(0);
            int[] positions = { 51, 50, 49, 46, 42, 37 };
            int[] ids = { 13, 1, 25, 50, 15, 51 };
            for (int i = 0; i < positions.Length; i++)
            {
                int old = Array.IndexOf(deck, ids[i]);
                int swap = deck[positions[i]];
                deck[positions[i]] = ids[i];
                deck[old] = swap;
            }
            var game = new EmojiSolitaireGame();
            game.NewGame(deck);
            string original = State(game);
            Require(!game.TryMove(1, 0, 8, out _), "Reject hidden Ace");
            Require(!game.TryMove(2, 2, 0, out _), "Reject incorrect rank");
            Require(!game.TryMove(4, 4, 0, out _), "Reject same color");
            Require(!game.TryMove(0, 0, 0, out _), "Reject same pile");
            Require(!game.TryMove(1, 1, 9, out _), "Foundation starts with Ace");
            Require(!game.TryMove(-1, 0, 0, out _), "Reject invalid source");
            Require(State(game) == original, "Failure cases must not mutate");
            Require(game.TryMove(1, 1, 0, out _), "Legal alternate-color Queen on King");
            Require(game.Pile(1).Count == 1 && game.Pile(1)[0].FaceUp, "Reveal card under moved Queen");
            Require(game.TryMove(2, 2, 0, out _), "Legal Jack on Queen");
            Require(!game.TryMove(0, 1, 9, out _), "Reject a multi-card foundation move");
            Require(!game.TryMove(1, 0, 9, out _), "Reject Ace to wrong suit");
            Require(game.TryMove(1, 0, 8, out _), "Accept matching Ace");
            Require(!game.TryMove(0, 1, 1, out _), "Only King may enter empty column");
            string stateBeforeRun = State(game);
            Require(game.TryMove(0, 0, 1, out _), "Move full King/Queen/Jack run");
            Require(game.Pile(1).Count == 3 && game.Pile(0).Count == 0, "All three cards transferred");
            Require(game.Undo(out _) && State(game) == stateBeforeRun, "Undo multi-card run");
            Require(game.TryMove(8, 0, 3, out _), "Foundation Ace can return below an opposite-color Two");
            AssertIntegrity(game);
        }

        private static void ReplaySolvableDeals()
        {
            for (int i = 0; i < Witnesses.Length; i++)
            {
                var game = Fresh(i);
                // Triples: source, source index, destination. 12 = draw/recycle.
                string[] tokens = Witnesses[i].Split(' ');
                foreach (var token in tokens)
                {
                    string[] parts = token.Split(',');
                    int from = int.Parse(parts[0]), index = int.Parse(parts[1]), to = int.Parse(parts[2]);
                    bool ok = from == 12 ? game.Draw(out _) : game.TryMove(from, index, to, out _);
                    Require(ok, "Deal " + i + " move " + token + " rejected after " + game.Moves + " moves");
                    AssertIntegrity(game);
                }
                Require(game.IsWon && game.FoundationCount == 52, "Entire deal solved");
                Require(!game.Draw(out _) && !game.TryMove(8, 12, 0, out _) && !game.Undo(out _),
                    "Completed deal is locked");
                Debug.Log("[Emoji Solitaire] Deal " + (i + 1) + " solved in " + game.Moves + " moves.");
            }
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
#endif
