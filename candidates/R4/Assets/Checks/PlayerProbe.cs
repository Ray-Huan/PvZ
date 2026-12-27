#if GARDEN_TEST
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
namespace Garden {
    public sealed class OutputMeter : MonoBehaviour {
        public volatile int activeBlocks;
        public volatile float peak;
        readonly short[] pcm=new short[48000*16];
        volatile int position;
        public void WriteMix(string file){
            int count=position;
            using(var b=new BinaryWriter(File.Create(file))){
                int rate=AudioSettings.outputSampleRate;
                b.Write(0x46464952);b.Write(36+count*2);b.Write(0x45564157);b.Write(0x20746D66);
                b.Write(16);b.Write((short)1);b.Write((short)1);b.Write(rate);b.Write(rate*2);b.Write((short)2);b.Write((short)16);
                b.Write(0x61746164);b.Write(count*2);
                for(int i=0;i<count;i++)b.Write(pcm[i]);
            }
        }
        void OnAudioFilterRead(float[] samples,int channels){
            float high=0;
            for(int i=0;i<samples.Length;i++)high=Math.Max(high,Math.Abs(samples[i]));
            if(high>.00001f)activeBlocks++;
            if(high>peak)peak=high;
            int pos=position;
            if(pos>0||high>.00001f){
                for(int i=0;i<samples.Length&&pos<pcm.Length;i+=channels)
                    pcm[pos++]=(short)(Math.Max(-1f,Math.Min(1f,samples[i]))*32767);
                position=pos;
            }
            // 验证桌面的声音在 Unity 合成后截断，避免打扰主桌面。
            Array.Clear(samples,0,samples.Length);
        }
    }
    public sealed partial class Courtyard {
        string ProbeName(){
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-gardenProbe");
            return i>=0&&i+1<args.Length&&"smoke resume duel guide finish model layout settle recheck tools almanac stages motions sun coast crew loadout slots pause details07 pkdeck05 pkdeck06".Split(' ').Contains(args[i+1])?args[i+1]:"";
        }
        readonly WaitForEndOfFrame render=new WaitForEndOfFrame();
        void AssertStep(bool ok,string step){
            if(!ok)throw new Exception(step+" / "+notice);
            Debug.Log("GARDEN_CHECK "+step);
        }
        void Capture(string title){
            var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);shot.Apply();
            File.WriteAllBytes(Path.Combine(folder,title+".png"),shot.EncodeToPNG());Destroy(shot);
        }
        void Click(string key){
            var z=zones.LastOrDefault(a=>a.key==key);
            if(z.key==null)throw new Exception("cannot find "+key+" / "+panel+" / "+notice);
            mouse=ProbePoint(z.rect.center);
            if(UsesPointerEvents){
                BattlePointer(EventType.MouseDown,mouse);BattlePointer(EventType.MouseUp,mouse);
            }else Tap(mouse);
        }
        void Cell(int row,int col){
            mouse=ProbePoint(new Vector2(X(col+.5f),Feet(row)-38));Tap(mouse);
        }
        IEnumerator Probe(){
            var audio=UnityEngine.Object.FindAnyObjectByType<AudioListener>().gameObject.AddComponent<OutputMeter>();
            int exceptions=0;
            Application.logMessageReceived+=(l,s,t)=>{if(t==LogType.Exception||t==LogType.Error)exceptions++;};
            while(UnityEngine.Rendering.SplashScreen.isFinished==false)yield return render;
            for(int n=0;n<16;n++)yield return render;
            var test=RunProbe(ProbeName(),audio);
            while(true){
                object wait=null;
                try{
                    if(exceptions!=0)throw new Exception("unexpected errors "+exceptions);
                    if(!test.MoveNext())break;
                    wait=test.Current;
                }catch(Exception e){
                    Debug.LogError("GARDEN_FAIL "+e);
                    Application.Quit(23);yield break;
                }
                yield return wait;
            }
            Debug.Log("GARDEN_PASS "+ProbeName());Application.Quit(0);
        }
        void Receipt(){
            var r=match.record;var g=match.g;
            Debug.Log("GARDEN_GAME "+r.id+" seed="+r.seed+" moves="+r.plant.played+"/"+r.zombie.played+" tick="+g.tick+
                " winner="+g.winner+" kills="+g.plantKills+" energy="+Game.Amount(g.Money(true))+"/"+Game.Amount(g.Money(false))+
                " moveQ="+g.plantMoveQ+"/"+g.zombieMoveQ+" refundQ="+g.plantRefundQ+"/"+g.zombieRefundQ+
                " plants="+g.plants.Count+" zombies="+g.zombies.Count+" pending="+g.incoming+" gates="+string.Join("",g.gates.Select(v=>v?"1":"0"))+" replay="+match.replay);
            File.WriteAllText(Path.Combine(folder,ProbeName()+(match.replay?"-replay":"")+"-match.json"),JsonUtility.ToJson(r,true));
        }
        void CheckLearning(){
            var b=Scrapbook.Start();
            var p=Battle.Pick(b.roster[1]);var z=Battle.Pick(b.roster[2]);
            var sample=new RoundLog{id=Guid.NewGuid().ToString("N"),seconds=180,waves=3,seed=3427,plant=p,zombie=z,version=Game.NearestSun};
            var g=sample.Create();
            b.save=sample;b.hasSave=true;
            AssertStep(!b.Close(sample)&&b.lessons.Count==0,"incomplete excluded");
            while(g.winner==0){
                var a=g.Decide(true,1,null);var c=g.Decide(false,1,null);
                sample.Record(g.tick,true,a);sample.Record(g.tick,false,c);g.Step(a,c);
            }
            sample.tick=g.tick;sample.reason=g.reason;sample.winner=g.winner;
            AssertStep(b.Close(sample)&&!b.Close(sample)&&b.lessons.Count==4,"complete once");
            AssertStep(b.Recall(Scrapbook.Key(p.id,false,false),"")==null&&b.Recall(Scrapbook.Key(z.id,true,false),"")==null,"role separation");
            b=JsonUtility.FromJson<Scrapbook>(JsonUtility.ToJson(b));
            b.Prepare(p,z,true,sample);b.Prepare(z,p,false,sample);
            foreach(bool plant in new[]{true,false}){
                int changed=0;
                for(int seed=1;seed<=60;seed++){
                    var s=new Game(seed,180,3,false,1,Game.NearestSun);
                    for(int i=0;i<700&&s.winner==0;i++){
                        var a=s.Decide(plant,1,null);
                        var alt=s.Decide(plant,1,plant?p.weights:z.weights);
                        if(a!=null&&alt!=null&&a.row!=alt.row){changed++;break;}
                        s.Step(s.Decide(true,1,null),s.Decide(false,1,null));
                    }
                }
                AssertStep(changed>0,"learned actual row changes "+(plant?"plant":"zombie")+" "+changed+"/60");
            }
            for(int i=0;i<80;i++){
                var r=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(sample));
                r.id=Guid.NewGuid().ToString("N");r.zombie.id="stranger-"+(i%20);
                b.hasSave=true;b.save=r;
                if(!b.Close(r))throw new Exception("memory retention");
            }
            var key=Scrapbook.Key(p.id,true,false);
            AssertStep(b.lessons.Count(l=>l.owner==key)==9&&b.Recall(key,"").games==81&&b.recent.Count==10,"bounded 81 terminals, 8 opponents + summary, 10 logs");
            var empty=new RoundLog{id=Guid.NewGuid().ToString("N"),version=2,seconds=120,waves=2,seed=5,plant=Battle.Pick(b.roster[1]),zombie=Battle.Pick(b.roster[2])};
            empty.plant.alias="failed";
            var arena=empty.Create();while(arena.winner==0)arena.Step(null,null);
            empty.tick=arena.tick;empty.reason=arena.reason;empty.winner=arena.winner;
            b.save=empty;b.hasSave=true;
            AssertStep(b.Close(empty)&&empty.unrated&&b.Recall(key,"").games==81,"no learning on complete model failure");
        }
        // 07 版暂停菜单为显式暂停；关闭详情不恢复，只有返回游戏才恢复。
        static string IntegratedStats(Game g){
            return string.Join(";",Enumerable.Range(0,Game.Walker).Select(i=>{
                var t=g.TotalsFor(i);return i+":"+t.count+"/"+t.damage;
            }));
        }
        void IntegratedDetailsPage(string label,bool damage){
            CheckScreen();
            AssertStep(panel==(damage?Sheet.DamageStats:Sheet.Details)&&!RunClock&&match.paused,
                "correct frozen page "+label);
            AssertStep(zones.Count==2&&zones.Any(z=>z.key=="dismiss")&&
                zones.Any(z=>z.key==(damage?"overview":"damage")),"no hidden arena click targets "+label);
            Capture("details07-"+Screen.width+"x"+Screen.height+"-"+label);
            Debug.Log("DETAILS07 "+label+" tick="+match.g.tick+" "+IntegratedStats(match.g));
        }
        void IntegratedAdvanceTo(int dest){
            var b=match;
            AssertStep(b!=null&&b.Live&&!b.paused&&!b.Metered&&b.g.tick<=dest,"offline starts no later than target");
            while(b.Live&&b.g.tick<dest)b.Step();
            AssertStep(b.Live&&b.g.tick==dest,"reached target "+dest);
        }
        IEnumerator IntegratedDetails07(){
            AssertStep(!link.Ready&&!book.hasSave,"isolated fresh offline fixture");
            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;Click("menu");yield return render;
            Click("details");yield return render;IntegratedDetailsPage("defense-overview",false);
            int emptyTick=match.g.tick;Click("damage");yield return render;
            IntegratedDetailsPage("empty",true);
            AssertStep(match.g.HasPlantTotals&&Enumerable.Range(0,Game.Walker).All(i=>match.g.TotalsFor(i).count==0),
                "complete empty state");
            // Only the paused synthetic test world is fault-injected; restore before leaving the page.
            try{match.g.tick=emptyTick+1;yield return render;IntegratedDetailsPage("incomplete",true);
                AssertStep(!match.g.HasPlantTotals,"no fabricated zero when data incomplete");}
            finally{match.g.tick=emptyTick;}
            Click("dismiss");yield return render;AssertStep(panel==Sheet.GameMenu&&match.paused&&match.g.tick==emptyTick,"returns to frozen menu");
            Click("dismissMenu");yield return render;
            IntegratedAdvanceTo(170); Click("card1");Cell(match.g.zombies[0].row,2);
            IntegratedAdvanceTo(245);Click("menu");yield return render;
            Click("settings");yield return render;Click("details");yield return render;
            Click("damage");yield return render;IntegratedDetailsPage("one-shooter",true);
            var g=match.g;var row=g.TotalsFor(Game.Pod);
            AssertStep(row.count==1&&row.damage>0&&row.damage==Game.Cards[Game.Walker].hp-g.zombies[0].hp,
                "single shooter actual hp loss "+row.damage);
            string defStats=IntegratedStats(g);string id=match.record.id;
            Click("overview");yield return render;GoBack();yield return render;
            Click("leave");yield return render;Click("saveExit");yield return render;foreach(var frame in ProbeNavigate("resume"))yield return frame;
            AssertStep(match.paused&&panel==Sheet.GameMenu&&match.record.id==id&&match.g.tick==245&&IntegratedStats(match.g)==defStats,
                "07 resume opened frozen menu and recomputed exact stats");
            Click("leave");yield return render;Click("giveUp");yield return render;
            foreach(var frame in ProbeNavigate("duel"))yield return frame;AssertStep(Left!=null&&Right!=null&&!HasModels,"two offline rule seats");
            foreach(var frame in ProbeNavigate("start"))yield return frame;IntegratedAdvanceTo(210);Click("menu");yield return render;
            Click("details");yield return render;IntegratedDetailsPage("pk-live",false);
            var r=match.record;string live=IntegratedStats(match.g);
            int left=ActionCount(true,out _), right=ActionCount(false,out _);
            AssertStep(left==r.plant.played&&right==r.zombie.played&&left>0&&right>0,"both seats move at tick 210");
            Click("damage");yield return render;IntegratedDetailsPage("pk-damage",true);
            AssertStep(match.g.HasPlantTotals&&Enumerable.Range(0,Game.Walker).Sum(i=>match.g.TotalsFor(i).damage)>0,"nonempty damage in PK");
            Click("dismiss");yield return render;Click("dismissMenu");yield return render;
            while(match.Live)match.Step();yield return render;
            string done=IntegratedStats(match.g);
            AssertStep(r.winner!=0&&IntegratedStats(r.Audit(true))==done,"completed audited tally");
            Click("home");yield return render;foreach(var frame in ProbeNavigate("history"))yield return frame;Click("log0");yield return render;
            int count=book.recent.Count,lessons=book.lessons.Count;
            AssertStep(match.replay&&!match.Metered&&r.id==match.record.id,"same match offline replay");
            IntegratedAdvanceTo(210);Click("menu");yield return render;Click("details");yield return render;
            IntegratedDetailsPage("replay",false);Click("damage");yield return render;
            IntegratedDetailsPage("replay-damage",true);
            AssertStep(IntegratedStats(match.g)==live&&ActionCount(true,out _)==left&&ActionCount(false,out _)==right,
                "same replay tick, counts and damage, no future actions");
            Click("dismiss");yield return render;Click("dismissMenu");yield return render;
            while(match.Live)match.Step();
            AssertStep(IntegratedStats(match.g)==done&&book.recent.Count==count&&book.lessons.Count==lessons&&!link.Ready,
                "same end without another stored match, learning record or model call");
        }

        // Isolated replay/price regression only; never a replacement for the new empty PK entry.
        // Kept behind GARDEN_TEST: no paid models, user saves or real runtime dispatch.
        void BeginLegacyProbeRound(){
            if(Defense||Left!=null&&Left.Api||Right!=null&&Right.Api||link.Ready||match!=null)
                throw new InvalidOperationException("legacy probe requires isolated offline seats and no running match");
            var record=new RoundLog{version=sunPlan,seed=seed,seconds=period,waves=waves,level=Math.Min(book.chapter,2),
                pkRules=Game.LegacyDuelRules,defense=false,plant=Battle.Pick(Left),zombie=Battle.Pick(Right),
                id=Guid.NewGuid().ToString("N"),when="legacy-probe"};
            Enter(new Battle(store,link,record));
            AssertStep(match.g.pkRules==Game.LegacyDuelRules,"legacy fixed roster / isolated pricing or tool regression");
        }
        // Walk only links visible to a player. Missing buttons must fail the check, not be synthesized.
        System.Collections.Generic.IEnumerable<object> ProbeNavigate(string key){
            for(int hops=0;hops<7&&!zones.Any(z=>z.key==key);hops++){
                string via=null;
                if(match!=null||panel!=Sheet.None)break;
                if(!inSetup){
                    if(key=="agents"||key=="history"||key=="sunPlan")via="duel";
                }else if(Defense){
                    if(key.StartsWith("day")||key=="all"||key=="empty"||key=="preset"||key.StartsWith("pilot")||key=="sunPlan"||key.StartsWith("pick"))via="classicOptions";
                    else if(key=="duel"||key=="history"||key=="agents"||key=="resume")via="back";
                }else{
                    if(key=="agents"||key=="history"||key=="sunPlan"||key=="atlas")via="pkOptions";
                    else if(key=="duel"||key=="resume")via="back";
                }
                if(via==null||!zones.Any(z=>z.key==via))break;
                Click(via);yield return render;
            }
            Click(key);yield return render;
        }

        IEnumerator RunProbe(string task,OutputMeter audio){
            AssertStep(!Screen.fullScreen&&Screen.fullScreenMode==FullScreenMode.Windowed,"window "+Screen.width+"x"+Screen.height);
            AssertStep(Defense&&match==null&&zones.Any(z=>z.key=="defense")&&!inSetup,"default defense entrance");
            if(task=="details07"){var f=IntegratedDetails07();while(f.MoveNext())yield return f.Current;yield break;}
            if(task=="pkdeck05"||task=="pkdeck06"){var f=PkDeck05();while(f.MoveNext())yield return f.Current;yield break;}
            if(task=="pause"){
                var steps=PauseProbe();
                while(steps.MoveNext())yield return steps.Current;
                yield break;
            }
            if(task=="slots"){
                var steps=SlotProbe();
                while(steps.MoveNext())yield return steps.Current;
                yield break;
            }
            if(task=="coast"||task=="crew"||task=="loadout"){
                var run=CoastProbe(task);
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="sun"){
                var run=SunProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="tools"){
                var run=ToolProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="almanac"){
                var run=AlmanacProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="stages"){
                var run=StageProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="motions"){
                var run=MotionProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="layout"){
                var run=LayoutProbe();
                while(run.MoveNext())yield return run.Current;
                yield break;
            }
            if(task=="smoke"){
                Capture("garden");
                if(!book.sound){Click("settings");yield return render;Click("sound");Click("dismiss");yield return render;}
                foreach(var pair in sounds){
                    var clip=pair.Value;
                    var samples=new float[clip.samples*clip.channels];
                    AssertStep(clip.loadState==AudioDataLoadState.Loaded&&clip.GetData(samples,0)&&samples.Any(v=>Math.Abs(v)>.001f),"clip "+pair.Key+" "+clip.loadState+" samples="+clip.samples);
                }
                foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                var s=match.g;
                AssertStep(s.defense&&s.plants.Count==0&&s.plantEnergy==150,"open empty lawn");
                Click("card0");Cell(0,0);
                while(s.tick<5)yield return render;
                AssertStep(s.plants.Count==1&&s.plantEnergy==100&&s.cd[0]>0,"plant & cost & cooldown");
                Click("card0");AssertStep(selected==-3,"rejected cooling card");
                bool hp=book.pHp,zhp=book.zHp;
                Click("menu");yield return render;Capture("menu");Click("settings");yield return render;
                Click("php");AssertStep(book.pHp!=hp&&book.zHp==zhp,"only plant HP");Click("php");
                Click("zhp");AssertStep(book.zHp!=zhp&&book.pHp==hp,"only zombie HP");Click("zhp");
                Click("sound");AssertStep(!book.sound,"mute");Click("sound");yield return render;Capture("settings");
                Click("dismiss");yield return render;Click("dismissMenu");yield return render;
                AssertStep(!match.paused&&book.sound,"resume after settings");
                Click("menu");yield return render;ClickSpeed(3);Click("dismissMenu");yield return render;
                while(s.tick<45)yield return render;
                AssertStep(s.suns.Count>0,"sky token");
                Click("sun"+s.suns[0].id);
                while(s.plantEnergy<125&&s.tick<65)yield return render;
                AssertStep(s.plantEnergy>=125,"pickup");
                while(s.zombies.Count==0&&s.tick<210)yield return render;
                var lane=s.zombies[0].row;Click("card1");Cell(lane,2);
                while(s.tick<202)yield return render;
                AssertStep(s.plants.Count==2&&s.shots.Count>0&&s.zombies[0].x>9,"automatic attack from road");
                Debug.Log("GARDEN_ENTRY defense x="+s.zombies[0].x);
                Capture("play");
                Click("menu");yield return render;AssertStep(panel==Sheet.GameMenu,"checkpoint in menu");
                AssertStep(match.paused&&book.hasSave&&File.Exists(Path.Combine(folder,Archive.SaveFile))&&!match.failedSave,"checkpoint");
                AssertStep(played.ContainsKey("plant")&&played.ContainsKey("pick")&&played.ContainsKey("shot")&&audio.activeBlocks>0,"mixed audio blocks="+audio.activeBlocks+" peak="+audio.peak);
                audio.WriteMix(Path.Combine(folder,"mix.wav"));
                Receipt();yield break;
            }
            if(task=="resume"){
                var t=book.save.tick;
                string id=book.save.id;
                foreach(var frame in ProbeNavigate("resume"))yield return frame;
                AssertStep(match!=null&&match.record.id==id&&match.paused&&match.g.tick==t&&match.g.plants.Count==2,"reload checkpoint "+id);
                AssertStep(panel==Sheet.GameMenu,"restored into pause menu");Click("dismissMenu");yield return render;
                int startQuarter=match.g.Money(true);
                Click("glove");Cell(0,0);Cell(2,1);
                while(match.g.tick<t+2)yield return render;
                AssertStep(match.g.plants.Any(u=>u.row==2&&u.col==1)&&match.g.Money(true)==startQuarter-100&&match.g.plantPart==0,"candidate glove -25");
                Click("dig");Cell(2,1);
                while(match.g.tick<t+5)yield return render;
                AssertStep(match.g.plants.Count==1&&played.ContainsKey("dig")&&match.g.Money(true)==startQuarter,"candidate shovel +25");
                Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
                AssertStep(!book.hasSave&&match==null&&!book.recent.Any(l=>l.id==id),"abandon no history");
                yield break;
            }
            if(task=="guide"){
                var lastPlant=book.recent.FirstOrDefault(r=>!r.defense&&r.plant.id==book.roster[1].id);
                if(lastPlant!=null)AssertStep(book.Recall(Scrapbook.Key(lastPlant.plant.id,true,false),"")!=null,"reopened agent experience "+lastPlant.id);
                Click("atlas");yield return render;Click("plants");yield return render;Click("unit3");yield return render;
                Capture("guide");Click("dismiss");yield return render;Click("zombies");yield return render;Click("unit9");yield return render;
                Capture("guide-zombie");Click("dismiss");yield return render;Click("dismiss");yield return render;
                // Only the defense roster offers the offline pilot's strategy control.
                Click("defense");yield return render;Click("classicOptions");yield return render;
                Click("agents");yield return render;
                int before=book.roster.Count;
                Click("create");yield return render;Click("skill");yield return render;
                Capture("edit");Click("commit");yield return render;
                AssertStep(book.roster.Count==before+1&&book.roster.Last().level==2,"new agent");
                Click("dismiss");yield return render;
                foreach(var frame in ProbeNavigate("duel"))yield return frame;for(int k=2;k<book.roster.Count-1;k++)Click("right+");yield return render;
                AssertStep(Right.id==book.roster.Last().id,"independent selector");
                Click("right+");yield return render;foreach(var frame in ProbeNavigate("start"))yield return frame;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                AssertStep(match.HumanZombie&&!match.HumanPlant,"human zombie seat");
                Click("card6");Cell(3,4);
                while(match.g.tick<4)yield return render;
                AssertStep(match.g.zombieSpent==60&&match.g.cd[6]>0&&match.record.moves.Any(x=>!x.plant&&x.card==6&&x.row==3),"lower bar grave energy debit");
                Unit pawn=match.g.zombies.Last();
                AssertStep(pawn.x>9&&match.g.zombies.All(z=>z.x>9),"roster and new zombie on road");
                Capture("human-zombie");
                Click("glove");mouse=new Vector2(X(pawn.x),Feet(3)-23);Tap(mouse);
                int id=held;
                AssertStep(id==pawn.id,"pick zombie by stable ID");
                Cell(1,4);
                AssertStep(match.player.Count==0&&match.g.zombieMoveQ==0&&held==id,"reject forward");
                BattleKey(KeyCode.Escape);yield return render;
                AssertStep(panel==Sheet.GameMenu&&match.paused&&held==0&&match.g.zombieMoveQ==0,"cancel free");
                Click("dismissMenu");yield return render;
                Click("glove");mouse=new Vector2(X(pawn.x),Feet(3)-23);Tap(mouse);
                yield return render;Capture("glove-range");
                mouse=new Vector2(X(pawn.x)+2,Feet(1)-23);Tap(mouse);
                for(int n=0;n<15&&pawn.row!=1;n++)yield return render;
                AssertStep(pawn.row==1&&pawn.id==id&&match.g.zombieMoveQ==60,"zombie same-x lane -15");
                Click("dig");mouse=new Vector2(X(pawn.x),Feet(1)-23);Tap(mouse);
                for(int n=0;n<15&&match.g.zombieRefundQ==0;n++)yield return render;
                AssertStep(match.g.zombieRefundQ==60&&match.g.Own(false,id)==null,"zombie refund +15");
                var again=match.record.Audit(false);
                AssertStep(again.Money(false)==match.g.Money(false)&&again.zombies.Count==match.g.zombies.Count,"tools replay and exact balance");
                Receipt();
                Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
                CheckLearning();
                yield break;
            }
            if(task=="finish"){
                foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("pilot"))yield return frame;foreach(var frame in ProbeNavigate("pilot"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                AssertStep(match.g.defense&&!match.HumanPlant,"agent plays classic");
                Click("menu");yield return render;ClickSpeed(3);Click("dismissMenu");yield return render;
                while(match.g.tick<850&&match.Live)yield return render;
                Capture("defense");
                while(match.Live||ShowingTail)yield return render;
                Receipt();Capture("defense-win");
                AssertStep(match.g.winner==1&&match.g.incoming==0&&match.g.zombies.Count==0&&match.g.spawnIndex==16,"classic waves and victory");
                Click("again");yield return render;
                AssertStep(book.chapter==1&&match==null&&Defense,"next chapter");
                foreach(var frame in ProbeNavigate("day2"))yield return frame;foreach(var frame in ProbeNavigate("pilot-"))yield return frame;foreach(var frame in ProbeNavigate("pilot-"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
                AssertStep(match.HumanPlant&&match.g.level==2,"manual third chapter");
                while(match.Live)match.Step();
                yield return render;
                AssertStep(match.g.winner==2&&match.g.gates.Any(x=>!x),"automatic waves break empty lawn");
                Capture("loss");yield break;
            }
            foreach(var frame in ProbeNavigate("duel"))yield return frame;foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("duel"))yield return frame;
            AssertStep(!Defense&&Right!=null&&Left!=null,"switch menu");
            if(task=="recheck"){
                var expected=JsonUtility.FromJson<RoundLog>(File.ReadAllText(Path.Combine(folder,"settle-match.json")));
                var snapshot=File.ReadAllText(Path.Combine(folder,"settle-terminal.json"));
                var stored=book.recent[0];string prior=JsonUtility.ToJson(book);
                AssertStep(stored.id==expected.id&&stored.Online&&stored.winner!=0&&!link.Ready,"restart / exact previous fixture ID "+stored.id);
                foreach(var frame in ProbeNavigate("history"))yield return frame;Click("log0");yield return render;
                AssertStep(match.replay&&!match.Metered&&match.record.id==stored.id,"model replay has no live seat");
                while(match.Live){match.Request(Now,begin);match.Step();}
                yield return render;Receipt();Capture("recheck");
                AssertStep(snapshot==JsonUtility.ToJson(match.g)&&JsonUtility.ToJson(stored)==JsonUtility.ToJson(expected),"full repeated state and receipts identical");
                Click("home");yield return render;
                AssertStep(prior==JsonUtility.ToJson(book)&&match==null&&!link.Ready,"replay leaves all memories and history unchanged");
                yield break;
            }
            if(task=="model"||task=="settle"){
                if(task=="model"){foreach(var frame in ProbeNavigate("sunPlan"))yield return frame;}
                foreach(var frame in ProbeNavigate("agents"))yield return frame;Click("connect");yield return render;
                double limit=Now+12;
                while(!link.Ready&&Now<limit)yield return render;
                AssertStep(link.Ready&&link.Providers.Length==2,"test bridge "+link.Status);
                foreach(string side in new[]{"left","right"}){
                    Click("create");yield return render;
                    Click("source");yield return render;if(side=="right"){Click("source");yield return render;}
                    AssertStep(draft.provider==side,"alias "+side);
                    values[2]="1";values[4]="128";draft.instructions=side+"-fixture";
                    yield return render;if(side=="right")Capture("model-editor");
                    Click("commit");yield return render;
                }
                leftChoice=book.roster.Count-2;rightChoice=leftChoice+1;
                // 只有验证版向临时档案种入标记，隔离探针检查另一方标记不会进入请求。
                foreach(bool p in new[]{true,false}){
                    var own=p?Left:Right;var rival=p?Right:Left;
                    book.lessons.Add(new Lesson{owner=Scrapbook.Key(own.id,p,false),opponent=rival.id,advice=p?"memo-left":"memo-right",games=2});
                    book.lessons.Add(new Lesson{owner=Scrapbook.Key(own.id,!p,false),opponent=rival.id,advice="wrong-role"});
                }
                Click("dismiss");yield return render;foreach(var frame in ProbeNavigate("start"))yield return frame;
                if(panel==Sheet.Replace){Click("replace");yield return render;}
                AssertStep(panel==Sheet.Consent&&match==null,"opt-in gate");
                Click("confirm");yield return render;
                Click("menu");yield return render;
                AssertStep(!zones.Any(z=>z.key=="pause"||z.key=="speed")&&RunClock,"metered clock / no pause or speed in menu");
                int beforeMenu=match.g.tick;
                while(match.g.tick<beforeMenu+3)yield return render;
                Capture("metered-menu");Click("dismissMenu");yield return render;
                while(match.g.tick<60||(match.record.moves.Count!=0&&match.g.tick<match.record.moves[0].tick+53))yield return render;
                if(task=="model")Receipt();
                Capture(task);
                var r=match.record;
                AssertStep(match.Metered&&r.plant.bill.calls==1&&r.zombie.bill.calls==1&&r.plant.bill.tokens==144&&r.zombie.bill.tokens==144,"two receipts "+r.plant.bill.Line()+" "+r.plant.bill.problem+" / "+r.zombie.bill.Line()+" "+r.zombie.bill.problem);
                AssertStep(r.moves.Count==6&&r.moves.Any(a=>a.plant&&a.card==1&&a.row==0&&a.col==3)&&r.moves.Any(a=>!a.plant&&a.card==6&&a.row==0),"two deployments from fixture");
                AssertStep(r.moves.Count(m=>m.card==Game.Glove)==2&&r.moves.Count(m=>m.card==Game.Shovel)==2&&
                    match.g.revision==(task=="model"?Game.LowerSun:Game.NearestSun)&&match.g.plantMoveQ==100&&match.g.plantRefundQ==100&&match.g.zombieMoveQ==60&&match.g.zombieRefundQ==60,
                    "fixture both tools / illegal attempted advance skipped");
                var paired=r.moves.GroupBy(m=>m.tick).ToArray();
                AssertStep(paired.All(t=>t.GroupBy(m=>m.plant).All(s=>s.Count()==1)&&(t.Count()!=2||t.First().plant))&&
                    match.g.plantSpent==100&&match.g.Money(true)%100==0&&match.g.zombieSpent==60&&match.g.plants.Any(p=>p.row==0&&p.col==3),"ordered slots / separate 100 and 60 / duplicate and stale skipped");
                Debug.Log("GARDEN_MOVES "+string.Join(" ",r.moves.Select(m=>m.tick+(m.plant?"P":"Z")+m.card)));
                var audited=r.Audit(false);
                var damaged=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(r));
                damaged.moves.Insert(0,damaged.moves[0]);bool caught=false;
                try{damaged.Audit(false);}catch(InvalidDataException){caught=true;}
                AssertStep(caught,"same-seat duplicate in replay rejected");
                AssertStep(audited.Money(false)==match.g.Money(false)&&audited.Money(true)==match.g.Money(true)&&
                    JsonUtility.ToJson(audited)==JsonUtility.ToJson(match.g),"exact simulation from accepted moves");
                if(task=="settle"){
                    int oldSerial=book.serial;
                    AssertStep(match.left.stopped&&match.right.stopped,"one-call quotas exhausted before fast stepping");
                    while(match.Live){match.Request(Now,begin);match.Step();}
                    yield return render;Receipt();Capture("settled");
                    AssertStep(r.winner!=0&&book.serial==oldSerial+1&&!book.hasSave&&!match.failedSave&&book.recent[0].id==r.id&&
                        !book.Close(r)&&!r.unrated,"two active model seats / single terminal");
                    foreach(bool p in new[]{true,false}){
                        var self=p?r.plant:r.zombie;var other=p?r.zombie:r.plant;
                        var key=Scrapbook.Key(self.id,p,false);
                        AssertStep(book.Recall(key,other.id).games==3&&book.Recall(key,"").games==1&&
                            book.Recall(Scrapbook.Key(self.id,!p,false),other.id).games==0,"memory updated solely for own side "+p);
                    }
                    File.WriteAllText(Path.Combine(folder,"settle-terminal.json"),JsonUtility.ToJson(match.g));
                    yield break;
                }
                Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
                AssertStep(match==null&&!book.hasSave&&!book.recent.Any(l=>l.id==r.id),"stop without learning");yield break;
            }
            int serial=book.serial;
            Capture("versus");foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            AssertStep(!match.g.defense&&!match.Metered,"local duel");
            Click("menu");yield return render;ClickSpeed(3);Click("dismissMenu");yield return render;
            while(match.Live&&match.g.tick<208)yield return render;
            Capture("duel");Click("menu");yield return render;Click("details");yield return render;Capture("details");Click("dismiss");yield return render;Click("dismissMenu");yield return render;
            var arena=match.g;
            int mark=arena.seconds*Game.TicksPerSecond/arena.waves;
            while(match.Live&&arena.tick<mark-11)yield return render;
            Click("menu");yield return render;ClickSpeed(1);Click("dismissMenu");yield return render;
            AssertStep(match.speed==1&&arena.tick<mark&&FlagLift(arena,1,0)==0,"1x before first wave end");
            Capture("flag-down");
            bool lifting=false;
            while(match.Live&&arena.tick<mark+6){
                yield return render;
                float lift=FlagLift(arena,1,RenderTail(arena));
                if(!lifting&&lift>.23f&&lift<1){
                    AssertStep(arena.tick>=mark&&arena.wave==2,"flag moves only after reaching marker at "+arena.tick);
                    Capture("flag-rising");lifting=true;
                }
            }
            AssertStep(lifting&&FlagLift(arena,1,0)==1&&FlagLift(arena,2,0)==0,"raised first flag, following down");
            Capture("flag-up");
            Click("menu");yield return render;ClickSpeed(3);Click("dismissMenu");yield return render;
            while(match.Live&&match.g.tick<760)yield return render;
            Capture("duel-late");
            while(match.Live||ShowingTail)yield return render;
            Receipt();Capture("outcome");
            var terminalState=JsonUtility.ToJson(match.g);
            var completed=match.record;
            AssertStep(completed.plant.played>0&&completed.zombie.played>0&&book.serial==serial+1&&!book.Close(completed)&&!match.failedSave,"both active / terminal once");
            Click("home");yield return render;
            foreach(var frame in ProbeNavigate("agents"))yield return frame;Capture("memory");Click("dismiss");yield return render;
            foreach(var frame in ProbeNavigate("history"))yield return frame;Click("log0");yield return render;
            AssertStep(match.replay&&match.record.id==completed.id,"replay by ID");
            int playbackTick=match.g.tick;
            BattleKey(KeyCode.Escape);yield return render;Click("atlas");yield return render;
            Click("dismiss");yield return render;
            AssertStep(match.replay&&match.paused&&panel==Sheet.GameMenu&&match.g.tick==playbackTick,"offline replay menu and atlas frozen");
            Click("dismissMenu");yield return render;
            while(match.Live)match.Step();
            yield return render;Receipt();
            AssertStep(JsonUtility.ToJson(match.g)==terminalState,"exact terminal simulation from replay");
            AssertStep(match.g.winner==completed.winner&&match.g.tick==completed.tick&&book.serial==serial+1,"replay no learning");
            Click("home");yield return render;
            OpenRound("removed",false);AssertStep(match==null&&!book.hasSave,"missing ID fails closed");
            foreach(var frame in ProbeNavigate("duel"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(match.record.plant.weights.Any(n=>n!=0)&&match.record.zombie.weights.Any(n=>n!=0),"recalled both roles");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
        }
    }
}
#endif
