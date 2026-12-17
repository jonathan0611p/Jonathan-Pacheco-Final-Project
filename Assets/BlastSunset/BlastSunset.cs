using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

namespace LeosDreamHome {
public sealed class BlastSunset : MonoBehaviour {
    static Color32 Hex(int n) => new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
    static readonly Color Plum=Hex(0x451831), Berry=Hex(0xB51D56), Slate=Hex(0x46537A);
    static readonly Color[] Walls={Hex(0xFFCCBC),Hex(0xCCD8FF),Hex(0xFFE3AC),Hex(0xEBCAEB)};
    readonly List<Image> images=new List<Image>();
    readonly List<SpriteRenderer> parts=new List<SpriteRenderer>();
    Camera cam;
    Sprite landscape;
    Transform sky;
    DreamHomeUIController ui;
    HouseWorldBuilder world;
    float next;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register(){
        SceneManager.sceneLoaded-=Attach;
        SceneManager.sceneLoaded+=Attach;
    }
    static void Attach(Scene scene,LoadSceneMode mode){
        if(scene.name=="MainGame" && !FindAnyObjectByType<BlastSunset>())
            new GameObject("Sunset theme").AddComponent<BlastSunset>();
    }
    void Start(){
        cam=Camera.main;
        world=FindAnyObjectByType<HouseWorldBuilder>();
        ui=FindAnyObjectByType<DreamHomeUIController>();
        if(!world || !cam || !ui){Debug.LogWarning("Sunset theme needs the house, UI and camera."); enabled=false;return;}
        int home=DreamHomeGameManager.Instance.SaveData.home;
        var tex=Resources.Load<Texture2D>(home==0?"StarterSky":home==1?"BlastSunsetSky":"CitySky");
        if(tex){
            landscape=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            var back=new GameObject("Sunset neighborhood").AddComponent<SpriteRenderer>();
            back.sprite=landscape; back.sortingOrder=-30;
            sky=back.transform; sky.SetParent(transform,false);
        }
        int room=0;
        foreach(var s in world.GetComponentsInChildren<SpriteRenderer>(true)){
            if(sky && s.sortingOrder < -1 && !s.name.StartsWith("Smoke_")) s.enabled=false;
            if(home==2 && (s.name.StartsWith("Roof") || s.name.StartsWith("Chimney") || s.name.StartsWith("Smoke_")))s.enabled=false;
            if(home==0 && s.name.StartsWith("Roof")){s.color=Hex(0x82716A);continue;}
            switch(s.name){
                case "Wall":
                    s.color=home==0 ? Hex(0xEDCEAA) : home==1 ? Walls[room++%4] : Hex(0xCCBBE1);
                    Trim(s.transform.parent);
                    break;
                case "Floor": s.color=Hex(0xD99379);break;
                case "RoofLower": s.color=Hex(0xBA2457);break;
                case "RoofUpper": s.color=Hex(0xF15A78);break;
                case "Chimney": s.color=Hex(0xDA6573);break;
                case "RoofRidge": case "ChimneyCap": s.color=Hex(0x89234D);break;
                case "StoneFoundation": s.color=Slate;break;
                case "HouseOuterFrame": s.color=Plum;break;
                case "Torso": s.color=Hex(0xFA6674);break;
                case "HoodieStripe": s.color=Plum;break;
                case "LeftLeg": case "RightLeg": s.color=Slate;break;
            }
        }
        if(home==2){
            Slab(0,2.12f,7.45f,.25f,Slate);
            Slab(0,2.27f,7.5f,.06f,Hex(0xFFCC65));
            Slab(0,-4.8f,7.05f,4.4f,Slate);
            for(int i=-3;i<=3;i++) Slab(i,-3.42f,.6f,.72f,Hex(0xFFD7A6),1);
        }
    }
    void Slab(float x,float y,float w,float h,Color color,int order=0){
        var r=new GameObject("Apartment facade").AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform,false);
        r.transform.localPosition=new Vector3(x,y,0);
        r.transform.localScale=new Vector3(w,h,1);
        r.sprite=ProceduralSpriteFactory.GetFlatQuad();
        r.sortingOrder=order;
        r.color=color;
    }
    void Trim(Transform room){
        void Bar(float x,float y,float width,float height,Color c){
            var r=new GameObject("Window trim").AddComponent<SpriteRenderer>();
            r.transform.SetParent(room,false);
            r.transform.localPosition=new Vector3(x,y,-.05f);
            r.transform.localScale=new Vector3(width,height,1);
            r.sprite=ProceduralSpriteFactory.GetFlatQuad();
            r.color=c; r.sortingOrder=3;
        }
        Bar(0,.78f,1.32f,.055f,Plum);
        Bar(0,-.09f,1.17f,.07f,Hex(0xFFF1D9));
        foreach(int side in new[]{-1,1}){
            Bar(.49f*side,.36f,.17f,.79f,Hex(0xE96580));
            Bar(.55f*side,.36f,.045f,.79f,Hex(0xB63861));
            Bar(.49f*side,.23f,.19f,.06f,Hex(0xFFD47A));
        }
    }
    void LateUpdate(){
        if(sky && cam){
            float visible=Mathf.Max(1080f,1920f/cam.aspect);
            float size=Mathf.Max(4.1f/cam.aspect,3.38f/(1-431f/visible));
            cam.orthographicSize=size;
            cam.transform.position=new Vector3(0,.22f-219f*size/visible,-10);
            var b=landscape.bounds.size;
            float h=2*cam.orthographicSize;
            sky.position=cam.transform.position+Vector3.forward*16;
            sky.localScale=Vector3.one*Mathf.Max(h/b.y,h*cam.aspect/b.x);
        }
        if(!ui || !world || Time.unscaledTime<next)return;
        next=Time.unscaledTime+.18f;
        ui.GetComponentsInChildren<Image>(true,images);
        foreach(var im in images){
            switch(im.name){
                case "TopHUD": case "RenovationDock": case "ToastBanner": im.color=Plum;break;
                case "CoinsPill": case "StylePill": case "RoomTabsRow": case "FurnitureCardsRow": im.color=Hex(0x623054);break;
                case "ResetBtn": im.color=Slate;break;
                case "PlayLevelBtn": im.color=Berry;break;
                case "BuyBtn":
                    var btn=im.GetComponent<Button>();
                    im.color=btn && btn.interactable ? Berry : Slate;break;
                default:
                    if(im.name.StartsWith("Card_")) im.color=Hex(0x502646);
                    if(im.name.StartsWith("Tab_")){
                        var tab=im.GetComponent<Button>();
                        im.color=tab && !tab.interactable ? Plum :
                            (im.color==Berry || im.color.b>.85f ? Berry : Slate);
                    }
                    break;
            }
        }
        world.GetComponentsInChildren<SpriteRenderer>(true,parts);
        foreach(var r in parts){
            switch(r.name){
                case "Pillow": r.color=Hex(0xFFAC9D);break;
                case "LampShade": r.color=Hex(0xFFCE84);break;
                case "Pot": r.color=Hex(0xD74D72);break;
                case "Leaves": r.color=Hex(0x27847E);break;
            }
        }
    }
    void OnDestroy(){if(landscape) Destroy(landscape);}
}
}
