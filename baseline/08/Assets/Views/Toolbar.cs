using System;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        // 对局卡槽布局。绘制、输入与尺寸验收共享坐标。
        const int CardEdge=0x90703e,StoneEdge=0x828995,Evening=0xe7ecf7,Granite=0x292d35,Ash=0x484e59,Chalk=0xc8d1d9;
        const int FeeSize=17,SunFeeSize=20;
        const float TrayH=128,PlantTray=110,RackW=678,SlotW=86,SlotH=110,Pitch=90;
        const float PacketStart=125,TrayEnd=13,MaxTrayWidth=964,PacketGap=4;
        const float ToolGap=6,ToolInset=8,ToolWidth=94,SmallToolWidth=78;
        const int CompactFeeSize=17,SmallFeeSize=14,FeeInk=0x100e0b,FeePaper=0xf3f5e9;
        // 2560×1600 adventure capture, in the 1280×800 board coordinate system.
        const float BattleTrayH=92,WellStart=85,WellPitch=54.5f,WellWidth=54,WellHeight=76;
        const float BattleToolW=76,BattleToolPitch=83;
        const int WellWood=0x82482a,WellShade=0x5c2b16,SunRim=0xa75325;
        const int ShortcutInk=0xe49726,FooterInk=0xc3a355,FooterBlack=0x000000;
        const int ShortcutSize=20,TotalSize=19,FooterSize=19,ChapterSize=16;
        const float FooterTop=741,ShortcutH=24,ShortcutGap=3;
        bool AdventureHud => match!=null&&match.g.defense;
        static Rect Well(int index) => new Rect(WellStart+index*WellPitch,8,WellWidth,WellHeight);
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
            float width=step-PacketGap,height=plant?Mathf.Min(PlantTray-14,width*1.65f):SlotH;
            float left=PacketStart+step*index;
            return new Rect(plant?left:W-left-width,RackTop(plant)+((plant?PlantTray:TrayH)-height)*.5f,width,height);
        }
        static bool Compact(Rect r){return r.width<SlotW;}
        static Rect PictureSlot(Rect r){
            if(r.width<=WellWidth)return new Rect(r.x+3,r.y+9,r.width-6,r.height-30);
            return Compact(r)?new Rect(r.x+4,r.y+10,r.width-8,r.height-41):new Rect(r.x+6,r.y+12,r.width-12,r.height-46);
        }
        static Rect PriceSlot(Rect r){
            if(r.width<=WellWidth)return new Rect(r.x+2,r.yMax-20,r.width-4,18);
            return Compact(r)?new Rect(r.x+2,r.yMax-28,r.width-4,25):new Rect(r.x+4,r.yMax-31,r.width-8,27);
        }
        static int PriceSize(Rect r){return r.width<=WellWidth?SmallFeeSize:Compact(r)?CompactFeeSize:SunFeeSize;}
        static bool CompactTools(int slots){return RackWidth(slots)+ToolInset+2*ToolWidth+ToolGap>W-197;}
        Rect ToolSlot(int index,float top,int slots=Game.DefaultSeedSlots){
            if(top==0&&AdventureHud)return new Rect(ClassicBankWidth+7+index*BattleToolPitch,3,BattleToolW,80);
            float w=top==0&&CompactTools(slots)?SmallToolWidth:ToolWidth;
            float x=RackWidth(slots)+ToolInset+(w+ToolGap)*index;
            return new Rect(top==0?x:W-x-w,top+(top==0?8:16)+(ToolWidth-w)*.5f,w,w-1);
        }
        Rect MenuRect(int slots){
            // The final mower reaches y=709 here. The hint strip starts at y=753.
            if(AdventureHud)return new Rect(10,712,136,41);
            return CompactTools(slots)?new Rect(W-134,32,120,60):new Rect(W-185,32,157,60);
        }
        static string Price(Game g,int card){return g.Cost(card)+(card<Game.Walker?" 阳光":" 墓能");}
        static string PrintedCost(Game g,int c){return c<Game.Walker?g.Cost(c).ToString():Price(g,c);}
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
        void AdventureTray(){
            Band(0,BattleTrayH,ClassicBankWidth);
            // Only the actual hand creates cards and hit zones. The rest is recessed wood.
            Rect first=Well(0);
            B(first.x-3,first.y-2,Game.MaxSeedSlots*WellPitch+5,first.height+4,WellShade,3);
            for(int i=0;i<Game.MaxSeedSlots;i++){
                Rect r=Well(i);
                B(r.x,r.y,r.width-1,r.height,WellWood,2);
            }
        }
        void Meter(Game g,bool sun){
            var r=TotalSlot(sun);float cx=r.center.x;
            int quarters=g.Money(sun);
            if(sun&&AdventureHud){
                B(cx-26,10,52,52,WellShade,26);
                B(cx-24,11,48,48,SunRim,24);
                B(cx-22,13,44,44,Deep,22);
                SunLight(cx,35,38,(float)Now,1);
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
                GUI.DrawTextureWithTexCoords(new Rect(5,62,72,28),art.sunTray,new Rect(.265f,0,.735f,1));
                T(line.x,line.y,line.width,line.height,Whole(quarters),TotalSize,FeeInk,1,true);
            }else{
                B(line.x,line.y+1,line.width,34,sun?Paper:Fog,5);
                T(line.x,line.y,line.width,line.height,Whole(quarters),29,sun?Ink:Night,1,true);
            }
            if(r.Contains(mouse))hint=(sun?"阳光 ":"墓能 ")+Game.Amount(quarters)+"   ·   "+(sun?
                (g.defense?"点击收集，每颗 25 点":g.revision<Game.NearestSun?"旧局每秒恢复 5 点，向日葵额外生产":"每 5 秒 +25，向日葵首产 "+Game.DuelFirstSun(g.seconds)/10+" 秒，之后每 10 秒 +25"):
                "每秒恢复 "+Game.GraveRate(g.seconds,g.waves,g.wave,g.revision)+" 点，上限 500");
        }
        void CardFace(Rect r,int c,bool pick,bool hot,int wait,bool afford,Game g){
            bool plant=c<Game.Walker;
            var picture=PictureSlot(r);var price=PriceSlot(r);
            int border=pick?Gold:hot?Cream:plant?CardEdge:CardGreen;
            B(r.x-2,r.y-2,r.width+4,r.height+4,Deep,6);
            B(r.x,r.y,r.width,r.height,border,5);
            // Both sides use the same existing seed-packet art as the reference catalogue.
            // Allegiance and resource remain visible on the appropriate bank and price label.
            Image(art.pieces["packet"],r.x+2,r.y+2,r.width-4,r.height-4);
            Image(art.shadow,picture.center.x-24,picture.yMax-10,48,9,.6f);
            Thumb(Game.Cards[c].id,picture.center.x,picture.center.y-1,picture.width-4,picture.height-3,hot||pick?(float)Now:-1);
            if(!afford)B(picture.x,picture.y,picture.width,picture.height,Night,3,.31f);
            if(wait>0){
                // Classic-style grey-to-bright recovery; keep the remaining time off the actor's face.
                float fraction=Mathf.Clamp01(wait/(float)Mathf.Max(1,g.Cooldown(c)));
                B(picture.x,picture.y,picture.width,picture.height*fraction,Night,3,.48f);
                string remaining=Mathf.CeilToInt(wait/(float)Game.TicksPerSecond)+"s";
                float badgeW=Mathf.Min(picture.width,Mathf.Max(25,Style(14,true,1).CalcSize(new GUIContent(remaining)).x+6));
                float badgeH=Mathf.Min(20,picture.height);
                var badge=new Rect(picture.xMax-badgeW,picture.yMax-badgeH,badgeW,badgeH);
                B(badge.x,badge.y,badge.width,badge.height,Night,4,.86f);
                T(badge.x,badge.y,badge.width,badge.height,remaining,14,Cream,1,true);
            }
            B(price.x,price.y,price.width,price.height,pick?Gold:plant?FeePaper:PacketPaper,3);
            PriceLabel(r,plant,PrintedCost(g,c),!afford?Red:plant?FeeInk:Night);
        }
        void PriceLabel(Rect r,bool plant,string value,int ink){
            var price=PriceSlot(r);
            int size=plant?PriceSize(r):FeeSize;
            float available=price.width;
            var content=new GUIContent(value);
            while(size>10&&Style(size,true,1).CalcSize(content).x>available)size--;
            T(price.x,price.y-1,available,price.height+1,value,size,ink,1,true);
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
                    string state="冷却 "+(g.Cooldown(c)*.1f).ToString("0.#")+" 秒";
                    if(g.cd[c]>0)state+="，剩 "+(g.cd[c]*.1f).ToString("0.0")+" 秒";
                    else if(lack>0)state+="，还差 "+Game.Amount(lack)+(plant?" 阳光":" 墓能");
                    hint=card.name+"   ·   "+card.desc+"   "+state;
                }
            }
            ToolTray(plant,y,slots);
            if(g.defense&&canPlay){
                for(int i=0;i<2;i++){
                    Rect r=ToolSlot(i,y,slots);
                    HighlightText(new Rect(r.x,r.yMax+ShortcutGap,r.width,ShortcutH),i==0?"X":"G",ShortcutSize,ShortcutInk,FooterBlack,2);
                }
            }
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
            T(158,756,348,39,"场上敌人数量："+g.zombies.Count+"     击退 "+g.plantKills,FooterSize,FooterInk,0,true);
            T(510,756,360,39,"第 "+g.wave+" / "+g.waves+" 波    ×"+match.speed,FooterSize,FooterInk,2,true);
        }
        void DrawMenuButton(int slots){
            Rect r=MenuRect(slots);
            Image(art.button,r.x,r.y,r.width,r.height);
            if(AdventureHud)HighlightText(r,"主菜单",MenuLabelSize,r.Contains(mouse)?Gold:StoneGreen,StoneShadow,1);
            else{
                T(r.x,r.y+1,r.width,r.height,"菜  单",24,Night,1,true);
                T(r.x,r.y-2,r.width,r.height,"菜  单",24,r.Contains(mouse)?Gold:Light,1,true);
            }
            Hotspot("menu",r.x,r.y,r.width,r.height,OpenMenu);
        }
    }
}
