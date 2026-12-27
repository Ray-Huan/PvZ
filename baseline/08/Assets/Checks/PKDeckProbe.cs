#if GARDEN_TEST
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        static bool PkNear(Rect a,Rect b)=>Mathf.Abs(a.x-b.x)<.01f&&Mathf.Abs(a.y-b.y)<.01f&&
            Mathf.Abs(a.width-b.width)<.01f&&Mathf.Abs(a.height-b.height)<.01f;
        void PkHit(string key,Rect r){
            var hits=zones.Where(h=>h.key==key).ToArray();
            if(hits.Length!=1||!PkNear(hits[0].rect,r)||!hits[0].Contains(ProbePoint(r.center)))
                throw new Exception("PK rendered coordinate/hit mismatch "+key+" "+r);
        }
        void PkBankTargets(bool plant){
            var cards=plant?duelPlants:duelZombies;
            string prefix=plant?"pkPlant":"pkZombie";
            for(int j=0;j<6;j++){
                var rect=PkPickedRect(plant,j);
                string name=prefix+"Pack"+j;
                if(j<cards.Count)PkHit(name,rect);
                else if(zones.Any(z=>z.key==name||z.Contains(ProbePoint(rect.center))))
                    throw new Exception("empty picked slot clickable "+name);
            }
        }
        void PkSetupTargets(bool advanced){
            AssertStep(inSetup&&!Defense&&match==null&&panel==Sheet.None&&pkAdvanced==advanced,"actual PK setup "+(advanced?"settings":"select"));
            AssertStep(zones.GroupBy(z=>z.key).All(g=>g.Count()==1),"no duplicate rendered hit keys");
            PkBankTargets(true);PkBankTargets(false);
            for(int j=0;j<6;j++){
                Rect p=PkPickedRect(true,j),z=PkPickedRect(false,j);
                if(Mathf.Abs(p.x-z.x)>.01f||Mathf.Abs(p.width-z.width)>.01f||Mathf.Abs(p.height-z.height)>.01f||
                    p.yMin<0||p.yMax>=H*.5f||z.yMin<=H*.5f||z.yMax>H)
                    throw new Exception("top/bottom picked geometry "+j);
                if(!advanced){
                    PkHit("pkPlant"+j,PkDeckCard(true,j));
                    PkHit("pkZombie"+(j+Game.Walker),PkDeckCard(false,j));
                    if(PkDeckCard(true,j).xMax>W*.5f||PkDeckCard(false,j).xMin<W*.5f)
                        throw new Exception("central catalogs cross sides "+j);
                }
            }
            string[] settings={"period-","period+","waves-","waves+","seed","sunPlan","agents","atlas","history"};
            AssertStep(settings.All(k=>zones.Any(z=>z.key==k)==advanced)&&
                Enumerable.Range(0,Game.Walker).All(i=>zones.Any(z=>z.key=="pkPlant"+i)==!advanced)&&
                Enumerable.Range(Game.Walker,Game.Cards.Length-Game.Walker).All(i=>zones.Any(z=>z.key=="pkZombie"+i)==!advanced),
                "advanced controls and real catalogs exclusive");
            AssertStep(zones.Any(z=>z.key=="start")&&zones.Any(z=>z.key=="pkOptions"),"core controls still available");
            foreach(var h in zones){
                var p=ProbePoint(h.rect.center);
                if(ox+h.rect.x*ratio<-.1f||oy+h.rect.y*ratio<-.1f||
                    ox+h.rect.xMax*ratio>Screen.width+.1f||oy+h.rect.yMax*ratio>Screen.height+.1f||!h.Contains(p))
                    throw new Exception("PK setup target outside actual window "+h.key);
                if(zones.Any(o=>o.key!=h.key&&o.rect.Overlaps(h.rect)))
                    throw new Exception("overlapping PK setup hit rectangles "+h.key);
            }
        }
        static int[] PkAll(bool plant)=>plant?Enumerable.Range(0,Game.Walker).ToArray():
            Enumerable.Range(Game.Walker,Game.Cards.Length-Game.Walker).ToArray();
        int[] PkExpected(bool plant){
            var board=new Game(seed,period,waves,false,Game.DuelPolicy,sunPlan,Game.FreeDuelRules);
            return DuelDeckPicker.Pick(board,plant,Game.DuelPolicy,PkAll(plant));
        }
        string PkUnits(System.Collections.Generic.IEnumerable<Unit> units)=>string.Join(";",units.OrderBy(u=>u.id)
            .Select(u=>u.id+":"+u.card+":"+u.row+":"+u.x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+u.hp));
        void PkRecordHands(RoundLog record,int[] p,int[] z){
            AssertStep(record.deckFormat==2&&record.seeds.SequenceEqual(p)&&record.zombieSeeds.SequenceEqual(z)&&
                match.g.Hand().SequenceEqual(p)&&match.g.ZombieHand().SequenceEqual(z),"both frozen selected orders");
            var pp=new PublicBoard(match.g,true);var zz=new PublicBoard(match.g,false);
            AssertStep(pp.hand.SequenceEqual(p)&&zz.hand.SequenceEqual(z),"real per-side public observation hands");
        }
        IEnumerator PkChooseRole(bool plant,int target){
            // Use actual arrow controls, not direct profile index assignment.
            int guard=book.roster.Count+2;
            while((plant?leftChoice:rightChoice)!=target&&guard-->0){
                Click((plant?"left":"right")+"+");yield return render;
            }
            if((plant?leftChoice:rightChoice)!=target)throw new Exception("role selector did not reach requested profile");
        }
        IEnumerator PkLeaveTest(){
            Click("menu");yield return render;
            Click("leave");yield return render;
            Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave,"abandon only disposable test duel");
            if(!inSetup){Click("duel");yield return render;}
            if(pkAdvanced){Click("pkOptions");yield return render;}
        }
        IEnumerator PkWaitForPaintedResult(){
            // Step() can finish the match inside this coroutine before the next OnGUI repaint.
            // A simulated end is not a clickable result. Wait for the actual button, never synthesize it.
            double deadline=Now+8;int frames=0;
            do {yield return render;frames++;}while((ShowingTail||!zones.Any(z=>z.key=="watch"))&&Now<deadline&&frames<900);
            AssertStep(!ShowingTail&&zones.Any(z=>z.key=="watch"),"complete result actually painted with watch control");
        }
        IEnumerator PkBoundaryCase(string prefix){
            string fixtureDir=Path.Combine(folder,"pk06-held-fixture");
            var log=new RoundLog{id=Guid.NewGuid().ToString("N"),version=Game.NearestSun,seed=3427,seconds=120,waves=3,
                level=Game.DuelPolicy,pkRules=Game.FreeDuelRules};
            // Build a legal, reproducible, synthetic predecessor with one recorded zombie move near expiry.
            var g=log.Create();int limit=log.seconds*Game.TicksPerSecond;
            while(g.tick<limit-1){
                int t=g.tick;var act=t==limit-2?new Move(Game.Walker,0,-1):null;
                var committed=g.ResolveTick(null,act);log.Record(t,false,committed.zombie);
                log.tick=g.tick;log.winner=g.winner;log.reason=g.reason;
            }
            Return(false);
            using(var temp=new Archive(fixtureDir)){
                temp.book.hasSave=true;temp.book.save=log;
                var b=new Battle(temp,link,log,false,true);
                Enter(b);yield return render;
                Click("dismissMenu");b.Step();b.Step();yield return render;
                AssertStep(!b.Live&&b.g.AwaitingPkRuling&&b.g.winner==0&&b.g.tick==limit&&b.g.zombies.Count==1&&
                    !temp.book.hasSave&&temp.book.pendingPkRulings.Count==1&&temp.book.recent.Count==0&&temp.book.serial==0&&
                    temp.book.lessons.Count==0&&!b.Metered&&!link.Ready,"unresolved boundary retained once; no result, rating, learning, further ticks or API");
                AssertStep(zones.Any(z=>z.key=="home")&&!zones.Any(z=>z.key=="watch"),"held boundary draws its own UI, not the completed-result replay");
                Capture(prefix+"awaiting-ruling-synthetic");Return(false);
            }
            using(var reopened=new Archive(fixtureDir)){
                var saved=reopened.book.pendingPkRulings.Single();
                AssertStep(saved.id==log.id&&saved.winner==0&&saved.Audit(false).AwaitingPkRuling&&
                    !reopened.book.hasSave&&reopened.book.recent.Count==0&&reopened.book.lessons.Count==0,
                    "actual synthetic archive reopened with unresolved record fully auditable; no auto-resume or completed result");
            }
        }
        IEnumerator PkDeck05(){
            string prefix="pkdeck06-"+Screen.width+"x"+Screen.height+"-";
            AssertStep(!link.Ready&&!book.hasSave&&!File.Exists(Path.Combine(folder,"models.env")),
                "fresh isolated no-model fixture");
            Capture(prefix+"home");
            Click("duel");yield return render;PkSetupTargets(false);
            int savedLeft=leftChoice,savedRight=rightChoice;
            int[] natural=deck.ToArray(),allP=PkAll(true),allZ=PkAll(false);
            AssertStep(duelPlants.SequenceEqual(allP)&&duelZombies.SequenceEqual(allZ),"default six plus six");
            Capture(prefix+"versus-default");
            // Opening the optional settings must not create a second copy of the catalogs.
            var origP=duelPlants.ToArray();var origZ=duelZombies.ToArray();
            int oldPeriod=period,oldWaves=waves,oldSeed=seed,oldPlan=sunPlan;
            Click("pkOptions");yield return render;PkSetupTargets(true);Capture(prefix+"advanced");
            Click("period+");yield return render;
            Click("waves+");yield return render;
            Click("sunPlan");yield return render;
            AssertStep(period!=oldPeriod&&waves!=oldWaves&&sunPlan!=oldPlan&&seed==oldSeed&&
                duelPlants.SequenceEqual(origP)&&duelZombies.SequenceEqual(origZ),"advanced edits do not touch either deck");
            Click("period-");yield return render;Click("waves-");yield return render;Click("sunPlan");yield return render;
            AssertStep(period==oldPeriod&&waves==oldWaves&&sunPlan==oldPlan,"settings reverted through real buttons");
            Click("pkOptions");yield return render;PkSetupTargets(false);
            // Every removed item is a real emitted card hotspot and only updates its own side.
            foreach(int id in allP.Where(c=>c!=Game.Pod)){
                int n=duelPlants.Count;
                Click("pkPlant"+id);yield return render;
                AssertStep(duelPlants.Count==n-1&&!duelPlants.Contains(id)&&duelZombies.SequenceEqual(allZ),"plant remove independent "+id);
            }
            foreach(int id in allZ.Where(c=>c!=Game.Walker)){
                int n=duelZombies.Count;
                Click("pkZombie"+id);yield return render;
                AssertStep(duelZombies.Count==n-1&&!duelZombies.Contains(id)&&duelPlants.SequenceEqual(new[]{Game.Pod}),"zombie remove independent "+id);
            }
            PkSetupTargets(false);
            Click("pkPlant"+Game.Pod);yield return render;
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod})&&notice.Contains("至少"),"plant last card cannot be removed");
            Click("pkZombiePack0");yield return render;
            AssertStep(duelZombies.SequenceEqual(new[]{Game.Walker})&&notice.Contains("至少"),"zombie last card cannot be removed in bank");
            Click("pkPlant"+Game.Bloom);yield return render;
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod,Game.Bloom}),"reinsert plant at end");
            Click("pkPlantPack1");yield return render;
            Click("pkZombie"+Game.Dash);yield return render;
            AssertStep(duelZombies.SequenceEqual(new[]{Game.Walker,Game.Dash}),"reinsert zombie at end");
            Click("pkZombiePack1");yield return render;
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod})&&duelZombies.SequenceEqual(new[]{Game.Walker}),"selected bank remove exact order");
            PkSetupTargets(false);Capture(prefix+"versus-one-each");
            Click("pkPlantSave");yield return render;
            Click("pkZombieSave");yield return render;
            Click("pkPlantAll");yield return render;
            Click("pkZombieAll");yield return render;
            Click("pkZombieLoad");yield return render;
            AssertStep(duelPlants.SequenceEqual(allP)&&duelZombies.SequenceEqual(new[]{Game.Walker}),"zombie saved load does not change plants");
            Click("pkPlantLoad");yield return render;
            int[] savedP,savedZ;
            var savedDeckDisk=JsonUtility.FromJson<Scrapbook>(File.ReadAllText(Path.Combine(folder,Archive.SaveFile)));
            AssertStep(!savedDeckDisk.hasSave&&savedDeckDisk.ReadPkPreset(true,out savedP)&&savedDeckDisk.ReadPkPreset(false,out savedZ)&&
                savedP.SequenceEqual(new[]{Game.Pod})&&savedZ.SequenceEqual(new[]{Game.Walker})&&duelPlants.SequenceEqual(savedP)&&duelZombies.SequenceEqual(savedZ),
                "both ordered deck slots saved to actual synthetic-profile disk before first match; load does not start a game");
            // Leave pregame and return. Independent adventure deck stays untouched.
            Click("back");yield return render;
            AssertStep(!inSetup&&match==null,"PK back to home");
            Click("duel");yield return render;PkSetupTargets(false);
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod})&&duelZombies.SequenceEqual(new[]{Game.Walker})&&
                deck.SequenceEqual(natural),"return retains drafts without altering adventure");
            // Verify an actual local selection result, not a UI click masquerading as played moves.
            AssertStep(LocalDeckPickerAvailable(true)&&LocalDeckPickerAvailable(false),"two local rule seats may draft");
            int[] expectedP=PkExpected(true),expectedZ=PkExpected(false);
            Click("pkPlantAuto");yield return render;
            AssertStep(duelPlants.SequenceEqual(expectedP)&&duelZombies.SequenceEqual(new[]{Game.Walker})&&
                DuelDeckChoiceLabel(true).Contains("本地规则智能体已选卡"),"actual local plant draft and provenance");
            Click("pkZombieAuto");yield return render;
            AssertStep(duelPlants.SequenceEqual(expectedP)&&duelZombies.SequenceEqual(expectedZ)&&
                Game.ValidDuelHand(true,expectedP)&&Game.ValidDuelHand(false,expectedZ)&&
                DuelDeckChoiceLabel(false).Contains("本地规则智能体已选卡")&&!link.Ready,"actual local zombie draft and provenance");
            PkSetupTargets(false);Capture(prefix+"auto-draft");
            // Explicit takeover: real profile arrow reaches the human role, no local auto control.
            var role=PkChooseRole(true,-1);while(role.MoveNext())yield return role.Current;
            AssertStep(Left==null&&DuelDeckChoiceLabel(true).Contains("玩家接管")&&
                !LocalDeckPickerAvailable(true)&&!zones.Any(z=>z.key=="pkPlantAuto"),"manual takeover does not pretend AI draft");
            Capture(prefix+"manual-role");
            // Only a synthetic profile in the disposable archive, never a real config or a network connection.
            var api=Profile.New("仅测试未连接",1);
            api.provider="synthetic-unconfigured-fixture";
            book.roster.Add(api);
            role=PkChooseRole(true,book.roster.Count-1);while(role.MoveNext())yield return role.Current;
            var beforeApi=duelPlants.ToArray();
            AssertStep(Left==api&&HasModels&&!link.Ready&&!LocalDeckPickerAvailable(true)&&
                !zones.Any(z=>z.key=="pkPlantAuto")&&
                (DuelDeckChoiceLabel(true).Contains("未联调")||DuelDeckChoiceLabel(true).Contains("未连接")),
                "unconfigured API role is honestly labelled, no local fake auto");
            Click("start");yield return render;
            AssertStep(match==null&&!link.Ready&&duelPlants.SequenceEqual(beforeApi)&&notice.Contains("API"),
                "unconnected API cannot start or change local selections");
            Capture(prefix+"api-unready");
            role=PkChooseRole(true,-1);while(role.MoveNext())yield return role.Current;
            book.roster.Remove(api);yield return render;
            AssertStep(Left==null&&!HasModels&&!link.Ready,"synthetic role removed before save");
            // Reset both to one real affordable card for hand restrictions and actual UI actions.
            Click("pkPlantAll");yield return render;
            Click("pkZombieAll");yield return render;
            foreach(int id in allP.Where(c=>c!=Game.Pod)){Click("pkPlant"+id);yield return render;}
            foreach(int id in allZ.Where(c=>c!=Game.Walker)){Click("pkZombie"+id);yield return render;}
            PkSetupTargets(false);
            Click("start");yield return render;
            AssertStep(match!=null&&match.HumanPlant&&!match.HumanZombie&&!match.Metered&&!match.g.defense,
                "manual plant vs real local zombie game");
            PkRecordHands(match.record,new[]{Game.Pod},new[]{Game.Walker});
            var authority=match.record.Create();
            var defaultBoard=new Game(authority.seed,authority.seconds,authority.waves,false,authority.level,authority.revision);
            AssertStep(authority.pkRules==Game.FreeDuelRules&&authority.plants.Count==0&&authority.zombies.Count==0&&
                defaultBoard.pkRules==Game.LegacyDuelRules&&defaultBoard.plants.Count==5&&defaultBoard.zombies.Count==5,
                "06 both seats deploy freely from empty board; matching legacy rules retain all five plus five starters");
            int cashP=authority.Money(true),cashZ=authority.Money(false);
            var cd=authority.cd.ToArray();var rejected=authority.ResolveTick(new Move(Game.Bloom,0,0),new Move(Game.Dash,0,-1));
            AssertStep(rejected.plant==null&&rejected.zombie==null&&rejected.plantError.Contains("未携带")&&rejected.zombieError.Contains("未携带")&&
                authority.Money(true)==cashP&&authority.Money(false)==cashZ&&authority.cd.SequenceEqual(cd),
                "unselected cards both rejected by real authority with zero charge and cooldown");
            AssertStep(zones.Where(z=>z.key.StartsWith("card")).Select(z=>z.key).SequenceEqual(new[]{"card1"})&&
                zones.Count(z=>z.key=="dig")==1&&zones.Count(z=>z.key=="glove")==1,"only actual plant hand and two real tools interactive");
            PickSlot(1);AssertStep(selected==-3,"unfilled keyboard position cannot select hidden card");
            PickSlot(0);AssertStep(selected==Game.Pod,"valid keyboard position selects actual card");
            CancelSelection();yield return render;
            Capture(prefix+"field-plant-control");
            int spend=match.g.plantSpent;
            var target=(from row in Enumerable.Range(0,Game.Rows)
                        from col in Enumerable.Range(0,Game.Cols)
                        let m=new Move(Game.Pod,row,col)
                        where match.g.Invalid(true,m)==""
                        select m).First();
            Click("card1");yield return render;
            Cell(target.row,target.col);match.Step();yield return render;
            AssertStep(match.record.moves.Any(m=>m.plant&&m.card==Game.Pod&&m.row==target.row&&m.col==target.col)&&
                match.g.plantSpent-spend==match.g.Cost(Game.Pod),"real mouse card selection and placement charged once");
            Click("menu");yield return render;var frozen=JsonUtility.ToJson(match.g);var saved=match.record.id;
            Click("leave");yield return render;Click("saveExit");yield return render;
            AssertStep(match==null&&book.hasSave&&book.save.id==saved,"actual save-and-return preserves id");
            var disk=JsonUtility.FromJson<Scrapbook>(File.ReadAllText(Path.Combine(folder,Archive.SaveFile)));
            AssertStep(disk.hasSave&&disk.save.id==saved&&disk.save.seeds.SequenceEqual(new[]{Game.Pod})&&
                disk.save.zombieSeeds.SequenceEqual(new[]{Game.Walker})&&JsonUtility.ToJson(disk.save.Audit(false))==frozen,
                "on-disk test save audits both exact hands and current board");
            Click("resume");yield return render;
            AssertStep(match!=null&&match.paused&&panel==Sheet.GameMenu&&match.record.id==saved&&JsonUtility.ToJson(match.g)==frozen,
                "actual resume reloads same full board");
            PkRecordHands(match.record,new[]{Game.Pod},new[]{Game.Walker});Capture(prefix+"resume-menu");
            Click("restart");yield return render;Click("confirmRestart");yield return render;
            AssertStep(match.record.id!=saved&&match.record.seeds.SequenceEqual(new[]{Game.Pod})&&
                match.record.zombieSeeds.SequenceEqual(new[]{Game.Walker}),"restart creates new round with both saved deck orders");
            var leave=PkLeaveTest();while(leave.MoveNext())yield return leave.Current;
            // Other manual side actually deploys a legal zombie using its own right-hand bank.
            role=PkChooseRole(true,savedLeft);while(role.MoveNext())yield return role.Current;
            role=PkChooseRole(false,-1);while(role.MoveNext())yield return role.Current;
            Click("start");yield return render;
            AssertStep(match!=null&&match.HumanZombie&&!match.HumanPlant&&zones.Count(z=>z.key=="dig")==1&&
                zones.Count(z=>z.key=="glove")==1&&zones.Where(z=>z.key.StartsWith("card")).Select(z=>z.key).SequenceEqual(new[]{"card6"}),
                "manual zombie has only its actual hand and tools");
            PickSlot(1);AssertStep(selected==-3,"zombie hidden position cannot select");
            Capture(prefix+"field-zombie-control");
            int zspent=match.g.zombieSpent;
            Click("card6");yield return render;
            Cell(0,Game.Cols-1);match.Step();yield return render;
            AssertStep(match.record.moves.Any(m=>!m.plant&&m.card==Game.Walker&&m.row==0)&&
                match.g.zombieSpent-zspent==match.g.Cost(Game.Walker),"real zombie card and row deployment charged once");
            leave=PkLeaveTest();while(leave.MoveNext())yield return leave.Current;
            role=PkChooseRole(false,savedRight);while(role.MoveNext())yield return role.Current;
            // Both real offline policy seats now draft their own choices and play the match.
            expectedP=PkExpected(true);expectedZ=PkExpected(false);
            Click("pkPlantAuto");yield return render;Click("pkZombieAuto");yield return render;
            AssertStep(duelPlants.SequenceEqual(expectedP)&&duelZombies.SequenceEqual(expectedZ),
                "dual policy drafts exact before battle");
            Capture(prefix+"versus-auto");
            Click("start");yield return render;
            AssertStep(match!=null&&!match.Metered&&!match.HumanPlant&&!match.HumanZombie,"actual offline two-seat PK");
            PkRecordHands(match.record,expectedP,expectedZ);
            while(match.Live&&match.g.tick<210)match.Step();
            yield return render;Capture(prefix+"field-dual-policy");
            while(match.Live)match.Step();
            var painted=PkWaitForPaintedResult();while(painted.MoveNext())yield return painted.Current;
            AssertStep(match.g.winner!=0&&match.record.plant.played>0&&match.record.zombie.played>0&&
                match.record.moves.Where(m=>m.card>=0).All(m=>(m.plant?expectedP:expectedZ).Contains(m.card)),
                "both local policies made legal selected-hand moves through completed match");
            var done=match.record;string terminal=JsonUtility.ToJson(match.g);
            AssertStep(JsonUtility.ToJson(done.Audit(true))==terminal&&!book.hasSave&&book.recent[0].id==done.id,
                "strict full action audit and stored completed duel");
            Receipt();Capture(prefix+"terminal");
            int serial=book.serial,lessons=book.lessons.Count,recent=book.recent.Count;
            Click("watch");yield return render;
            AssertStep(match.replay&&match.record.id==done.id&&!match.Metered&&!link.Ready,"actual replay entry");
            PkRecordHands(match.record,expectedP,expectedZ);
            while(match.Live)match.Step();
            painted=PkWaitForPaintedResult();while(painted.MoveNext())yield return painted.Current;
            AssertStep(JsonUtility.ToJson(match.g)==terminal&&book.serial==serial&&book.lessons.Count==lessons&&
                book.recent.Count==recent&&!link.Ready,"replay terminal state exact without learning or model calls");
            Receipt();Capture(prefix+"replay");
            var held=PkBoundaryCase(prefix);while(held.MoveNext())yield return held.Current;
            var limits=PkLimitCases(prefix);while(limits.MoveNext())yield return limits.Current;
        }
        IEnumerator PkLimitCases(string prefix){
            yield return render;
            Click("pkPlantAll");yield return render;Click("pkZombieAll");yield return render;
            Click("pkPlantSave");yield return render;Click("pkZombieSave");yield return render;
            Click("pkOptions");yield return render;
            AssertStep(!zones.Any(z=>z.key=="difficulty"||z.key=="skill"),"no PK difficulty");
            Click("agents");yield return render;Click("edit");yield return render;
            AssertStep(!zones.Any(z=>z.key=="skill"),"no PK profile difficulty");
            Click("dismiss");yield return render;Click("dismiss");yield return render;
            for(int i=1;i<6;i++){Click("plantLimit-");yield return render;}
            for(int i=2;i<6;i++){Click("zombieLimit-");yield return render;}
            PkSetupTargets(true);Capture(prefix+"asymmetric-settings");
            Click("pkOptions");yield return render;PkSetupTargets(false);
            Click("pkPlant"+Game.Pod);yield return render;
            Click("pkZombie"+Game.Drum);yield return render;
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod})&&duelZombies.SequenceEqual(new[]{Game.Walker,Game.Dash})&&
                notice.Contains("已满"),"one-slot replacement, two-slot overflow refused");
            Click("pkPlantLoad");yield return render;Click("pkZombieLoad");yield return render;
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod})&&duelZombies.Count==2&&notice.Contains("超过")&&
                book.savedPkPlants.SequenceEqual(PkAll(true))&&book.savedPkZombies.SequenceEqual(PkAll(false)),
                "oversized loads change neither hand nor saved presets");
            Click("pkZombiePack0");yield return render;Click("pkZombieAll");yield return render;
            AssertStep(duelZombies.SequenceEqual(new[]{Game.Dash,Game.Walker}),"limited fill preserves existing order");
            Click("pkPlantAuto");yield return render;Click("pkZombieAuto");yield return render;
            AssertStep(duelPlants.Count==1&&Game.Cards[duelPlants[0]].damage>0&&duelZombies.Count==2,"independent automatic draft caps");
            var role=PkChooseRole(true,-1);while(role.MoveNext())yield return role.Current;
            if(duelPlants[0]!=Game.Pod){Click("pkPlant"+Game.Pod);yield return render;}
            AssertStep(duelPlants.SequenceEqual(new[]{Game.Pod}),"manual single-slot takeover");
            Capture(prefix+"asymmetric-draft");
            Click("start");yield return render;
            probePointer=Track(false).center;yield return render;
            AssertStep(match.HumanPlant&&match.record.deckFormat==RoundLog.LimitedDuel&&match.g.SeedSlots==1&&
                match.g.ZombieSeedSlots==2&&match.g.incoming==0&&match.g.spawnIndex==0&&hint!=TimeLine()&&
                zones.Count(z=>z.key.StartsWith("card"))==1,"limited human PK, free deployment without old progress hover");
            Capture(prefix+"asymmetric-field");probePointer=null;
            Click("menu");yield return render;Click("details");yield return render;
            Capture(prefix+"human-pk-details");Click("dismiss");yield return render;
            Click("leave");yield return render;Click("saveExit");yield return render;
            var disk=JsonUtility.FromJson<Scrapbook>(File.ReadAllText(Path.Combine(folder,Archive.SaveFile)));
            var g=disk.save.Audit(false);
            AssertStep(disk.hasSave&&g.SeedSlots==1&&g.ZombieSeedSlots==2&&g.Hand().SequenceEqual(duelPlants)&&
                g.ZombieHand().SequenceEqual(duelZombies),"actual file retains both capacities and orders");
            Click("resume");yield return render;Click("restart");yield return render;Click("confirmRestart");yield return render;
            AssertStep(match.g.SeedSlots==1&&match.g.ZombieSeedSlots==2&&match.g.Hand().SequenceEqual(duelPlants)&&
                match.g.ZombieHand().SequenceEqual(duelZombies),"limited restart after resume");
            var leave=PkLeaveTest();while(leave.MoveNext())yield return leave.Current;
        }
    }
}
#endif
