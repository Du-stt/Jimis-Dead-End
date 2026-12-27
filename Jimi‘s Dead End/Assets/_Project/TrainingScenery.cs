using UnityEngine;

namespace Jimi
{
    public sealed class TrainingScenery : MonoBehaviour
    {
        public Camera View;
        public Transform SkyFrame,Gate;
        public Color Earth=new Color32(23,22,42,255),Soil=new Color32(86,50,65,255),Rim=new Color32(255,178,104,255);
        public Color Deck=new Color32(48,35,55,255),Edge=new Color32(244,189,121,255),Joint=new Color32(153,97,80,255);
        public Texture2D Platform;
        Vector3 offset,scale;
        float referenceHeight;

        void Awake()
        {
            if(!View || !SkyFrame)return;
            offset=SkyFrame.position-View.transform.position;
            scale=SkyFrame.localScale;
            referenceHeight=View.orthographicSize;
        }

        public void Follow(ArenaCamera state)
        {
            if(!View || state.Unit<=0)return;
            View.transform.position=new Vector3(state.Center.x,state.Center.y,View.transform.position.z);
            View.orthographicSize=state.Pixels.y/(2*state.Unit);
            if(!SkyFrame || referenceHeight<=0)return;
            float factor=View.orthographicSize/referenceHeight;
            SkyFrame.position=View.transform.position+offset;
            SkyFrame.localScale=Vector3.Scale(scale,new Vector3(factor*View.aspect*9/16,factor,1));
        }

        // Preserve the existing TrainingArt hot reload without writing to scene assets.
        SpriteRenderer backdropPreview,gatePreview;
        public void Preview(TrainingArt art)
        {
            Replace(ref backdropPreview,SkyFrame,art["Backdrop"],new Vector2(0,0),new Vector2(referenceHeight*32/9,referenceHeight*2),-50);
            Replace(ref gatePreview,Gate,art["Gate"],new Vector2(0,2.4f),new Vector2(5.28f,4.8f),-20);
        }

        static void Replace(ref SpriteRenderer overlay,Transform group,Texture2D image,Vector2 center,Vector2 size,int order)
        {
            if(!group || (!image && !overlay))return;
            if(!overlay)
            {
                overlay=new GameObject("TrainingArt preview").AddComponent<SpriteRenderer>();
                overlay.transform.SetParent(group,false);
                overlay.transform.localPosition=center;
                overlay.sortingOrder=order;
            }
            foreach(var r in group.GetComponentsInChildren<SpriteRenderer>(true))
                if(r!=overlay)r.forceRenderingOff=image!=null;
            if(overlay.sprite)Destroy(overlay.sprite);
            overlay.sprite=image?Sprite.Create(image,new Rect(0,0,image.width,image.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect):null;
            if(image)overlay.transform.localScale=new Vector3(size.x*100/image.width,size.y*100/image.height,1);
        }

        void OnDestroy()
        {
            if(backdropPreview)Destroy(backdropPreview.sprite);
            if(gatePreview)Destroy(gatePreview.sprite);
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if(Application.isPlaying)return;
            var map=new ArenaMap();
            Gizmos.color=Rim;
            Vector2 last=new(-9,map.Ground(-9));
            foreach(var p in map.Terrain){Gizmos.DrawLine(last,p);last=p;}
            Gizmos.DrawLine(last,new Vector2(9,map.Ground(9)));
            Gizmos.color=Edge;
            foreach(var d in map.Decks)Gizmos.DrawLine(new Vector2(d.x,d.y),new Vector2(d.z,d.y));
        }
#endif
    }
}
