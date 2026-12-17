using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LeosDreamHome
{
    public sealed class EmojiSolitaire : MonoBehaviour
    {
        public Action<int> OnVictory;
        public Action OnClosed;

        private static readonly string[] SuitNames = { "Smile", "Cat", "Dog", "Frog" };
        private static readonly string[] SuitCodes = { "SM", "CA", "DO", "FR" };
        // Two DARK suits and two RED suits. Both groups and individual suits are
        // identified by readable words, independently of the color or emoji.
        private static readonly Color[] SuitInks =
        {
            new Color32(36, 65, 124, 255),  // Smile: navy
            new Color32(174, 32, 62, 255),  // Cat: cherry
            new Color32(172, 54, 26, 255),  // Dog: vermilion
            new Color32(33, 100, 64, 255)   // Frog: forest
        };
        private static readonly Color[] SuitPapers =
        {
            new Color32(233, 240, 255, 255),
            new Color32(255, 232, 239, 255),
            new Color32(255, 238, 224, 255),
            new Color32(228, 248, 233, 255)
        };
        private static readonly Color Ink = new Color32(24, 33, 49, 255);
        private static readonly Color Navy = new Color32(17, 25, 40, 255);
        private static readonly Color Slate = new Color32(39, 52, 73, 255);
        private static readonly Color Cream = new Color32(250, 248, 239, 255);
        private static readonly Color Mint = new Color32(126, 249, 179, 255);
        private static readonly Color GuideColor = new Color32(92, 223, 255, 255);
        private static readonly Color Amber = new Color32(255, 202, 83, 255);
        private static readonly Color ErrorColor = new Color32(255, 145, 145, 255);
        private static readonly Color Muted = new Color32(185, 200, 219, 255);
        private const float CardW = 174f;
        private const float CardH = 146f;
        private const float TableauY = 342f;
        private const float TableauHeight = 572f;
        private const float DragThreshold = 12f; // canvas units, not device pixels

        private sealed class Hit
        {
            public RectTransform Rect;
            public Button Button;
            public int Pile = -1;
            public int Index = -1;
            public bool IsCard => Pile >= 0 && Index >= 0;
            public Action Click;
        }

        private sealed class DropZone
        {
            public int Pile;
            public RectTransform Rect;
            public RectTransform Border;
            public Image[] Lines;
        }

        private sealed class CardVisual
        {
            public int Pile, Index;
            public RectTransform Border;
        }

        private readonly EmojiSolitaireGame game = new EmojiSolitaireGame();
        private SolitaireGuide guide;
        private bool recovering, hintStock;
        private int hintedDestination = -1;
        private string recoveryPosition = "";
        private RectTransform stockGuideBorder;
        private Text guideButtonLabel;
        private readonly Texture2D[] icons = new Texture2D[4];
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Hit> hits = new List<Hit>();
        private readonly List<DropZone> dropZones = new List<DropZone>();
        private readonly List<CardVisual> cardVisuals = new List<CardVisual>();
        private RectTransform modal, panel, content, dragLayer, ghost;
        private Canvas rootCanvas;
        private Text feedbackLabel, restartLabel, exitLabel, newDealLabel;
        private Font font;
        private GameObject previousFocus;
        private int level, retry, selectedPile = -1, selectedIndex = -1, hoverPile = -1;
        private bool victorySent, confirmingExit, confirmingRestart, confirmingNew, renderPending;
        private bool pointerActive, dragging;
        private int pointerSource; // 1 = mouse, 2 = touch, 3 = event-only
        private int eventPointerId = int.MinValue, releasedFrame = -1;
        private int legacyFingerId = -1;
        private Hit pressedHit;
        private Vector2 pressPosition;
        private float lastSelectTime = -100f;
        private string feedback = "";
        private string focusKey = "";

        public void BuildUI(Transform parentCanvas, Font uiFont)
        {
            font = uiFont;
            var parent = parentCanvas.GetComponentInParent<Canvas>();
            rootCanvas = parent != null ? parent.rootCanvas : null;
            for (int i = 0; i < icons.Length; i++)
            {
                string path = "EmojiSolitaire/" + SuitNames[i];
                icons[i] = Resources.Load<Texture2D>(path);
                if (icons[i] == null)
                {
                    var sprite = Resources.Load<Sprite>(path);
                    if (sprite != null) icons[i] = sprite.texture;
                }
            }

            modal = Rect("EmojiSolitaireModal", parentCanvas);
            Stretch(modal);
            var shade = modal.gameObject.AddComponent<Image>();
            shade.color = new Color(.035f, .05f, .08f, .98f);
            shade.raycastTarget = true;
            panel = Rect("SolitairePanel", modal);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(1500, 1000);
            Paint(panel, Navy, false);
            modal.gameObject.SetActive(false);
        }

        public void StartLevel(int campaignLevel)
        {
            if (modal == null) throw new InvalidOperationException("BuildUI must run before StartLevel.");
            if (modal.gameObject.activeSelf) return;
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            level = campaignLevel;
            retry = 0;
            victorySent = false;
            modal.SetAsLastSibling();
            modal.gameObject.SetActive(true);
            StartDeal();
        }

        private void StartDeal()
        {
            int deal = EmojiSolitaireDeals.DealIndex(level, retry);
            game.NewGame(EmojiSolitaireDeals.Get(deal));
            guide = new SolitaireGuide(deal);
            ClearSelection();
            ResetConfirmations();
            feedback = "Drag or tap cards. Hint shows a solution move; Guide move plays one for you.";
            focusKey = "Stock";
            RequestRender();
        }

        private void RequestRender() { renderPending = true; }

        private void LateUpdate()
        {
            if (renderPending && modal != null && modal.gameObject.activeInHierarchy)
            {
                renderPending = false;
                Render();
            }
        }

        private Camera UICamera
        {
            get
            {
                if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
                return rootCanvas.worldCamera;
            }
        }

        private void ClearSelection()
        {
            selectedPile = selectedIndex = -1;
            lastSelectTime = -100f;
        }

        private void ClearGuidance()
        {
            recovering = hintStock = false;
            hintedDestination = -1;
            recoveryPosition = "";
            if (guideButtonLabel != null) guideButtonLabel.text = "Guide move";
        }

        private void ResetConfirmations(bool clearGuide = true)
        {
            if (clearGuide) ClearGuidance();
            confirmingExit = confirmingRestart = confirmingNew = false;
            if (restartLabel != null) restartLabel.text = "Retry deal";
            if (exitLabel != null) exitLabel.text = game.IsWon ? "Continue" : "Leave";
            if (newDealLabel != null) newDealLabel.text = "New deal";
        }

        private void Close()
        {
            if (modal == null || !modal.gameObject.activeSelf) return;
            CancelPointer();
            renderPending = false;
            modal.gameObject.SetActive(false);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousFocus != null && previousFocus.activeInHierarchy ? previousFocus : null);
            OnClosed?.Invoke();
        }

        private void Exit()
        {
            if (game.IsWon || confirmingExit) { Close(); return; }
            ResetConfirmations();
            confirmingExit = true;
            feedback = "Leave this deal? Select Leave again to confirm. No coins until you win.";
            focusKey = "Exit";
            RequestRender();
        }

        private void Restart(bool newDeal)
        {
            if (game.IsWon) return;
            if ((newDeal && confirmingNew) || (!newDeal && confirmingRestart) || game.Moves == 0)
            {
                if (newDeal) retry = (retry + 1) % EmojiSolitaireDeals.Count;
                StartDeal();
                return;
            }
            ResetConfirmations();
            if (newDeal) confirmingNew = true; else confirmingRestart = true;
            feedback = "Select the same button again to discard this deal.";
            focusKey = newDeal ? "NewDeal" : "Restart";
            RequestRender();
        }

        private void Draw()
        {
            if (game.IsWon) return;
            ResetConfirmations();
            game.Draw(out feedback);
            ClearSelection();
            focusKey = "Stock";
            RequestRender();
        }

        private void Undo()
        {
            if (game.IsWon) return;
            ResetConfirmations();
            game.Undo(out feedback);
            ClearSelection();
            focusKey = "Undo";
            RequestRender();
        }

        // Hint only marks a move. Guide move performs exactly one valid action,
        // through the same normal Draw/CommitMove path as mouse/touch/keyboard.
        private void ShowHint()
        {
            if (game.IsWon || guide == null || renderPending) return;
            ResetConfirmations();
            ClearSelection();
            if (!guide.TrySuggest(game, out SolitaireStep step))
            {
                feedback = "Different route. Guide move can recover to a proven position; your deal may still be solvable.";
                RefreshInteraction();
                return;
            }
            if (step.IsDraw)
            {
                hintStock = true;
                feedback = game.Pile(EmojiSolitaireGame.StockPile).Count > 0
                    ? "Hint: draw one card from Stock." : "Hint: recycle the Waste into Stock.";
            }
            else
            {
                SelectSource(step.From, step.Index);
                hintedDestination = step.To;
                var card = game.Pile(step.From)[step.Index];
                string from = step.From == EmojiSolitaireGame.WastePile ? "Waste"
                    : step.From < 7 ? "column " + (step.From + 1) : SuitNames[step.From - 8] + " foundation";
                string to = step.To < 7 ? "column " + (step.To + 1) : SuitNames[step.To - 8] + " foundation";
                feedback = "Hint: move " + Rank(card.Rank) + " " + SuitNames[card.Suit] + " from " + from + " to " + to + ".";
            }
            RefreshInteraction();
        }

        private void GuideMove()
        {
            if (game.IsWon || guide == null || renderPending) return;
            // A recovery deliberately discards some of the player's own moves;
            // require a second press at the very same position before rewinding.
            if (recovering && recoveryPosition == game.PositionKey())
            {
                ResetConfirmations();
                ClearSelection();
                int undone = guide.RewindToCheckpoint(game);
                if (!guide.IsCheckpoint(game))
                {
                    StartDeal();
                    feedback = "Returned to the verified starting deal. Use Hint or Guide move.";
                }
                else
                {
                    feedback = "Rewound " + undone + " action(s) to a proven solution position. Use Hint or Guide move.";
                    focusKey = "GuideMove";
                    RequestRender();
                }
                return;
            }

            ResetConfirmations();
            if (guide.TrySuggest(game, out SolitaireStep step))
            {
                if (step.IsDraw) Draw();
                else if (!CommitMove(step.From, step.Index, step.To))
                {
                    feedback = "The suggested move changed. Try Hint again.";
                    RefreshInteraction();
                }
                // Keep keyboard focus on the assist button for repeated legal
                // actions. It does not automatically run or award anything.
                if (!game.IsWon) focusKey = "GuideMove";
                return;
            }

            ClearSelection();
            recovering = true;
            recoveryPosition = game.PositionKey();
            if (guideButtonLabel != null) guideButtonLabel.text = "Recover?";
            feedback = "Off the proven route. Press Recover? again to undo to the last verified position.";
            RefreshInteraction();
        }

        private static string PileKey(int pile, int index)
        {
            if (pile == EmojiSolitaireGame.WastePile) return "Waste";
            if (pile >= EmojiSolitaireGame.FirstFoundation) return "Foundation" + pile;
            return "Column" + pile + "Card" + index;
        }

        private void SelectSource(int pile, int index)
        {
            selectedPile = pile;
            selectedIndex = index;
            lastSelectTime = Time.unscaledTime;
            focusKey = PileKey(pile, index);
            var c = game.Pile(pile)[index];
            int legal = 0;
            foreach (var zone in dropZones)
                if (game.CanMove(pile, index, zone.Pile, out _)) legal++;

            feedback = Rank(c.Rank) + " " + SuitNames[c.Suit] + " (" + Group(c.Suit) + ") selected. " +
                (legal > 0 ? "Tap or drag to a green outline." : "No legal destination. Try another card or the stock.");
        }

        private bool CommitMove(int from, int index, int to)
        {
            if (!game.TryMove(from, index, to, out feedback)) return false;
            ClearGuidance();
            ClearSelection();
            focusKey = PileKey(to, game.Pile(to).Count - 1);
            if (game.IsWon && !victorySent)
            {
                victorySent = true;
                focusKey = "Exit";
                OnVictory?.Invoke(EmojiSolitaireDeals.Reward(level));
            }
            RequestRender();
            return true;
        }

        private void ClickPile(int pile, int index)
        {
            if (game.IsWon || renderPending) return;
            ResetConfirmations();
            focusKey = PileKey(pile, index);
            if (selectedPile == pile && selectedIndex == index)
            {
                // Quick double-tap sends an eligible card to its own foundation.
                var c = game.Pile(pile)[index];
                int target = EmojiSolitaireGame.FirstFoundation + c.Suit;
                if (Time.unscaledTime - lastSelectTime <= .42f &&
                    game.CanMove(pile, index, target, out _) && CommitMove(pile, index, target)) return;
                ClearSelection();
                feedback = "Selection cleared.";
            }
            else if (selectedPile >= 0 && selectedPile != pile &&
                game.CanMove(selectedPile, selectedIndex, pile, out _))
            {
                if (CommitMove(selectedPile, selectedIndex, pile)) return;
            }
            else if (game.CanSelect(pile, index))
            {
                // Re-selecting a different valid source is always allowed.
                SelectSource(pile, index);
            }
            else if (selectedPile >= 0 && selectedPile != pile)
            {
                game.CanMove(selectedPile, selectedIndex, pile, out feedback);
            }
            else
            {
                feedback = pile < 7 && index >= 0
                    ? "Face-down card. Move the exposed cards to reveal it."
                    : "Select a face-up card first.";
            }
            RefreshInteraction();
        }

        private void ClickColumn(int col)
        {
            if (game.IsWon || renderPending) return;
            ResetConfirmations();
            if (selectedPile >= 0 && selectedPile != col)
            {
                if (CommitMove(selectedPile, selectedIndex, col)) return;
                RefreshInteraction();
            }
            else if (game.Pile(col).Count == 0) ClickPile(col, -1);
            else
            {
                feedback = "Tap an exposed card, or use the green outline as a destination.";
                RefreshInteraction();
            }
        }

        // Standard UI pointer/drag events and device polling feed one gesture.
        // Polling also covers a decorative graphic intercepting a UI raycast.
        // Keyboard submit remains a normal Button action.
        private void Update()
        {
            if (modal == null || !modal.gameObject.activeInHierarchy || renderPending || content == null) return;
            if (pointerActive && pointerSource == 3) return; // standard UI event-owned gesture
#if ENABLE_INPUT_SYSTEM
            var touch = Touchscreen.current;
            var mouse = Mouse.current;
            if (pointerActive)
            {
                if (pointerSource == 2)
                {
                    if (touch == null) { CancelPointer(); return; }
                    var t = touch.primaryTouch;
                    Vector2 pos = t.position.ReadValue();
                    if (t.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled) CancelPointer();
                    else if (t.press.wasReleasedThisFrame || !t.press.isPressed) ReleasePointer(pos);
                    else TrackPointer(pos);
                    return;
                }
                if (mouse == null) { CancelPointer(); return; }
                Vector2 mp = mouse.position.ReadValue();
                if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed) ReleasePointer(mp);
                else TrackPointer(mp);
                return;
            }
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                BeginPointer(touch.primaryTouch.position.ReadValue(), 2);
                if (touch.primaryTouch.press.wasReleasedThisFrame) ReleasePointer(touch.primaryTouch.position.ReadValue());
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                BeginPointer(mouse.position.ReadValue(), 1);
                if (mouse.leftButton.wasReleasedThisFrame) ReleasePointer(mouse.position.ReadValue());
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (pointerActive && pointerSource == 2)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.fingerId != legacyFingerId) continue;
                    if (t.phase == TouchPhase.Canceled) CancelPointer();
                    else if (t.phase == TouchPhase.Ended) ReleasePointer(t.position);
                    else TrackPointer(t.position);
                    return;
                }
                CancelPointer();
                return;
            }
            if (pointerActive)
            {
                Vector2 pos = Input.mousePosition;
                if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0)) ReleasePointer(pos);
                else TrackPointer(pos);
                return;
            }
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase != TouchPhase.Began) continue;
                    legacyFingerId = t.fingerId;
                    BeginPointer(t.position, 2);
                    break;
                }
            }
            else if (Input.GetMouseButtonDown(0)) BeginPointer(Input.mousePosition, 1);
