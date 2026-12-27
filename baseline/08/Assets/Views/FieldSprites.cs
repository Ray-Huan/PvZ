using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Garden {
    // Frame cuts are in source pixels. The camera and all hit targets share the same
    // top-left logical canvas. A renderer slot belongs to a draw order, not a Unit.
    sealed class FieldSprites : IDisposable {
        const float Ppu=100;
        readonly Camera view;
        readonly Transform root;
        readonly Material paint, silhouette;
        readonly Dictionary<(Texture2D,Rect),Sprite> slices=new Dictionary<(Texture2D,Rect),Sprite>();
        readonly List<SpriteRenderer> pool=new List<SpriteRenderer>();
        int used,previous;

        public FieldSprites(Transform parent,float width,float height){
            view=Object.FindAnyObjectByType<Camera>();
            var shader=Resources.Load<Shader>("LawnSprite");
            if(!view||!view.orthographic||!shader||!shader.isSupported)
                throw new InvalidOperationException("草坪相机或 LawnSprite 着色器不可用");
            view.transform.SetPositionAndRotation(new Vector3(width*.5f/Ppu,-height*.5f/Ppu,-10),Quaternion.identity);
            paint=new Material(shader);
            silhouette=new Material(shader);
            silhouette.SetFloat("_Wash",1);
            root=new GameObject("草坪 · 2D").transform;
            root.SetParent(parent,false);
        }

        public void Begin(float pixelRatio){
            view.orthographicSize=Screen.height/(2*Ppu*pixelRatio);
            used=0;
        }
        public void End(){
            for(int i=used;i<previous;i++)pool[i].enabled=false;
            previous=used;
        }
        Sprite Cut(Texture2D texture,Rect pixels){
            if(slices.TryGetValue((texture,pixels),out var sprite))return sprite;
            sprite=Sprite.Create(texture,pixels,new Vector2(.5f,.5f),Ppu,0,SpriteMeshType.FullRect);
            slices.Add((texture,pixels),sprite);
            return sprite;
        }
        void Put(Sprite sprite,float x,float y,float sx,float sy,Color color,float angle,bool wash=false){
            if(color.a<=0||sx<=0||sy<=0)return;
            if(used==pool.Count){
                var node=new GameObject("层 "+used);
                node.transform.SetParent(root,false);
                var slot=node.AddComponent<SpriteRenderer>();
                slot.sortingOrder=used;
                pool.Add(slot);
            }
            var r=pool[used++];
            r.enabled=true;
            r.sharedMaterial=wash?silhouette:paint;
            r.sprite=sprite;
            r.color=color;
            r.transform.SetLocalPositionAndRotation(new Vector3(x/Ppu,-y/Ppu,0),Quaternion.Euler(0,0,-angle));
            r.transform.localScale=new Vector3(sx,sy,1);
        }

        public void Tile(Texture2D image,Rect area,float alpha=1,float angle=0,Rect? source=null){
            Rect crop=source??new Rect(0,0,image.width,image.height);
            Put(Cut(image,crop),area.center.x,area.center.y,area.width/crop.width,area.height/crop.height,
                new Color(1,1,1,alpha),angle);
        }
        public void Fill(Rect area,Color color,float angle=0){
            var white=Texture2D.whiteTexture;
            Put(Cut(white,new Rect(0,0,white.width,white.height)),area.center.x,area.center.y,
                area.width/white.width,area.height/white.height,color,angle);
        }
        public void Frame(Picture p,float x,float feet,float scale,int frame,float alpha=1,
                          Texture2D variant=null,Color flash=default,float lean=0){
            int i=Mathf.Clamp(frame,0,p.ms.Length-1);
            var image=variant??p.image;
            var cut=Cut(image,new Rect(i%p.cols*p.w,image.height-(i/p.cols+1)*p.h,p.w,p.h));
            // Rotate about the source foot anchor. Rotation of the transparent frame
            // centre alone would make the shoes skate during impact.
            Vector2 offset=new Vector2(p.w*.5f-p.anchorX,p.h*.5f-p.anchorY)*scale;
            if(lean!=0)offset=Quaternion.Euler(0,0,lean)*offset;
            x+=offset.x;feet+=offset.y;
            Put(cut,x,feet,scale,scale,new Color(1,1,1,alpha),lean);
            if(flash.a>0)Put(cut,x,feet,scale,scale,flash,lean,true);
        }
        public void Dispose(){
            if(root)Object.Destroy(root.gameObject);
            foreach(var sprite in slices.Values)Object.Destroy(sprite);
            Object.Destroy(paint);
            Object.Destroy(silhouette);
        }
    }
}
