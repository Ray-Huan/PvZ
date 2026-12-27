using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace Garden {
    [Serializable] sealed class SheetList { public Picture[] clips; }
    [Serializable] sealed class Picture {
        public string key;
        public int cols,w,h,anchorX,anchorY,top,left,bottom,right;
        public float scale;
        public int[] ms;
        [NonSerialized] public Texture2D image;
        [NonSerialized] public int length;
        [NonSerialized] public Vector2[] flight;
        // The vault sheets include the actor's travel relative to two different pivots.
        // Keep only a silhouette centre per frame before releasing the readable pixels.
        public void MeasureFlight(Color32[] pixels,int width,int height){
            flight=new Vector2[ms.Length];
            for(int i=0;i<flight.Length;i++){
                int start=i%cols*w+(height-1-i/cols*h)*width;
                int sum=0,sx=0,sy=0;
                for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                    if(pixels[start+x-y*width].a<100)continue;
                    sx+=x;sy+=y;sum++;
                }
                if(sum==0)throw new InvalidDataException(key+" empty vault frame "+i);
                flight[i]=new Vector2((float)sx/sum-anchorX,(float)sy/sum-anchorY);
            }
        }
        public int Frame(float seconds){
            if(ms.Length==1)return 0;
            int t=Math.Max(0,(int)(seconds*1000))%length;
            for(int i=0;i<ms.Length;i++)if((t-=ms[i])<0)return i;
            return 0;
        }
        public void Draw(float x,float y,float factor,int frame,float alpha=1,bool crop=false,Texture variant=null,Color? tint=null){
            frame=Mathf.Clamp(frame,0,ms.Length-1);
            float a=crop?left:0,b=crop?top:0,sw=crop?right-left:w,sh=crop?bottom-top:h;
            var rect=new Rect(x-factor*(crop?sw*.5f:anchorX),y-factor*(crop?sh*.5f:anchorY),sw*factor,sh*factor);
            float sx=(frame%cols)*w+a,sy=(frame/cols)*h+b;
            var old=GUI.color;GUI.color=tint??Color.white;GUI.color=new Color(GUI.color.r,GUI.color.g,GUI.color.b,alpha);
            GUI.DrawTextureWithTexCoords(rect,variant??image,new Rect(sx/image.width,1-(sy+sh)/image.height,sw/image.width,sh/image.height));
            GUI.color=old;
        }
    }
    sealed class ArtBook {
        public Texture2D button,stones,garden,shadow,pea,ice,head,tray,sunTray,spadeTray,flag,empty,full;
        public readonly Dictionary<string,Texture2D> pieces=new Dictionary<string,Texture2D>();
        public readonly Texture2D[] packets=new Texture2D[12];
        readonly Dictionary<string,Picture> all=new Dictionary<string,Picture>();
        public Picture this[string k]{get{return all[k];}}
        readonly Dictionary<Texture2D,Texture2D> frozen=new Dictionary<Texture2D,Texture2D>();
        public Texture2D Surface(string id,int wear,bool ice){
            var t=wear==0?all[id].image:pieces[id+wear];
            return ice?frozen[t]:t;
        }
        Texture2D Image(string path,Picture clip=null){
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            string id=Path.GetFileNameWithoutExtension(path);
            bool actor=id.StartsWith("walker")||id.StartsWith("guard")||id.StartsWith("brute")||id.StartsWith("dash")||id.StartsWith("hop")||id.StartsWith("drum");
            bool sod=id=="sod3row"||id=="sod1row";
            bool veil=id=="canopy";
            if(!t.LoadImage(File.ReadAllBytes(path),!actor&&!sod&&!veil))throw new InvalidDataException(path);
            if(clip!=null&&(t.width!=clip.w*clip.cols||t.height<clip.h*((clip.ms.Length+clip.cols-1)/clip.cols)))
                throw new InvalidDataException(clip.key);
            if(veil){
                var leaves=t.GetPixels32();
                for(int i=0;i<leaves.Length;i++){
                    var pixel=leaves[i];
                    pixel.a=(byte)(pixel.a*Mathf.Clamp01((t.height-1-i/t.width)/33f));
                    leaves[i]=pixel;
                }
                t.SetPixels32(leaves);t.Apply(false,true);
            }
            if(sod){
                // The daylight grass and the verge use the same warm light. Alpha keeps the jagged rim.
                var pixels=t.GetPixels32();
                for(int i=0;i<pixels.Length;i++){
                    var p=pixels[i];
                    if(p.a==0||p.g<=p.r)continue;
                    int high=p.g-p.r;
                    int red=p.r+(int)(high*.56f);
                    int green=(int)(p.g*.962f+p.b*.03f);
                    int blue=(int)(p.b*.62f+high*.105f);
                    pixels[i]=new Color32((byte)red,(byte)green,(byte)blue,p.a);
                }
                if(id=="sod3row"){
                    // Five contiguous rows. Sample interior turf at the join so no soil can show through.
                    int w=t.width,h=t.height;
                    var field=new Color32[w*546];
                    for(int y=0;y<546;y++){
                        int a=y<315?y:Math.Min(h-1,y-216);
                        int b=Math.Min(h-1,Math.Max(0,y-216));
                        float blend=Mathf.SmoothStep(0,1,(y-273)/32f);
                        for(int x=0;x<w;x++){
                            var px=pixels[a*w+x];
                            if(blend>0)px=Color32.Lerp(px,pixels[b*w+w-1-x],blend);
                            float light=Mathf.Min(1,.83f+Math.Min(y,545-y)*.0022f);
                            px.r=(byte)(px.r*light);px.g=(byte)(px.g*light);
                            field[y*w+x]=px;
                        }
                    }
                    var five=new Texture2D(w,546,TextureFormat.RGBA32,false);
                    five.SetPixels32(field);five.Apply(false,true);five.wrapMode=TextureWrapMode.Clamp;
                    pieces.Add("meadow",five);
                }
                t.SetPixels32(pixels);t.Apply(false,true);
            }
            if(actor){
                var pixels=t.GetPixels32();
                if(id=="hop_jump"||id=="hop_land")clip?.MeasureFlight(pixels,t.width,t.height);
                for(int k=0;k<pixels.Length;k++){
                    Color32 c=pixels[k];if(c.a==0)continue;
                    int v=(2*c.r+5*c.g+c.b)/8;
                    pixels[k]=new Color32((byte)Mathf.Min(249,(v*72+c.r*24)/100),
                        (byte)Mathf.Min(246,(v*90+c.g*17)/100),
                        (byte)Mathf.Min(255,v*13/10+Mathf.Min(99,v*2)),c.a);
                }
                var icy=new Texture2D(t.width,t.height,TextureFormat.RGBA32,false);
                icy.SetPixels32(pixels);icy.Apply(false,true);icy.wrapMode=TextureWrapMode.Clamp;
                frozen.Add(t,icy);t.Apply(false,true);
            }
            t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;return t;
        }
        public void Load(string root){
            var baseDir=Path.Combine(root,"Art");var terrain=Path.Combine(root,"Terrain");
            string table=Path.Combine(root,"Table");
            string[] names="SunFlower Peashooter WallNut SnowPea CherryBomb Repeater Zombie FootballZombie BucketheadZombie PoleVaultingZombie ScreenDoorZombie FlagZombie".Split(' ');
            for(int i=0;i<names.Length;i++)packets[i]=Image(Path.Combine(table,names[i]+".png"));
            button=Image(Path.Combine(table,"Button.png"));stones=Image(Path.Combine(table,"Tombstones.png"));
            tray=Image(Path.Combine(table,"SeedChooser_Background.png"));
            sunTray=Image(Path.Combine(table,"SunBack.png"));spadeTray=Image(Path.Combine(table,"ShovelBack.png"));
            flag=Image(Path.Combine(table,"FlagMeterParts2.png"));empty=Image(Path.Combine(table,"FlagMeterEmpty.png"));full=Image(Path.Combine(table,"FlagMeterFull.png"));
            garden=Image(Path.Combine(terrain,"background1.jpg"));shadow=Image(Path.Combine(terrain,"plantshadow32.png"));
            pea=Image(Path.Combine(terrain,"PB00.png"));ice=Image(Path.Combine(terrain,"PB-10.png"));head=Image(Path.Combine(terrain,"FlagMeterParts1.png"));
            foreach(string wrap in new[]{"Classic","Shore"})
            foreach(var file in Directory.GetFiles(Path.Combine(root,wrap))){
                var ext=Path.GetExtension(file).ToLowerInvariant();
                if(ext==".jpg"||ext==".png")pieces.Add(Path.GetFileNameWithoutExtension(file),Image(file));
            }
            foreach(string list in new[]{"index.json","classic.json"})
            foreach(var c in JsonUtility.FromJson<SheetList>(File.ReadAllText(Path.Combine(baseDir,list))).clips){
                c.image=Image(Path.Combine(baseDir,c.key+".png"),c);
                foreach(int duration in c.ms)c.length+=duration;
                if(c.key=="sun"){
                    pieces.Add("priceSun",c.image);
                    c.image=pieces["sunlight"];
                }
                all.Add(c.key,c);
            }
        }
    }
    public sealed partial class Courtyard {
        const int SodShade=0xb6c2ad,Soil=0x402419,Deep=0x241c17,Bark=0x69452c,Wood=0x91603a,Honey=0xd69a46,Brass=0xf4c376,
                  Gold=0xffd354,Paper=0xffedbc,Cream=0xfff6d6,Pale=0xf6dfa0,Ink=0x44301d,Quiet=0x765632,
                  Leaf=0x547e31,Fern=0x285436,Forest=0x193b2a,Night=0x112721,Mint=0xbce781,Light=0xe1ffac,
                  Fog=0xb4eafa,Slate=0x354d60,Steel=0x526a7a,Red=0x9e3726,Fire=0xffb69b,Warn=0xffdf8f;
        const float cw=104,firstColumn=160;
        float rh {get{return match==null?100:match.g.defense?117:90;}}
        Rect grass {get{return new Rect(firstColumn,match==null?166:match.g.defense?146:166,Game.Cols*cw,Game.Rows*rh);}}
        readonly ArtBook art=new ArtBook();
        readonly Dictionary<int,GUIStyle> fonts=new Dictionary<int,GUIStyle>();
        Font chinese;
        struct Hot {
            public string key;
            public Rect rect;
            public Action exec;
            public float angle;
            public bool Contains(Vector2 v){
                return angle==0?rect.Contains(v):rect.Contains(rect.center+(Vector2)(Quaternion.Euler(0,0,-angle)*(v-rect.center)));
            }
        }
        readonly List<Hot> zones=new List<Hot>();
        bool repaint;
        static Color C(int rgb,float a=1){return new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,a);}
        void B(float x,float y,float w,float h,int color,float radius=0,float alpha=1){
            if(repaint&&w>0&&h>0)GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,C(color,alpha),0,radius);
        }
        GUIStyle Style(int size,bool bold,int align){
            int id=size*10+align+(bold?3:0);
            GUIStyle st;
            if(fonts.TryGetValue(id,out st))return st;
            st=new GUIStyle{font=chinese,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                alignment=align==0?TextAnchor.MiddleLeft:align==1?TextAnchor.MiddleCenter:TextAnchor.MiddleRight,
                clipping=TextClipping.Clip,richText=false,wordWrap=false};
            fonts.Add(id,st);return st;
        }
        void T(float x,float y,float w,float h,string value,int size,int color,int align=1,bool bold=false){
            if(!repaint||string.IsNullOrEmpty(value))return;
            GUIStyle s=Style(size,bold,align);s.normal.textColor=C(color);
            GUI.Label(new Rect(x,y,w,h),value,s);
        }
        // Compose in board space. GUIUtility.RotateAroundPivot expects screen-space pivots.
        static Matrix4x4 BoardTurn(float angle,Vector2 pivot){
            Vector3 p=pivot;
            return Matrix4x4.TRS(p,Quaternion.Euler(0,0,angle),Vector3.one)*Matrix4x4.Translate(-p);
        }
        static void RotateLocal(float angle,Vector2 pivot){
            GUI.matrix=GUI.matrix*BoardTurn(angle,pivot);
        }
        void Image(Texture tex,float x,float y,float w,float h,float alpha=1){
            if(!repaint)return;var old=GUI.color;GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTexture(new Rect(x,y,w,h),tex);GUI.color=old;
        }
        void Thumb(string id,float x,float y,float w,float h,float time=-1,float opacity=1){
            if(!repaint)return;
            Picture c=art[id];float z=Mathf.Min(w/(c.right-c.left),h/(c.bottom-c.top));
            c.Draw(x,y,z,time<0?0:c.Frame(time),opacity,true);
        }
        void Hotspot(string id,float x,float y,float w,float h,Action action,float angle=0){
            if(repaint)zones.Add(new Hot{key=id,rect=new Rect(x,y,w,h),exec=action,angle=angle});
        }
        bool Over(float x,float y,float w,float h){return new Rect(x,y,w,h).Contains(mouse);}
        void Tap(Vector2 v){
            for(int n=zones.Count-1;n>=0;n--)if(zones[n].Contains(v)){
                var t=zones[n];
                if(UsingTool&&t.key.StartsWith("sun",StringComparison.Ordinal))continue;
                if(t.key!="field"&&!t.key.StartsWith("card")&&!t.key.StartsWith("sun"))Play("click",.42f);
                t.exec();return;
            }
        }
        void Btn(string id,float x,float y,float w,float h,string text,Action action,int fill=Fern,int size=17){
            bool hover=Over(x,y,w,h);
            bool pale=fill==Gold||fill==Pale||fill==Paper||fill==Cream;
            B(x,y+3,w,h,Deep,10,.85f);B(x,y,w,h,hover?Gold:Soil,10);
            B(x+2,y+2,w-4,h-4,fill,8);B(x+4,y+3,w-8,h*.37f,Cream,6,hover?.19f:.09f);
            T(x+2,y,w-4,h,text,size,pale?Ink:Cream,1,true);
            Hotspot(id,x,y,w,h,action);
        }
        void Board(float x,float y,float w,float h){
            B(x-2,y+7,w+4,h,Deep,23,.48f);B(x,y,w,h,Soil,22);
            B(x+3,y+3,w-6,h-6,Honey,19);B(x+6,y+6,w-12,h-12,Bark,16);
            B(x+11,y+11,w-22,h-22,Paper,11);
            for(int n=0;n<4;n++){float ax=x+((n&1)==0?11:w-11),ay=y+(n<2?11:h-11);
                B(ax-5,ay-4,10,10,Soil,5);B(ax-4,ay-4,8,8,Brass,4);}
        }
        void OnGUI(){
            if(chinese==null)chinese=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei"},22);
            Resize();
            if(ratio<=0)return;
            if(crash==""&&UsesPointerEvents)ReadBattlePointer(Event.current);
            GUI.matrix=Matrix4x4.TRS(new Vector3(ox,oy,0),Quaternion.identity,new Vector3(ratio,ratio,1));
            repaint=Event.current.type==EventType.Repaint;
            if(repaint){drawnMatch=match;drawnPanel=panel;}
            if(repaint)zones.Clear();
            if(crash!=""){T(50,250,1180,200,crash,24,Gold);return;}
            if(panel!=Sheet.Atlas&&guideSide!=AtlasIndex)TurnAtlas(AtlasIndex);
            ReleaseAtlasInput();
            if(!repaint&&panel!=Sheet.Editor&&panel!=Sheet.Atlas)return;
#if GARDEN_TEST
            if(repaint&&showTrayStudy){DrawTrayStudy();return;}
#endif
            if(repaint){
                if(!ShowLawn)B(0,0,W,H,Night);
                // Native sprites can extend past the board on wide and tall displays.
                // The IMGUI group below clips only the HUD.
                if(ox>0){
                    float pad=ox/ratio;
                    // Open the two verges out to 16:9 without stretching the lawn or changing input.
                    float edge=match==null?0:Mathf.Min(pad,72);
                    B(-pad,0,pad-edge,H,Night);B(W+edge,0,pad-edge,H,Night);
                    if(edge>0){
                        float baseY=match.g.defense?741:H-TrayH;
                        int shade=match.g.defense?Deep:Granite;
                        B(-edge,baseY,edge,H-baseY,shade);B(W,baseY,edge,H-baseY,shade);
                        if(panel!=Sheet.None||!match.Live&&!ShowingTail){
                            B(-edge,0,edge,H,Night,0,.58f);B(W,0,edge,H,Night,0,.58f);
                        }
                    }
                }
                if(oy>0){
                    float pad=oy/ratio;
                    B(0,-pad,W,pad,Night);B(0,H,W,pad,Night);
                }
                GUI.BeginGroup(new Rect(0,0,W,H));
                try{if(match==null)Menu();else Arena();}
                finally{GUI.EndGroup();}
            }
            if(panel!=Sheet.None){
                if(repaint)zones.Clear();
                B(0,0,W,H,Night,0,panel==Sheet.GameMenu?.14f:.62f);
                Panels();
            }
            if(Now<noticeUntil){
                float w=Mathf.Clamp(notice.Length*18+56,168,960);
                B(640-w/2,650,w,43,Night,16,.96f);
                T(640-w/2,650,w,43,notice,16,Gold,1,true);
            }
        }
    }
}
