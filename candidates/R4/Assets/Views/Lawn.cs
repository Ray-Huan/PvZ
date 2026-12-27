using System;
using System.Collections.Generic;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        static float X(float loc){return firstColumn+loc*cw;}
        float Feet(int row){return grass.y+(row+.83f)*rh;}
        FieldSprites field;
        bool ShowLawn => match!=null || (inSetup&&!Defense);
        bool FieldInput => match.Live&&!match.paused&&panel==Sheet.None&&(match.HumanPlant||match.HumanZombie);
        float fieldTick;
        float MarchZoom => match!=null&&match.g.defense?1.28f:1.17f;
        // Keep shoes inside their row. The upper lanes need more headroom below the tray.
        float MarchFeet(int row) => Feet(row)+(match!=null&&match.g.defense?19-row:13-row);
        // Only stagger the approach on the pavement. The lawn, tool limits and hit tests stay in board space.
        float ApproachX(int row,float at){
            float stagger=(row&1)==1&&!match.g.defense?24:0;
            return X(at)-stagger*Mathf.SmoothStep(0,1,(at-Game.Cols)/(Game.Road-Game.Cols));
        }
        float MarchScale(Picture p,int row){
            float natural=p.scale*MarchZoom;
            if(row!=0)return natural;
            // A pole tip is allowed behind the tray. Never shrink the jumper to fit the pole.
            // Use a stable height across the walk, bite and vault sheets of the same actor.
            switch(p.key){
                case "hop_jump":case "hop_land":case "hop_walk":case "hop_eat":p=art["hop"];break;
                case "guard_eat":p=art["guard"];break;
                case "brute_eat":p=art["brute"];break;
                case "walker_eat":p=art["walker"];break;
                case "dash_eat":p=art["dash"];break;
                case "drum":p=art["drum_eat"];break;
            }
            return Mathf.Min(natural,(MarchFeet(0)-PlantTray-4)/(p.anchorY-p.top));
        }
        float PlantZoom => match.g.defense?1.14f:1.04f;

        void LateUpdate(){
            if(shutdown||crash!=""||ratio<=0)return;
            field.Begin(ratio);
            if(ShowLawn){
                Yard();
                if(match!=null)PaintField(match.g);
            }
            field.End();
        }
        void Yard(){
            float top=grass.y,foot=grass.yMax;
            var drive=art.pieces["background1unsodded"];
            float width=grass.width*1400/750,origin=grass.x-250*width/1400;
            field.Tile(drive,new Rect(origin,0,width,top+10),source:new Rect(0,517,1400,83));
            field.Tile(drive,new Rect(origin,top+9,width,foot-top-8),source:new Rect(0,24,1400,494));
            float end=match!=null&&!match.g.defense?H-TrayH+2:H;
            field.Tile(drive,new Rect(origin,foot,width,end-foot+1),source:new Rect(0,0,1400,25));
            field.Tile(art.pieces["meadow"],new Rect(grass.x-11,top-14,grass.width+22,rh*5+23));
            for(int row=0;row<Game.Rows;row++)for(int col=(row+1)%2;col<Game.Cols;col+=2)
                field.Fill(new Rect(X(col),top+row*rh,cw,rh),C(Soil,.052f));
            // Frame the verge without casting leaf silhouettes across the first line of faces.
            field.Tile(art.pieces["canopy"],new Rect(-7,top-118,W+28,178),.34f);
            field.Tile(art.pieces["canopy"],new Rect(-35,end-97,1350,141),.22f,180);
        }
        void Actor(string id,float x,float feet,float time,float scale=1,float opacity=1,int fixedFrame=-1){
            var pic=art[id];
            pic.Draw(x,feet,pic.scale*scale,fixedFrame<0?pic.Frame(time):fixedFrame,opacity);
        }
        float CartX(int row){return firstColumn-48-Mathf.Sin(row*.82f)*5-row*.85f;}
        void Cart(int row,float progress=0){
            float x=Mathf.Lerp(CartX(row),1250,progress);
            float y=Feet(row)-3;
            float scale=1.19f+.018f*row;
            field.Tile(art.shadow,new Rect(x-31*scale,y-8,71*scale,17),.94f);
            var cart=art["cart"];
            field.Frame(cart,x,y+1,cart.scale*scale,0);
        }
        void Shadow(float x,float y,float w=69){
            Image(art.shadow,x-w*.5f,y-11,w,22,.77f);
        }
        void Gauge(float x,float y,string value,bool plant){
            float span=plant?44:70;
            bool side=y-18<TrayH+2;
            float start=side?x+(x<W*.5f?38:-38-span):x-span*.5f;
            var box=new Rect(Mathf.Clamp(start,2,W-span-2),Mathf.Max(y-18,TrayH+2),span,19);
            for(int tries=0;tries<labels.Count&&labels.Exists(l=>l.Overlaps(box));tries++){
                if(box.y>=TrayH+22)box.y-=20;
                else if(x<W*.5f&&box.xMax+span<=W-2)box.x+=span;
                else if(box.x>span+2)box.x-=span;
                else break;
            }
            x=box.center.x;
            labels.Add(box);
            float w=span-2;
            B(x-w*.5f,box.y,w,18,Night,9,.83f);
            T(x-42,box.y-1,84,19,value,14,plant?Light:Fog,1,true);
        }
        readonly List<Rect> labels=new List<Rect>();
        readonly List<(Unit unit,float x,float top)> healthTags=new List<(Unit,float,float)>();
        readonly Dictionary<int,Vector2> airborne=new Dictionary<int,Vector2>();
        static Rect Centred(float x,float y,float width,float height){
            return new Rect(x-width*.5f,y-height*.5f,width,height);
        }
        static float Kick(float ticks,float duration){
            float rest=1-Mathf.Clamp01(ticks/duration);
            return rest*rest;
        }
        // Horizontal centroids of the shoe band, in source pixels. The door extends
        // below the feet and must not drag its owner's shadow towards the handle.
        static float ContactX(string key,bool plant){
            if(plant)return key.StartsWith("bark",StringComparison.Ordinal)?0:-3;
            switch(key){
                case "walker_eat":case "drum_eat":return 19;
                case "drum":return 14;
                case "guard":case "hop_walk":case "hop_eat":return 7;
                case "brute":case "dash_eat":return 3;
                case "brute_eat":return 13;
                default:return 10;
            }
        }
        void DrawUnit(Game g,Unit u,bool plant,bool carry=false){
            float x=X(u.x),foot=plant?Feet(u.row):MarchFeet(u.row),shadowX=x;
            float part=Mathf.Clamp01(fieldTick-g.tick);
            float hit=99,fire=99,bite=99,jump=99,arrival=99;
            foreach(var e in g.events){
                if(e.unitId!=u.id)continue;
                float age=fieldTick-e.tick;
                switch(e.type){
                    case "spawn":case "move":arrival=age;jump=99;break;
                    case "jump":jump=age;break;
                    case "bite":bite=age;break;
                    case "fire":fire=age;break;
                    case "hit":hit=age;break;
                }
            }
            string key=Game.Cards[u.card].id;
            float time=fieldTick*.1f+u.id*.487f;
            int frame=-1,layer=0;
            if(plant){
                if(u.card==Game.Bark)key=NutSkin(u);
                if(u.card==Game.Burst)frame=Mathf.Clamp(6-u.wait,0,6);
            }else{
                if(!poses.TryGetValue(u.id,out var pose))pose=new Pose(u);
                time=pose.stride+part*(u.slow>0?.065f:.1f);
                shadowX=x=ApproachX(u.row,Mathf.Lerp(pose.from,u.x,part));
                if(jump<9){
                    bool rising=jump<5;
                    key=rising?"hop_jump":"hop_land";
                    if(rising)x=X(pose.jumpStart);
                    frame=(int)((rising?jump/5:(jump-5)/4)*art[key].ms.Length);
                }else if(u.wait>0)key+="_eat";
                else if(u.jumped)key="hop_walk";
                layer=MarchLayer(u,ref key);
                if(u.wait>0&&jump>=9){
                    float phase=1-(u.wait-part)/Game.Cards[u.card].interval;
                    time=Mathf.Clamp01(phase)*art[key].length*.001f;
                }
            }
            Picture p=art[key];
            float scale=plant?p.scale*PlantZoom:MarchScale(p,u.row);
            float recoil=Kick(fire,2.2f),flinch=Kick(hit,2.4f);
            float lean=plant?-5*recoil-3*flinch:3.4f*flinch-4*Kick(bite,2.8f);
            float shadowWidth=plant?76:u.card==Game.Dash?98:88;
            float ground=foot-3;
            if(jump<9){
                if(u.row==0){
                    float arc=Mathf.Clamp01(1-Mathf.Abs(jump-5)/2.5f);
                    foot+=Mathf.SmoothStep(0,1,arc)*28;
                }
                Vector2 body=new Vector2(x,foot)+p.flight[frame]*scale;
                airborne[u.id]=body;
                shadowX=Mathf.Lerp(body.x,x+scale*ContactX("hop_walk",false),Mathf.SmoothStep(0,1,(jump-7)/2));
            }else shadowX+=scale*ContactX(key,plant);
            if(carry){
                var aim=InspectTool(mouse);
                x=mouse.x;foot=mouse.y+8-ToolLift(aim);
            }else field.Tile(art.shadow,Centred(shadowX,ground,shadowWidth,jump<9?13:21),jump<9?.46f:.86f);
            if(plant&&arrival<3)scale*=1+.055f*Mathf.Sin(arrival*Mathf.PI/3);
            Color flash=C(plant?Warn:u.slow>0?Fog:Cream,.41f*Kick(hit,1.8f));
            field.Frame(p,x,foot,scale,frame<0?p.Frame(time):frame,carry?1:SourceOpacity(u),
                plant?null:art.Surface(key,layer,u.slow>0),flash,lean);
            if(!carry&&(plant?book.pHp:book.zHp))healthTags.Add((u,x,foot-(p.anchorY-p.top)*scale-2));
        }
        Vector2 SunAt(Sun sun,float tick){
            float flight=Mathf.Clamp01((tick-sun.born)/(sun.land-sun.born));
            float target=Feet(sun.row)-20;
            return sun.col<0?new Vector2(X(sun.x),Mathf.Lerp(156,target,flight)):
                new Vector2(X(sun.x)+flight*32,target-23*(1-flight)-47*Mathf.Sin(flight*Mathf.PI));
        }
        void PaintField(Game g){
            fieldTick=g.tick+Mathf.Min(RenderTail(g),FinalFrames*Game.TicksPerSecond);
            float t=fieldTick*.1f;
            healthTags.Clear();
            airborne.Clear();
            placementReason="";
            if(FieldInput)Selection(g,t);
            for(int row=0;row<Game.Rows;row++){
                if(g.gates[row])Cart(row);
                foreach(var p in g.plants)if(p.row==row)DrawUnit(g,p,true);
                PaintDebris(row);
                foreach(var z in g.zombies)if(z.row==row)DrawUnit(g,z,false);
                foreach(var shot in g.shots)if(shot.row==row)DrawShot(shot,Mathf.Clamp01(fieldTick-g.tick));
            }
            foreach(var e in g.events){
                float age=(fieldTick-e.tick)*.1f;
                float x=e.card<Game.Walker?X(e.x):ApproachX(e.row,e.x);
                float y=e.card<Game.Walker?Feet(e.row):MarchFeet(e.row);
                switch(e.type){
                    case "gate":
                        if(age<.85f)Cart(e.row,age/.85f);
                        break;
                    case "spawn":case "dig":case "move":
                        if(e.card<Game.Walker&&age<.42f){
                            var p=art["dirt"];
                            field.Frame(p,x,y,p.scale*1.3f,(int)(age/.42f*p.ms.Length));
                        }
                        break;
                    case "burst":
                        if(age<.65f){
                            var p=art["boom"];
                            field.Frame(p,x,y-54,p.scale,(int)(age/.65f*p.ms.Length));
                        }
                        break;
                    case "hit":
                        if(age<.28f)Impact(g,e,x,y,age);
                        break;
                }
            }
            foreach(var sun in g.suns){
                var v=SunAt(sun,fieldTick);
                falling[sun.id]=v;
                float alpha=sun.expires-fieldTick<16?.68f+.29f*Mathf.Sin(t*16):1;
                bool focused=CanPickSun&&!dragging&&SunBounds(v).Contains(mouse);
                float glow=(focused?123:101)+7*Mathf.Sin(t*4);
                field.Tile(art.pieces["halo"],Centred(v.x,v.y,glow,glow),alpha);
                var p=art["sun"];
                field.Frame(p,v.x,v.y,71f/(p.right-p.left),p.Frame(t+sun.id*.32f),alpha);
            }
            if(ToolActive&&held!=0&&mouse.x>=0&&mouse.x<W&&mouse.y>=TrayH&&mouse.y<(g.defense?H-55:H-TrayH)){
                var source=g.Own(match.HumanPlant,held);
                if(source!=null)DrawUnit(g,source,match.HumanPlant,true);
            }
        }
        bool CanPickSun => FieldInput&&match.HumanPlant&&!UsingTool;
        static Rect SunBounds(Vector2 point) => Centred(point.x,point.y,72,72);
        void FieldOverlay(Game g){
            if(FieldInput){
                var area=FieldBounds;
                Hotspot("field",area.x,area.y,area.width,area.height,()=>Place(mouse));
                if(CanPickSun)foreach(var sun in g.suns){
                    var rect=SunBounds(falling[sun.id]);
                    int id=sun.id;
                    if(!dragging&&rect.Contains(mouse)){
                        string reason=g.Invalid(true,new Move(Game.Collect,id));
                        hint=reason!=""?reason:selected>=0?"收集阳光，保留当前选牌":"点击收集阳光";
                    }
                    Hotspot("sun"+id,rect.x,rect.y,rect.width,rect.height,()=>Send(new Move(Game.Collect,id)));
                }
                if(selected>=Game.Walker){
                    for(int row=0;row<Game.Rows;row++)
                        T(ApproachX(row,g.EntryX)-40,grass.y+row*rh,80,26,"入场",16,Soil,1,true);
                }
                if(selected>=0&&!area.Contains(mouse)&&mouse.y>TrayH&&mouse.y<(g.defense?H:H-TrayH))
                    Thumb(Game.Cards[selected].id,mouse.x,mouse.y,68,77,fieldTick*.1f,.78f);
            }
            labels.Clear();
            DrawToolAmounts(g,fieldTick);
            foreach(var label in healthTags){
                Unit u=label.unit;
                bool plant=u.card<Game.Walker;
                Gauge(label.x,label.top,plant?u.hp.ToString():u.hp+"/"+u.maxHp,plant);
            }
            foreach(var e in g.events){
                float age=(fieldTick-e.tick)*.1f;
                if(age>=.8f||string.IsNullOrEmpty(e.text))continue;
                float x=X(e.x),y=Feet(e.row);
                if(e.type=="earn"&&age<.65f){
                    var start=PickupOrigin(e);
                    float p=Mathf.SmoothStep(0,1,age/.65f);
                    var pos=Vector2.Lerp(start,TotalSlot(true).center+Vector2.down*18,p);
                    pos.y-=Mathf.Sin(Mathf.PI*p)*34;
                    if(g.defense)Thumb("sun",pos.x,pos.y,51-p*21,51-p*21);
                    float top=Mathf.Max(TrayH+2,start.y-59-age*42);
                    T(start.x-52,top+2,104,27,e.text,20,Soil,1,true);
                    T(start.x-52,top,104,27,e.text,20,Gold,1,true);
                }
            }
        }
        void Band(float y,float h,float span=W){
            // 保留选种盘的木框、包角与螺钉比例，中间的纹理分段拼接。
            var image=art.tray;
            B(0,y,span,h,Deep);
            for(int i=0;i<3;i++){
                float x=i==0?0:i==1?84:span-84,w=i==1?span-168:84;
                float u=i==0?0:i==1?.19f:.81f,du=i==1?.62f:.19f;
                GUI.DrawTextureWithTexCoords(new Rect(x,y,w,15),image,new Rect(u,1-33/554f,du,33/554f));
                GUI.DrawTextureWithTexCoords(new Rect(x,y+15,w,h-25),image,new Rect(u,.65f,du,.26f));
                GUI.DrawTextureWithTexCoords(new Rect(x,y+h-10,w,10),image,new Rect(u,0,du,14/554f));
            }
        }
        string hint="";
        string Clock(int seconds){return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
        void Arena(){
            var s=match.g;var log=match.record;
            hint="";
            FieldOverlay(s);Rack(s,true);
            if(!s.defense)Rack(s,false);
            MenuButton();Progress(s);
            if(ToolActive)DrawToolPointer(s);
            if(!match.Live){if(!ShowingTail)Result();return;}
            if(match.Metered&&(!string.IsNullOrEmpty(log.plant.bill.problem)||!string.IsNullOrEmpty(log.zombie.bill.problem)))
                hint="模型停止调用，已发出的请求可能计费。可在菜单查看记录。";
            if(match.failedSave)hint="存档失败，请保留窗口并检查存储空间";
            if(hint==""&&selected!=-3)hint=SelectionTip(s);
            if(hint==""&&s.defense&&match.HumanPlant&&s.tick<105)
                hint=s.suns.Count>0?"点击阳光收集 25 点，留意来敌所在的行":"点上方种子再点草坪，也可以直接拖到空格。";
            if(hint!=""&&panel==Sheet.None&&!match.paused){
                float maxWidth=855;
                int size=16;
                var content=new GUIContent(hint);
                while(size>12&&Style(size,true,1).CalcSize(content).x>maxWidth-24)size--;
                float width=Mathf.Clamp(Style(size,true,1).CalcSize(content).x+32,320,maxWidth);
                float y=s.defense?H-47:grass.yMax+9;
                float x=18;
                if(s.defense)B(x,y,864,38,Deep);
                else B(x,y,width,38,Night,13,.9f);
                T(x+7,y,width-14,38,hint,size,Paper,1,true);
            }
        }
    }
}
