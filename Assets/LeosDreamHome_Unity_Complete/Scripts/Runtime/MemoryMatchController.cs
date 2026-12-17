using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LeosDreamHome
{
    public class MemoryMatchController : MonoBehaviour
    {
        private class CardSlot
        {
            public int index;
            public int pairId;
            public string label;
            public Button button;
            public Image bgImage;
            public GameObject artRoot;
            public Text questionText;
            public bool isFaceUp;
            public bool isMatched;
        }

        private GameObject _modalRoot;
        private Text _headerText, _movesText, _pairsText, _statusText;
        private Transform _gridContainer;
        private Font _font;

        private readonly List<CardSlot> _cards = new List<CardSlot>();
        private CardSlot _firstPick;
        private CardSlot _secondPick;
        private bool _inputLocked;
        private bool _roundCompleted;
        private Button _closeButton, _newBoardButton;
        private int _movesLeft;
        private int _pairsFound;
        private int _totalPairs;
        private int _currentDifficulty;

        public Action<int> OnVictory;
        public Action OnClosed;

        private static readonly string[] IconNames =
        {
            "House", "Crown", "Rocket", "Heart", "Star", "Diamond", "Sun", "Flower"
        };

        public void BuildUI(Transform canvasRoot, Font uiFont)
        {
            _font = uiFont;

            RectTransform overlay = CreatePanel("MemoryMatchModal", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.02f, 0.14f, 0.86f));
            _modalRoot = overlay.gameObject;

            RectTransform window = CreatePanel("MemoryWindow", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-560f, -410f), new Vector2(560f, 410f), new Color(0.20f, 0.07f, 0.28f, 0.98f));

            // Header bar
            RectTransform topBar = CreatePanel("TopBar", window, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -92f), new Vector2(-20f, -18f), new Color(0.30f, 0.11f, 0.38f, 1f));
            _headerText = CreateText("Title", topBar, new Vector2(24f, 0f), new Vector2(620f, 64f), "Emoji Memory Match", 30, TextAnchor.MiddleLeft, new Color(1.0f, 0.84f, 0.44f), true);

            _closeButton = CreateButton("CloseBtn", topBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-150f, -26f), new Vector2(-18f, 26f), "Close", new Color(0.78f, 0.22f, 0.36f), CloseModal);

            // Stats bar
            RectTransform statsBar = CreatePanel("StatsBar", window, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -158f), new Vector2(-20f, -102f), new Color(0.15f, 0.05f, 0.22f, 1f));
            _pairsText = CreateText("PairsTxt", statsBar, new Vector2(24f, 0f), new Vector2(360f, 50f), "Pairs: 0 / 6", 24, TextAnchor.MiddleLeft, new Color(0.56f, 0.92f, 0.74f), true);
            _movesText = CreateText("MovesTxt", statsBar, new Vector2(390f, 0f), new Vector2(360f, 50f), "Flips Left: 16", 24, TextAnchor.MiddleLeft, new Color(1.0f, 0.74f, 0.56f), true);

            _newBoardButton = CreateButton("RestartMiniBtn", statsBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-185f, -21f), new Vector2(-16f, 21f), "New Board", new Color(0.28f, 0.58f, 0.82f), () => StartGame(_currentDifficulty));

            // Card Grid Area
            RectTransform gridArea = CreatePanel("CardGridArea", window, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 84f), new Vector2(-24f, -172f), new Color(0.14f, 0.05f, 0.20f, 0.95f));
            GridLayoutGroup glg = gridArea.gameObject.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            glg.cellSize = new Vector2(245f, 165f);
            glg.spacing = new Vector2(16f, 16f);
            glg.padding = new RectOffset(22, 22, 18, 18);
            glg.childAlignment = TextAnchor.MiddleCenter;
            _gridContainer = gridArea;

            // Footer status
            _statusText = CreateText("StatusTxt", window, new Vector2(0f, 0f), new Vector2(1120f, 68f), "Match all pairs to earn bonus coins!", 24, TextAnchor.MiddleCenter, new Color(1.0f, 0.88f, 0.76f), true);
            RectTransform stRt = _statusText.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.anchoredPosition = new Vector2(0f, 12f);
            stRt.sizeDelta = new Vector2(0f, 64f);

            _modalRoot.SetActive(false);
        }

        public void StartGame(int levelHint = 1)
        {
            if (_modalRoot == null || (_modalRoot.activeSelf && _roundCompleted)) return;
            _roundCompleted = false;
            if (_newBoardButton) _newBoardButton.interactable = true;
            _currentDifficulty = Mathf.Max(1, levelHint);
            _headerText.text = $"Level {_currentDifficulty}: Emoji Memory Match";
            gameObject.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();
            _modalRoot.SetActive(true);

            StopAllCoroutines();
            _inputLocked = false;
            _firstPick = null;
            _secondPick = null;

            _totalPairs = 6; // 12 cards (4x3 grid)
            _pairsFound = 0;
            _movesLeft = Mathf.Clamp(18 - (_currentDifficulty / 5), 12, 18);

            for (int i = _gridContainer.childCount - 1; i >= 0; i--)
            {
                var oldCard = _gridContainer.GetChild(i).gameObject;
                oldCard.SetActive(false);
                Destroy(oldCard);
            }
            _cards.Clear();

            List<int> deck = new List<int>();
            for (int p = 0; p < _totalPairs; p++)
            {
                deck.Add(p);
                deck.Add(p);
            }

            // Fisher-Yates shuffle
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int swapIdx = UnityEngine.Random.Range(0, i + 1);
                int temp = deck[i];
                deck[i] = deck[swapIdx];
                deck[swapIdx] = temp;
            }

            for (int i = 0; i < deck.Count; i++)
            {
                int pairId = deck[i];
                CardSlot slot = CreateCardVisual(i, pairId, IconNames[pairId % IconNames.Length]);
                _cards.Add(slot);
            }

            UpdateHUD("Tap two cards to find matching icons!");
            if (EventSystem.current != null && _cards.Count > 0)
                EventSystem.current.SetSelectedGameObject(_cards[0].button.gameObject);
        }

        private CardSlot CreateCardVisual(int index, int pairId, string iconName)
        {
            GameObject go = new GameObject($"Card_{index}");
            go.transform.SetParent(_gridContainer, false);

            Image bg = go.AddComponent<Image>();
            bg.sprite = ProceduralSpriteFactory.GetRoundedSquare();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.38f, 0.16f, 0.46f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;

            // Question mark for face-down state
            Text qLbl = CreateText("QuestionMark", go.transform, Vector2.zero, Vector2.zero, "?", 52, TextAnchor.MiddleCenter, new Color(1.0f, 0.84f, 0.44f), true);
            RectTransform qRt = qLbl.GetComponent<RectTransform>();
            qRt.anchorMin = Vector2.zero;
            qRt.anchorMax = Vector2.one;
            qRt.offsetMin = Vector2.zero;
            qRt.offsetMax = Vector2.zero;

            // Container for colorful procedural emoji icon when face-up
            GameObject artRoot = new GameObject("EmojiArt");
            artRoot.transform.SetParent(go.transform, false);
            RectTransform artRt = artRoot.AddComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0.5f, 0.5f);
            artRt.anchorMax = new Vector2(0.5f, 0.5f);
            artRt.sizeDelta = new Vector2(120f, 120f);
            artRt.anchoredPosition = Vector2.zero;

            BuildProceduralEmojiArt(artRoot.transform, pairId);

            CardSlot slot = new CardSlot
            {
                index = index,
                pairId = pairId,
                label = iconName,
                button = btn,
                bgImage = bg,
                artRoot = artRoot,
                questionText = qLbl,
                isFaceUp = false,
                isMatched = false
            };

            SetCardFace(slot, false);
            btn.onClick.AddListener(() => OnCardClicked(slot));
            return slot;
        }

        private void BuildProceduralEmojiArt(Transform parent, int pairId)
        {
            switch (pairId % 8)
            {
                case 0: // House Emoji
                    AddShape(parent, new Vector2(0f, -14f), new Vector2(64f, 46f), new Color(1.0f, 0.90f, 0.78f), true);
                    AddShape(parent, new Vector2(0f, 18f), new Vector2(78f, 22f), new Color(0.94f, 0.34f, 0.36f), true);
                    AddShape(parent, new Vector2(0f, 34f), new Vector2(46f, 16f), new Color(0.94f, 0.34f, 0.36f), true);
                    AddShape(parent, new Vector2(0f, -22f), new Vector2(18f, 28f), new Color(0.54f, 0.24f, 0.22f), true);
                    AddShape(parent, new Vector2(-18f, -10f), new Vector2(14f, 14f), new Color(0.36f, 0.80f, 0.98f), false);
                    AddShape(parent, new Vector2(18f, -10f), new Vector2(14f, 14f), new Color(0.36f, 0.80f, 0.98f), false);
                    break;

                case 1: // Royal Crown Emoji
                    AddShape(parent, new Vector2(0f, -18f), new Vector2(74f, 22f), new Color(1.0f, 0.78f, 0.22f), true);
                    AddShape(parent, new Vector2(-26f, 4f), new Vector2(18f, 30f), new Color(1.0f, 0.84f, 0.30f), true);
                    AddShape(parent, new Vector2(0f, 10f), new Vector2(20f, 40f), new Color(1.0f, 0.84f, 0.30f), true);
                    AddShape(parent, new Vector2(26f, 4f), new Vector2(18f, 30f), new Color(1.0f, 0.84f, 0.30f), true);
                    AddShape(parent, new Vector2(0f, -18f), new Vector2(12f, 12f), new Color(0.96f, 0.28f, 0.44f), false);
                    AddShape(parent, new Vector2(-22f, -18f), new Vector2(10f, 10f), new Color(0.28f, 0.78f, 0.98f), false);
                    AddShape(parent, new Vector2(22f, -18f), new Vector2(10f, 10f), new Color(0.28f, 0.78f, 0.98f), false);
                    break;

                case 2: // Rocket Emoji
                    AddShape(parent, new Vector2(0f, -34f), new Vector2(22f, 24f), new Color(1.0f, 0.54f, 0.20f), false);
                    AddShape(parent, new Vector2(0f, -30f), new Vector2(12f, 16f), new Color(1.0f, 0.88f, 0.32f), false);
                    AddShape(parent, new Vector2(-24f, -16f), new Vector2(18f, 26f), new Color(0.94f, 0.32f, 0.38f), true);
                    AddShape(parent, new Vector2(24f, -16f), new Vector2(18f, 26f), new Color(0.94f, 0.32f, 0.38f), true);
                    AddShape(parent, new Vector2(0f, 2f), new Vector2(34f, 54f), Color.white, true);
                    AddShape(parent, new Vector2(0f, 34f), new Vector2(24f, 20f), new Color(0.94f, 0.32f, 0.38f), true);
                    AddCircle(parent, new Vector2(0f, 6f), 16f, new Color(0.30f, 0.78f, 0.98f));
                    break;

                case 3: // Heart Emoji
                    AddCircle(parent, new Vector2(-17f, 12f), 38f, new Color(0.98f, 0.26f, 0.44f));
                    AddCircle(parent, new Vector2(17f, 12f), 38f, new Color(0.98f, 0.26f, 0.44f));
                    GameObject diamond = AddShape(parent, new Vector2(0f, -4f), new Vector2(48f, 48f), new Color(0.98f, 0.26f, 0.44f), false);
                    diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    AddCircle(parent, new Vector2(-18f, 16f), 10f, new Color(1f, 0.76f, 0.82f));
                    break;

                case 4: // Gold Star Emoji
                    AddShape(parent, new Vector2(0f, 0f), new Vector2(28f, 78f), new Color(1.0f, 0.82f, 0.24f), true);
                    AddShape(parent, new Vector2(0f, 4f), new Vector2(78f, 26f), new Color(1.0f, 0.82f, 0.24f), true);
                    GameObject starDiag = AddShape(parent, new Vector2(0f, -2f), new Vector2(52f, 52f), new Color(1.0f, 0.76f, 0.20f), true);
                    starDiag.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    break;

                case 5: // Diamond Gem Emoji
                    AddShape(parent, new Vector2(0f, 16f), new Vector2(68f, 24f), new Color(0.46f, 0.90f, 1.0f), true);
                    GameObject gemBottom = AddShape(parent, new Vector2(0f, -4f), new Vector2(48f, 48f), new Color(0.24f, 0.72f, 0.98f), true);
                    gemBottom.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    AddShape(parent, new Vector2(-10f, 16f), new Vector2(22f, 14f), new Color(0.84f, 0.98f, 1.0f), false);
                    break;

                case 6: // Smiling Sun Emoji
                    AddCircle(parent, Vector2.zero, 76f, new Color(1.0f, 0.68f, 0.20f));
                    AddCircle(parent, Vector2.zero, 58f, new Color(1.0f, 0.86f, 0.28f));
                    AddCircle(parent, new Vector2(-11f, 6f), 8f, new Color(0.24f, 0.12f, 0.16f));
                    AddCircle(parent, new Vector2(11f, 6f), 8f, new Color(0.24f, 0.12f, 0.16f));
                    AddShape(parent, new Vector2(0f, -10f), new Vector2(22f, 8f), new Color(0.86f, 0.30f, 0.32f), false);
                    break;

                default: // Potted Flower Emoji
                    AddShape(parent, new Vector2(0f, -26f), new Vector2(36f, 28f), new Color(0.88f, 0.42f, 0.30f), true);
                    AddShape(parent, new Vector2(0f, -10f), new Vector2(42f, 8f), new Color(0.96f, 0.54f, 0.38f), true);
                    AddShape(parent, new Vector2(0f, 8f), new Vector2(8f, 32f), new Color(0.32f, 0.80f, 0.48f), false);
                    AddCircle(parent, new Vector2(-14f, 24f), 22f, new Color(1.0f, 0.48f, 0.72f));
                    AddCircle(parent, new Vector2(14f, 24f), 22f, new Color(1.0f, 0.48f, 0.72f));
                    AddCircle(parent, new Vector2(0f, 36f), 22f, new Color(1.0f, 0.48f, 0.72f));
                    AddCircle(parent, new Vector2(0f, 14f), 22f, new Color(1.0f, 0.48f, 0.72f));
                    AddCircle(parent, new Vector2(0f, 24f), 16f, new Color(1.0f, 0.86f, 0.28f));
                    break;
            }
        }

        private GameObject AddShape(Transform parent, Vector2 pos, Vector2 size, Color col, bool voxel)
        {
            var g = new GameObject("Part");
            g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = g.AddComponent<Image>();
            img.sprite = voxel ? ProceduralSpriteFactory.GetVoxelBlock() : ProceduralSpriteFactory.GetFlatQuad();
            img.color = col;
            img.raycastTarget = false;
            return g;
        }

        private GameObject AddCircle(Transform parent, Vector2 pos, float diameter, Color col)
        {
            var g = new GameObject("Circle");
            g.transform.SetParent(parent, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);
            var img = g.AddComponent<Image>();
            img.sprite = ProceduralSpriteFactory.GetCircle();
            img.color = col;
            img.raycastTarget = false;
            return g;
        }

        private void SetCardFace(CardSlot slot, bool faceUp)
        {
            slot.isFaceUp = faceUp;
            if (slot.isMatched)
            {
                slot.bgImage.color = new Color(0.20f, 0.56f, 0.44f);
                slot.questionText.gameObject.SetActive(false);
                slot.artRoot.SetActive(true);
            }
            else if (faceUp)
            {
                slot.bgImage.color = new Color(0.28f, 0.13f, 0.40f);
                slot.questionText.gameObject.SetActive(false);
                slot.artRoot.SetActive(true);
            }
            else
            {
                slot.bgImage.color = new Color(0.38f, 0.16f, 0.46f);
                slot.questionText.gameObject.SetActive(true);
                slot.artRoot.SetActive(false);
            }
        }

        private void OnCardClicked(CardSlot slot)
        {
            if (_roundCompleted || _inputLocked || slot.isMatched || slot.isFaceUp || _movesLeft <= 0)
                return;

            SetCardFace(slot, true);

            if (_firstPick == null)
            {
                _firstPick = slot;
                return;
            }

            _secondPick = slot;
            _movesLeft--;
            _inputLocked = true;
            StartCoroutine(EvaluatePairRoutine());
        }

        private IEnumerator EvaluatePairRoutine()
        {
            yield return new WaitForSeconds(0.55f);

            if (_firstPick != null && _secondPick != null)
            {
                if (_firstPick.pairId == _secondPick.pairId)
                {
                    _firstPick.isMatched = true;
                    _secondPick.isMatched = true;
                    SetCardFace(_firstPick, true);
                    SetCardFace(_secondPick, true);
                    _pairsFound++;
                    UpdateHUD($"Matched {_firstPick.label}!");
                }
                else
                {
                    SetCardFace(_firstPick, false);
                    SetCardFace(_secondPick, false);
                    UpdateHUD("Not a match — try again!");
                }
            }

            _firstPick = null;
            _secondPick = null;
            _inputLocked = false;

            if (_pairsFound >= _totalPairs && !_roundCompleted)
            {
                _roundCompleted = true;
                _inputLocked = true;
                if (_newBoardButton) _newBoardButton.interactable = false;
                foreach (var card in _cards) card.button.interactable = false;
                if (_closeButton && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
                int reward = 75 + (_movesLeft * 10);
                UpdateHUD($"All Pairs Matched! You won +{reward} Coins!");
                // Save through the shared campaign callback BEFORE closing.
                // Closing during the message cannot lose or duplicate the reward.
                OnVictory?.Invoke(reward);
                yield return new WaitForSecondsRealtime(0.95f);
                CloseModal();
            }
            else if (_movesLeft <= 0)
            {
                UpdateHUD("Out of flips! Tap 'New Board' to retry.");
            }
        }

        private void UpdateHUD(string message)
        {
            if (_pairsText != null) _pairsText.text = $"Pairs: {_pairsFound} / {_totalPairs}";
            if (_movesText != null) _movesText.text = $"Flips Left: {_movesLeft}";
            if (_statusText != null) _statusText.text = message;
        }

        private void CloseModal()
        {
            if (_modalRoot == null || !_modalRoot.activeSelf) return;
            _inputLocked = true;
            StopAllCoroutines();
            _modalRoot.SetActive(false);
            gameObject.SetActive(false);
            OnClosed?.Invoke();
        }

        private RectTransform CreatePanel(string n, Transform p, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, Color col)
        {
            var g = new GameObject(n);
            g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = a0;
            rt.anchorMax = a1;
            rt.offsetMin = o0;
            rt.offsetMax = o1;
            var im = g.AddComponent<Image>();
            im.sprite = ProceduralSpriteFactory.GetRoundedSquare();
            im.type = Image.Type.Sliced;
            im.color = col;
            return rt;
        }

        private Text CreateText(string n, Transform p, Vector2 pos, Vector2 sz, string txt, int fs, TextAnchor al, Color col, bool bold)
        {
            var g = new GameObject(n);
            g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sz;
            var t = g.AddComponent<Text>();
            t.font = _font;
            t.text = txt;
            t.fontSize = fs;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = al;
            t.color = col;
            t.raycastTarget = false;
            var sh = g.AddComponent<Shadow>();
            sh.effectColor = new Color(0.10f, 0.02f, 0.16f, 0.85f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private Button CreateButton(string n, Transform p, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, string lbl, Color col, UnityAction act)
        {
            var rt = CreatePanel(n, p, a0, a1, o0, o1, col);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = rt.GetComponent<Image>();
            b.onClick.AddListener(act);
            var t = CreateText("Label", rt, Vector2.zero, Vector2.zero, lbl, 22, TextAnchor.MiddleCenter, Color.white, true);
            var trt = t.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            return b;
        }
    }
}