#endif
        }

        internal void EventPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || modal == null ||
                !modal.gameObject.activeInHierarchy || renderPending) return;
            if (pointerActive)
            {
                // The device-polling pass may already have seen this same press.
                if (eventPointerId == int.MinValue && (data.position - pressPosition).sqrMagnitude < 64f)
                    eventPointerId = data.pointerId;
                return;
            }
            int source = 3;
#if ENABLE_INPUT_SYSTEM
            var touch = Touchscreen.current;
            if (touch != null && (touch.primaryTouch.press.isPressed || touch.primaryTouch.press.wasPressedThisFrame)) source = 2;
            else if (Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.leftButton.wasPressedThisFrame)) source = 1;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                source = 2;
                legacyFingerId = Input.GetTouch(0).fingerId;
            }
            else if (Input.GetMouseButton(0) || Input.GetMouseButtonDown(0)) source = 1;
#endif
            BeginPointer(data.position, source);
            if (pointerActive) eventPointerId = data.pointerId;
        }

        internal void EventPointerDrag(PointerEventData data)
        {
            if (pointerActive && eventPointerId == data.pointerId) TrackPointer(data.position);
        }

        internal void EventPointerUp(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && pointerActive && eventPointerId == data.pointerId)
                ReleasePointer(data.position);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                if (dragging) feedback = "Drag canceled. Card returned.";
                CancelPointer();
            }
        }

        private Hit HitAt(Vector2 pos)
        {
            // Last drawn cards are visually on top. This prevents a tap on an
            // overlapping card body from selecting a covered card.
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                Hit hit = hits[i];
                if (hit.Rect == null || !hit.Rect.gameObject.activeInHierarchy) continue;
                if (hit.Button != null && !hit.Button.IsInteractable()) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(hit.Rect, pos, UICamera)) return hit;
            }
            return null;
        }

        private int DropAt(Vector2 pos)
        {
            foreach (var zone in dropZones)
                if (RectTransformUtility.RectangleContainsScreenPoint(zone.Rect, pos, UICamera)) return zone.Pile;
            return -1;
        }

        private void BeginPointer(Vector2 pos, int source)
        {
            // Even if both the raycaster and device polling deliver a very quick
            // tap in the same frame, commit it only once.
            if (pointerActive || releasedFrame == Time.frameCount || renderPending) return;
            eventPointerId = int.MinValue;
            pressedHit = HitAt(pos);
            if (pressedHit == null) return;
            pointerSource = source;
            pressPosition = pos;
            pointerActive = true;
            dragging = false;
        }

        private void TrackPointer(Vector2 pos)
        {
            if (!pointerActive) return;
            if (!dragging && pressedHit != null && pressedHit.IsCard &&
                game.CanSelect(pressedHit.Pile, pressedHit.Index))
            {
                float scale = rootCanvas != null ? Mathf.Max(.2f, rootCanvas.scaleFactor) : 1f;
                if ((pos - pressPosition).sqrMagnitude >= (DragThreshold * scale) * (DragThreshold * scale))
                {
                    dragging = true;
                    ResetConfirmations();
                    SelectSource(pressedHit.Pile, pressedHit.Index);
                    CreateGhost();
                }
            }
            if (dragging)
            {
                PositionGhost(pos);
                hoverPile = DropAt(pos);
                RefreshInteraction();
            }
        }

        private void ReleasePointer(Vector2 pos)
        {
            if (!pointerActive) return;
            TrackPointer(pos); // capture a drag whose final movement occurs on release
            Hit start = pressedHit;
            bool wasDragging = dragging;
            int destination = wasDragging ? DropAt(pos) : -1;
            pointerActive = false;
            eventPointerId = int.MinValue;
            releasedFrame = Time.frameCount;
            pressedHit = null;
            dragging = false;
            hoverPile = -1;
            DestroyGhost();

            if (wasDragging && start != null)
            {
                if (destination >= 0 && CommitMove(start.Pile, start.Index, destination)) return;
                if (destination < 0) feedback = "Drop on a green column or foundation. Card returned.";
                else feedback += " Card returned.";
                RefreshInteraction();
                return;
            }

            // A tap must begin and end on the same visible control. Releasing
            // elsewhere cancels instead of accidentally clicking a different card.
            if (start != null && ReferenceEquals(start, HitAt(pos)))
            {
                if (start.Button != null && start.Button.IsInteractable())
                {
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(start.Button.gameObject);
                    start.Button.onClick.Invoke();
                }
                else if (start.Button == null) start.Click?.Invoke();
            }
            else RefreshInteraction();
        }

        private void CancelPointer()
        {
            pointerActive = dragging = false;
            eventPointerId = int.MinValue;
            pressedHit = null;
            hoverPile = -1;
            DestroyGhost();
            if (feedbackLabel != null) RefreshInteraction();
        }

        private void CreateGhost()
        {
            DestroyGhost();
            if (dragLayer == null || selectedPile < 0) return;
            var source = game.Pile(selectedPile);
            int count = source.Count - selectedIndex;
            float step = 29f;
            ghost = Rect("DraggedCards", dragLayer);
            ghost.anchorMin = ghost.anchorMax = new Vector2(.5f, .5f);
            ghost.pivot = new Vector2(.5f, 1f);
            ghost.sizeDelta = new Vector2(CardW, CardH + (count - 1) * step);
            var g = ghost.gameObject.AddComponent<CanvasGroup>();
            g.alpha = .92f;
            g.interactable = false;
            g.blocksRaycasts = false;
            for (int i = 0; i < count; i++)
            {
                var tile = At("GhostCard" + i, ghost, 0, i * step, CardW, CardH);
                RenderFace(tile, source[selectedIndex + i], false);
            }
        }

        private void PositionGhost(Vector2 pos)
        {
            if (ghost == null || dragLayer == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, pos, UICamera, out Vector2 local))
                ghost.anchoredPosition = local + new Vector2(0, 22);
        }

        private void DestroyGhost()
        {
            if (ghost != null)
            {
                ghost.gameObject.SetActive(false);
                Destroy(ghost.gameObject);
                ghost = null;
            }
        }

        private static string Rank(int rank)
        {
            switch (rank) { case 1: return "A"; case 11: return "J"; case 12: return "Q"; case 13: return "K"; default: return rank.ToString(); }
        }

        private static string Group(int suit) => suit == 1 || suit == 2 ? "RED" : "DARK";

        private void Render()
        {
            CancelPointer();
            if (content != null)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }
            content = Rect("DealUI", panel);
            Stretch(content);
            buttons.Clear();
            hits.Clear();
            dropZones.Clear();
            cardVisuals.Clear();
            feedbackLabel = null;
            stockGuideBorder = null;

            Label(content, "Title", 46, 17, 596, 53, "Emoji Solitaire", 46, Color.white, TextAnchor.MiddleLeft, true);
            Label(content, "Level", 48, 70, 608, 35,
                "LEVEL " + level + "    |    " + game.FoundationCount + " / 52 cards    |    " + game.Moves + " moves",
                28, Mint, TextAnchor.MiddleLeft, true);
            Control("ShowHint", 650, 25, 116, 62, "Hint", new Color32(32, 87, 108, 255), ShowHint);
            guideButtonLabel = Control("GuideMove", 778, 25, 135, 62,
                recovering ? "Recover?" : "Guide move", new Color32(32, 87, 108, 255), GuideMove);
            Control("Undo", 925, 25, 132, 62, "Undo", Slate, Undo);
            restartLabel = Control("Restart", 1069, 25, 170, 62, confirmingRestart ? "Confirm" : "Retry deal", Slate, () => Restart(false));
            exitLabel = Control("Exit", 1251, 25, 200, 62, game.IsWon ? "Continue" : confirmingExit ? "Confirm leave" : "Leave",
                game.IsWon ? new Color32(29, 118, 77, 255) : new Color32(115, 40, 67, 255), Exit);

            Label(content, "StockLabel", 48, 112, CardW, 28, "STOCK", 23, Muted, TextAnchor.MiddleCenter, true);
            Label(content, "WasteLabel", 248, 112, CardW, 28, "WASTE", 23, Muted, TextAnchor.MiddleCenter, true);
            Label(content, "FoundationLabel", 648, 112, 774, 28, "FOUNDATIONS  /  ACE TO KING", 23, Muted, TextAnchor.MiddleCenter, true);

            const float topY = 144f;
            int stock = game.Pile(EmojiSolitaireGame.StockPile).Count;
            var stockBtn = Tile("Stock", 48, topY, CardW, CardH, Slate, Draw);
            Label(stockBtn.transform, "StockCount", 0, 14, CardW, 71, stock > 0 ? stock.ToString() : "Recycle",
                stock > 0 ? 50 : 32, Cream, TextAnchor.MiddleCenter, true);
            Label(stockBtn.transform, "StockHint", 0, 88, CardW, 39, stock > 0 ? "Draw a card" : "Turn over",
                23, Mint, TextAnchor.MiddleCenter, true);
            stockGuideBorder = At("StockGuide", content, 48, topY, CardW, CardH);
            BorderLines(stockGuideBorder, CardW, CardH, 5, GuideColor);
            stockGuideBorder.gameObject.SetActive(false);

            var waste = game.Pile(EmojiSolitaireGame.WastePile);
            if (waste.Count > 0) DrawCard(7, waste.Count - 1, waste[waste.Count - 1], 248, topY);
            else EmptyTile(7, 248, topY, "Empty", -1);

            for (int suit = 0; suit < 4; suit++)
            {
                int pile = 8 + suit;
                float x = 648 + suit * 200;
                AddDropZone(pile, x, topY, CardW, CardH, false);
                var f = game.Pile(pile);
                if (f.Count > 0) DrawCard(pile, f.Count - 1, f[f.Count - 1], x, topY);
                else EmptyTile(pile, x, topY, "A", suit);
            }

            newDealLabel = Control("NewDeal", 448, topY + 4, CardW, 62, confirmingNew ? "Confirm?" : "New deal", Slate, () => Restart(true));
            Control("Cancel", 448, topY + 78, CardW, 62, "Deselect", Slate, () =>
            {
                ClearSelection(); ResetConfirmations(); feedback = "Selection cleared.";
                focusKey = "Cancel"; RefreshInteraction();
            });

            Label(content, "Rule", 48, 301, 1400, 33,
                "TABLEAU   •   One rank lower, opposite RED / DARK group. Empty columns take Kings.",
                26, Cream, TextAnchor.MiddleLeft, true);

            for (int col = 0; col < 7; col++)
            {
                float x = 48 + col * 200;
                AddDropZone(col, x, TableauY, CardW, TableauHeight, true);
                var t = game.Pile(col);
                if (t.Count == 0) EmptyTile(col, x, TableauY, "King only", -1);
                else
                {
                    int hidden = 0;
                    while (hidden < t.Count && !t[hidden].FaceUp) hidden++;
                    int visibleGaps = Mathf.Max(0, t.Count - hidden - 1);
                    float downStep = 10;
                    float upStep = visibleGaps == 0 ? 43 : Mathf.Min(43, (TableauHeight - CardH - hidden * downStep) / visibleGaps);
                    float y = TableauY;
                    for (int i = 0; i < t.Count; i++)
                    {
                        DrawCard(col, i, t[i], x, y);
                        y += t[i].FaceUp ? upStep : downStep;
                    }
                }
            }

            // Bring outlines in front of cards; they never block pointer targets.
            foreach (var zone in dropZones) zone.Border.SetAsLastSibling();
            foreach (var card in cardVisuals) card.Border.SetAsLastSibling();

            feedbackLabel = Label(content, "Feedback", 48, 921, 1400, 43, "", 27, Amber, TextAnchor.MiddleLeft, true);
            Label(content, "Hint", 48, 967, 1400, 29,
                "Hint: cyan outline  •  Guide move: one legal action  •  Drag, tap, or arrows + Enter",
                22, Muted, TextAnchor.MiddleLeft, false);

            dragLayer = Rect("DragLayer", content);
            Stretch(dragLayer);
            var dragGroup = dragLayer.gameObject.AddComponent<CanvasGroup>();
            dragGroup.interactable = false;
            dragGroup.blocksRaycasts = false;
            dragLayer.SetAsLastSibling();

            RefreshInteraction();
            WireFocus();
            Canvas.ForceUpdateCanvases();
        }

        private void AddDropZone(int pile, float x, float y, float w, float h, bool clickable)
        {
            var zone = At("DropZone_" + pile, content, x, y, w, h);
            Paint(zone, new Color32(25, 36, 52, 255), false);
            if (clickable)
                hits.Add(new Hit { Rect = zone, Pile = pile, Click = () => ClickColumn(pile) });
            var border = At("DropBorder_" + pile, content, x, y, w, h);
            Image[] lines = BorderLines(border, w, h, 4, Mint);
            border.gameObject.SetActive(false);
            dropZones.Add(new DropZone { Pile = pile, Rect = zone, Border = border, Lines = lines });
        }

        private void DrawCard(int pile, int index, EmojiSolitaireGame.Card card, float x, float y)
        {
            var b = Tile(PileKey(pile, index), x, y, CardW, CardH,
                card.FaceUp ? SuitPapers[card.Suit] : Slate, () => ClickPile(pile, index), pile, index);
            RenderFace((RectTransform)b.transform, card, true);
            if (card.FaceUp)
            {
                var border = At("PickBorder", content, x, y, CardW, 29);
                BorderLines(border, CardW, 29, 3, Amber);
                border.gameObject.SetActive(false);
                cardVisuals.Add(new CardVisual { Pile = pile, Index = index, Border = border });
            }
        }

        private void RenderFace(RectTransform tile, EmojiSolitaireGame.Card card, bool alreadyPainted)
        {
            if (!alreadyPainted) Paint(tile, card.FaceUp ? SuitPapers[card.Suit] : Slate, false);
            if (!card.FaceUp)
            {
                Label(tile, "BackTop", 0, 0, CardW, 12, "J J  •  J J", 12, Muted, TextAnchor.MiddleCenter, true);
                Label(tile, "BackQuestion", 0, 37, CardW, 70, "?", 54, Muted, TextAnchor.MiddleCenter, true);
                return;
            }

            Color suit = SuitInks[card.Suit];
            // At least 30 canvas units of each exposed strip remain visible even
            // in the longest legal stack, including rank AND explicit suit/group.
            Bar(tile, "SuitStripe", 0, 0, CardW, 30, suit);
            Label(tile, "Rank", 7, 0, 40, 30, Rank(card.Rank), 27, Color.white, TextAnchor.MiddleLeft, true);
            Label(tile, "SuitGroup", 48, 0, CardW - 51, 30,
                SuitNames[card.Suit].ToUpperInvariant() + " " + Group(card.Suit), 17,
                Color.white, TextAnchor.MiddleLeft, true);
            Icon(tile, card.Suit, 45, 32, 84, 84);
            Label(tile, "ColorName", 0, 116, CardW, 28, Group(card.Suit), 24, suit, TextAnchor.MiddleCenter, true);
        }

        private void EmptyTile(int pile, float x, float y, string text, int suit)
        {
            var b = Tile(PileKey(pile, -1), x, y, CardW, CardH, suit >= 0 ? SuitPapers[suit] : Slate,
                () => ClickPile(pile, -1), pile, -1);
            if (suit >= 0)
            {
                Bar(b.transform, "SuitStripe", 0, 0, CardW, 30, SuitInks[suit]);
                Label(b.transform, "Ace", 7, 0, 40, 30, "A", 27, Color.white, TextAnchor.MiddleLeft, true);
                Label(b.transform, "SuitGroup", 48, 0, CardW - 51, 30,
                    SuitNames[suit].ToUpperInvariant() + " " + Group(suit), 17, Color.white, TextAnchor.MiddleLeft, true);
                Icon(b.transform, suit, 45, 32, 84, 84);
                Label(b.transform, "Empty", 0, 116, CardW, 28, "Start with Ace", 21, SuitInks[suit], TextAnchor.MiddleCenter, true);
            }
            else Label(b.transform, "Empty", 0, 0, CardW, CardH, text, 26, Muted, TextAnchor.MiddleCenter, true);
        }

        private void RefreshInteraction()
        {
            if (stockGuideBorder != null) stockGuideBorder.gameObject.SetActive(hintStock && !game.IsWon);
            if (feedbackLabel != null)
            {
                feedbackLabel.text = game.IsWon
                    ? "YOU WON!  +" + EmojiSolitaireDeals.Reward(level) + " coins. Continue to return home."
                    : feedback;
                feedbackLabel.color = game.IsWon ? Mint : Amber;
            }
            foreach (var visual in cardVisuals)
            {
                if (visual.Border == null) continue;
                bool selected = visual.Pile == selectedPile &&
                    (visual.Pile < 7 ? visual.Index >= selectedIndex : visual.Index == selectedIndex);
                visual.Border.gameObject.SetActive(selected && selectedIndex >= 0);
            }
            foreach (var zone in dropZones)
            {
                if (zone.Border == null) continue;
                bool legal = selectedPile >= 0 && game.CanMove(selectedPile, selectedIndex, zone.Pile, out _);
                bool hovered = dragging && hoverPile == zone.Pile;
                zone.Border.gameObject.SetActive(legal || hovered);
                Color color = hovered ? (legal ? Color.white : ErrorColor)
                    : (legal && zone.Pile == hintedDestination ? GuideColor : Mint);
                foreach (var line in zone.Lines) line.color = color;
            }
        }

        private void Icon(Transform parent, int suit, float x, float y, float w, float h)
        {
            if (icons[suit] == null)
            {
                Label(parent, "EmojiFallback", x, y, w, h, SuitCodes[suit], 31, Ink, TextAnchor.MiddleCenter, true);
                return;
            }
            var r = At("Emoji", parent, x, y, w, h);
            var image = r.gameObject.AddComponent<RawImage>();
            image.texture = icons[suit];
            image.raycastTarget = false;
        }

        private Text Control(string key, float x, float y, float w, float h, string text, Color color, UnityAction act)
        {
            Button b = Tile(key, x, y, w, h, color, act);
            return Label(b.transform, "Label", 0, 0, w, h, text,
                key == "GuideMove" ? 21 : 24, Color.white, TextAnchor.MiddleCenter, true);
        }

        private Button Tile(string key, float x, float y, float w, float h, Color color, UnityAction act,
            int pile = -1, int index = -1)
        {
            var r = At(key, content, x, y, w, h);
            var img = Paint(r, color, true);
            var btn = r.gameObject.AddComponent<SolitaireInputButton>();
            btn.Bind(this);
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(.91f, .97f, 1f);
            colors.selectedColor = new Color(.76f, .90f, 1f);
            colors.pressedColor = new Color(.72f, .83f, .91f);
            colors.fadeDuration = .06f;
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                if (renderPending || dragging) return;
                focusKey = key;
                act();
            });
            buttons.Add(btn);
            hits.Add(new Hit { Rect = r, Button = btn, Pile = pile, Index = index });
            return btn;
        }

        private void WireFocus()
        {
            if (buttons.Count == 0) return;
            Button focused = null;
            if (game.IsWon)
            {
                foreach (Button button in buttons)
                {
                    button.interactable = button.name == "Exit";
                    if (button.interactable)
                    {
                        focused = button;
                        button.navigation = new Navigation { mode = Navigation.Mode.None };
                    }
                }
                if (EventSystem.current != null && focused != null)
                    EventSystem.current.SetSelectedGameObject(focused.gameObject);
                return;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                Button b = buttons[i];
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnLeft = buttons[(i + buttons.Count - 1) % buttons.Count];
                nav.selectOnRight = buttons[(i + 1) % buttons.Count];
                nav.selectOnUp = nav.selectOnLeft;
                nav.selectOnDown = nav.selectOnRight;
                b.navigation = nav;
                if (b.name == focusKey) focused = b;
            }
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject((focused != null ? focused : buttons[0]).gameObject);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static RectTransform At(string name, Transform parent, float x, float y, float w, float h)
        {
            var r = Rect(name, parent);
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        private static Image Paint(RectTransform r, Color color, bool raycast)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = ProceduralSpriteFactory.GetRoundedSquare();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image Bar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var img = At(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Image[] BorderLines(RectTransform parent, float w, float h, float thick, Color color)
        {
            return new[]
            {
                Bar(parent, "Top", 0, 0, w, thick, color),
                Bar(parent, "Bottom", 0, h - thick, w, thick, color),
                Bar(parent, "Left", 0, 0, thick, h, color),
                Bar(parent, "Right", w - thick, 0, thick, h, color)
            };
        }

        private Text Label(Transform parent, string name, float x, float y, float w, float h, string value, int size, Color color, TextAnchor alignment, bool bold)
        {
            var text = At(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }
    }
}
