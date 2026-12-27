#if GARDEN_TEST
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        void CheckScreen(){
            foreach(var z in zones){
                var r=z.rect;
                if(r.x<0||r.y<0||r.xMax>W||r.yMax>H||r.width<32||r.height<32)
                    throw new Exception("unusable zone "+z.key+" "+r);
                if(!z.Contains(ProbePoint(r.center))||zones.Any(b=>b.key!=z.key&&b.Contains(r.center)))
                    throw new Exception("overlap "+z.key);
            }
            AssertStep(true,"unique hit targets="+zones.Count);
        }
        IEnumerator CoastProbe(string task){
            string stem="coast-"+Screen.width+"x"+Screen.height;
            if(task=="loadout"){
                string id=book.save.id;
                int t=book.save.tick;
                foreach(var frame in ProbeNavigate("resume"))yield return frame;
                AssertStep(match.paused&&match.g.tick==t&&match.record.id==id&&match.g.Hand().SequenceEqual(new[]{2,1,0,4}),"ordered hand survives restart");
                AssertStep(match.record.Day==3&&match.g.level==1&&match.g.revision==5,"chapter and scheme locked on restart");
                AssertStep(panel==Sheet.GameMenu,"reload opens pause menu");
                Click("leave");yield return render;Click("giveUp");yield return render;
                AssertStep(!book.hasSave,"abandon isolated checkpoint");
                yield break;
            }
            Capture(stem+"-home");CheckScreen();
            Click("settings");yield return render;AssertStep(panel==Sheet.Settings,"options sack");Click("dismiss");yield return render;
            Click("rules");yield return render;AssertStep(panel==Sheet.Rules,"help sack");Click("dismiss");yield return render;
            foreach(var frame in ProbeNavigate("defense"))yield return frame;
            AssertStep(Defense&&inSetup&&deck.SequenceEqual(new[]{1,0,4,2}),"open card selection with four seeds");
            CheckScreen();foreach(var frame in ProbeNavigate("day3"))yield return frame;
            AssertStep(forecastDay==3&&forecast.Sum()==41&&forecast[Game.Drum]==1&&forecast[Game.Walker]>0,"fourth custom schedule");
            Capture(stem+"-seeds");
            // Changing difficulty on the same chapter must refresh both the forecast and the actual scheduler.
            bool aiPilot=task=="crew";
            if(aiPilot){Click("pilot+");yield return render;}
            Click("difficulty-");yield return render;
            CheckScreen();Capture(stem+"-difficulty");
            var hard=new Game(daySeeds[3],days[3],flags[3],true,2,sunPlan);
            AssertStep(forecast.SequenceEqual(hard.Forecast())&&forecastLevel==2,"same chapter updated preview");
            Click("start");yield return render;
            AssertStep(match.g.defense&&match.g.level==2&&match.record.level==2&&match.record.Day==3&&
                match.HumanPlant!=aiPilot&&match.g.Forecast().SequenceEqual(forecast)&&
                (!aiPilot||match.record.plant.level==book.roster[0].level),"human or AI vs game, independent pilot and chapter difficulty");
            Click("menu");yield return render;Click("restart");yield return render;Click("confirmRestart");yield return render;
            AssertStep(match.record.Day==3&&match.g.level==2&&match.g.Forecast().SequenceEqual(forecast),"defense restart retains chosen level");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            Click("defense");yield return render;Click("classicOptions");yield return render;
            if(aiPilot){Click("pilot-");yield return render;}
            Click("difficulty+");yield return render;
            AssertStep(AdventureLevel==ranks[3]&&forecast.Sum()==41&&plantChoice==-1,"restore default chapter and player");
            if(task=="crew"){
                foreach(var frame in ProbeNavigate("pilot"))yield return frame;foreach(var frame in ProbeNavigate("pilot"))yield return frame;
                foreach(var frame in ProbeNavigate("start"))yield return frame;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                var g=match.g;
                var published=new PublicBoard(g,true);
                AssertStep(!match.HumanPlant&&!match.Metered&&published.hand.SequenceEqual(new[]{1,0,4,2}),"defense agent sees actual hand");
                while(match.Live){
                    match.Step();CaptureEffects(g);
                    if(g.tick==838||g.tick==1267){
                        int at=g.tick;yield return render;
                        Capture(stem+"-crew-"+at);
                    }
                }
                var result=match.record;Receipt();
                AssertStep(result.moves.Where(m=>m.card>=0).All(m=>g.Packed(m.card))&&result.plant.played>0,"bot deployment is hand-constrained");
                AssertStep(JsonUtility.ToJson(result.Audit(true))==JsonUtility.ToJson(g),"chosen deck full replay and state");
                var test=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(result));
                test.seeds=new int[]{1,1};
                bool reject=false;try{test.Audit(true);}catch(ArgumentException){reject=true;}
                AssertStep(reject,"reject duplicate in corrupted deck");
                test.seeds=new int[]{3,5};reject=false;
                try{test.Audit(true);}catch(InvalidDataException){reject=true;}
                AssertStep(reject,"reject moves from outside restored deck");
                yield break;
            }
            foreach(var frame in ProbeNavigate("pack0"))yield return frame;
            AssertStep(!deck.Contains(1)&&deck.Count==3,"remove selected seed");
            foreach(var frame in ProbeNavigate("pick1"))yield return frame;
            AssertStep(deck[3]==1&&deck.Distinct().Count()==4,"reinsert at end");
            foreach(var frame in ProbeNavigate("empty"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(match==null&&deck.Count==0&&!link.Ready,"empty rejected before match or model");
            foreach(var frame in ProbeNavigate("all"))yield return frame;AssertStep(deck.Count==6,"classic full deck");
            foreach(var frame in ProbeNavigate("preset"))yield return frame;AssertStep(deck.SequenceEqual(new[]{1,0,4,2}),"reference four-card order");
            foreach(var frame in ProbeNavigate("empty"))yield return frame;
            foreach(int c in new[]{2,1,0,4}){foreach(var frame in ProbeNavigate("pick"+c))yield return frame;}
            foreach(var frame in ProbeNavigate("duel"))yield return frame;CheckScreen();
            Capture(stem+"-duel");
            Click("back");yield return render;
            foreach(var frame in ProbeNavigate("defense"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{2,1,0,4})&&forecastDay==3,"selection persists through navigation");
            foreach(var frame in ProbeNavigate("sunPlan"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            Game s=match.g;
            AssertStep(s.Hand().SequenceEqual(new[]{2,1,0,4})&&match.record.Day==3&&s.revision==5&&match.HumanPlant,"selected deck and trial B");
            foreach(int n in new[]{0,1}){
                var tool=ToolSlot(n,0);
                var m=Matrix4x4.TRS(new Vector3(ox,oy,0),Quaternion.identity,new Vector3(ratio,ratio,1));
                var mid=(m*BoardTurn(n==0?-40:13,tool.center)).MultiplyPoint3x4(tool.center);
                AssertStep(Vector3.Distance(mid,m.MultiplyPoint3x4(tool.center))<.01f,"tool pivot inside tray "+n);
            }
            AssertStep(zones.Count(z=>z.key.StartsWith("card"))==4&&zones.All(z=>z.key!="card3"&&z.key!="card5"),"hidden slots not clickable");
            var probe=new Move(3,1,4);
            AssertStep(s.Invalid(true,probe)=="未携带这张种子","authority refuses absent seed before cost");
            PickSlot(4);AssertStep(selected==-3,"unused shortcut inert");
            PickSlot(0);AssertStep(selected==2,"number key maps by position");
            Cell(0,1);while(s.tick<2)yield return render;
            Click("card1");Cell(2,2);while(s.tick<5)yield return render;
            AssertStep(s.plants.Count==2&&s.plantEnergy==0&&s.plants[0].card==2&&s.plants[1].card==1,"spend 50 and 100 on chosen plants");
            Capture(stem+"-field");
            Click("menu");yield return render;ClickSpeed(3);yield return render;Click("dismissMenu");yield return render;
            while(s.tick<179)yield return render;
            Capture(stem+"-sun");
            AssertStep(s.zombies.Count>0&&s.suns.Count>0,"road and sky");
            Click("sun"+s.suns[0].id);while(s.plantEnergy==0&&s.tick<213)yield return render;
            AssertStep(s.plantEnergy==25&&s.plantPart==0,"actual pickup");
            Click("menu");yield return render;AssertStep(panel==Sheet.GameMenu&&!RunClock,"checkpoint frozen in menu");
            AssertStep(match.paused&&book.hasSave&&!match.failedSave&&JsonUtility.ToJson(match.record.Audit(false))==JsonUtility.ToJson(s),"full checkpoint replay");
            Receipt();
        }
    }
}
#endif
