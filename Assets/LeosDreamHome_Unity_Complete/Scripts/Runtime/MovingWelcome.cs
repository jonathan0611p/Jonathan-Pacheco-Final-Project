using UnityEngine;
namespace LeosDreamHome {
public sealed class MovingWelcome : MonoBehaviour {
    public RectTransform layout, art, controls, left, right;
    void LateUpdate(){
        Rect safe=Screen.safeArea;
        if(safe.width<=0 || safe.height<=0 || Screen.height==0 || Screen.width==0) return;
        Rect canvas=((RectTransform)transform).rect;
        float unit=canvas.width/Screen.width;
        bool wide=safe.width>safe.height*1.18f;
        float k=Mathf.Min(safe.width/(wide?1480f:900f),safe.height/(wide?790f:1410f))*unit;
        layout.localScale=Vector3.one*k;
        layout.anchoredPosition=(safe.center-new Vector2(Screen.width,Screen.height)*.5f)*unit;
        art.anchoredPosition=wide?new Vector2(-280,0):new Vector2(0,330);
        controls.anchoredPosition=wide?new Vector2(438,0):new Vector2(0,-355);
        float t=Time.unscaledTime;
        FloatFace(left,-211,t);
        FloatFace(right,211,t+2.6f);
    }
    static void FloatFace(RectTransform face,float x,float t){
        face.anchoredPosition=new Vector2(x+5*Mathf.Sin(t),259+13*Mathf.Sin(t*1.8f));
        face.localRotation=Quaternion.Euler(0,0,11*Mathf.Sin(t*1.4f));
    }
}
}
