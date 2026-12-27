#if GARDEN_TEST
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        Vector2 RailPoint(float x){return ProbePoint(new Vector2(x,SpeedZone.center.y));}
        void ClickSpeed(int value){
            int index=Array.IndexOf(SpeedSteps,value);
            if(index<0||!zones.Any(z=>z.key=="speed"))throw new Exception("missing speed "+value);
            var point=RailPoint(SpeedX(index));
            BattlePointer(EventType.MouseDown,point);
            BattlePointer(EventType.MouseUp,point);
            AssertStep(match.paused&&match.speed==value&&!speedHeld,"click slider x"+value);
        }
        void StillFrozen(Battle original,string state,float fraction,Sheet page,string label){
            AssertStep(match==original&&match.Live&&match.paused&&!RunClock&&panel==page&&
                match.player.Count==0&&sim==fraction&&JsonUtility.ToJson(match.g)==state&&
                book.hasSave&&book.save.id==match.record.id&&book.save.tick==match.g.tick,label);
        }
        IEnumerator PauseProbe(){
            string prefix="menu-"+Screen.width+"x"+Screen.height+"-";
            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            var original=match;var g=original.g;int serial=book.serial;
            Click("card0");CancelPointer();yield return render;
            AssertStep(selected==-3&&!dragging&&g.plants.Count==0&&g.plantEnergy==150,"cancel before planting");
            Vector2 nut=ProbePoint(zones.Single(z=>z.key=="card2").rect.center);
            Vector2 ground=ProbePoint(new Vector2(X(2.5f),Feet(2)-38));
            BattlePointer(EventType.MouseDown,nut);BattlePointer(EventType.MouseDrag,ground);
            BattlePointer(EventType.MouseUp,ground);
            while(g.tick<4)yield return render;
            AssertStep(g.plants.Count==1&&g.plants[0].card==Game.Bark&&g.plants[0].row==2&&g.plants[0].col==2&&g.plantEnergy==100,"dragging nut from seed to field");
            Click("card1");AssertStep(selected==1,"selected before Escape");
            string frozen=JsonUtility.ToJson(g);float fraction=sim;
            BattleKey(KeyCode.Escape);
            AssertStep(selected==-3&&match.paused&&!RunClock&&panel==Sheet.GameMenu,"Escape immediately opens and cancels");
            for(int i=0;i<9;i++)yield return render;
            CheckScreen();StillFrozen(original,frozen,fraction,Sheet.GameMenu,"Escape freezes simulation and interpolation");
            Capture(prefix+"pause");
            AssertStep(SpeedSteps.SequenceEqual(new[]{1,2,3}),"only 1x, 2x, 3x are available");
            foreach(int speed in new[]{1,2,3})ClickSpeed(speed);
            BattlePointer(EventType.MouseDown,RailPoint(RailStart));
            BattlePointer(EventType.MouseDrag,RailPoint(SpeedX(1)));
            AssertStep(speedHeld&&match.speed==2,"drag over x2");
            BattlePointer(EventType.MouseDrag,RailPoint(RailEnd+180));
            AssertStep(speedHeld&&match.speed==3,"drag right clamps x3");
            yield return render;Capture(prefix+"drag");
            BattlePointer(EventType.MouseDrag,RailPoint(RailStart-220));
            AssertStep(speedHeld&&match.speed==1,"drag left clamps x1");
            BattlePointer(EventType.MouseUp,ProbePoint(BaseButton.center));
            AssertStep(!speedHeld&&panel==Sheet.GameMenu,"release over a different button does not click it");
            BattlePointer(EventType.MouseDown,RailPoint(SpeedX(1)));OnApplicationFocus(false);
            BattlePointer(EventType.MouseDrag,RailPoint(RailEnd));
            AssertStep(!speedHeld&&match.speed==2,"focus loss ends pointer capture");
            ClickSpeed(1);
            foreach(string id in new[]{"menuSound","menuPhp","menuZhp"}){
                bool value=id=="menuSound"?book.sound:id=="menuPhp"?book.pHp:book.zHp;
                Click(id);yield return render;
                AssertStep((id=="menuSound"?book.sound:id=="menuPhp"?book.pHp:book.zHp)!=value,"menu control "+id);
                Click(id);yield return render;
            }
            StillFrozen(original,frozen,fraction,Sheet.GameMenu,"slider and side buttons do not advance play");
            foreach(string item in new[]{"atlas","settings","details","restart","leave"}){
                Sheet target=item=="atlas"?Sheet.Atlas:item=="settings"?Sheet.Settings:item=="details"?Sheet.Details:item=="restart"?Sheet.Restart:Sheet.Leave;
                Rect entry=zones.Single(z=>z.key==item).rect;
                Click(item);yield return render;
                if(item=="atlas"){Click("zombies");yield return render;Click("unit6");yield return render;}
                if(item=="restart"||item=="leave"){
                    AssertStep(zones.All(z=>!entry.Overlaps(z.rect)),item+" no confirmation under original hit area");
                    PrimaryDown(ProbePoint(entry.center));yield return render;
                    StillFrozen(original,frozen,fraction,target,item+" repeated entry click cannot execute");
                }
                for(int i=0;i<5;i++)yield return render;
                CheckScreen();StillFrozen(original,frozen,fraction,target,item+" remains frozen");
                Capture(prefix+item);
                Click("dismiss");yield return render;
                if(item=="atlas"){
                    StillFrozen(original,frozen,fraction,Sheet.Atlas,"atlas index frozen");
                    Click("dismiss");yield return render;
                }
                StillFrozen(original,frozen,fraction,Sheet.GameMenu,item+" button returns to same frozen round");
                if(item=="restart"||item=="leave"){
                    var point=BaseButton.center*ratio+new Vector2(ox,oy);
                    var second=new Event{type=EventType.MouseDown,button=0,clickCount=2,mousePosition=point};
                    ReadBattlePointer(second);yield return render;
                    StillFrozen(original,frozen,fraction,Sheet.GameMenu,item+" double cancel does not resume");
                }
                Click(item);yield return render;BattleKey(KeyCode.Escape);yield return render;
                StillFrozen(original,frozen,fraction,Sheet.GameMenu,item+" Escape returns to same frozen round");
            }
            Click("settings");yield return render;Click("details");yield return render;Click("dismiss");yield return render;
            StillFrozen(original,frozen,fraction,Sheet.GameMenu,"nested details return frozen");
            int before=g.tick;
            Click("dismissMenu");yield return render;
            AssertStep(panel==Sheet.None&&!match.paused&&RunClock&&g.tick-before<3,"resume without catchup");
            while(g.tick<before+4)yield return render;
            int atPress=g.tick;
            PrimaryDown(ProbePoint(zones.Single(z=>z.key=="menu").rect.center));
            AssertStep(!RunClock&&match.paused&&panel==Sheet.GameMenu,"top-right pauses before next step");
            yield return render;
            AssertStep(g.tick==atPress&&g.tick>before&&panel==Sheet.GameMenu&&!RunClock&&match.paused,"top-right pauses after progress");
            foreach(int multiplier in new[]{1,2,3}){
                ClickSpeed(multiplier);
                double position=g.tick+sim*10;double start=Now;
                Click("dismissMenu");
                while(Now-start<.52)yield return render;
                double expected=(Now-start)*Game.TicksPerSecond*multiplier;
                double advanced=g.tick+sim*10-position;
                BattleKey(KeyCode.Space);yield return render;
                AssertStep(panel==Sheet.GameMenu&&match.paused&&advanced>0&&Math.Abs(advanced-expected)<2.5,
                    "clock x"+multiplier+" advanced="+advanced.ToString("0.00")+" expected="+expected.ToString("0.00"));
            }
            int savedTick=g.tick;string savedId=match.record.id;
            Click("leave");yield return render;Click("saveExit");yield return render;
            AssertStep(!inSetup&&match==null&&book.hasSave&&book.save.id==savedId&&book.save.tick==savedTick,"confirm save and return home");
            foreach(var frame in ProbeNavigate("resume"))yield return frame;
            AssertStep(match.paused&&panel==Sheet.GameMenu&&match.g.tick==savedTick&&JsonUtility.ToJson(match.g)==JsonUtility.ToJson(g),"restored game opens menu and retains all units");
            BattleKey(KeyCode.Space);yield return render;
            AssertStep(RunClock&&panel==Sheet.None,"space resumes");
            Click("menu");yield return render;Click("restart");yield return render;Click("confirmRestart");yield return render;
            AssertStep(RunClock&&panel==Sheet.None&&match.record.id!=savedId&&match.record.seed==g.seed&&
                match.g.tick<4&&match.g.plants.Count==0&&match.g.Hand().SequenceEqual(g.Hand())&&match.g.SeedSlots==g.SeedSlots&&
                book.serial==serial&&match.HumanPlant,"confirm isolated restart with original setup and fresh round");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave&&!inSetup&&book.serial==serial,"confirmed exit forgets only disposable checkpoint");

            foreach(var frame in ProbeNavigate("duel"))yield return frame;Click("left-");Click("left-");yield return render;foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(!match.g.defense&&match.HumanPlant&&!match.HumanZombie&&!match.Metered,"human vs agent PK");
            while(match.g.tick<12)yield return render;
            original=match;fraction=sim;frozen=JsonUtility.ToJson(match.g);
            Click("menu");yield return render;
            StillFrozen(original,frozen,fraction,Sheet.GameMenu,"local PK frozen");
            Capture(prefix+"pk-menu");Click("details");yield return render;
            StillFrozen(original,frozen,fraction,Sheet.Details,"real PK record stays frozen");
            Capture(prefix+"pk-details");
            string pk=JsonUtility.ToJson(match.record);
            Click("dismiss");yield return render;Click("leave");yield return render;Click("dismiss");yield return render;
            AssertStep(match.paused&&panel==Sheet.GameMenu&&JsonUtility.ToJson(match.record)==pk,"PK cancellation preserves both seats and recorded actions");
            Click("restart");yield return render;Click("confirmRestart");yield return render;
            AssertStep(RunClock&&match.HumanPlant&&match.record.zombie.id==original.record.zombie.id&&!match.g.defense&&match.g.SeedSlots==6,"PK restart preserves seats");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave&&book.serial==serial&&!link.Ready,"no model connected or training on discarded rounds");
        }
    }
}
#endif
