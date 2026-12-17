using UnityEngine;
using System.Collections.Generic;
namespace LeosDreamHome {
public static class BlastDecor {
    static readonly Dictionary<string,Sprite> cache=new Dictionary<string,Sprite>();
    static readonly Color[] shades={Color.white,new Color32(186,121,76,255),new Color32(37,174,175,255),new Color32(171,83,217,255),new Color32(255,188,34,255)};
    public static string SetName(string id){
        if(id.StartsWith("lr_seat"))return "Sofa & floor lamp";
        if(id.StartsWith("lr_dec"))return "TV, table & plant";
        if(id.StartsWith("kt_cen"))return "Fridge & stove";
        if(id.StartsWith("kt_dec"))return "Coffee station";
        if(id.StartsWith("bd_cen"))return "Bed & nightstand";
        if(id.StartsWith("bd_dec"))return "Wardrobe & shelves";
        return id.StartsWith("st_cen")?"Shower & toilet":"Sink & mirror";
    }
    public static Sprite Preview(string id,int tier){
        string key=id.StartsWith("lr_seat")?"couch":id.StartsWith("lr_dec")?"tv":
            id.StartsWith("kt_cen")?"fridge":id.StartsWith("kt_dec")?"coffeemachine":
            id.StartsWith("bd_cen")?"bed":id.StartsWith("bd_dec")?"bookshelf":
            id.StartsWith("st_cen")?"shower":"mirror";
        return Get(key,tier);
    }
    // Build each sprite once. White paper is keyed out at the outer edges only.
    public static Sprite Get(string key,int tier){
        string code=key+tier;
        if(cache.TryGetValue(code,out var old) && old)return old;
        var data=Resources.Load<TextAsset>("BlastDecor/"+key);
        if(!data){Debug.LogError("Missing decor "+key);return null;}
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!tex.LoadImage(data.bytes)){Object.Destroy(tex);return null;}
        int w=tex.width,h=tex.height;
        var pixels=tex.GetPixels32();
        var pending=new Stack<int>();
        void Mark(int i){
            Color32 c=pixels[i];
            if(c.a==0 || c.r<222 || c.g<222 || c.b<222)return;
            pixels[i]=new Color32(0,0,0,0);
            pending.Push(i);
        }
        for(int x=0;x<w;x++){Mark(x);Mark((h-1)*w+x);}
        for(int y=0;y<h;y++){Mark(y*w);Mark(y*w+w-1);}
        while(pending.Count>0){
            int i=pending.Pop();
            if(i%w>0)Mark(i-1);
            if(i%w<w-1)Mark(i+1);
            if(i>=w)Mark(i-w);
            if(i<w*(h-1))Mark(i+w);
        }
        int l=w,r=0,b=h,t=0;
        for(int i=0;i<pixels.Length;i++){
            if(pixels[i].a==0)continue;
            int x=i%w,y=i/w;
            if(key=="lamp" && x<8 && y<h/2){pixels[i]=default;continue;}
            l=Mathf.Min(l,x);r=Mathf.Max(r,x);b=Mathf.Min(b,y);t=Mathf.Max(t,y);
            if(tier==0)continue;
            Color c=pixels[i];
            float v=Mathf.Max(c.r,Mathf.Max(c.g,c.b));
            if(v<.19f || v>.97f && Mathf.Min(c.r,c.g,c.b)>.87f)continue;
            if(key=="plant" && c.g>c.r || key=="mirror" && c.b>.75f || key=="tv" && y>h*.35f)continue;
            Color dye=Color.Lerp(Color.black,shades[tier],Mathf.Min(1,v*1.36f));
            dye=Color.Lerp(dye,Color.white,Mathf.Clamp01((v-.75f)*1.8f));
            pixels[i]=Color.Lerp(c,dye,tier==4 ? .86f : .74f);
        }
        int step=Mathf.Max(1,Mathf.CeilToInt(Mathf.Max(r-l+1,t-b+1)/512f));
        int width=(r-l)/step+1, height=(t-b)/step+1;
        var cropped=new Color32[width*height];
        for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)cropped[y*width+x]=pixels[(b+y*step)*w+l+x*step];
        Object.Destroy(tex);
        var output=new Texture2D(width,height,TextureFormat.RGBA32,true);
        output.wrapMode=TextureWrapMode.Clamp;
        output.SetPixels32(cropped);
        output.Apply(true,true);
        var result=Sprite.Create(output,new Rect(0,0,width,height),new Vector2(.5f,0),100,0,SpriteMeshType.FullRect);
        cache[code]=result;
        return result;
    }
    public static Transform Put(Transform parent,string key,int tier,float x,float y,float width,float height,int order){
        var s=Get(key,tier);
        var tr=new GameObject(key).transform;
        tr.SetParent(parent,false);
        tr.localPosition=new Vector3(x,y,-.07f);
        if(!s)return tr;
        var sr=tr.gameObject.AddComponent<SpriteRenderer>();
        sr.sprite=s;sr.sortingOrder=order;
        tr.localScale=Vector3.one*Mathf.Min(width/s.bounds.size.x,height/s.bounds.size.y);
        return tr;
    }
    public static void Place(Transform p,string id,int tier){
        void Piece(string name,float x,float y,float w,float h,int z=5)=>Put(p,name,tier,x,y,w,h,z);
        if(id.StartsWith("lr_seat")){
            Piece(new[]{"","floorlamp","lamp3","lamp2","lamp"}[tier],-.51f,0,.48f,1.39f);
            Piece("couch",.06f,-.07f,1.39f,.72f,6);
        }else if(id.StartsWith("lr_dec")){
            Piece("tv",-.08f,.18f,1.12f,.78f);
            Piece("plant",.49f,0,.47f,.62f,6);
            Piece("coffeetable",-.2f,-.12f,.82f,.48f,7);
        }else if(id.StartsWith("kt_cen")){
            Piece("fridge",-.34f,0,.77f,1.35f);
            Piece("stove",.39f,0,.72f,.86f);
        }else if(id.StartsWith("kt_dec")){
            Piece("cabinet",.1f,0,.72f,.9f);
            Piece("coffeemachine",.1f,.85f,.4f,.54f,6);
        }else if(id.StartsWith("bd_cen")){
            Piece("dresser",-.52f,.04f,.45f,.79f);
            Piece("bed",.18f,-.07f,1.14f,.84f,6);
        }else if(id.StartsWith("bd_dec")){
            Piece("bookshelf",-.38f,0,.68f,1.19f);
            Piece("wardrobe",.34f,0,.73f,1.18f);
        }else if(id.StartsWith("st_cen")){
            Piece("shower",-.23f,.06f,1.02f,1.42f);
            Piece("toilet",.44f,-.07f,.64f,.77f,6);
        }else{
            Piece("sink",.14f,0,.78f,.77f);
            Piece("mirror",.14f,.81f,.57f,.65f);
        }
    }
}
}
