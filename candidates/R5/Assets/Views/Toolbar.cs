using System;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        // 对局卡槽布局。绘制、输入与尺寸验收共享坐标。
        const int CardEdge=0x21311c,StoneEdge=0x828995,Evening=0xe7ecf7,Granite=0x292d35,Ash=0x484e59,Chalk=0xc8d1d9;
        const int PrintTint=0xb9ffcc,PaperRim=0x9aa675,SeedStock=0xf4f6df,WindowLight=0xf9ffcf;
        const int WindowEdge=0x6d8a4a,WindowRim=0xc3e8a5,WindowLine=0x779957,FeeRim=0x84945f;
        const int ShortInk=0xbf291a,ShortWash=0x3a4042;
        const float ShortOpacity=.24f;
        const float TrayH=128,PlantTray=110,RackW=678,SlotW=86,SlotH=110,Pitch=90;
        const float PacketStart=125,TrayEnd=13,MaxTrayWidth=964,PacketGap=4;
        const float ToolGap=6,ToolInset=8,ToolWidth=94,SmallToolWidth=78;
        const int CompactFeeSize=17,FeeInk=0x100e0b,FeePaper=0xf4f1e3;
        // 2560×1600 adventure capture, in the 1280×800 board coordinate system.
        const float BattleTrayH=92,WellStart=85,WellPitch=54.5f,WellWidth=54,WellHeight=80;
        const float BattleToolW=76,BattleToolPitch=83.5f,BattleToolH=80,CooldownLayer=.5f;
        const int WellWood=0x82482a,WellShade=0x5c2b16,SunRim=0xa75325;
        const int ShortcutInk=0xe49726,FooterInk=0xc3a355,FooterBlack=0x000000;
        const int ShortcutSize=15,BankMenuSize=18,TotalSize=19,FooterSize=19,ChapterSize=16;
        const float FooterTop=741,ShortcutH=24,ShortcutGap=3;
        bool AdventureHud => match!=null&&match.g.defense;
        static Rect Well(int index) => new Rect(WellStart+index*WellPitch,(BattleTrayH-WellHeight)*.5f,WellWidth,WellHeight);
        static float SeedPitch(int slots){return Mathf.Min(Pitch,Mathf.Floor((MaxTrayWidth-PacketStart-TrayEnd)/slots));}
        static float RackWidth(int slots){return PacketStart+SeedPitch(slots)*slots+TrayEnd;}
        static float RackTop(bool plant){return plant?0:H-TrayH;}
        Rect TotalSlot(bool plant){
            if(plant&&AdventureHud)return new Rect(0,0,82,BattleTrayH);
            return new Rect(plant?12:W-118,RackTop(plant)+(plant?6:8),106,plant?98:112);
        }
        Rect TotalText(Rect r) => AdventureHud?new Rect(9,63,64,26):new Rect(r.x+5,r.yMax-40,r.width-10,36);
        // PK selection and its two battle racks use positions, never card ids.
        static Rect Packet(bool plant,int index,int slots){
            float step=plant?SeedPitch(slots):Pitch;
            float width=step-PacketGap,height=plant?Mathf.Min(PlantTray-10,width*1.65f):SlotH;
            float left=PacketStart+step*index;
            return new Rect(plant?left:W-left-width,RackTop(plant)+((plant?PlantTray:TrayH)-height)*.5f,width,height);
        }
        static Rect PriceSlot(Rect r){
            float q=r.width/WellWidth,margin=r.width<=WellWidth?2:3;
            float h=Mathf.Min(15*q,r.height*.205f);
            return new Rect(r.x+margin,r.yMax-2.4f*q-h,r.width-2*margin,h);
        }
        static Rect PictureSlot(Rect r){
            float q=r.width/WellWidth;
            return new Rect(r.x+3.9f*q,r.y+9.9f*q,r.width-7.8f*q,PriceSlot(r).y-r.y-12.9f*q);
        }
        static float StampSize(Rect price)=>Mathf.Min(price.width*.29f,price.height);
        static Rect PriceDigits(Rect price){
            float q=price.width/50;
            return new Rect(price.x+4*q,price.y,price.width-6*q-StampSize(price),price.height);
        }
        static int PriceSize(Rect r)=>Mathf.FloorToInt(PriceSlot(r).height*.82f);
        static bool CompactTools(int slots){return RackWidth(slots)+ToolInset+2*ToolWidth+ToolGap>W-197;}
        Rect ToolSlot(int index,float top,int slots=Game.DefaultSeedSlots){
            if(top==0&&AdventureHud)return new Rect(ClassicBankWidth+7+index*BattleToolPitch,3,BattleToolW,BattleToolH);
            float w=top==0&&CompactTools(slots)?SmallToolWidth:ToolWidth;
            float x=RackWidth(slots)+ToolInset+(w+ToolGap)*index;
            return new Rect(top==0?x:W-x-w,top+(top==0?8:16)+(ToolWidth-w)*.5f,w,w-1);
        }
        Rect MenuRect(int slots){
            if(AdventureHud){
                float left=ToolSlot(3,0,slots).xMax+11;
                return new Rect(left,7,W-left-6,42);
            }
            return CompactTools(slots)?new Rect(W-134,32,120,60):new Rect(W-185,32,157,60);
        }
        static string Price(Game g,int card){return g.Cost(card)+(card<Game.Walker?" 阳光":" 墓能");}
        static string PrintedCost(Game g,int c){return g.Cost(c).ToString();}
        static string Whole(int q){return (q/4).ToString();}
        void Rotated(Texture tex,float x,float y,float w,float h,float angle,float alpha){
            var m=GUI.matrix;var center=new Vector3(x,y,0);
            GUI.matrix=m*Matrix4x4.TRS(center,Quaternion.Euler(0,0,angle),Vector3.one)*Matrix4x4.Translate(-center);
            Image(tex,x-w*.5f,y-h*.5f,w,h,alpha);
            GUI.matrix=m;
        }
        void StonePocket(Rect r){
            B(r.x+1,r.y+1,r.width-2,r.height-2,Granite,9);
            B(r.x+3,r.y+3,r.width-6,r.height-6,StoneEdge,7);
            B(r.x+6,r.y+6,r.width-12,r.height-12,Ash,5);
            B(r.x+7,r.y+7,r.width-14,4,Granite,2,.75f);
        }
        void SunLight(float x,float y,float size,float time,float alpha){
            float glow=size*(1.44f+.11f*Mathf.Sin(time*4));
            Image(art.pieces["halo"],x-glow/2,y-glow/2,glow,glow,alpha);
            Thumb("sun",x,y,size,size,time,alpha);
        }
        void BankFrame(float width){
            // Preserve the tray corners and wood grain without stretching the brass studs.
            B(0,0,width,BattleTrayH,WellShade,5);
            for(int i=0;i<3;i++){
                float x=i==0?0:i==1?16:width-16,w=i==1?width-32:16;
                float u=i==0?0:i==1?215:433,du=i==1?96:32;
                GUI.DrawTextureWithTexCoords(new Rect(x,0,w,8),art.tray,new Rect(u/465,521/554f,du/465,33/554f));
                GUI.DrawTextureWithTexCoords(new Rect(x,8,w,BattleTrayH-16),art.tray,new Rect(u/465,.65f,du/465,.26f));
                GUI.DrawTextureWithTexCoords(new Rect(x,BattleTrayH-8,w,8),art.tray,new Rect(u/465,0,du/465,23/554f));
            }
        }
        void AdventureTray(){
            BankFrame(ClassicBankWidth);
            BankFrame(TotalSlot(true).width);
            B(7,6,67,79,WellShade,6,.76f);
            B(9,8,63,75,WellWood,5,.46f);
            var first=Well(0);
            B(first.x-2,first.y,Game.MaxSeedSlots*WellPitch+4,first.height,WellShade,3);
            for(int i=0;i<Game.MaxSeedSlots;i++){
                Rect r=Well(i);
                B(r.x,r.y+1,r.width,r.height-2,WellWood,3);
                B(r.x,r.y,r.width,5,WellShade,2,.26f);
                B(r.x+1,r.y,r.width-2,2,WellShade,1,.38f);
                B(r.x,r.y+1,3,r.height-2,WellShade,1,.30f);
                B(r.xMax-2,r.y+1,2,r.height-2,WellShade,1,.23f);
                B(r.x+2,r.yMax-2,r.width-4,1,SunRim,1,.46f);
            }
        }
        void SunLens(float cx){
            if(!repaint)return;
            B(cx-26,11,52,52,Deep,26,.75f);
            B(cx-25,10,50,50,SunRim,25);
            B(cx-23,12,46,46,WellShade,23);
            B(cx-21,14,42,42,Deep,21,.7f);
            B(cx-21,14,42,42,Brass,21,.24f);
            SunLight(cx,35,41,(float)Now,.48f);
            var sun=art["sun"];
            sun.Draw(cx,35,36f/(sun.right-sun.left),sun.Frame((float)Now),.92f,true,art.pieces["priceSun"]);
            Image(art.pieces["halo"],cx-20,15,40,40,.53f);
            // The glint stays on the glass while the star animates.
            B(cx-13,19,26,18,Cream,9,.12f);
            for(int i=0;i<16;i++){
                float a=3.47f+.073f*i,d=1.4f+1.3f*Mathf.Sin(i*Mathf.PI/15);
                B(cx+19*Mathf.Cos(a)-d*.5f,35+19*Mathf.Sin(a)-d*.5f,d,d,Cream,d*.5f,.82f);
            }
            B(cx+12,49,2,2,Cream,1,.66f);
            B(cx+9,51,1.5f,1.5f,Cream,.75f,.48f);
        }
        void Meter(Game g,bool sun){
            var r=TotalSlot(sun);float cx=r.center.x;
            int quarters=g.Money(sun);
            if(sun&&AdventureHud){
                SunLens(cx);
            }else if(sun){
                B(r.x,r.y,r.width,r.height,Soil,9);B(r.x+2,r.y+2,r.width-4,r.height-4,Honey,8);
                B(r.x+4,r.y+4,r.width-8,r.height-8,Bark,6);
                B(cx-26,r.y+4,52,52,Deep,26,.56f);
                SunLight(cx,r.y+30,54,(float)Now,1);
            }else{
                StonePocket(r);
                GUI.DrawTextureWithTexCoords(new Rect(cx-28,r.y+7,56,62),art.stones,new Rect(267/430f,1/273f,73/430f,83/273f));
            }
            var line=TotalText(r);
            if(sun&&AdventureHud){
                GUI.DrawTextureWithTexCoords(new Rect(5,63,70,26),art.sunTray,new Rect(32/123f,0,88/123f,1));
                T(line.x,line.y,line.width,line.height,Whole(quarters),TotalSize,FeeInk,1,true);
            }else{
                B(line.x,line.y+1,line.width,34,sun?Paper:Fog,5);
                T(line.x,line.y,line.width,line.height,Whole(quarters),29,sun?Ink:Night,1,true);
            }
            if(r.Contains(mouse))hint=(sun?"阳光 ":"墓能 ")+Game.Amount(quarters)+"   ·   "+(sun?
                (g.defense?"点击收集，每颗 25 点":g.revision<Game.NearestSun?"旧局每秒恢复 5 点，向日葵额外生产":"每 5 秒 +25，向日葵首产 "+Game.DuelFirstSun(g.seconds)/10+" 秒，之后每 10 秒 +25"):
                "每秒恢复 "+Game.GraveRate(g.seconds,g.waves,g.wave,g.revision)+" 点，上限 500");
        }
        // Only the clear parts of the 08 table frames: light from the left and trees on the right.
        void CardLandscape(Rect r,Rect pic){
            float q=r.width/WellWidth;
            var saved=GUI.color;
            GUI.color=C(PrintTint);
            GUI.DrawTextureWithTexCoords(new Rect(r.x+2.5f*q,r.y+1.6f*q,r.width-5*q,6.05f*q),
                art.pieces["packet"],new Rect(2/258f,302/330f,254/258f,26/330f));
            GUI.color=Color.white;
            GUI.DrawTextureWithTexCoords(pic,art.packets[Game.Bark],new Rect(62/100f,67/120f,31/100f,41/120f));
            var light=art.packets[Game.Hop];
            GUI.DrawTextureWithTexCoords(new Rect(pic.x,pic.y,5*q,pic.height),light,new Rect(.07f,67/120f,.04f,41/120f));
            for(int i=0;i<5;i++){
                GUI.color=new Color(1,1,1,(5-i)/6f);
                GUI.DrawTextureWithTexCoords(new Rect(pic.x+(5+i*2.5f)*q,pic.y,2.5f*q,pic.height),light,
                    new Rect((11+2*i)/100f,67/120f,.02f,41/120f));
            }
            GUI.color=saved;
            B(pic.x,pic.y,pic.width,pic.height,WindowLight,.4f*q,.11f);
        }
        void CardFace(Rect r,int c,bool pick,bool hot,int wait,bool afford,Game g){
            if(!repaint)return;
            bool plant=c<Game.Walker;
            float q=r.width/WellWidth;
            var pic=PictureSlot(r);var price=PriceSlot(r);
            B(r.x,r.y,r.width,r.height,pick?Gold:hot?Cream:CardEdge,2.7f*q);
            B(r.x+.65f*q,r.y+.65f*q,r.width-1.3f*q,r.height-1.3f*q,pick?Gold:PaperRim,2.25f*q);
            B(r.x+1.2f*q,r.y+1.2f*q,r.width-2.4f*q,r.height-2.4f*q,SeedStock,1.8f*q);
            float head=r.y+7.7f*q,frame=price.y-head-.8f*q;
            B(r.x+1.7f*q,head,r.width-3.4f*q,frame,WindowEdge,2.4f*q);
            B(r.x+2.4f*q,head+.7f*q,r.width-4.8f*q,frame-1.4f*q,WindowRim,1.9f*q);
            B(r.x+3.2f*q,head+1.5f*q,r.width-6.4f*q,frame-3*q,WindowLine,1.35f*q);
            CardLandscape(r,pic);

            var unit=art[Game.Cards[c].id];
            float limitW=37*q,limitH=pic.height-9*q;
            float scale=Mathf.Min(limitW/(unit.right-unit.left),limitH/(unit.bottom-unit.top));
            float shadow=Mathf.Min(32*q,(unit.right-unit.left)*scale*.96f);
            Image(art.shadow,pic.center.x-shadow*.5f,pic.center.y+(unit.bottom-unit.top)*scale*.5f-3*q,shadow,4.2f*q,.5f);
            Thumb(unit.key,pic.center.x,pic.center.y,limitW,limitH,hot||pick?(float)Now:-1);
            if(!afford)B(r.x,r.y,r.width,r.height,ShortWash,2.7f*q,ShortOpacity);
            B(price.x,price.y,price.width,price.height,FeeRim,2.1f*q);
            B(price.x+.7f*q,price.y+.7f*q,price.width-1.4f*q,price.height-1.4f*q,
                pick&&afford?Gold:FeePaper,1.6f*q);
            PriceLabel(r,plant,PrintedCost(g,c),afford?FeeInk:ShortInk);
            if(wait>0){
                float fraction=Mathf.Clamp01(wait/(float)Mathf.Max(1,g.Cooldown(c)));
                float height=afford?r.height:price.y-r.y;
                B(r.x,r.y,r.width,height,FooterBlack,3*q,Mathf.Min(CooldownLayer,fraction));
                B(r.x,r.y,r.width,height*fraction,FooterBlack,0,CooldownLayer);
            }
        }
        void PriceLabel(Rect r,bool plant,string value,int ink){
            var price=PriceSlot(r);var digits=PriceDigits(price);
            float q=price.width/50,size=StampSize(price),x=price.xMax-q-size*.5f,y=price.center.y;
            if(repaint&&plant){
                var sun=art["sun"];var star=art.pieces["priceSun"];
                float scale=(size-2*q)/(sun.right-sun.left);
                for(int i=0;i<4;i++){
                    float a=i*Mathf.PI*.5f;
                    sun.Draw(x+Mathf.Cos(a)*q,y+Mathf.Sin(a)*q,scale,0,.8f,true,star,C(Soil));
                }
                sun.Draw(x,y,scale,0,1,true,star);
            }else if(repaint){
                GUI.DrawTextureWithTexCoords(new Rect(x-size*.365f,y-size*.425f,size*.73f,size*.85f),
                    art.stones,new Rect(267/430f,1/273f,73/430f,83/273f));
            }
            int font=PriceSize(r);
            var content=new GUIContent(value);
            while(font>10&&Style(font,true,1).CalcSize(content).x>digits.width)font--;
            T(digits.x,digits.y-.5f,digits.width,digits.height+1,value,font,ink,1,true);
        }
        void Rack(Game g,bool plant){
            float y=RackTop(plant);
            int slots=plant?g.SeedSlots:g.ZombieSeedSlots;
            bool canPlay=match.Live&&!match.paused&&!match.replay&&(plant?match.HumanPlant:match.HumanZombie);
            if(plant&&g.defense)AdventureTray();
            else if(plant)Band(0,PlantTray,RackWidth(slots));
            else{
                // Single mirrored-width wooden rack, not a second full-screen bottom dashboard.
                var matrix=GUI.matrix;
                float span=RackWidth(slots);
                GUI.matrix=matrix*Matrix4x4.Translate(new Vector3(W-span,0,0));
                Band(y,TrayH,span);
                GUI.matrix=matrix;
                // Remaining time stays on the game canvas at bottom-left; only text + text shadow.
                string time=Clock(Math.Max(0,g.seconds-g.tick/Game.TicksPerSecond));
                T(18,y+19,176,31,"剩余时间",21,Night,0,true);
                T(16,y+17,176,31,"剩余时间",21,Cream,0,true);
                T(18,y+46,180,61,time,41,Night,0,true);
                T(16,y+44,180,61,time,41,Cream,0,true);
                if(Over(16,y+17,180,88))hint=TimeLine();
            }
            if(!g.defense)B(plant?120:W-123,y+10,3,(plant?PlantTray:TrayH)-20,plant?Honey:Chalk,2,.65f);
            Meter(g,plant);
            for(int i=0;i<slots;i++){
                int c=plant?g.SeedAt(i):g.ZombieSeedAt(i);
                Rect r=g.defense?Well(i):Packet(plant,i,slots);
                if(c<0){if(!g.defense)EmptySlot(r);continue;}
                var card=Game.Cards[c];
                bool hot=r.Contains(mouse),pick=selected==c&&canPlay;
                CardFace(r,c,pick,hot,g.cd[c],g.Money(plant)>=4*g.Cost(c),g);
                if(canPlay){

                    if(pick)B(r.x+4,plant?r.yMax-3:r.y,r.width-8,4,Gold,2);
                    Hotspot("card"+c,r.x,r.y,r.width,r.height,()=>Choose(c));
                }
                if(hot){
                    int lack=4*g.Cost(c)-g.Money(plant);
                    hint=card.name+"   ·   "+card.desc;
                    if(g.cd[c]>0)hint+="   冷却中";
                    if(lack>0)hint+="   还差 "+Game.Amount(lack)+(plant?" 阳光":" 墓能");
                }
            }
            ToolTray(plant,y,slots);
            if(plant&&g.defense)DrawAdventureTools(y,slots);
            if(g.defense&&canPlay){
                for(int i=0;i<2;i++){
                    Rect r=ToolSlot(i,y,slots);
                    HighlightText(new Rect(r.x,r.yMax+ShortcutGap,r.width,ShortcutH),i==0?"快捷键：X":"快捷键：G",ShortcutSize,ShortcutInk,FooterBlack,2);
                }
            }
        }
        void DrawBankTool(Rect slot,int index,bool hover=false,bool picked=false){
            if(!repaint)return;
            float rim=picked||hover?2:0;
            if(rim>0)B(slot.x,slot.y,slot.width,slot.height,picked?Gold:Brass,4);
            // The 71 x 35 source has thin side rails. Keep its corners and sprout at full width.
            Rect r=new Rect(slot.x+rim,slot.y+rim,slot.width-2*rim,slot.height-2*rim);
            const float lip=22;
            GUI.DrawTextureWithTexCoords(new Rect(r.x,r.y,lip,r.height),art.spadeTray,new Rect(0,0,12/71f,1));
            GUI.DrawTextureWithTexCoords(new Rect(r.x+lip,r.y,r.width-2*lip,r.height),art.spadeTray,new Rect(12/71f,0,47/71f,1));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax-lip,r.y,lip,r.height),art.spadeTray,new Rect(59/71f,0,12/71f,1));
            if(picked)return;
            Vector2 center=slot.center;
            float zoom=hover?1.025f:1;
            if(index==0){
                DrawToolIcon(Game.Shovel,center,.91f*zoom);
            }else if(index==1){
                float size=slot.width*zoom;
                Image(art.pieces["hud_mitt"],center.x-size*.5f,center.y-size*.5f,size,size);
            }else{
                DrawTrialIcon(index==2?MalletCursor:BarrowCursor,center,1);
            }
        }
        void DrawAdventureTools(float y,int slots){
            bool active=CanLiftTrialTool;
            trialKeysReady=active&&GUIUtility.keyboardControl==0&&GUIUtility.hotControl==0;
            if(!active){DrawInactiveTools(y,slots);return;}
            var owner=match;
            for(int i=2;i<4;i++){
                Rect slot=ToolSlot(i,y,slots);
                int tool=i==2?MalletCursor:BarrowCursor;
                bool hot=slot.Contains(mouse),picked=selected==tool;
                DrawBankTool(slot,i,hot,picked);
                Hotspot(i==2?"mallet":"barrow",slot.x,slot.y,slot.width,slot.height,()=>ToggleTrialTool(owner,tool));
                if(hot)hint=(picked?"放下":"拿起")+(i==2?"锤子   ·   暂不能敲击":"手推车   ·   暂不能装载");
            }
        }
        void DrawInactiveTools(float y,int slots){
            // Images only. No action, hit zone, label or shortcut.
            for(int i=2;i<4;i++)DrawBankTool(ToolSlot(i,y,slots),i);
        }
        // Keep existing selection callsites compatible; keyboard shortcuts remain active without visual badges.
        void SlotNumber(Rect r,int index,bool selectedSlot){}
        static Rect Track(bool defense){return new Rect(913,defense?755:643,330,19);}
        static float Phase(Game g){return Mathf.Clamp01(g.tick/(10f*g.seconds));}
        static float Front(Rect track,float phase){return Mathf.Lerp(track.xMax-10,track.x+10,phase);}
        static float FlagLift(Game g,int i,float extra){
            float since=g.tick+extra-(float)i*g.seconds*Game.TicksPerSecond/g.waves;
            return Mathf.SmoothStep(0,1,Mathf.Clamp01(since/4f));
        }
        void Progress(Game g){
            if(!g.defense)return;
            Rect r=Track(true);
            float front=Front(r,Phase(g));
            for(int i=1;i<=g.waves;i++){
                float x=Front(r,(float)i/g.waves);
                float lift=FlagLift(g,i,RenderTail(g));
                float dy=8+15*lift;
                B(x-2,r.y-dy+2,4,dy+2,Soil,1);B(x-1,r.y-dy+2,2,dy+2,Paper,1);
                Image(art.flag,x-1,r.y-dy,24,19,.83f+.17f*lift);
            }
            Image(art.empty,r.x,r.y,r.width,r.height);
            if(front<r.xMax-10){
                float length=r.xMax-front;
                GUI.DrawTextureWithTexCoords(new Rect(front,r.y,length,r.height),art.full,new Rect(1-length/r.width,0,length/r.width,1));
            }
            Image(art.head,front-17,r.center.y-17,34,34);
            if(Over(r.x-9,r.y-24,r.width+18,54))hint=TimeLine();
        }
        string TimeLine(){
            var g=match.g;
            string clock=Clock(Math.Max(0,g.seconds-g.tick/10));
            return g.defense?dayNames[match.record.Day]+"   ·   "+(g.incoming==0?"清场中":"剩余出兵时间 "+clock)+"   ·   场上 "+g.zombies.Count+"   待入场 "+g.incoming+"   击退 "+g.plantKills:
                 "庭院攻防   ·   剩余 "+clock+"   ·   "+(match.replay?"回放":match.Metered?"实时对战":match.speed+" 倍速");
        }
        void MenuButton(){
            var g=match.g;
            if(g.defense)B(0,FooterTop,W,H-FooterTop,FooterBlack);
            DrawMenuButton(g.SeedSlots);
            if(!g.defense||panel!=Sheet.None)return;
            int day=match.record.Day;
            string context=match.replay?"回放":"冒险模式";
            T(901,778,360,22,context+"：第"+(day+1)+"关    "+dayNames[day],ChapterSize,FooterInk,1,true);
            if(hint!=""||selected!=-3||match.HumanPlant&&g.tick<105)return;
            T(158,756,348,39,"场上敌人数量："+g.zombies.Count,FooterSize,FooterInk,0,true);
            T(510,756,360,39,"第 "+g.wave+" / "+g.waves+" 波    ×"+match.speed,FooterSize,FooterInk,2,true);
        }
        void DrawMenuButton(int slots){
            Rect r=MenuRect(slots);
            Image(art.button,r.x,r.y,r.width,r.height);
            if(AdventureHud)HighlightText(r,"主菜单",BankMenuSize,r.Contains(mouse)?Gold:StoneGreen,StoneShadow,1);
            else{
                T(r.x,r.y+1,r.width,r.height,"菜  单",24,Night,1,true);
                T(r.x,r.y-2,r.width,r.height,"菜  单",24,r.Contains(mouse)?Gold:Light,1,true);
            }
            Hotspot("menu",r.x,r.y,r.width,r.height,OpenMenu);
        }
    }
}
