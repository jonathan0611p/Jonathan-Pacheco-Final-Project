using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Events;
namespace LeosDreamHome {
public static class MovingMenu {
    static AudioSource music;
    const string Key="JJ.Music";
    static string results;
    static readonly Color ink=new Color32(38,49,78,255);
    static readonly Color cream=new Color32(255,248,226,255);
    static readonly Color mint=new Color32(118,229,193,255);
    public static void EnsureMusic(){
        if(music) return;
        var go=new GameObject("Moving In Music");
        Object.DontDestroyOnLoad(go);
        music=go.AddComponent<AudioSource>();
        music.clip=Resources.Load<AudioClip>("MovingIn");
        music.loop=true;
        music.volume=.4f;
        music.mute=PlayerPrefs.GetInt(Key,1)==0;
        music.Play();
    }
    static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color color){
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent,false);
        r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x,y);
        var im=r.gameObject.AddComponent<Image>();
        im.color=color;
        im.raycastTarget=false;
        return r;
    }
    static Text Label(Transform p,string value,int size,Color color){
        var t=new GameObject("Label",typeof(RectTransform)).AddComponent<Text>();
        var r=t.rectTransform;
        r.SetParent(p,false);
        r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one;
        r.offsetMin=Vector2.zero; r.offsetMax=Vector2.zero;
        t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize=size; t.fontStyle=FontStyle.Bold; t.color=color;
        t.alignment=TextAnchor.MiddleCenter; t.raycastTarget=false;
        t.text=value;
        return t;
    }
    static Text ActionButton(RectTransform r,string value,int size,UnityAction action){
        var b=r.gameObject.AddComponent<Button>();
        b.targetGraphic=r.GetComponent<Image>();
        b.targetGraphic.raycastTarget=true;
        b.onClick.AddListener(action);
        return Label(r,value,size,ink);
    }
    static void Go(string scene){
        Time.timeScale=1;
        SceneManager.LoadScene("Assets/Scenes/"+scene+".unity");
    }
    // The gameplay HUD now owns the completion button.
    public static void AddFinish(Transform parent){}
    public static void FinishCampaign(){
        var g=DreamHomeGameManager.Instance;
        if(!g || !g.Ready || g.SaveData.home!=2)return;
        g.SaveData.finished=true;
        g.SaveGame();
        results="3 homes complete   /   "+(g.SaveData.currentLevel-1)+" levels\nCoins  "+g.SaveData.coins+"     Total style  "+(g.SaveData.priorStyle+g.GetTotalStylePoints());
        Go("EndScene");
    }
    const string Greeting="Hey! We just moved in.\nWanna help us decorate?";
    static RectTransform Tile(Transform p,string name,float x,float y,float w,float h,Color c,bool round=false){
        var r=Box(p,name,x,y,w,h,c);
        var im=r.GetComponent<Image>();
        im.sprite=round?ProceduralSpriteFactory.GetRoundedSquare():ProceduralSpriteFactory.GetVoxelBlock();
        im.type=Image.Type.Sliced;
        im.pixelsPerUnitMultiplier=round?5f:4f;
        return r;
    }
    static void Welcome(GameObject go){
        Color plum=new Color32(68,22,55,255), pink=new Color32(226,39,99,255);
        Color blush=new Color32(255,229,220,255), coral=new Color32(255,123,132,255);
        var bg=Box(go.transform,"Plum",0,0,0,0,plum);
        bg.anchorMin=Vector2.zero; bg.anchorMax=Vector2.one;
        RectTransform Disc(Transform parent,float x,float y,float w,float h,Color c){
            var r=Box(parent,"Circle",x,y,w,h,c);
            r.GetComponent<Image>().sprite=ProceduralSpriteFactory.GetCircle();
            return r;
        }
        var anim=go.AddComponent<MovingWelcome>();
        var group=anim.layout=Box(bg,"Tricky Emoji Blast",0,0,0,0,Color.clear);
        Disc(group,-430,275,1550,1550,new Color32(97,30,73,255));
        Disc(group,670,-530,1350,1350,new Color32(80,35,77,255));
        void Art(Transform parent,string file,float x,float y,float h){
            var tex=Resources.Load<Texture2D>(file);
            if(!tex){ Debug.LogError("Missing artwork "+file); return; }
            var pic=new GameObject(file,typeof(RectTransform)).AddComponent<RawImage>();
            pic.transform.SetParent(parent,false);
            pic.texture=tex; pic.raycastTarget=false;
            pic.rectTransform.sizeDelta=new Vector2(h*tex.width/tex.height,h);
            pic.rectTransform.anchoredPosition=new Vector2(x,y);
        }
        var cover=anim.art=Tile(group,"Cover",0,0,862,695,blush,true);
        Art(cover,"BlastCover",0,0,676);
        var panel=anim.controls=Tile(group,"Welcome",0,0,530,635,blush,true);
        Tile(panel,"Portraits",0,187,494,226,Color.white,true);
        Art(panel,"LuePortrait",-62,186,212);
        Art(panel,"JJPortrait",62,186,203);
        RectTransform Face(bool shades){
            var f=Disc(panel,0,0,90,90,plum);
            Disc(f,0,0,81,81,new Color32(255,168,49,255));
            Disc(f,0,4,77,72,new Color32(255,218,78,255));
            if(shades) Box(f,"Bridge",0,12,69,6,plum);
            foreach(int side in new[]{-1,1})
                Disc(f,side*17,7,shades?31:10,shades?22:17,plum);
            Disc(f,0,-16,shades?34:16,20,plum);
            if(shades) Disc(f,0,-9,37,15,new Color32(255,218,78,255));
            return f;
        }
        anim.left=Face(true); anim.right=Face(false);
        Label(Box(panel,"Hosts",0,42,504,56,Color.clear),"Jay Jay & Lue",36,plum);
        Label(Box(panel,"Message",0,-20,500,84,Color.clear),Greeting,29,plum);
        Tile(panel,"Start shadow",0,-129,460,112,new Color32(149,20,70,255),true);
        var play=Tile(panel,"Start",0,-119,460,110,pink,true);
        Tile(play,"Gloss",0,24,438,47,new Color(1,.75f,.8f,.32f),true);
        var caption=ActionButton(play,"START",56,()=>Go("MainGame"));
        caption.color=Color.white;
        var shadow=caption.gameObject.AddComponent<Shadow>();
        shadow.effectDistance=new Vector2(0,-3); shadow.effectColor=plum;
        var toggle=Tile(panel,"Music",0,-246,460,94,plum,true);
        var track=Tile(toggle,"Switch",132,0,114,56,coral,true);
        var knob=Disc(track,0,0,44,44,Color.white);
        Text status=null;
        void Refresh(){
            status.text=music.mute?"Music OFF":"Music ON";
            knob.anchoredPosition=new Vector2(music.mute?-27:27,0);
            track.GetComponent<Image>().color=music.mute?new Color32(100,114,146,255):coral;
        }
        status=ActionButton(toggle,"Music",32,()=>{
            music.mute=!music.mute;
            PlayerPrefs.SetInt(Key,music.mute?0:1);
            PlayerPrefs.Save();
            Refresh();
        });
        status.rectTransform.anchoredPosition=new Vector2(-66,0);
        status.color=Color.white;
        Refresh();
    }
    public static void Show(bool end){
        var go=new GameObject("Tricky Emoji Blast",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(760,880);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        if(!end){ Welcome(go); return; }
        Color plum=new Color32(60,19,54,255), gold=new Color32(255,215,119,255);
        var bg=Box(go.transform,"Dusk",0,0,0,0,plum);
        bg.anchorMin=Vector2.zero; bg.anchorMax=Vector2.one;
        var skyline=Resources.Load<Texture2D>("CitySky");
        if(skyline){
            var raw=new GameObject("Skyline",typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(bg,false);
            raw.texture=skyline;raw.raycastTarget=false;
            var fit=raw.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio=(float)skyline.width/skyline.height;
        }
        Tile(bg,"Gold edge",0,0,660,786,gold,true);
        var card=Tile(bg,"Finale",0,0,646,772,plum,true);
        Label(Box(card,"Title",0,309,610,96,Color.clear),"Home sweet home!",55,gold);
        var photo=Tile(card,"Portraits",0,157,290,192,Color.white,true);
        for(int i=0;i<2;i++){
            var tex=Resources.Load<Texture2D>(i==0?"LuePortrait":"JJPortrait");
            if(!tex) continue;
            var art=new GameObject(tex.name,typeof(RectTransform)).AddComponent<RawImage>();
            art.transform.SetParent(photo,false);art.texture=tex;art.raycastTarget=false;
            art.rectTransform.sizeDelta=new Vector2(182f*tex.width/tex.height,182);
            art.rectTransform.anchoredPosition=new Vector2(i==0?-55:55,0);
        }
        Label(Box(card,"Thanks",0,20,620,60,Color.clear),"Thanks for helping us settle in!",30,cream);
        Label(Box(card,"Results",0,-65,612,106,Color.clear),results??"Three homes, one adventure!",27,gold);
        ActionButton(Tile(card,"Play",0,-185,526,82,new Color32(255,142,158,255),true),"Keep decorating",35,()=>Go("MainGame"));
        ActionButton(Tile(card,"Menu",-135,-291,255,74,cream,true),"Main menu",28,()=>Go("StartScene"));
        ActionButton(Tile(card,"Restart",135,-291,255,74,gold,true),"Restart",28,ConfirmRestart);
    }
    static GameObject dialog;
    public static void ConfirmRestart(){
        if(dialog) return;
        dialog=new GameObject("Confirm restart",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=dialog.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=300;
        var scaler=dialog.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(800,760);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var shade=Box(dialog.transform,"Block input",0,0,0,0,new Color(.1f,.02f,.1f,.84f));
        shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;
        shade.GetComponent<Image>().raycastTarget=true;
        var g=Tile(shade,"Confirm",0,0,710,460,cream,true);
        Label(Box(g,"Title",0,152,670,80,Color.clear),"Restart from Maple Street?",42,ink);
        Label(Box(g,"Warning",0,29,650,165,Color.clear),"This clears all three homes, furniture, levels,\ncoins and style points. You'll start again\nwith 250 coins. This can't be undone.",28,ink);
        ActionButton(Tile(g,"Cancel",-162,-136,296,92,mint,true),"Cancel",32,()=>Object.Destroy(dialog));
        ActionButton(Tile(g,"Erase",162,-136,296,92,new Color32(180,25,72,255),true),"Erase & restart",29,()=>{
            if(!Application.CanStreamedLevelBeLoaded("MainGame")){
                Debug.LogError("Enable MainGame in the scene list before restarting.");
                return;
            }
            var manager=DreamHomeGameManager.Instance;
            if(manager) manager.ResetProgress(); else DreamHomeGameManager.WriteFreshCampaign();
            results=null;
            Go("MainGame");
        }).color=Color.white;
        var es=UnityEngine.EventSystems.EventSystem.current;
        if(es) es.SetSelectedGameObject(g.Find("Cancel").gameObject);
    }
}
}
