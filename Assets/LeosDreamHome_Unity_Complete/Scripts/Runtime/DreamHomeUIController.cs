using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LeosDreamHome
{
    public class DreamHomeUIController : MonoBehaviour
    {
        private HouseWorldBuilder _worldBuilder;
        private HybridPuzzleController _puzzleController;
        private MemoryMatchController _memoryController;
        private EmojiSolitaire _solitaireController;
        private readonly MinigameRun minigameRun = new MinigameRun();
        private readonly System.Collections.Generic.List<CanvasGroup> homeInputGroups = new System.Collections.Generic.List<CanvasGroup>();
        private string pendingCompletionToast;
        private Button _playButton;
        private Font _uiFont;

        private Text _coinsText, address, moveLabel;
        private Button move;
        private float confirmUntil;
        private readonly System.Collections.Generic.List<int> startingRooms = new System.Collections.Generic.List<int>();
        private DreamHomeGameManager G => DreamHomeGameManager.Instance;
        private void Update(){
            if(confirmUntil>0 && Time.unscaledTime>confirmUntil){
                confirmUntil=0;
                RefreshMove();
            }
        }
        private void RefreshMove(){
            address.text=$"{G.SaveData.home+1}/3   {G.Address}   {G.CountSpots()}/8";
            move.interactable=G.Ready;
            moveLabel.text=!G.Ready ? "Decorate 8 spots" : G.SaveData.home==2 ? "Finish game" :
                confirmUntil>Time.unscaledTime ? "Confirm move" : G.SaveData.home==0 ? "Move to suburbs" : "Move to city";
        }
        private void NextHome(){
            if(!G.Ready)return;
            if(G.SaveData.home==2){ MovingMenu.FinishCampaign();return; }
            if(confirmUntil<=Time.unscaledTime){
                confirmUntil=Time.unscaledTime+8;
                RefreshMove();
                ShowToast("Move out? Furniture stays here. You keep your coins and level.");
                return;
            }
            if(G.Move()){
                move.interactable=false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }
        }
        private Text _stylePointsText;
        private Text _playBtnLabel;
        private Text _toastText;
        private GameObject _toastBanner;

        private Transform _roomTabsContainer;
        private Transform _catalogContainer;
        private RoomType _selectedRoom;

        public void Initialize(HouseWorldBuilder worldBuilder)
        {
            _worldBuilder = worldBuilder;
            _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Helvetica" }, 32);
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();

            Array rooms = Enum.GetValues(typeof(RoomType));
            if (rooms.Length > 0) _selectedRoom = (RoomType)rooms.GetValue(0);

            BuildMainCanvas();
            RefreshAllUI();
            ShowToast(G.Address+"   /   "+new[]{"Thrifted","Thrifted + Modern","Luxury + Golden VIP"}[G.SaveData.home]);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        private void BuildMainCanvas()
        {
            Canvas canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.dynamicPixelsPerUnit = 2f;

            if (gameObject.GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();

            RectTransform topBar = CreateBeveledPanel("TopHUD", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -106f), new Vector2(-28f, -20f), new Color(0.11f, 0.14f, 0.22f, 0.94f));

            RectTransform coinPill = CreateBeveledPanel("CoinsPill", topBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -30f), new Vector2(300f, 30f), new Color(0.18f, 0.22f, 0.34f, 1f));
            RectTransform coinIcon = CreateBeveledPanel("CoinIcon", coinPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, -16f), new Vector2(46f, 16f), new Color(1.0f, 0.80f, 0.18f, 1f));
            coinIcon.GetComponent<Image>().sprite = ProceduralSpriteFactory.GetCircle();
            _coinsText = CreateText("CoinsTxt", coinPill, new Vector2(58f, 0f), new Vector2(230f, 60f), "Coins: 250", 28, TextAnchor.MiddleLeft, new Color(1.0f, 0.90f, 0.38f), false, false, true);

            RectTransform stylePill = CreateBeveledPanel("StylePill", topBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(320f, -30f), new Vector2(640f, 30f), new Color(0.18f, 0.22f, 0.34f, 1f));
            RectTransform starIcon = CreateBeveledPanel("StarIcon", stylePill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, -16f), new Vector2(46f, 16f), new Color(0.32f, 0.86f, 1.0f, 1f));
            starIcon.GetComponent<Image>().sprite = ProceduralSpriteFactory.GetCircle();
            _stylePointsText = CreateText("StyleTxt", stylePill, new Vector2(58f, 0f), new Vector2(280f, 60f), "Style Points: 0", 28, TextAnchor.MiddleLeft, new Color(0.55f, 0.94f, 1.0f), false, false, true);

            _playButton = CreateAnchoredButton("PlayLevelBtn", topBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-415f, -31f), new Vector2(-155f, 31f), "Play Level 1", new Color(0.18f, 0.78f, 0.42f), StartCurrentMinigame);
            _playBtnLabel = _playButton.GetComponentInChildren<Text>();
            if (_playBtnLabel != null) _playBtnLabel.fontSize = 23;

            var title=CreateBeveledPanel("Address",topBar,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(658,-30),new Vector2(1180,30),new Color(.32f,.12f,.24f));
            address=CreateText("Home",title,Vector2.zero,Vector2.zero,"",26,TextAnchor.MiddleCenter,Color.white,false,true,true);
            move=CreateAnchoredButton("MoveHome",topBar,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-670,-31),new Vector2(-434,31),"Move",new Color(.68f,.12f,.32f),NextHome);
            moveLabel=move.GetComponentInChildren<Text>();
            moveLabel.fontSize=23;
            CreateAnchoredButton("Menu",topBar,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-138,-31),new Vector2(-22,31),"Menu",new Color(.28f,.31f,.5f),()=>{
                G.SaveGame();
                UnityEngine.SceneManagement.SceneManager.LoadScene("StartScene");
            });

            Button restartButton = CreateAnchoredButton("Restart",transform,new Vector2(1,1),new Vector2(1,1),new Vector2(-229,-182),new Vector2(-30,-119),"Restart",new Color(.59f,.09f,.26f),MovingMenu.ConfirmRestart);
            RectTransform toastRt = CreateBeveledPanel("ToastBanner", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-420f, -172f), new Vector2(420f, -118f), new Color(0.14f, 0.18f, 0.28f, 0.96f));
            toastRt.GetComponent<Image>().raycastTarget = false;
            _toastBanner = toastRt.gameObject;
            _toastText = CreateText("ToastTxt", toastRt, Vector2.zero, Vector2.zero, "", 24, TextAnchor.MiddleCenter, new Color(0.45f, 0.96f, 0.65f), false, true, true);
            _toastText.raycastTarget = false;
            _toastBanner.SetActive(false);

            RectTransform shopDock = CreateBeveledPanel("RenovationDock", transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 20f), new Vector2(-28f, 325f), new Color(0.11f, 0.14f, 0.22f, 0.95f));

            RectTransform tabsRow = CreateBeveledPanel("RoomTabsRow", shopDock, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -72f), new Vector2(-18f, -14f), new Color(0.08f, 0.10f, 0.16f, 0.92f));
            HorizontalLayoutGroup tabLayout = tabsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 14f;
            tabLayout.padding = new RectOffset(10, 10, 6, 6);
            tabLayout.childControlWidth = true;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = true;
            _roomTabsContainer = tabsRow;

            RectTransform cardsRow = CreateBeveledPanel("FurnitureCardsRow", shopDock, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 16f), new Vector2(-18f, -80f), new Color(0.08f, 0.10f, 0.16f, 0.65f));
            HorizontalLayoutGroup cardLayout = cardsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            cardLayout.spacing = 18f;
            cardLayout.padding = new RectOffset(14, 14, 12, 12);
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            _catalogContainer = cardsRow;

            // Prevent keyboard or pointer interaction with house/shop controls while
            // any minigame or its victory banner is open.
            homeInputGroups.Add(topBar.gameObject.AddComponent<CanvasGroup>());
            homeInputGroups.Add(shopDock.gameObject.AddComponent<CanvasGroup>());
            homeInputGroups.Add(restartButton.gameObject.AddComponent<CanvasGroup>());

            GameObject puzzleHost = new GameObject("PuzzleControllerHost");
            puzzleHost.transform.SetParent(transform, false);
            _puzzleController = puzzleHost.AddComponent<HybridPuzzleController>();
            _puzzleController.BuildUI(transform, _uiFont);
            _puzzleController.OnVictory = (coinsEarned, unused) => HandleLevelVictory(coinsEarned, CampaignMinigame.BlockBlast);
            _puzzleController.OnClosed = () => HandleLevelClosed(CampaignMinigame.BlockBlast);
            puzzleHost.SetActive(false);

            GameObject memoryHost = new GameObject("MemoryMatchControllerHost");
            memoryHost.transform.SetParent(transform, false);
            _memoryController = memoryHost.AddComponent<MemoryMatchController>();
            _memoryController.BuildUI(transform, _uiFont);
            _memoryController.OnVictory = coinsEarned => HandleLevelVictory(coinsEarned, CampaignMinigame.MemoryMatch);
            _memoryController.OnClosed = () => HandleLevelClosed(CampaignMinigame.MemoryMatch);
            memoryHost.SetActive(false);

            GameObject solitaireHost = new GameObject("EmojiSolitaireControllerHost");
            solitaireHost.transform.SetParent(transform, false);
            _solitaireController = solitaireHost.AddComponent<EmojiSolitaire>();
            _solitaireController.BuildUI(transform, _uiFont);
            _solitaireController.OnVictory = coinsEarned => HandleLevelVictory(coinsEarned, CampaignMinigame.Solitaire);
            _solitaireController.OnClosed = () => HandleLevelClosed(CampaignMinigame.Solitaire);
        }

        private void SetHomeInput(bool enabled)
        {
            foreach (var group in homeInputGroups)
            {
                group.interactable = enabled;
                group.blocksRaycasts = enabled;
            }
        }

        private void StartCurrentMinigame()
        {
            if (!G || minigameRun.Active) return;
            int level = GetCurrentLevel();
            CampaignMinigame kind = MinigameRotation.ForLevel(level);
            if (kind == CampaignMinigame.BlockBlast && !_puzzleController ||
                kind == CampaignMinigame.MemoryMatch && !_memoryController ||
                kind == CampaignMinigame.Solitaire && !_solitaireController) return;
            if (!minigameRun.TryStart(level)) return;
            pendingCompletionToast = null;
            startingRooms.Clear();
            startingRooms.AddRange(G.SaveData.unlockedRoomIndices);
            SetHomeInput(false);
            switch (kind)
            {
                case CampaignMinigame.BlockBlast:
                    _puzzleController.StartLevel(level);
                    break;
                case CampaignMinigame.MemoryMatch:
                    _memoryController.StartGame(level);
                    break;
                case CampaignMinigame.Solitaire:
                    _solitaireController.StartLevel(level);
                    break;
            }
        }

        private void HandleLevelClosed(CampaignMinigame kind)
        {
            if (!minigameRun.TryClose(kind)) return;
            SetHomeInput(true);
            RefreshAllUI();
            if (_playButton && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_playButton.gameObject);
            if (!string.IsNullOrEmpty(pendingCompletionToast))
            {
                ShowToast(pendingCompletionToast);
                pendingCompletionToast = null;
            }
        }

        private void HandleLevelVictory(int coinsEarned, CampaignMinigame kind)
        {
            // The updated controllers no longer touch the save. Award now (before
            // the victory banner closes) and reject duplicate/stale callbacks.
            if (!G || !minigameRun.TryComplete(kind, G.SaveData.currentLevel, coinsEarned)) return;
            int won = minigameRun.Level;
            G.CompleteCurrentLevel(coinsEarned);
            string notice = "";
            foreach (var room in G.Rooms)
            {
                if (startingRooms.Contains((int)room.roomType) || !G.IsRoomUnlocked(room.roomType)) continue;
                _selectedRoom = room.roomType;
                notice = "   Unlocked " + room.displayName + "!";
            }
            Debug.Log($"[Jay Jays] {kind} won {won}, next {G.SaveData.currentLevel}, +{coinsEarned} coins");
            RefreshAllUI();
            if (_worldBuilder)
            {
                _worldBuilder.RefreshHouseVisuals();
                _worldBuilder.FocusRoom(_selectedRoom);
                _worldBuilder.TriggerCelebrationJump();
            }
            pendingCompletionToast = $"Level {won} complete! +{coinsEarned} coins{notice}";
        }

        public void RefreshAllUI()
        {
            int coins = GetSaveInt("coins", 250);
            int style = G.GetTotalStylePoints();
            RefreshMove();
            int level = GetCurrentLevel();

            if (_coinsText != null) _coinsText.text = $"Coins: {coins}";
            if (_stylePointsText != null) _stylePointsText.text = $"Style Points: {style}";
            if (_playBtnLabel != null)
                _playBtnLabel.text = $"Play Lv. {level}\n{MinigameRotation.DisplayName(MinigameRotation.ForLevel(level))}";

            RebuildRoomTabs();
            RebuildFurnitureCards();
        }

        private void RebuildRoomTabs()
        {
            if (_roomTabsContainer == null) return;
            for (int i = _roomTabsContainer.childCount - 1; i >= 0; i--)
                Destroy(_roomTabsContainer.GetChild(i).gameObject);

            Array rooms = Enum.GetValues(typeof(RoomType));
            for (int i = 0; i < rooms.Length; i++)
            {
                RoomType rt = (RoomType)rooms.GetValue(i);
                bool unlocked = IsRoomUnlocked(rt);
                bool isSelected = rt.Equals(_selectedRoom);

                string label = unlocked ? FormatRoomName(rt.ToString())+"   "+G.Filled(rt)+"/2" : $"Locked (Lv.{G.SaveData.arrivalLevel+i})";
                Color bg = !unlocked
                    ? new Color(0.18f, 0.20f, 0.26f)
                    : (isSelected ? new Color(0.20f, 0.56f, 0.92f) : new Color(0.16f, 0.22f, 0.34f));

                GameObject tabGo = new GameObject($"Tab_{rt}");
                tabGo.transform.SetParent(_roomTabsContainer, false);
                Image img = tabGo.AddComponent<Image>();
                img.sprite = ProceduralSpriteFactory.GetRoundedSquare();
                img.type = Image.Type.Sliced;
                img.color = bg;

                Button btn = tabGo.AddComponent<Button>();
                btn.interactable = unlocked;
                RoomType captured = rt;
                btn.onClick.AddListener(() =>
                {
                    _selectedRoom = captured;
                    if (_worldBuilder != null) _worldBuilder.FocusRoom(captured);
                    RefreshAllUI();
                });

                CreateText("Label", tabGo.transform, Vector2.zero, Vector2.zero, label, 22, TextAnchor.MiddleCenter, unlocked ? Color.white : new Color(0.55f, 0.58f, 0.65f), false, true, true);
            }
        }

        private void RebuildFurnitureCards()
        {
            if (_catalogContainer == null) return;
            for (int i = _catalogContainer.childCount - 1; i >= 0; i--)
                Destroy(_catalogContainer.GetChild(i).gameObject);

            foreach(var item in G.Catalog){
                if(item.room!=_selectedRoom || !G.Allowed(item))continue;
                string id=item.id, displayName=BlastDecor.SetName(id);
                int cost=item.cost, style=item.stylePoints, tier=(int)item.tier;
                string tierLabel = tier == 4 ? "TIER 4: GOLDEN VIP" : (tier == 3 ? "TIER 3: LUXURY" : (tier == 2 ? "TIER 2: MODERN" : "TIER 1: THRIFTED"));
                Color swatch = tier == 4 ? new Color(0.98f, 0.76f, 0.18f) : (tier == 3 ? new Color(0.68f, 0.32f, 0.86f) : (tier == 2 ? new Color(0.20f, 0.68f, 0.74f) : new Color(0.68f, 0.50f, 0.32f)));
                CreateFallbackCard((item.slot==FurnitureSlotType.Decor?"DECOR   /   ":"MAIN   /   ")+tierLabel, displayName, style, cost, swatch, id);
            }
        }

        private void CreateFallbackCard(string tierHeader, string title, int styleBonus, int cost, Color swatchColor, string itemId)
        {
            bool isRoyal = tierHeader.Contains("TIER 4");
            GameObject cardGo = new GameObject($"Card_{title}");
            cardGo.transform.SetParent(_catalogContainer, false);
            Image cardImg = cardGo.AddComponent<Image>();
            cardImg.sprite = ProceduralSpriteFactory.GetRoundedSquare();
            cardImg.type = Image.Type.Sliced;
            cardImg.color = isRoyal ? new Color(0.24f, 0.19f, 0.12f, 1f) : new Color(0.15f, 0.19f, 0.29f, 1f);

            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            CreateText("TierTxt", cardRt, new Vector2(18f, -12f), new Vector2(360f, 26f), tierHeader, 17, TextAnchor.MiddleLeft, isRoyal ? new Color(1,.87f,.42f) : new Color(1,.78f,.83f), true, false, true);

            RectTransform iconRt = CreateBeveledPanel("VoxelPreview", cardRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, -20f), new Vector2(64f, 26f), swatchColor);
            var icon=iconRt.GetComponent<Image>();
            icon.sprite=BlastDecor.Preview(itemId,(int)G.Catalog.Find(x=>x.id==itemId).tier);
            icon.type=Image.Type.Simple;
            icon.color=Color.white;
            icon.preserveAspect=true;
            iconRt.offsetMin=new Vector2(10,-28);
            iconRt.offsetMax=new Vector2(100,47);

            CreateText("NameTxt", cardRt, new Vector2(112f, -42f), new Vector2(320f, 32f), title, 22, TextAnchor.MiddleLeft, isRoyal ? new Color(1.0f, 0.92f, 0.55f) : Color.white, true, false, true);
            CreateText("StyleTxt", cardRt, new Vector2(112f, -74f), new Vector2(320f, 26f), $"+{styleBonus} Style Points", 19, TextAnchor.MiddleLeft, new Color(0.45f, 0.94f, 0.60f), true, false, false);

            int coins = GetSaveInt("coins", 250);
            bool owned=G.IsOwned(itemId), placed=G.IsEquipped(itemId);
            bool canAfford = !placed && (owned || coins >= cost);
            Color btnColor = canAfford ? (isRoyal ? new Color(0.95f, 0.68f, 0.12f) : new Color(0.88f, 0.58f, 0.16f)) : new Color(0.28f, 0.31f, 0.38f);

            Button buyBtn = CreateAnchoredButton("BuyBtn", cardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-155f, 14f), new Vector2(155f, 58f), placed ? "Placed" : owned ? "Equip" : $"Buy ({cost}c)", btnColor, () => TryPurchaseOrEquip(itemId, title, cost, styleBonus));
            Text buyLabel = buyBtn.GetComponentInChildren<Text>();
            if (buyLabel != null) buyLabel.fontSize = 22;
            buyBtn.interactable = canAfford;
        }

        private void TryPurchaseOrEquip(string itemId, string title, int cost, int styleBonus)
        {
            var item=G.Catalog.Find(x=>x.id==itemId);
            if(!G.TryBuyOrEquip(item)){ ShowToast("Check the room and coin balance.");return; }
            _worldBuilder.RefreshHouseVisuals();
            _worldBuilder.TriggerCelebrationJump();
            RefreshAllUI();
            ShowToast(G.Ready ? "All eight spots filled! Use the button above." : "Placed "+title+"!");
        }

        private void ShowToast(string message)
        {
            if (_toastBanner == null || _toastText == null) return;
            StopAllCoroutines();
            _toastText.text = message;
            _toastBanner.SetActive(true);
            StartCoroutine(HideToastRoutine());
        }

        private IEnumerator HideToastRoutine()
        {
            yield return new WaitForSeconds(3.0f);
            if (_toastBanner != null) _toastBanner.SetActive(false);
        }

        private int GetCurrentLevel() => Mathf.Max(1, GetSaveInt("currentLevel", 1));

        private bool IsRoomUnlocked(RoomType roomType) => G.IsRoomUnlocked(roomType);
        private int GetSaveInt(string fieldName,int fallback) => fieldName=="coins" ? G.SaveData.coins : G.SaveData.currentLevel;

        private string FormatRoomName(string raw)
        {
            if(raw=="Studio")return "Bathroom";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                if (i > 0 && char.IsUpper(raw[i])) sb.Append(' ');
                sb.Append(raw[i]);
            }
            return sb.ToString();
        }

        private RectTransform CreateBeveledPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            Image img = go.AddComponent<Image>();
            img.sprite = ProceduralSpriteFactory.GetRoundedSquare();
            img.type = Image.Type.Sliced;
            img.color = color;
            return rt;
        }

        private Text CreateText(string name, Transform parent, Vector2 pos, Vector2 size, string content, int fontSize, TextAnchor align, Color color, bool topLeftAnchor = false, bool stretch = false, bool bold = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            if (stretch)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else if (topLeftAnchor)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }

            Text txt = go.AddComponent<Text>();
            txt.font = _uiFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            txt.alignment = align;
            txt.color = color;

            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return txt;
        }

        private Button CreateAnchoredButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, string label, Color bgColor, UnityAction onClick)
        {
            RectTransform rt = CreateBeveledPanel(name, parent, anchorMin, anchorMax, offsetMin, offsetMax, bgColor);
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText("Label", rt, Vector2.zero, Vector2.zero, label, 24, TextAnchor.MiddleCenter, Color.white, false, true, true);
            return btn;
        }
    }
}