#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LeosDreamHome
{
    // Optional Play Mode test: exercises real Unity UI event callbacks against a
    // separate temporary canvas. It never creates or uses a campaign save manager.
    public static class SolitaireInputSmokeTest
    {
        private static GameObject temporaryCanvas, temporaryEventSystem;
        private static GameObject oldFocus;
        private static EmojiSolitaire controller;
        private static EmojiSolitaireGame model;
        private static FieldInfo renderPendingField;
        private static EventSystem events;
        private static int stage, lastFrame;
        private static double deadline;
        private static bool fullRun, awaitClose;
        private static SolitaireGuide fullGuide;
        private static SolitaireStep fullStep;
        private static int expectedMoves, winCount, winReward, closeCount;

        [MenuItem("Jay Jays/Run Solitaire Input Smoke Test (Play Mode)")]
        public static void Run() { RunTest(false); }

        [MenuItem("Jay Jays/Run Full Solitaire Playthrough (Play Mode)")]
        public static void RunFull() { RunTest(true); }

        private static void RunTest(bool full)
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Solitaire Input] Enter Play Mode first. Then run this menu item.");
                return;
            }
            if (temporaryCanvas != null) return;
            try
            {
                events = EventSystem.current;
                if (events == null)
                {
                    temporaryEventSystem = new GameObject("Solitaire Input Test EventSystem", typeof(EventSystem));
                    events = temporaryEventSystem.GetComponent<EventSystem>();
                }
                oldFocus = events.currentSelectedGameObject;
                temporaryCanvas = new GameObject("Solitaire Input Test (Temporary)",
                    typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = temporaryCanvas.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32760;
                var scaler = temporaryCanvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                controller = temporaryCanvas.AddComponent<EmojiSolitaire>();
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                controller.BuildUI(temporaryCanvas.transform, font);
                fullRun = full;
                awaitClose = false;
                winCount = winReward = closeCount = 0;
                fullGuide = full ? new SolitaireGuide(0) : null;
                controller.OnVictory += reward => { winCount++; winReward = reward; };
                controller.OnClosed += () => closeCount++;
                controller.StartLevel(3);
                // Read only the isolated game's rules model; no modifications or
                // direct game moves bypass the UI methods under test.
                model = (EmojiSolitaireGame)typeof(EmojiSolitaire)
                    .GetField("game", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
                renderPendingField = typeof(EmojiSolitaire).GetField("renderPending", BindingFlags.Instance | BindingFlags.NonPublic);
                stage = 0;
                lastFrame = Time.frameCount;
                deadline = EditorApplication.timeSinceStartup + (fullRun ? 180 : 20);
                EditorApplication.update += Tick;
                Debug.Log(fullRun
                    ? "[Solitaire Input] Playing all 52 cards through Unity UI events. Please do not interact until PASS/FAIL."
                    : "[Solitaire Input] Testing tap, drag, invalid drop, duplicate release and undo. Do not interact for a moment.");
            }
            catch (Exception error) { Finish(false, error.Message); }
        }

        private static void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || controller == null)
                { Finish(false, "Play Mode ended."); return; }
                if (EditorApplication.timeSinceStartup > deadline)
                { Finish(false, "Timed out. Make sure Play Mode is not paused."); return; }
                if (lastFrame == Time.frameCount || (bool)renderPendingField.GetValue(controller)) return;
                if (fullRun && awaitClose)
                {
                    Require(closeCount == 1 && winCount == 1 && model.IsWon,
                        "Continue did not close exactly once after victory.");
                    Finish(true, "Full level 3: all 52 cards played through UI; one victory, 230 coins, one Continue callback. No campaign save changed.");
                    return;
                }
                var board = temporaryCanvas.transform.Find("EmojiSolitaireModal/SolitairePanel/DealUI");
                if (board == null || !board.gameObject.activeInHierarchy) return;
                lastFrame = Time.frameCount;
                if (fullRun) { FullTick(board); return; }

                switch (stage)
                {
                    case 0:
                        Require(model.Moves == 0 && model.Pile(12).Count == 24, "Initial deal expected.");
                        Tap(board, "Column3Card3"); // Cat Ace
                        stage++;
                        break;
                    case 1:
                        Tap(board, "Foundation9"); // Cat foundation
                        stage++;
                        break;
                    case 2:
                        Require(model.Moves == 1 && model.Pile(9).Count == 1, "Tap-to-move Ace failed.");
                        Drag(board, "Column0Card0", "Column5Card5"); // Smile 4 onto Cat 5
                        stage++;
                        break;
                    case 3:
                        Require(model.Moves == 2 && model.Pile(0).Count == 0 &&
                                model.Pile(5).Count == 7, "Drag-to-move failed or duplicated.");
                        Drag(board, "Column6Card6", "Column5Card6"); // Frog 3 onto Smile 4: same group, invalid
                        stage++;
                        break;
                    case 4:
                        Require(model.Moves == 2 && model.Pile(6).Count == 7, "Invalid drag changed the deal.");
                        Tap(board, "Undo");
                        stage++;
                        break;
                    case 5:
                        Require(model.Moves == 1 && model.Pile(0).Count == 1 && model.Pile(9).Count == 1,
                            "Undo failed after drag.");
                        Finish(true, "Tap-to-move, drag-to-move, duplicate release rejection, invalid drop and undo passed. No campaign data changed.");
                        break;
                }
            }
            catch (Exception error) { Finish(false, error.Message); }
        }

        private static string PileTile(int pile, int index)
        {
            if (pile == 7) return "Waste";
            if (pile >= 8) return "Foundation" + pile;
            return "Column" + pile + "Card" + index;
        }

        private static void FullTick(Transform board)
        {
            switch (stage)
            {
                case 0:
                    if (model.IsWon)
                    {
                        Require(model.FoundationCount == 52 && winCount == 1 &&
                            winReward == EmojiSolitaireDeals.Reward(3), "Missing or repeated victory/reward.");
                        Tap(board, "Exit");
                        awaitClose = true;
                        return;
                    }
                    Require(fullGuide.TrySuggest(model, out fullStep), "No verified move during full UI test.");
                    expectedMoves = model.Moves + 1;
                    if (fullStep.IsDraw)
                    {
                        Tap(board, "Stock");
                        stage = 2;
                    }
                    else
                    {
                        // The visible header is clickable even when the rest of
                        // a card is covered by the next card in a tableau run.
                        Tap(board, PileTile(fullStep.From, fullStep.Index), true);
                        stage = 1;
                    }
                    break;
                case 1:
                    Tap(board, PileTile(fullStep.To, model.Pile(fullStep.To).Count - 1));
                    stage = 2;
                    break;
                case 2:
                    Require(model.Moves == expectedMoves, "A full UI move did not complete once: " +
                        fullStep.From + "," + fullStep.Index + "," + fullStep.To);
                    int cards = 0;
                    for (int p = 0; p <= 12; p++) cards += model.Pile(p).Count;
                    Require(cards == 52, "Card lost in UI move.");
                    Require(winCount == (model.IsWon ? 1 : 0), "Unexpected victory callback.");
                    stage = 0;
                    break;
            }
        }

        private static GameObject Tile(Transform board, string name)
        {
            var tile = board.Find(name);
            if (tile == null) throw new InvalidOperationException("Missing card or control: " + name);
            return tile.gameObject;
        }

        private static Vector2 Center(GameObject obj)
        {
            var rect = obj.GetComponent<RectTransform>();
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private static PointerEventData Press(GameObject obj, bool header = false)
        {
            Vector2 position = Center(obj);
            if (header)
            {
                var rect = obj.GetComponent<RectTransform>();
                position = RectTransformUtility.WorldToScreenPoint(null,
                    rect.TransformPoint(new Vector3(rect.rect.center.x, rect.rect.yMax - 15f, 0)));
            }
            var data = new PointerEventData(events)
            {
                pointerId = 123456,
                button = PointerEventData.InputButton.Left,
                position = position,
                pressPosition = position
            };
            ExecuteEvents.Execute(obj, data, ExecuteEvents.pointerDownHandler);
            return data;
        }

        private static void Tap(Transform board, string name, bool header = false)
        {
            var obj = Tile(board, name);
            var data = Press(obj, header);
            ExecuteEvents.Execute(obj, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(obj, data, ExecuteEvents.pointerClickHandler);
        }

        private static void Drag(Transform board, string from, string to)
        {
            var obj = Tile(board, from);
            var data = Press(obj);
            data.position = Center(Tile(board, to));
            data.dragging = true;
            ExecuteEvents.Execute(obj, data, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(obj, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(obj, data, ExecuteEvents.pointerUpHandler);
            // A second release and click must not award/move the same card again.
            ExecuteEvents.Execute(obj, data, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(obj, data, ExecuteEvents.pointerClickHandler);
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void Finish(bool ok, string message)
        {
            EditorApplication.update -= Tick;
            if (temporaryCanvas != null)
            {
                temporaryCanvas.SetActive(false);
                if (EditorApplication.isPlaying) UnityEngine.Object.Destroy(temporaryCanvas);
                else UnityEngine.Object.DestroyImmediate(temporaryCanvas);
            }
            if (events != null && oldFocus != null && oldFocus.activeInHierarchy)
                events.SetSelectedGameObject(oldFocus);
            if (temporaryEventSystem != null)
            {
                if (EditorApplication.isPlaying) UnityEngine.Object.Destroy(temporaryEventSystem);
                else UnityEngine.Object.DestroyImmediate(temporaryEventSystem);
            }
            temporaryCanvas = temporaryEventSystem = oldFocus = null;
            controller = null;
            model = null;
            fullGuide = null;
            renderPendingField = null;
            events = null;
            if (ok) Debug.Log("[Solitaire Input] PASS: " + message);
            else Debug.LogError("[Solitaire Input] FAIL: " + message);
        }
    }
}
#endif
