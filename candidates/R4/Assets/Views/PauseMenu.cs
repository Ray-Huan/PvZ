using System;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        const int StoneGreen=0x00e037,StoneShadow=0x17212c,StoneType=0xbecbee,StoneHandle=0x8796bd;
        const int MenuLabelSize=22,MenuSideSize=19,MenuReturnSize=37;
        const float StoneX=376,StoneY=72,StoneW=528,StoneH=622;
        const float RowX=510,RowW=260,RowH=53,SideX=216,SideW=151,SideH=54;
        static readonly int[] SpeedSteps={1,2,3};
        static readonly Rect SpeedZone=new Rect(570,317,210,53);
        static readonly Rect BaseButton=new Rect(415,561,450,120);
        const float RailStart=584,RailEnd=766;
        Battle drawnMatch;
        Sheet drawnPanel;
        bool speedHeld;
        bool UsesPointerEvents => match!=null&&match.Live&&(panel==Sheet.None||panel==Sheet.GameMenu);
        void CancelPointer(){speedHeld=false;CancelSelection();}

        void PrimaryDown(Vector2 point){
            if(!UsesPointerEvents){Tap(point);return;}
            // Pause before this frame can advance a tick. OnGUI ignores the previous page's event.
            if(panel==Sheet.None&&drawnMatch==match&&drawnPanel==panel&&MenuRect(match.g.SeedSlots).Contains(point))
                Tap(point);
        }

        // Use the event's own position, even when down, drag and release happen in one rendered frame.
        void ReadBattlePointer(Event e){
            if(Input.GetMouseButtonDown(1)||!e.isMouse||e.button!=0||drawnMatch!=match||drawnPanel!=panel)return;
            if(e.type!=EventType.MouseDown&&e.type!=EventType.MouseDrag&&e.type!=EventType.MouseUp)return;
            Vector2 point=new Vector2((e.mousePosition.x-ox)/ratio,(e.mousePosition.y-oy)/ratio);
            // Cancel and resume share the stone base. A double-click on cancel must not resume play.
            if(e.type!=EventType.MouseDown||e.clickCount<=1||panel!=Sheet.GameMenu||!BaseButton.Contains(point))
                BattlePointer(e.type,point);
            e.Use();
        }
        void BattlePointer(EventType phase,Vector2 point){
            mouse=point;
            if(phase==EventType.MouseDown){
                int previous=selected;
                Tap(point);
                if(panel==Sheet.None&&selected>=0&&selected!=previous)dragging=true;
                return;
            }
            if(speedHeld){
                if(Options&&panel==Sheet.GameMenu)SetSpeedAt(point.x);
                if(phase==EventType.MouseUp)speedHeld=false;
            }else if(phase==EventType.MouseUp&&dragging){
                dragging=false;
                if(panel==Sheet.None)Place(point);
            }
        }
        void ToggleHealth(bool plants){
            if(plants)book.pHp=!book.pHp;else book.zHp=!book.zHp;
            book.displaySet=true;Save();
        }
        static float SpeedX(int i){return Mathf.Lerp(RailStart,RailEnd,i/(float)(SpeedSteps.Length-1));}
        void SetSpeedAt(float x){
            float fraction=Mathf.InverseLerp(RailStart,RailEnd,x);
            int i=Mathf.FloorToInt(fraction*(SpeedSteps.Length-1)+.5f);
            match.speed=SpeedSteps[i];
        }
        void SpeedSlider(){
            var r=SpeedZone;
            bool active=speedHeld||r.Contains(mouse);
            float y=r.center.y,knob=SpeedX(Array.IndexOf(SpeedSteps,match.speed));
            HighlightText(new Rect(437,r.y,130,r.height),"速度x"+match.speed+".00",MenuLabelSize,active?Gold:StoneType,StoneShadow,1);
            B(RailStart-3,y-3,RailEnd-RailStart+6,8,StoneShadow,4);
            B(RailStart,y+4,RailEnd-RailStart,2,StoneHandle,1,.56f);
            B(RailStart,y-1,knob-RailStart,3,active?Gold:StoneHandle,2);
            for(int i=0;i<SpeedSteps.Length;i++){
                float x=SpeedX(i);
                B(x-2,y-4,4,10,StoneHandle,2);
            }
            B(knob-12,y-15,26,36,StoneShadow,11,.95f);
            B(knob-11,y-17,22,34,active?Gold:StoneHandle,10);
            B(knob-8,y-14,16,28,Granite,8);
            B(knob-6,y-12,12,22,active?Honey:StoneEdge,6);
            B(knob-4,y-10,4,13,Cream,3,.8f);
            Hotspot("speed",r.x,r.y,r.width,r.height,()=>{speedHeld=true;SetSpeedAt(mouse.x);});
        }
        void StoneButton(string key,Rect r,string text,Action action,int size=MenuLabelSize,int color=StoneGreen){
            bool hot=r.Contains(mouse);
            Image(art.button,r.x,r.y,r.width,r.height);
            HighlightText(new Rect(r.x,r.y-2,r.width,r.height),text,size,hot?Gold:color,StoneShadow,1);
            Hotspot(key,r.x,r.y,r.width,r.height,action);
        }
        void BaseAction(string key,string text,Action action){
            var r=BaseButton;
            bool hot=r.Contains(mouse);
            GUI.DrawTextureWithTexCoords(r,art.pieces["OptionsBackButton32"],new Rect(0,hot?0:.5f,1,.5f));
            HighlightText(new Rect(r.x,r.y-4,r.width,r.height),text,MenuReturnSize,hot?Gold:StoneGreen,StoneShadow,2);
            Hotspot(key,r.x+10,r.y+10,r.width-20,r.height-20,action);
        }
        static Rect MenuRow(int index){return new Rect(RowX,372+index*RowH,RowW,RowH);}
        static Rect SideRow(int index){return new Rect(SideX,348+index*62,SideW,SideH);}
        void BattleMenu(){
            Image(art.pieces["OptionsMenuback32"],StoneX,StoneY,StoneW,StoneH);
            var g=match.g;
            string policy=g.revision<Game.NearestSun?"旧规则 v"+g.revision:g.revision==Game.NearestSun?"植物工具 A":"植物工具 B";
            string scene=match.replay?"战报回放":g.defense?dayNames[match.record.Day]+" · "+skills[g.level]:"庭院攻防";
            T(440,208,400,37,scene+"    "+policy,20,Gold,1,true);
            string remaining=g.defense&&g.incoming==0?"清场中":(g.defense?"出兵剩余 ":"对局剩余 ")+Clock(Math.Max(0,g.seconds-g.tick/Game.TicksPerSecond));
            T(435,246,410,34,remaining+(g.defense?"     第 "+g.wave+" / "+g.waves+" 波":""),18,StoneType,1,true);
            string counts=g.defense?"在场 "+g.zombies.Count+"    待入场 "+g.incoming+"    击退 "+g.plantKills:
                "植物 "+g.plants.Count+"    僵尸 "+g.zombies.Count+"    击退 "+g.plantKills;
            T(430,281,420,34,counts,17,Paper,1,true);
            if(Options)SpeedSlider();
            else T(450,319,380,48,"模型实时运行，不可暂停或调速",18,Gold,1,true);

            StoneButton("atlas",MenuRow(0),"查看图鉴",()=>panel=Sheet.Atlas);
            if(Options)StoneButton("restart",MenuRow(1),match.replay?"从头回放":"重新开始",()=>panel=Sheet.Restart);
            else T(RowX,MenuRow(1).y,RowW,RowH,"仍可能产生调用费用",17,Paper,1,true);
            StoneButton("leave",MenuRow(2),match.replay?"结束回放":"主菜单",()=>panel=Sheet.Leave);
            StoneButton("settings",SideRow(0),"设置",()=>panel=Sheet.Settings,MenuSideSize);
            StoneButton("menuSound",SideRow(1),book.sound?"关闭音效":"开启音效",ToggleAudio,MenuSideSize);
            StoneButton("details",SideRow(2),"对局记录",()=>panel=Sheet.Details,MenuSideSize);
            StoneButton("menuZhp",SideRow(3),book.zHp?"隐藏僵尸血量":"僵尸显血",()=>ToggleHealth(false),MenuSideSize);
            StoneButton("menuPhp",SideRow(4),book.pHp?"隐藏植物血量":"植物显血",()=>ToggleHealth(true),MenuSideSize);
            BaseAction("dismissMenu",match.replay?"继续回放":"返回游戏",ResumeGame);
        }
        void ConfirmBattleExit(){
            bool restart=panel==Sheet.Restart;
            Image(art.pieces["OptionsMenuback32"],StoneX,StoneY,StoneW,StoneH);
            string title=restart?(match.replay?"从头回放？":"重新开始本局？"):(match.replay?"结束回放？":"返回主菜单？");
            T(440,226,400,46,title,26,Gold,1,true);
            string warning=match.replay?"原战报不会改变。":match.Metered?"结束后，已发出的请求仍可能计费。":
                restart?"当前进度会丢失，将沿用本局配置。":"结束本局会丢失当前进度。";
            T(444,285,392,42,warning,19,Paper,1,true);
            if(!match.replay)T(452,328,376,40,match.Metered?"结束后不会自动重开。":"主动结束不写战报，也不更新学习记录。",17,StoneType);
            // Reserve the first row for confirmation. Neither entry button overlaps it.
            if(restart)StoneButton("confirmRestart",MenuRow(0),"确定",RestartRound,21,Gold);
            else{
                StoneButton("giveUp",MenuRow(0),match.replay?"确定结束回放":"确定结束本局",()=>ExitToGarden(true),21,Gold);
                if(Options&&!match.replay)StoneButton("saveExit",MenuRow(1),"保存并返回",()=>ExitToGarden(false),21);
            }
            BaseAction("dismiss","取消",GoBack);
        }
        void ExitToGarden(bool abandon){
            if(panel!=Sheet.Leave||match==null)return;
            if(!abandon&&!match.replay&&!Save())return;
            inSetup=false;
            Return(abandon);
        }
        static Seat FreshSeat(Seat old){
            return new Seat{id=old.id,name=old.name,level=old.level};
        }
        void RestartRound(){
            if(panel!=Sheet.Restart||!Options)return;
            var old=match;var r=old.record;
            if(old.replay){Enter(new Battle(store,link,r,true));return;}
            // Preserve the original setup even if the lobby now points at another chapter or pilot.
            var next=new RoundLog{
                id=Guid.NewGuid().ToString("N"),when=DateTime.Now.ToString("MM/dd  HH:mm"),
                version=r.version,seed=r.seed,seconds=r.seconds,waves=r.waves,level=r.level,defense=r.defense,
                deckFormat=r.deckFormat,pkRules=r.pkRules,chapter=r.chapter,seedSlots=r.seedSlots,seeds=r.seeds==null?null:(int[])r.seeds.Clone(),
                zombieSeedSlots=r.zombieSeedSlots,zombieSeeds=r.zombieSeeds==null?null:(int[])r.zombieSeeds.Clone(),
                plant=FreshSeat(r.plant),zombie=FreshSeat(r.zombie)
            };
            var replacement=new Battle(store,link,next);
            if(replacement.failedSave){
                book.save=r;book.hasSave=true;
                Tell("保存失败，已保留原局");return;
            }
            old.Leave(false);
            Enter(replacement);
        }
    }
}
