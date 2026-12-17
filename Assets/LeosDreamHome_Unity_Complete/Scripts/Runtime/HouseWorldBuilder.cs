using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace LeosDreamHome
{
    public class HouseWorldBuilder : MonoBehaviour
    {
        private class RoomVisualNode
        {
            public RoomType roomType;
            public Vector3 centerPos;
            public GameObject roomRoot;
            public GameObject lockedOverlay;
            public Transform slot1Anchor; // Main furniture set (BlastDecor)
            public Transform slot2Anchor; // Decor furniture set (BlastDecor)
            public Transform wallTransform;
            public Transform ceilingTransform;
            public Transform floorTransform;
            public Transform baseboardTransform;
        }

        private readonly Dictionary<RoomType, RoomVisualNode> _rooms = new Dictionary<RoomType, RoomVisualNode>();
        private readonly Dictionary<string, Vector3> _customSlotPositions = new Dictionary<string, Vector3>();
        private readonly List<GameObject> _exteriorObjects = new List<GameObject>();
        private readonly List<Transform> _clouds = new List<Transform>();
        private readonly List<Transform> _smokePuffs = new List<Transform>();

        private GameObject _sceneSunsetThemeObj;

        // Illustrated Boy (png 14) & Girl (png 11) Avatars
        private Transform _boyRoot, _boyVisual;
        private Transform _girlRoot, _girlVisual;
        private Vector3 _boyTargetPos, _girlTargetPos;
        private float _jumpTimer;
        private RoomType _activeRoom;

        // Full-Screen Room Interior & Free Furniture Dragging
        private bool _isInsideRoomMode;
        private RoomType _focusedInteriorRoom;
        private Camera _mainCam;
        private Vector3 _defaultCamPos;
        private float _defaultCamSize;
        private bool _camDefaultsCaptured;
        private Transform _draggedSlot;
        private string _draggedSlotKey;
        private Vector3 _dragWorldOffset;

        // Reflection cache for New Input System (Mouse.current)
        private static bool _inputReflectionInit;
        private static PropertyInfo _mouseCurrentProp;
        private static PropertyInfo _mousePositionProp;
        private static PropertyInfo _mouseLeftButtonProp;
        private static PropertyInfo _btnIsPressedProp;
        private static PropertyInfo _btnWasPressedProp;
        private static PropertyInfo _btnWasReleasedProp;
        private static MethodInfo _readVector2Method;

        private void Awake()
        {
            InitInputReflection();
            BuildEnvironment();
            BuildHouseStructure();
            BuildCharacters();
            RefreshHouseVisuals();
        }

        private void Update()
        {
            AnimateCloudsAndSmoke();
            AnimateCharacters();
            UpdateRoomCameraZoom();
            HandleInteriorFurnitureDrag();
        }

        private static void InitInputReflection()
        {
            if (_inputReflectionInit) return;
            _inputReflectionInit = true;
            Type mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
            if (mouseType != null)
            {
                _mouseCurrentProp = mouseType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                _mousePositionProp = mouseType.GetProperty("position", BindingFlags.Public | BindingFlags.Instance);
                _mouseLeftButtonProp = mouseType.GetProperty("leftButton", BindingFlags.Public | BindingFlags.Instance);
                if (_mousePositionProp != null)
                    _readVector2Method = _mousePositionProp.PropertyType.GetMethod("ReadValue", Type.EmptyTypes);
                if (_mouseLeftButtonProp != null)
                {
                    Type btnType = _mouseLeftButtonProp.PropertyType;
                    _btnIsPressedProp = btnType.GetProperty("isPressed", BindingFlags.Public | BindingFlags.Instance);
                    _btnWasPressedProp = btnType.GetProperty("wasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance);
                    _btnWasReleasedProp = btnType.GetProperty("wasReleasedThisFrame", BindingFlags.Public | BindingFlags.Instance);
                }
            }
        }

        private static bool TryGetPointerState(out Vector2 screenPos, out bool down, out bool held, out bool up)
        {
            screenPos = Vector2.zero;
            down = held = up = false;

            if (_mouseCurrentProp != null)
            {
                object mouse = _mouseCurrentProp.GetValue(null);
                if (mouse != null && _mousePositionProp != null && _mouseLeftButtonProp != null && _readVector2Method != null)
                {
                    object posControl = _mousePositionProp.GetValue(mouse);
                    object leftBtn = _mouseLeftButtonProp.GetValue(mouse);
                    if (posControl != null && leftBtn != null)
                    {
                        screenPos = (Vector2)_readVector2Method.Invoke(posControl, null);
                        down = _btnWasPressedProp != null && (bool)_btnWasPressedProp.GetValue(leftBtn);
                        held = _btnIsPressedProp != null && (bool)_btnIsPressedProp.GetValue(leftBtn);
                        up = _btnWasReleasedProp != null && (bool)_btnWasReleasedProp.GetValue(leftBtn);
                        return true;
                    }
                }
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            screenPos = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
            return true;
#else
            return false;
#endif
        }

        public void EnterRoomView(RoomType roomType)
        {
            _focusedInteriorRoom = roomType;
            _activeRoom = roomType;
            _isInsideRoomMode = true;
            FocusRoom(roomType);
            ApplyFullScreenRoomVisibility(true);
        }

        public void ExitRoomView()
        {
            _isInsideRoomMode = false;
            if (_draggedSlot != null)
            {
                _draggedSlot.localScale = Vector3.one;
                _draggedSlot = null;
            }
            ApplyFullScreenRoomVisibility(false);
        }

        private void ApplyFullScreenRoomVisibility(bool inside)
        {
            for (int i = 0; i < _exteriorObjects.Count; i++)
                if (_exteriorObjects[i] != null) _exteriorObjects[i].SetActive(!inside);

            if (_sceneSunsetThemeObj != null)
                _sceneSunsetThemeObj.SetActive(!inside);

            float aspect = (_mainCam != null && _mainCam.aspect > 0.1f) ? _mainCam.aspect : (16f / 9f);
            float fullWidth = inside ? Mathf.Max(3.12f, 2.04f * aspect + 0.12f) : 3.12f;

            foreach (var kvp in _rooms)
            {
                RoomVisualNode node = kvp.Value;
                bool isTargetRoom = !inside || kvp.Key.Equals(_focusedInteriorRoom);
                if (node.roomRoot != null) node.roomRoot.SetActive(isTargetRoom);

                if (node.wallTransform != null) node.wallTransform.localScale = new Vector3(fullWidth, 2.06f, 1f);
                if (node.ceilingTransform != null) node.ceilingTransform.localScale = new Vector3(fullWidth, 0.14f, 1f);
                if (node.floorTransform != null) node.floorTransform.localScale = new Vector3(fullWidth, 0.40f, 1f);
                if (node.baseboardTransform != null) node.baseboardTransform.localScale = new Vector3(fullWidth, 0.08f, 1f);
            }
        }

        public void ResetRoomFurniturePositions(RoomType roomType)
        {
            _customSlotPositions.Remove($"{roomType}_0");
            _customSlotPositions.Remove($"{roomType}_1");
            RefreshHouseVisuals();
        }

        private void UpdateRoomCameraZoom()
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            if (!_camDefaultsCaptured)
            {
                _defaultCamPos = _mainCam.transform.position;
                _defaultCamSize = _mainCam.orthographicSize;
                _camDefaultsCaptured = true;
            }

            Vector3 targetPos = _defaultCamPos;
            float targetSize = _defaultCamSize;

            if (_isInsideRoomMode && _rooms.TryGetValue(_focusedInteriorRoom, out RoomVisualNode node))
            {
                targetPos = new Vector3(node.centerPos.x, node.centerPos.y, _defaultCamPos.z);
                targetSize = 1.01f;
            }

            _mainCam.transform.position = Vector3.Lerp(_mainCam.transform.position, targetPos, Time.deltaTime * 10f);
            _mainCam.orthographicSize = Mathf.Lerp(_mainCam.orthographicSize, targetSize, Time.deltaTime * 10f);
        }

        private void HandleInteriorFurnitureDrag()
        {
            if (!_isInsideRoomMode || _mainCam == null) return;
            if (!_rooms.TryGetValue(_focusedInteriorRoom, out RoomVisualNode node)) return;

            if (!TryGetPointerState(out Vector2 screenPos, out bool down, out bool held, out bool up))
                return;

            Vector3 mouseScreen = new Vector3(screenPos.x, screenPos.y, Mathf.Abs(_mainCam.transform.position.z));
            Vector3 mouseWorld = _mainCam.ScreenToWorldPoint(mouseScreen);
            mouseWorld.z = 0f;

            if (down)
            {
                Transform[] slots = { node.slot1Anchor, node.slot2Anchor };
                float bestDist = float.MaxValue;
                Transform bestSlot = null;
                int bestIdx = -1;

                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || slots[i].childCount == 0) continue;
                    Bounds b = CalculateSlotBounds(slots[i]);
                    b.Expand(0.32f);
                    Vector2 m2 = new Vector2(mouseWorld.x, mouseWorld.y);
                    Vector2 c2 = new Vector2(b.center.x, b.center.y);
                    float d = Vector2.Distance(m2, c2);
                    if (b.Contains(new Vector3(mouseWorld.x, mouseWorld.y, b.center.z)) && d < bestDist)
                    {
                        bestDist = d;
                        bestSlot = slots[i];
                        bestIdx = i;
                    }
                }

                if (bestSlot != null)
                {
                    _draggedSlot = bestSlot;
                    _draggedSlotKey = $"{_focusedInteriorRoom}_{bestIdx}";
                    _dragWorldOffset = bestSlot.position - mouseWorld;
                    bestSlot.localScale = Vector3.one * 1.06f;
                }
            }

            if (_draggedSlot != null && held)
            {
                float halfW = (_mainCam.orthographicSize * _mainCam.aspect) - 0.35f;
                Vector3 targetWorld = mouseWorld + _dragWorldOffset;
                Vector3 localInRoom = _draggedSlot.parent.InverseTransformPoint(targetWorld);
                localInRoom.x = Mathf.Clamp(localInRoom.x, -halfW, halfW);
                localInRoom.y = Mathf.Clamp(localInRoom.y, -0.82f, 0.64f);
                localInRoom.z = -0.06f;
                _draggedSlot.localPosition = localInRoom;
                _customSlotPositions[_draggedSlotKey] = localInRoom;
            }

            if (_draggedSlot != null && up)
            {
                _draggedSlot.localScale = Vector3.one;
                _draggedSlot = null;
            }
        }

        private Bounds CalculateSlotBounds(Transform slot)
        {
            SpriteRenderer[] renderers = slot.GetComponentsInChildren<SpriteRenderer>();
            if (renderers.Length == 0) return new Bounds(slot.position, new Vector3(0.6f, 0.6f, 0.2f));
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private GameObject TrackExterior(GameObject go)
        {
            _exteriorObjects.Add(go);
            return go;
        }

        private void BuildEnvironment()
        {
            _sceneSunsetThemeObj = GameObject.Find("Sunset theme");
            if (_sceneSunsetThemeObj != null)
            {
                foreach (SpriteRenderer sr in _sceneSunsetThemeObj.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.sortingOrder >= 0) sr.sortingOrder = -10;
                }
                return;
            }

            TrackExterior(CreateFlatRect("SkyTop", transform, new Vector3(0f, 4.4f, 6.0f), new Vector2(30f, 2.2f), new Color(0.24f, 0.08f, 0.36f), -24));
            TrackExterior(CreateFlatRect("SkyUpperMid", transform, new Vector3(0f, 2.7f, 5.9f), new Vector2(30f, 2.0f), new Color(0.56f, 0.14f, 0.42f), -23));
            TrackExterior(CreateFlatRect("SkyLowerMid", transform, new Vector3(0f, 1.1f, 5.8f), new Vector2(30f, 1.8f), new Color(0.86f, 0.27f, 0.34f), -22));
            TrackExterior(CreateFlatRect("SkyHorizon", transform, new Vector3(0f, -0.4f, 5.7f), new Vector2(30f, 1.8f), new Color(0.96f, 0.49f, 0.28f), -21));

            TrackExterior(CreateCircleSprite("SunDisc", transform, new Vector3(-5.8f, 2.2f, 5.0f), 1.55f, new Color(1.0f, 0.78f, 0.34f, 1.0f), -18));
            TrackExterior(CreateStudRect("GroundPlumLayer", transform, new Vector3(0f, -3.55f, 1f), new Vector2(30f, 1.35f), new Color(0.20f, 0.08f, 0.28f), -5));
            TrackExterior(CreateFlatRect("SunsetGroundGlow", transform, new Vector3(0f, -2.88f, 0.9f), new Vector2(30f, 0.14f), new Color(0.95f, 0.45f, 0.48f), -4));
        }

        private void BuildHouseStructure()
        {
            TrackExterior(CreateVoxelRect("StoneFoundation", transform, new Vector3(0f, -2.65f, 0.2f), new Vector2(7.3f, 0.42f), new Color(0.26f, 0.12f, 0.32f), -1, true));
            TrackExterior(CreateFlatRect("HouseOuterFrame", transform, new Vector3(0f, -0.25f, 0.3f), new Vector2(7.05f, 4.55f), new Color(0.18f, 0.07f, 0.24f), 0));

            TrackExterior(CreateVoxelRect("Chimney", transform, new Vector3(2.15f, 2.75f, 0.25f), new Vector2(0.68f, 1.15f), new Color(0.56f, 0.20f, 0.32f), 0, true));
            TrackExterior(CreateVoxelRect("ChimneyCap", transform, new Vector3(2.15f, 3.32f, 0.2f), new Vector2(0.82f, 0.18f), new Color(0.95f, 0.48f, 0.48f), 1, true));

            TrackExterior(CreateStudRect("RoofLower", transform, new Vector3(0f, 2.22f, 0.15f), new Vector2(7.65f, 0.52f), new Color(0.76f, 0.24f, 0.36f), 2));
            TrackExterior(CreateStudRect("RoofUpper", transform, new Vector3(0f, 2.68f, 0.15f), new Vector2(6.35f, 0.46f), new Color(0.92f, 0.38f, 0.42f), 2));
            TrackExterior(CreateVoxelRect("RoofRidge", transform, new Vector3(0f, 3.02f, 0.15f), new Vector2(4.9f, 0.28f), new Color(0.98f, 0.58f, 0.44f), 2, true));

            for (int i = 0; i < 3; i++)
            {
                GameObject puff = TrackExterior(CreateFlatRect($"Smoke_{i}", transform, new Vector3(2.15f, 3.55f + i * 0.45f, 0.2f), new Vector2(0.24f, 0.24f), new Color(1.0f, 0.72f, 0.68f, 0.65f), 1));
                _smokePuffs.Add(puff.transform);
            }

            Array roomValues = Enum.GetValues(typeof(RoomType));
            Vector3[] roomCenters =
            {
                new Vector3(-1.66f, -1.36f, 0f),
                new Vector3(1.66f, -1.36f, 0f),
                new Vector3(-1.66f, 0.86f, 0f),
                new Vector3(1.66f, 0.86f, 0f)
            };

            Color[] wallColors =
            {
                new Color(0.98f, 0.84f, 0.74f),
                new Color(0.95f, 0.76f, 0.82f),
                new Color(0.88f, 0.76f, 0.94f),
                new Color(0.98f, 0.80f, 0.72f)
            };

            Color[] floorColors =
            {
                new Color(0.58f, 0.28f, 0.30f),
                new Color(0.46f, 0.22f, 0.34f),
                new Color(0.54f, 0.26f, 0.32f),
                new Color(0.50f, 0.24f, 0.32f)
            };

            for (int i = 0; i < roomValues.Length && i < roomCenters.Length; i++)
            {
                RoomType rt = (RoomType)roomValues.GetValue(i);
                BuildSingleRoom(rt, roomCenters[i], wallColors[i % wallColors.Length], floorColors[i % floorColors.Length]);
            }
        }

        private void BuildSingleRoom(RoomType roomType, Vector3 center, Color wallColor, Color floorColor)
        {
            GameObject roomGo = new GameObject($"Room_{roomType}");
            roomGo.transform.SetParent(transform);
            roomGo.transform.position = center;

            GameObject wallGo = CreateFlatRect("Wall", roomGo.transform, Vector3.zero, new Vector2(3.12f, 2.02f), wallColor, 1);
            GameObject ceilGo = CreateFlatRect("CeilingShadow", roomGo.transform, new Vector3(0f, 0.93f, -0.02f), new Vector2(3.12f, 0.14f), new Color(0.20f, 0.06f, 0.24f, 0.18f), 2);

            GameObject floorGo = CreateStudRect("Floor", roomGo.transform, new Vector3(0f, -0.82f, -0.03f), new Vector2(3.12f, 0.36f), floorColor, 3);
            GameObject baseGo = CreateFlatRect("Baseboard", roomGo.transform, new Vector3(0f, -0.62f, -0.03f), new Vector2(3.12f, 0.08f), new Color(0.96f, 0.56f, 0.56f), 3);

            GameObject win = new GameObject("VoxelWindow");
            win.transform.SetParent(roomGo.transform, false);
            win.transform.localPosition = new Vector3(-0.34f, 0.34f, -0.04f);
            win.transform.localScale = new Vector3(0.74f, 0.74f, 1f);
            SpriteRenderer winSr = win.AddComponent<SpriteRenderer>();
            winSr.sprite = ProceduralSpriteFactory.GetWindowPane();
            winSr.color = new Color(1.0f, 0.78f, 0.84f);
            winSr.sortingOrder = 3;

            GameObject slot1 = new GameObject("Slot1_MainAnchor");
            slot1.transform.SetParent(roomGo.transform, false);
            slot1.transform.localPosition = new Vector3(-0.68f, -0.60f, -0.05f);

            GameObject slot2 = new GameObject("Slot2_DecorAnchor");
            slot2.transform.SetParent(roomGo.transform, false);
            slot2.transform.localPosition = new Vector3(0.68f, -0.60f, -0.05f);

            GameObject lockOverlay = CreateFlatRect("LockedOverlay", roomGo.transform, new Vector3(0f, 0f, -0.2f), new Vector2(3.12f, 2.02f), new Color(0.16f, 0.05f, 0.24f, 0.84f), 20);
            CreateVoxelRect("LockPadBody", lockOverlay.transform, new Vector3(0f, -0.08f, -0.02f), new Vector2(0.46f, 0.38f), new Color(1.0f, 0.68f, 0.28f), 22, true);
            CreateFlatRect("LockShackleL", lockOverlay.transform, new Vector3(-0.10f, 0.18f, -0.01f), new Vector2(0.07f, 0.22f), new Color(0.96f, 0.58f, 0.62f), 21);
            CreateFlatRect("LockShackleR", lockOverlay.transform, new Vector3(0.10f, 0.18f, -0.01f), new Vector2(0.07f, 0.22f), new Color(0.96f, 0.58f, 0.62f), 21);
            CreateFlatRect("LockShackleTop", lockOverlay.transform, new Vector3(0f, 0.27f, -0.01f), new Vector2(0.27f, 0.07f), new Color(0.96f, 0.58f, 0.62f), 21);

            _rooms[roomType] = new RoomVisualNode
            {
                roomType = roomType,
                centerPos = center,
                roomRoot = roomGo,
                lockedOverlay = lockOverlay,
                slot1Anchor = slot1.transform,
                slot2Anchor = slot2.transform,
                wallTransform = wallGo.transform,
                ceilingTransform = ceilGo.transform,
                floorTransform = floorGo.transform,
                baseboardTransform = baseGo.transform
            };
        }

        private Sprite LoadCharacterSprite(string assetPath, params string[] resourceNames)
        {
            Sprite raw = null;
#if UNITY_EDITOR
            raw = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (raw == null)
            {
                Texture2D rawTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (rawTex != null)
                    raw = Sprite.Create(rawTex, new Rect(0, 0, rawTex.width, rawTex.height), new Vector2(0.5f, 0f), 100f);
            }
#endif
            if (raw == null && resourceNames != null)
            {
                for (int i = 0; i < resourceNames.Length && raw == null; i++)
                    raw = Resources.Load<Sprite>(resourceNames[i]);
            }

            if (raw == null) return null;

            // Key out white outer paper background just like BlastDecor so the character blends cleanly
            try
            {
                Texture2D src = raw.texture;
                if (src != null && src.isReadable)
                {
                    int w = src.width, h = src.height;
                    Color32[] pixels = src.GetPixels32();
                    Stack<int> pending = new Stack<int>();
                    void Mark(int idx)
                    {
                        Color32 c = pixels[idx];
                        if (c.a == 0 || c.r < 222 || c.g < 222 || c.b < 222) return;
                        pixels[idx] = new Color32(0, 0, 0, 0);
                        pending.Push(idx);
                    }
                    for (int x = 0; x < w; x++) { Mark(x); Mark((h - 1) * w + x); }
                    for (int y = 0; y < h; y++) { Mark(y * w); Mark(y * w + w - 1); }
                    while (pending.Count > 0)
                    {
                        int idx = pending.Pop();
                        if (idx % w > 0) Mark(idx - 1);
                        if (idx % w < w - 1) Mark(idx + 1);
                        if (idx >= w) Mark(idx - w);
                        if (idx < w * (h - 1)) Mark(idx + w);
                    }
                    int l = w, r = 0, b = h, t = 0;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].a == 0) continue;
                        int x = i % w, y = i / w;
                        l = Mathf.Min(l, x); r = Mathf.Max(r, x); b = Mathf.Min(b, y); t = Mathf.Max(t, y);
                    }
                    if (r > l && t > b)
                    {
                        int cw = r - l + 1, ch = t - b + 1;
                        Color32[] cropped = new Color32[cw * ch];
                        for (int y = 0; y < ch; y++)
                            for (int x = 0; x < cw; x++)
                                cropped[y * cw + x] = pixels[(b + y) * w + l + x];
                        Texture2D outTex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                        outTex.wrapMode = TextureWrapMode.Clamp;
                        outTex.SetPixels32(cropped);
                        outTex.Apply();
                        return Sprite.Create(outTex, new Rect(0, 0, cw, ch), new Vector2(0.5f, 0f), 100f);
                    }
                }
            }
            catch { }

            return Sprite.Create(raw.texture, raw.rect, new Vector2(0.5f, 0f), raw.pixelsPerUnit);
        }

        private void BuildCharacters()
        {
            // Boy Sprite: Assets/pictures png 1-18/png (14).png
            GameObject boy = new GameObject("Boy_Avatar");
            boy.transform.SetParent(transform);
            _boyRoot = boy.transform;

            GameObject boyVis = new GameObject("Sprite");
            boyVis.transform.SetParent(_boyRoot, false);
            _boyVisual = boyVis.transform;
            SpriteRenderer boySr = boyVis.AddComponent<SpriteRenderer>();
            boySr.sortingOrder = 15;
            Sprite boySprite = LoadCharacterSprite("Assets/pictures png 1-18/png (14).png", "boy", "png (14)", "BlastDecor/boy");
            if (boySprite != null)
            {
                boySr.sprite = boySprite;
                float scale = 1.05f / Mathf.Max(0.01f, boySprite.bounds.size.y);
                boyVis.transform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                boySr.sprite = ProceduralSpriteFactory.GetVoxelBlock();
                boySr.color = new Color(0.96f, 0.26f, 0.36f);
                boyVis.transform.localScale = new Vector3(0.42f, 0.95f, 1f);
                boyVis.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            }

            // Girl Sprite: Assets/pictures png 1-18/png (11).png
            GameObject girl = new GameObject("Girl_Avatar");
            girl.transform.SetParent(transform);
            _girlRoot = girl.transform;

            GameObject girlVis = new GameObject("Sprite");
            girlVis.transform.SetParent(_girlRoot, false);
            _girlVisual = girlVis.transform;
            SpriteRenderer girlSr = girlVis.AddComponent<SpriteRenderer>();
            girlSr.sortingOrder = 15;
            Sprite girlSprite = LoadCharacterSprite("Assets/pictures png 1-18/png (11).png", "girl", "png (11)", "BlastDecor/girl");
            if (girlSprite != null)
            {
                girlSr.sprite = girlSprite;
                float scale = 1.02f / Mathf.Max(0.01f, girlSprite.bounds.size.y);
                girlVis.transform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                girlSr.sprite = ProceduralSpriteFactory.GetVoxelBlock();
                girlSr.color = new Color(0.16f, 0.82f, 0.86f);
                girlVis.transform.localScale = new Vector3(0.40f, 0.92f, 1f);
                girlVis.transform.localPosition = new Vector3(0f, 0.46f, 0f);
            }

            Array vals = Enum.GetValues(typeof(RoomType));
            if (vals.Length > 0)
            {
                _activeRoom = (RoomType)vals.GetValue(0);
                Vector3 basePos = _rooms[_activeRoom].centerPos + new Vector3(0f, -0.60f, -0.15f);
                _boyRoot.position = basePos + new Vector3(-0.22f, 0f, 0f);
                _girlRoot.position = basePos + new Vector3(0.22f, 0f, 0f);
                _boyTargetPos = _boyRoot.position;
                _girlTargetPos = _girlRoot.position;
            }
        }

        public void FocusRoom(RoomType roomType)
        {
            _activeRoom = roomType;
            if (_rooms.TryGetValue(roomType, out RoomVisualNode node))
            {
                Vector3 basePos = node.centerPos + new Vector3(0f, -0.60f, -0.15f);
                _boyTargetPos = basePos + new Vector3(-0.22f, 0f, 0f);
                _girlTargetPos = basePos + new Vector3(0.22f, 0f, 0f);
            }
        }

        public void TriggerCelebrationJump() => _jumpTimer = 0.65f;

        public void RefreshHouseVisuals()
        {
            var gm = DreamHomeGameManager.Instance;
            Array roomVals = Enum.GetValues(typeof(RoomType));

            foreach (var kvp in _rooms)
            {
                RoomType roomType = kvp.Key;
                RoomVisualNode node = kvp.Value;
                int roomIdx = Array.IndexOf(roomVals, roomType);

                bool unlocked = (gm != null) ? gm.IsRoomUnlocked(roomType) : (roomIdx == 0);
                if (node.lockedOverlay != null) node.lockedOverlay.SetActive(!unlocked);

                node.slot1Anchor.localPosition = _customSlotPositions.TryGetValue($"{roomType}_0", out Vector3 p0) ? p0 : new Vector3(-0.68f, -0.60f, -0.05f);
                node.slot2Anchor.localPosition = _customSlotPositions.TryGetValue($"{roomType}_1", out Vector3 p1) ? p1 : new Vector3(0.68f, -0.60f, -0.05f);

                ClearChildren(node.slot1Anchor);
                ClearChildren(node.slot2Anchor);

                if (gm != null && gm.Catalog != null)
                {
                    foreach (var item in gm.Catalog)
                    {
                        if (item.room != roomType || !gm.IsEquipped(item.id)) continue;
                        Transform targetSlot = (item.slot == FurnitureSlotType.Decor) ? node.slot2Anchor : node.slot1Anchor;
                        BlastDecor.Place(targetSlot, item.id, (int)item.tier);
                    }
                }
            }
        }

        public void RefreshAllRooms() => RefreshHouseVisuals();
        public void UpdateHouseVisuals() => RefreshHouseVisuals();

        private void AnimateCloudsAndSmoke()
        {
            for (int i = 0; i < _clouds.Count; i++)
            {
                Vector3 p = _clouds[i].position;
                p.x += (0.18f + i * 0.05f) * Time.deltaTime;
                if (p.x > 9.5f) p.x = -9.5f;
                _clouds[i].position = p;
            }
            for (int i = 0; i < _smokePuffs.Count; i++)
            {
                Vector3 p = _smokePuffs[i].position;
                p.y += 0.35f * Time.deltaTime;
                p.x = 2.15f + Mathf.Sin(Time.time * 2f + i) * 0.12f;
                if (p.y > 4.8f) p.y = 3.45f;
                _smokePuffs[i].position = p;
            }
        }

        private void AnimateCharacters()
        {
            if (_jumpTimer > 0f) _jumpTimer -= Time.deltaTime;
            float jumpArc = (_jumpTimer > 0f) ? Mathf.Sin((1f - (_jumpTimer / 0.65f)) * Mathf.PI) * 0.42f : 0f;

            AnimateSpriteCharacter(_boyRoot, _boyVisual, _boyTargetPos, jumpArc, 0f);
            AnimateSpriteCharacter(_girlRoot, _girlVisual, _girlTargetPos, jumpArc, 1.4f);
        }

        private void AnimateSpriteCharacter(Transform root, Transform visual, Vector3 targetPos, float jumpArc, float phase)
        {
            if (root == null || visual == null) return;
            Vector3 current = root.position;
            float dist = Vector2.Distance(new Vector2(current.x, current.y), new Vector2(targetPos.x, targetPos.y));

            if (dist > 0.04f)
            {
                root.position = Vector3.MoveTowards(current, targetPos, 3.4f * Time.deltaTime);
                root.localScale = new Vector3((targetPos.x >= current.x) ? 1f : -1f, 1f, 1f);
                float walkHop = Mathf.Abs(Mathf.Sin(Time.time * 14f + phase)) * 0.08f;
                visual.localPosition = new Vector3(0f, walkHop + jumpArc, 0f);
                visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 14f + phase) * 6f);
            }
            else
            {
                visual.localRotation = Quaternion.identity;
                float idleBob = Mathf.Sin(Time.time * 3.2f + phase) * 0.015f;
                visual.localPosition = new Vector3(0f, idleBob + jumpArc, 0f);
            }
        }

        private void ClearChildren(Transform t) { if (t != null) for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }
        private GameObject CreateFlatRect(string n, Transform p, Vector3 lp, Vector2 sz, Color col, int ord) { var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = new Vector3(sz.x, sz.y, 1f); var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = ProceduralSpriteFactory.GetFlatQuad(); sr.color = col; sr.sortingOrder = ord; return g; }
        private GameObject CreateVoxelRect(string n, Transform p, Vector3 lp, Vector2 sz, Color col, int ord, bool bev) { var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = new Vector3(sz.x, sz.y, 1f); var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = bev ? ProceduralSpriteFactory.GetVoxelBlock() : ProceduralSpriteFactory.GetFlatQuad(); sr.color = col; sr.sortingOrder = ord; return g; }
        private GameObject CreateStudRect(string n, Transform p, Vector3 lp, Vector2 sz, Color col, int ord) { var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = new Vector3(sz.x, sz.y, 1f); var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = ProceduralSpriteFactory.GetStudTile(); sr.color = col; sr.sortingOrder = ord; return g; }
        private GameObject CreateCircleSprite(string n, Transform p, Vector3 lp, float d, Color col, int ord) { var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = new Vector3(d, d, 1f); var sr = g.AddComponent<SpriteRenderer>(); sr.sprite = ProceduralSpriteFactory.GetCircle(); sr.color = col; sr.sortingOrder = ord; return g; }
    }
}