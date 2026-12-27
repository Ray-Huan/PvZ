#if GARDEN_TEST
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        void CheckLegacySaves(){
            string path=Path.GetFullPath(Path.Combine(folder,@"..\..\..\Checks\Player\legacy"));
            var old=Scrapbook.Start();
            foreach(string name in new[]{"duel","finish","settle"}){
                var log=JsonUtility.FromJson<RoundLog>(File.ReadAllText(Path.Combine(path,name+"-match.json")));
                var board=log.Audit(true);
                AssertStep(log.version==3&&board.winner==log.winner&&board.tick==log.tick,"legacy "+name+" "+log.id+" tick "+board.tick+" winner "+board.winner);
                if(name=="settle"){
                    string state=File.ReadAllText(Path.Combine(path,"settle-terminal.json"));
                    AssertStep(JsonUtility.ToJson(board)==state&&board.plantMoveQ==55&&board.plantRefundQ==55&&board.plantSpent==90,
                        "v3 full model terminal and fractional tools identical / no request");
                }
                old.recent.Add(log);
            }
            old.hasSave=true;
            old.save=JsonUtility.FromJson<RoundLog>(File.ReadAllText(Path.Combine(path,"smoke-match.json")));
            old.lessons.Add(new Lesson{owner=Scrapbook.Key(old.roster[1].id,true,true),games=7,advice="fixture"});
            string dest=Directory.CreateDirectory(Path.Combine(folder,"Legacy-"+Guid.NewGuid().ToString("N"))).FullName;
            string before=JsonUtility.ToJson(old);
            var legacy=Path.Combine(dest,"garden.json");
            File.WriteAllText(legacy,before);File.WriteAllText(legacy+".prior",before);
            using(var files=new Archive(dest)){
                bool refused=false;
                try{using(var second=new Archive(dest)){}}
                catch(IOException){refused=true;}
                AssertStep(refused&&files.book.lessons[0].games==7,"archive keeps one writer and former lessons");
                var live=new Battle(files,link,files.book.save,false,true);
                var g=live.g;
                AssertStep(live.paused&&g.tick==202&&g.plants.Count==2&&g.Money(true)==100,"old checkpoint "+old.save.id);
                live.paused=false;
                var flower=g.plants.Single(p=>p.card==Game.Bloom);
                live.player.Enqueue(new Move(Game.Glove,2,1){unit=flower.id});live.Step();
                AssertStep(g.plantMoveQ==50&&g.Money(true)==50&&flower.row==2,"v3 glove still costs 12.5");
                live.player.Enqueue(new Move(Game.Shovel,2,1){unit=flower.id});live.Step();
                AssertStep(g.plantRefundQ==50&&g.Money(true)==100&&g.plants.Count==1,"v3 shovel still returns 12.5");
                live.Leave(false);
            }
            using(var files=new Archive(dest)){
                var checkpoint=files.book.save;
                AssertStep(checkpoint.version==3&&checkpoint.tick==204&&checkpoint.Audit(false).Money(true)==100&&
                    files.book.recent.Count==3&&File.ReadAllText(legacy)==before&&File.ReadAllText(legacy+".prior")==before,"new preview save survives reopening / both originals identical");
            }
            AssertStep(!link.Ready,"no real or simulated model needed for migration");
        }
        IEnumerator SunProbe(){
            CheckLegacySaves();
            Click("rules");yield return render;Capture("rules");Click("dismiss");yield return render;
            foreach(var frame in ProbeNavigate("duel"))yield return frame;Click("left-");Click("left-");yield return render;
            for(int k=0;k<=1;k++){
                if(k>0){foreach(var frame in ProbeNavigate("duel"))yield return frame;foreach(var frame in ProbeNavigate("sunPlan"))yield return frame;}
                string tag=k==0?"A":"B";
                Capture("candidate-"+tag);
                foreach(var frame in ProbeNavigate("atlas"))yield return frame;Click("plants");yield return render;Click("unit3");yield return render;
                Capture("guide-"+tag);Click("dismiss");yield return render;Click("dismiss");yield return render;
                BeginLegacyProbeRound();yield return render;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                var g=match.g;int quote=k==0?50:25;
                AssertStep(match.HumanPlant&&g.revision==4+k&&g.plantEnergy==150&&g.Cost(Game.Frost)==175,"trial "+tag+" locked");
                CheckToolbar(true);CheckToolbar(false);
                var frost=g.plants.Single(p=>p.card==Game.Frost);
                Click("glove");Cell(1,1);
                AssertStep(held==frost.id&&SelectionTip(g).Contains(quote+" 阳光"),"price before action "+tag+" "+quote);
                yield return render;Capture("quote-"+tag);
                Cell(2,1); // The existing shooter occupies this square.
                AssertStep(held==frost.id&&match.player.Count==0&&g.plantMoveQ==0&&g.plantEnergy==150,"occupied cell keeps selection without spending");
                Cell(2,3);
                while(g.tick<4)yield return render;
                AssertStep(g.plantEnergy==150-quote&&g.plantPart==0&&g.plantMoveQ==quote*4&&frost.row==2&&frost.col==3&&Whole(g.Money(true))==(150-quote).ToString(),"paid "+tag);
                Capture("spent-"+tag);
                Click("dig");Cell(2,3);
                while(g.tick<8)yield return render;
                AssertStep(g.plantEnergy==150&&g.plantRefundQ==quote*4,"refund "+tag);
                Click("card3");AssertStep(selected==-3&&g.Invalid(true,new Move(Game.Frost,4,4))=="阳光不足","150 cannot buy 175");
                while(g.tick<47)yield return render;
                AssertStep(g.tick<50&&g.plantEnergy==150,"no partial credit before second 5");
                while(g.tick<51)yield return render;
                Click("card3");AssertStep(selected==3&&g.plantEnergy==175&&g.Invalid(true,new Move(Game.Frost,4,4))=="","175 can buy 175");
                BattleKey(KeyCode.Escape);yield return render;
                AssertStep(match.paused&&selected==-3&&panel==Sheet.GameMenu,"escape cancels and pauses");
                ClickSpeed(3);Click("dismissMenu");yield return render;
                while(g.tick<140)yield return render;
                AssertStep(g.plantEnergy==250&&g.plantPart==0&&g.plantEarned==100,"5s sky packs, both flowers at 14s");
                var r=match.record;
                if(k==1){
                    var restart=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(r));
                    AssertStep(restart.Audit(false).revision==Game.LowerSun&&restart.Audit(false).plantMoveQ==100,"B survives serialized restore");
                }
                AssertStep(JsonUtility.ToJson(r.Audit(false))==JsonUtility.ToJson(g),"full partial replay "+tag);
                File.WriteAllText(Path.Combine(folder,"candidate-"+tag+"-match.json"),JsonUtility.ToJson(r,true));
                Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            }
        }
    }
}
#endif
