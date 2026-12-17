using System;
using System.Collections;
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
    public class HybridPuzzleController : MonoBehaviour
    {
        private class GridCell { public bool occupied; public int colorIndex; public string solitaireTag; public Image bg; public Text label; }
        private class DockPiece
        {
            public bool used;
            public List<Vector2Int> cells = new List<Vector2Int>();
            public List<int> colors = new List<int>();
            public List<string> tags = new List<string>();
            public RectTransform slotRoot;
            public RectTransform pieceRoot;
            public CanvasGroup canvasGroup;
            public Vector2 origAnchoredPos;
            public Vector2Int dragGrabOffset;
            public bool wasDragged;
        }

        public Action<int, string> OnVictory;
        public Action OnClosed;

        private const int GridSize = 8, TraySize = 7;
        private readonly GridCell[,] _grid = new GridCell[GridSize, GridSize];
        private readonly Image[] _traySlots = new Image[TraySize];
        private readonly Text[] _trayLabels = new Text[TraySize];
        private readonly List<int> _trayColors = new List<int>();
        private readonly List<string> _trayTags = new List<string>();
        private readonly DockPiece[] _dock = new DockPiece[3];

        private readonly Color[] _palette =
        {
            new Color(0.95f, 0.34f, 0.42f),
            new Color(0.24f, 0.72f, 0.96f),
            new Color(0.32f, 0.84f, 0.46f),
            new Color(0.98f, 0.72f, 0.22f),
            new Color(0.76f, 0.38f, 0.94f)
        };
        private readonly string[] _tagNames = { "KEY", "HOME", "LEAF", "CAFE", "ART", "SOFA", "BOX" };

        private Font _font;
        private GameObject _modalRoot, _winBanner;
        private RectTransform _gridContainer, _dragLayer;
        private Text _scoreTxt, _bannerTxt, _winTxt;
        private Image _progressFill;
        private Button _exitButton;
        private int _level = 1, _score, _targetScore = 1000, _selectedDockIndex = 0;
        private bool _roundOver;
        private DockPiece _draggingPiece;

        private static readonly Vector2Int[][] Shapes =
        {
            new[] { new Vector2Int(0, 0) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) },
            new[] { new Vector2Int(0, 0), new Vector2Int(0, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0) },
            new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(1, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1) },
            new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(2, 1) },
            new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) }
        };

        public void BuildUI(Transform canvasRoot, Font uiFont)
        {
            _font = uiFont;
            _modalRoot = new GameObject("PuzzleModal");
            _modalRoot.transform.SetParent(canvasRoot, false);
            var mr = _modalRoot.AddComponent<RectTransform>();
            mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = mr.offsetMax = Vector2.zero;
            var dim = _modalRoot.AddComponent<Image>();
            dim.color = new Color(0.06f, 0.03f, 0.12f, 0.84f);

            RectTransform card = Panel("PuzzleCard", _modalRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-390f, -490f), new Vector2(390f, 490f), new Color(0.14f, 0.17f, 0.27f, 0.98f));

            _scoreTxt = Txt("ScoreTxt", card, new Vector2(26f, -20f), new Vector2(460f, 44f), "Score: 0 / 1000", 30, TextAnchor.MiddleLeft, Color.white, true, false, true);
            _exitButton = Btn("ExitBtn", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-115f, -62f), new Vector2(-24f, -20f), "Exit", new Color(0.86f, 0.28f, 0.34f), CloseModal, 22);

            RectTransform barBg = Panel("ProgressBg", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(26f, -84f), new Vector2(-26f, -70f), new Color(0.08f, 0.10f, 0.18f));
            RectTransform barFill = Panel("ProgressFill", barBg, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Color(0.32f, 0.86f, 0.52f));
            _progressFill = barFill.GetComponent<Image>();

            Txt("TrayHint", card, new Vector2(26f, -94f), new Vector2(720f, 28f), "COMBO TRAY: Match 3 identical tags for +350 points!", 18, TextAnchor.MiddleLeft, new Color(1.0f, 0.84f, 0.42f), true, false, true);

            RectTransform trayRow = Panel("SolitaireTray", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-340f, -184f), new Vector2(340f, -124f), new Color(0.09f, 0.11f, 0.19f));
            var tlg = trayRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            tlg.spacing = 8f; tlg.padding = new RectOffset(8, 8, 6, 6);
            tlg.childControlWidth = tlg.childControlHeight = tlg.childForceExpandWidth = tlg.childForceExpandHeight = true;
            for (int i = 0; i < TraySize; i++)
            {
                RectTransform sl = Panel($"TraySlot_{i}", trayRow, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.18f, 0.21f, 0.32f));
                _traySlots[i] = sl.GetComponent<Image>();
                _trayLabels[i] = Txt("Tag", sl, Vector2.zero, Vector2.zero, "", 18, TextAnchor.MiddleCenter, Color.white, false, true, true);
            }

            _bannerTxt = Txt("BannerTxt", card, new Vector2(0f, -192f), new Vector2(780f, 32f), "Tap a piece or press R to Flip! Drag onto grid.", 20, TextAnchor.MiddleCenter, new Color(0.62f, 0.88f, 1.0f), true, false, true);
            _bannerTxt.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _bannerTxt.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _bannerTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
            _bannerTxt.rectTransform.anchoredPosition = new Vector2(0f, -192f);

            RectTransform boardFrame = Panel("BoardFrame", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-252f, -734f), new Vector2(252f, -230f), new Color(0.09f, 0.11f, 0.19f));
            _gridContainer = boardFrame;
            var glg = boardFrame.gameObject.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(56f, 56f);
            glg.spacing = new Vector2(4f, 4f);
            glg.padding = new RectOffset(14, 14, 14, 14);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = GridSize;

            for (int r = 0; r < GridSize; r++)
            {
                for (int c = 0; c < GridSize; c++)
                {
                    RectTransform cellRt = Panel($"Cell_{r}_{c}", boardFrame, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.18f, 0.22f, 0.34f));
                    Text lbl = Txt("Tag", cellRt, Vector2.zero, Vector2.zero, "", 15, TextAnchor.MiddleCenter, Color.white, false, true, true);
                    _grid[r, c] = new GridCell { bg = cellRt.GetComponent<Image>(), label = lbl };
                }
            }

            // Bottom Dock with 3 Piece Slots + Flip Button
            RectTransform dockRow = Panel("PieceDock", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-345f, 24f), new Vector2(215f, 194f), new Color(0.09f, 0.11f, 0.19f));
            var dlg = dockRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            dlg.spacing = 12f; dlg.padding = new RectOffset(12, 12, 12, 12);
            dlg.childControlWidth = dlg.childControlHeight = dlg.childForceExpandWidth = dlg.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                RectTransform slot = Panel($"DockSlot_{i}", dockRow, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.15f, 0.18f, 0.28f));
                _dock[i] = new DockPiece { slotRoot = slot };
                AddSlotPointerEvents(slot.gameObject, idx);
            }

            Button flipBtn = Btn("FlipPieceBtn", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(228f, 24f), new Vector2(345f, 194f), "FLIP\n[R]", new Color(0.24f, 0.56f, 0.88f), () => FlipPiece(_selectedDockIndex), 26);

            _dragLayer = new GameObject("DragLayer").AddComponent<RectTransform>();
            _dragLayer.SetParent(card, false);
            _dragLayer.anchorMin = Vector2.zero; _dragLayer.anchorMax = Vector2.one; _dragLayer.offsetMin = _dragLayer.offsetMax = Vector2.zero;

            _winBanner = Panel("WinBanner", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280f, -120f), new Vector2(280f, 120f), new Color(0.16f, 0.08f, 0.28f, 0.98f)).gameObject;
            _winTxt = Txt("WinTxt", _winBanner.transform, Vector2.zero, Vector2.zero, "LEVEL CLEAR!", 30, TextAnchor.MiddleCenter, new Color(1.0f, 0.82f, 0.36f), false, true, true);
            _winBanner.SetActive(false);
            _modalRoot.SetActive(false);
        }

        private void Update()
        {
            if (_modalRoot == null || !_modalRoot.activeSelf || _roundOver) return;

            // Supports the Unity 6 Input System as well as legacy input projects.
            bool flipPressed = false;
            bool rightPressed = false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            flipPressed = keyboard != null && (keyboard.rKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
            var mouse = Mouse.current;
            rightPressed = mouse != null && mouse.rightButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            flipPressed = Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Space);
            rightPressed = Input.GetMouseButtonDown(1);
#endif
            if (flipPressed)
            {
                if (_draggingPiece != null)
                {
                    int idx = Array.IndexOf(_dock, _draggingPiece);
                    if (idx >= 0) FlipPiece(idx, true);
                }
                else
                {
                    FlipPiece(_selectedDockIndex);
                }
            }

            if (_draggingPiece != null && rightPressed)
            {
                int idx = Array.IndexOf(_dock, _draggingPiece);
                if (idx >= 0) FlipPiece(idx, true);
            }
        }

        public void StartLevel(int level)
        {
            if (_modalRoot == null || _modalRoot.activeSelf) return;
            gameObject.SetActive(true);
            StopAllCoroutines();
            _draggingPiece = null;
            _level = Mathf.Max(1, level);
            _score = 0;
            _targetScore = 700 + (_level * 250);
            _roundOver = false;
            _selectedDockIndex = 0;
            _winBanner.SetActive(false);
            _trayColors.Clear();
            _trayTags.Clear();

            for (int r = 0; r < GridSize; r++)
                for (int c = 0; c < GridSize; c++)
                {
                    _grid[r, c].occupied = false;
                    _grid[r, c].solitaireTag = "";
                }

            int prefill = Mathf.Min(14, 3 + _level);
            for (int i = 0; i < prefill; i++)
            {
                int r = UnityEngine.Random.Range(4, GridSize);
                int c = UnityEngine.Random.Range(0, GridSize);
                _grid[r, c].occupied = true;
                _grid[r, c].colorIndex = UnityEngine.Random.Range(0, _palette.Length);
                _grid[r, c].solitaireTag = _tagNames[UnityEngine.Random.Range(0, _tagNames.Length)];
            }

            RefillDock();
            SelectFirstAvailableDockPiece();
            RefreshBoardVisuals();
            RefreshTrayVisuals();
            UpdateScoreUI();
            _bannerTxt.text = "Tap a piece or press R to Flip! Drag onto grid.";
            _modalRoot.transform.SetAsLastSibling();
            _modalRoot.SetActive(true);
            if (_exitButton && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_exitButton.gameObject);
        }

        private void CloseModal()
        {
            if (_modalRoot == null || !_modalRoot.activeSelf) return;
            _roundOver = true;
            _draggingPiece = null;
            StopAllCoroutines();
            _modalRoot.SetActive(false);
            gameObject.SetActive(false);
            OnClosed?.Invoke();
        }

        private void SelectFirstAvailableDockPiece()
        {
            for (int i = 0; i < 3; i++)
            {
                if (_dock[i] != null && !_dock[i].used)
                {
                    _selectedDockIndex = i;
                    HighlightSelectedSlot();
                    return;
                }
            }
        }

        private void HighlightSelectedSlot()
        {
            for (int i = 0; i < 3; i++)
            {
                if (_dock[i]?.slotRoot == null) continue;
                var img = _dock[i].slotRoot.GetComponent<Image>();
                if (img != null)
                    img.color = (i == _selectedDockIndex && !_dock[i].used)
                        ? new Color(0.24f, 0.30f, 0.46f)
                        : new Color(0.15f, 0.18f, 0.28f);
            }
        }

        public void FlipPiece(int dockIndex, bool keepDragging = false)
        {
            if (_roundOver || dockIndex < 0 || dockIndex >= 3) return;
            DockPiece p = _dock[dockIndex];
            if (p == null || p.used || p.cells.Count == 0) return;

            _selectedDockIndex = dockIndex;
            HighlightSelectedSlot();

            // Rotate 90 degrees clockwise and normalize back to (0,0) top-left origin
            int minX = int.MaxValue, minY = int.MaxValue;
            List<Vector2Int> rotated = new List<Vector2Int>(p.cells.Count);
            for (int i = 0; i < p.cells.Count; i++)
            {
                Vector2Int v = p.cells[i];
                Vector2Int nv = new Vector2Int(-v.y, v.x);
                rotated.Add(nv);
                if (nv.x < minX) minX = nv.x;
                if (nv.y < minY) minY = nv.y;
            }
            for (int i = 0; i < rotated.Count; i++)
                p.cells[i] = new Vector2Int(rotated[i].x - minX, rotated[i].y - minY);

            RebuildPieceVisual(p, keepDragging ? 56f : 32f);
            if (!keepDragging)
                CenterPieceInSlot(p);
            else
                p.dragGrabOffset = Vector2Int.zero;

            _bannerTxt.text = "Flipped block! Drag onto grid or tap again.";
        }

        private void RefillDock()
        {
            for (int i = 0; i < 3; i++)
            {
                DockPiece p = _dock[i];
                p.used = false;
                p.cells.Clear(); p.colors.Clear(); p.tags.Clear();

                Vector2Int[] shape = Shapes[UnityEngine.Random.Range(0, Shapes.Length)];
                int baseCol = UnityEngine.Random.Range(0, _palette.Length);
                for (int k = 0; k < shape.Length; k++)
                {
                    p.cells.Add(shape[k]);
                    p.colors.Add((k == 0 || UnityEngine.Random.value > 0.35f) ? baseCol : UnityEngine.Random.Range(0, _palette.Length));
                    p.tags.Add(UnityEngine.Random.value < 0.65f ? _tagNames[UnityEngine.Random.Range(0, _tagNames.Length)] : "");
                }

                RebuildPieceVisual(p, 32f);
                CenterPieceInSlot(p);
            }
            SelectFirstAvailableDockPiece();
        }

        private void RebuildPieceVisual(DockPiece p, float cellSize)
        {
            if (p.pieceRoot != null) Destroy(p.pieceRoot.gameObject);

            GameObject go = new GameObject("PieceVisual");
            go.transform.SetParent(p.slotRoot, false);
            p.pieceRoot = go.AddComponent<RectTransform>();
            p.canvasGroup = go.AddComponent<CanvasGroup>();
            p.canvasGroup.blocksRaycasts = false;

            float step = cellSize + (cellSize > 40f ? 4f : 2f);
            int maxX = 0, maxY = 0;
            foreach (var c in p.cells) { if (c.x > maxX) maxX = c.x; if (c.y > maxY) maxY = c.y; }
            float w = (maxX + 1) * step;
            float h = (maxY + 1) * step;
            p.pieceRoot.sizeDelta = new Vector2(w, h);

            for (int i = 0; i < p.cells.Count; i++)
            {
                Vector2Int c = p.cells[i];
                RectTransform block = Panel($"Blk_{i}", p.pieceRoot, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(c.x * step, -(c.y + 1) * step),
                    new Vector2(c.x * step + cellSize, -c.y * step),
                    _palette[p.colors[i]]);
                if (!string.IsNullOrEmpty(p.tags[i]))
                    Txt("Tag", block, Vector2.zero, Vector2.zero, p.tags[i], cellSize > 40f ? 14 : 10, TextAnchor.MiddleCenter, Color.white, false, true, true);
            }
        }

        private void CenterPieceInSlot(DockPiece p)
        {
            if (p.pieceRoot == null) return;
            p.pieceRoot.SetParent(p.slotRoot, false);
            p.pieceRoot.anchorMin = p.pieceRoot.anchorMax = p.pieceRoot.pivot = new Vector2(0.5f, 0.5f);
            p.pieceRoot.anchoredPosition = Vector2.zero;
        }

        private void AddSlotPointerEvents(GameObject slotGo, int idx)
        {
            EventTrigger et = slotGo.AddComponent<EventTrigger>();

            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener((data) =>
            {
                if (_roundOver || _dock[idx].used) return;
                _dock[idx].wasDragged = false;
                _selectedDockIndex = idx;
                HighlightSelectedSlot();
            });
            et.triggers.Add(down);

            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener((data) =>
            {
                if (_roundOver || _dock[idx].used || _dock[idx].wasDragged) return;
                FlipPiece(idx, false);
            });
            et.triggers.Add(click);

            var beginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            beginDrag.callback.AddListener((data) =>
            {
                if (_roundOver || _dock[idx].used) return;
                _dock[idx].wasDragged = true;
                _draggingPiece = _dock[idx];
                _selectedDockIndex = idx;
                HighlightSelectedSlot();
                RebuildPieceVisual(_draggingPiece, 56f);
                _draggingPiece.pieceRoot.SetParent(_dragLayer, true);
                _draggingPiece.pieceRoot.pivot = new Vector2(0.25f, 0.75f);
            });
            et.triggers.Add(beginDrag);

            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener((data) =>
            {
                if (_draggingPiece == null) return;
                var ped = (PointerEventData)data;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_dragLayer, ped.position, ped.pressEventCamera, out Vector2 lp);
                _draggingPiece.pieceRoot.anchoredPosition = lp;
                PreviewPlacement(_draggingPiece, ped);
            });
            et.triggers.Add(drag);

            var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            endDrag.callback.AddListener((data) =>
            {
                if (_draggingPiece == null) return;
                var ped = (PointerEventData)data;
                bool placed = TryPlacePiece(_draggingPiece, ped);
                ClearPreview();
                if (!placed)
                {
                    RebuildPieceVisual(_draggingPiece, 32f);
                    CenterPieceInSlot(_draggingPiece);
                }
                _draggingPiece = null;
            });
            et.triggers.Add(endDrag);
        }

        private bool GetTargetCell(DockPiece p, PointerEventData ped, out int baseR, out int baseC)
        {
            baseR = baseC = -1;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_gridContainer, ped.position, ped.pressEventCamera, out Vector2 lp)) return false;
            float x = lp.x + (_gridContainer.rect.width * 0.5f) - 14f;
            float y = (_gridContainer.rect.height * 0.5f) - lp.y - 14f;
            baseC = Mathf.FloorToInt(x / 60f);
            baseR = Mathf.FloorToInt(y / 60f);
            return CanPlace(p, baseR, baseC);
        }

        private bool CanPlace(DockPiece p, int baseR, int baseC)
        {
            foreach (var cell in p.cells)
            {
                int r = baseR + cell.y;
                int c = baseC + cell.x;
                if (r < 0 || r >= GridSize || c < 0 || c >= GridSize || _grid[r, c].occupied) return false;
            }
            return true;
        }

        private void PreviewPlacement(DockPiece p, PointerEventData ped)
        {
            ClearPreview();
            if (!GetTargetCell(p, ped, out int br, out int bc)) return;
            for (int i = 0; i < p.cells.Count; i++)
            {
                int r = br + p.cells[i].y;
                int c = bc + p.cells[i].x;
                Color col = _palette[p.colors[i]];
                _grid[r, c].bg.color = new Color(col.r, col.g, col.b, 0.45f);
            }
        }

        private void ClearPreview() => RefreshBoardVisuals();

        private bool TryPlacePiece(DockPiece p, PointerEventData ped)
        {
            if (_roundOver || p == null || p.used || !GetTargetCell(p, ped, out int br, out int bc)) return false;

            for (int i = 0; i < p.cells.Count; i++)
            {
                int r = br + p.cells[i].y;
                int c = bc + p.cells[i].x;
                _grid[r, c].occupied = true;
                _grid[r, c].colorIndex = p.colors[i];
                _grid[r, c].solitaireTag = p.tags[i];
            }

            p.used = true;
            if (p.pieceRoot != null) Destroy(p.pieceRoot.gameObject);
            _score += p.cells.Count * 15;

            CheckLineClears();
            RefreshBoardVisuals();
            RefreshTrayVisuals();
            UpdateScoreUI();

            if (_score >= _targetScore)
            {
                HandleVictory();
                return true;
            }

            if (_dock[0].used && _dock[1].used && _dock[2].used) RefillDock();
            else SelectFirstAvailableDockPiece();

            if (!AnyMovePossible())
            {
                _bannerTxt.text = "No moves left! Shuffling fresh pieces...";
                RefillDock();
            }
            return true;
        }

        private bool AnyMovePossible()
        {
            for (int i = 0; i < 3; i++)
            {
                if (_dock[i].used) continue;
                for (int r = 0; r < GridSize; r++)
                    for (int c = 0; c < GridSize; c++)
                        if (CanPlace(_dock[i], r, c)) return true;
            }
            return false;
        }

        private void CheckLineClears()
        {
            List<int> fullRows = new List<int>();
            List<int> fullCols = new List<int>();

            for (int r = 0; r < GridSize; r++)
            {
                bool full = true;
                for (int c = 0; c < GridSize; c++) if (!_grid[r, c].occupied) { full = false; break; }
                if (full) fullRows.Add(r);
            }
            for (int c = 0; c < GridSize; c++)
            {
                bool full = true;
                for (int r = 0; r < GridSize; r++) if (!_grid[r, c].occupied) { full = false; break; }
                if (full) fullCols.Add(c);
            }

            int lines = fullRows.Count + fullCols.Count;
            if (lines == 0) return;

            HashSet<Vector2Int> toClear = new HashSet<Vector2Int>();
            foreach (int r in fullRows) for (int c = 0; c < GridSize; c++) toClear.Add(new Vector2Int(r, c));
            foreach (int c in fullCols) for (int r = 0; r < GridSize; r++) toClear.Add(new Vector2Int(r, c));

            foreach (var pos in toClear)
            {
                GridCell cell = _grid[pos.x, pos.y];
                if (!string.IsNullOrEmpty(cell.solitaireTag) && _trayColors.Count < TraySize)
                {
                    _trayColors.Add(cell.colorIndex);
                    _trayTags.Add(cell.solitaireTag);
                }
                cell.occupied = false;
                cell.solitaireTag = "";
            }

            int pts = lines * 200;
            _score += pts;
            _bannerTxt.text = $"LINE CLEAR x{lines}! +{pts} pts!";
            ResolveSolitaireTray();
        }

        private void ResolveSolitaireTray()
        {
            bool matched = true;
            while (matched && _trayTags.Count >= 3)
            {
                matched = false;
                for (int i = 0; i < _trayTags.Count; i++)
                {
                    string tag = _trayTags[i];
                    List<int> same = new List<int>();
                    for (int j = 0; j < _trayTags.Count; j++) if (_trayTags[j] == tag) same.Add(j);
                    if (same.Count >= 3)
                    {
                        for (int k = 2; k >= 0; k--) { _trayTags.RemoveAt(same[k]); _trayColors.RemoveAt(same[k]); }
                        _score += 350;
                        _bannerTxt.text = $"COMBO TRIPLE [{tag}]! +350 pts!";
                        matched = true;
                        break;
                    }
                }
            }
            if (_trayTags.Count >= TraySize)
            {
                _trayTags.Clear();
                _trayColors.Clear();
            }
        }

        private void HandleVictory()
        {
            if (_roundOver) return;
            _roundOver = true;
            int coinsEarned = 140 + (_level * 25);
            _winTxt.text = $"LEVEL {_level} COMPLETE!\n+{coinsEarned} Coins";
            _winBanner.SetActive(true);
            // Report success immediately. The campaign manager owns reward,
            // level advancement, room unlocking, and saving. No direct writes.
            OnVictory?.Invoke(coinsEarned, "");
            if (_modalRoot.activeSelf) StartCoroutine(AutoCloseAfterWin());
        }

        private IEnumerator AutoCloseAfterWin()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            CloseModal();
        }

        private void RefreshBoardVisuals()
        {
            for (int r = 0; r < GridSize; r++)
            {
                for (int c = 0; c < GridSize; c++)
                {
                    GridCell cell = _grid[r, c];
                    if (cell.occupied)
                    {
                        cell.bg.color = _palette[cell.colorIndex];
                        cell.label.text = cell.solitaireTag;
                    }
                    else
                    {
                        cell.bg.color = new Color(0.18f, 0.22f, 0.34f);
                        cell.label.text = "";
                    }
                }
            }
        }

        private void RefreshTrayVisuals()
        {
            for (int i = 0; i < TraySize; i++)
            {
                if (i < _trayTags.Count)
                {
                    _traySlots[i].color = _palette[_trayColors[i]];
                    _trayLabels[i].text = _trayTags[i];
                }
                else
                {
                    _traySlots[i].color = new Color(0.18f, 0.21f, 0.32f);
                    _trayLabels[i].text = "";
                }
            }
        }

        private void UpdateScoreUI()
        {
            _scoreTxt.text = $"Score: {_score} / {_targetScore}";
            float pct = Mathf.Clamp01((float)_score / Mathf.Max(1, _targetScore));
            _progressFill.rectTransform.anchorMax = new Vector2(pct, 1f);
        }

        private RectTransform Panel(string n, Transform p, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, Color col)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>(); rt.anchorMin = a0; rt.anchorMax = a1; rt.offsetMin = o0; rt.offsetMax = o1;
            var im = g.AddComponent<Image>(); im.sprite = ProceduralSpriteFactory.GetRoundedSquare(); im.type = Image.Type.Sliced; im.color = col;
            return rt;
        }

        private Text Txt(string n, Transform p, Vector2 pos, Vector2 sz, string txt, int fs, TextAnchor al, Color col, bool tl, bool st, bool b)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false);
            var rt = g.AddComponent<RectTransform>();
            if (st) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
            else { rt.anchorMin = rt.anchorMax = rt.pivot = tl ? new Vector2(0f, 1f) : new Vector2(0f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = sz; }
            var t = g.AddComponent<Text>(); t.font = _font; t.text = txt; t.fontSize = fs; t.fontStyle = b ? FontStyle.Bold : FontStyle.Normal; t.alignment = al; t.color = col;
            return t;
        }

        private Button Btn(string n, Transform p, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, string lbl, Color col, UnityAction act, int fs = 22)
        {
            var rt = Panel(n, p, a0, a1, o0, o1, col);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = rt.GetComponent<Image>();
            b.onClick.AddListener(act);
            Txt("Label", rt, Vector2.zero, Vector2.zero, lbl, fs, TextAnchor.MiddleCenter, Color.white, false, true, true);
            return b;
        }
    }
}