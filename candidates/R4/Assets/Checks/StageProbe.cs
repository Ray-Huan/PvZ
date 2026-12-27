#if GARDEN_TEST
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        // Resolve one real combat step per rendered sample. The feeder only supplies
        // projectiles at collision range. The normal firing cadence is covered by motions.
        IEnumerator StageProbe(){
            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            var g=match.g;
            AssertStep(g.tick==0&&g.zombies.Count==0&&g.defense&&!match.Metered,"empty offline stage fixture");
            match.paused=true;sim=0;
            var targets=new[]{
                PlaceFixture(g,Game.Walker,0,7.8f),PlaceFixture(g,Game.Guard,1,7.8f),
                PlaceFixture(g,Game.Brute,2,7.8f),PlaceFixture(g,Game.Walker,3,6.95f),
                PlaceFixture(g,Game.Guard,4,3.2f)
            };
            PlaceFixture(g,Game.Bark,3,6.5f);
            var charge=PlaceFixture(g,Game.Burst,4,3.5f);
            charge.wait=15;
            ResetEffects(g);
            var camera=UnityEngine.Object.FindAnyObjectByType<Camera>();
            var order=new string[5];var lastSeen=new string[5];
            var released=new int[5];var arms=new int[5];var deaths=new int[5];
            var trace=new StringBuilder("tick,row,card,unit,hp,hits,stage,clip,armorDrops,armDrops,falls\n");
            for(int t=1;t<=123;t++){
                if((t&1)==1)foreach(var u in targets)if(u.hp>0)
                    g.shots.Add(new Shot{id=g.nextId++,card=Game.Pod,row=u.row,x=u.x-.22f});
                g.Step(null,null);CaptureEffects(g);yield return render;
                var layers=GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled&&r.sprite!=null).ToArray();
                bool capture=false;
                foreach(var u in targets){
                    int i=u.row;
                    var events=g.events.Where(e=>e.tick==t&&e.unitId==u.id).ToArray();
                    int hits=events.Count(e=>e.type=="hit");
                    var pieces=remnants.Where(r=>r.row==i&&r.tick==t).ToArray();
                    released[i]+=pieces.Count(r=>r.kind=="pail"||r.kind=="frame");
                    arms[i]+=pieces.Count(r=>r.kind=="sleeve");
                    if(events.Any(e=>e.type=="fall")){
                        AssertStep(deaths[i]==0&&pieces.Count(r=>r.kind==(i==4?"topple":"collapse"))==1,"one lethal body event row "+i);
                        deaths[i]=t;
                    }
                    if(i==4&&t==15)AssertStep(hits==2&&u.hp==0&&pieces.Length==1&&pieces[0].kind=="topple","blast survivor finished by pea in same tick");
                    if(i==4&&u.hp<=0){
                        if(t==15)AssertStep(layers.Any(r=>r.sprite.texture==art.pieces["guard1"]),"retain dented bucket on same-tick fatal impact");
                        if(t==15)trace.AppendLine($"{t},5,{u.card},{u.id},0,{hits},Topple,guard1,0,0,1");
                        continue;
                    }
                    string state,id;Texture2D texture;Picture pic;
                    if(u.hp>0){
                        var stage=Appearance(u.card,u.hp,u.maxHp);
                        state=stage.ToString();id=Game.Cards[u.card].id+(u.wait>0?"_eat":"");
                        int wear=MarchLayer(u,ref id);pic=art[id];texture=art.Surface(id,wear,false);
                        id+=wear>0?wear.ToString():"";
                    }else{
                        int age=t-deaths[i];
                        if(age>17)continue;
                        state=age<7?"HeadOff":"Falling";id=age<7?"headless":"fall";
                        pic=art[id];texture=age<7?art.pieces["headless1"]:pic.image;
                        if(age<7&&!layers.Any(r=>r.sprite.texture==art["tumble"].image&&
                            Mathf.Abs(ProjectAnchor(camera,r,art["tumble"]).y-(MarchFeet(i)-6))<1))throw new Exception("missing head row "+i);
                    }
                    if(!layers.Any(r=>r.sprite.texture==texture&&Mathf.Abs(ProjectAnchor(camera,r,pic).y-MarchFeet(i))<1))
                        throw new Exception("missing rendered "+id+" row "+i+" tick "+t);
                    if(state!=lastSeen[i]){
                        order[i]+=(lastSeen[i]==null?"":">")+state;
                        Debug.Log($"STAGE {t} row={i+1} hp={u.hp} state={state} clip={id}");
                        lastSeen[i]=state;capture=true;
                    }
                    trace.AppendLine($"{t},{i+1},{u.card},{u.id},{u.hp},{hits},{state},{id},{released[i]},{arms[i]},{(deaths[i]>0?1:0)}");
                }
                if(capture)Capture("stages-"+t.ToString("D3"));
            }
            File.WriteAllText(Path.Combine(folder,"stages.csv"),trace.ToString());
            for(int i=0;i<4;i++){
                bool armored=i==1||i==2;
                string expected=(armored?"Sound>Dent>Split>":"")+"Bare>Sleeve>HeadOff>Falling";
                AssertStep(order[i]==expected&&released[i]==(armored?1:0)&&arms[i]==1&&deaths[i]>0,
                    "rendered lane "+(i+1)+" "+order[i]+" with unique drops");
            }
            AssertStep(g.zombies.Count==0&&g.plantKills==5&&remnants.Count==0,"end of ordinary tails");
            var walker=PlaceFixture(g,Game.Walker,1,5.5f);
            var door=PlaceFixture(g,Game.Brute,2,5.5f);
            var edge=PlaceFixture(g,Game.Walker,0,7.01f);
            PlaceFixture(g,Game.Burst,1,5.5f).wait=1;
            ResetEffects(g);g.Step(null,null);CaptureEffects(g);yield return render;
            AssertStep(walker.hp==0&&door.hp==460&&edge.hp==160&&remnants.Count(r=>r.kind=="burn")==1&&
                !remnants.Any(r=>r.kind=="collapse"||r.kind=="sleeve"),"real 3x3 burst, shield survives, outside tile intact");
            AssertStep(GetComponentsInChildren<SpriteRenderer>().Any(r=>r.enabled&&r.sprite.texture==art["burn"].image),"burn sprite on the lawn");
            Capture("stages-blast");
            for(int n=0;n<8;n++){g.Step(null,null);CaptureEffects(g);yield return render;}
            Capture("stages-burn");
            var others=new[]{PlaceFixture(g,Game.Dash,0,3.2f),PlaceFixture(g,Game.Drum,2,3.2f),PlaceFixture(g,Game.Hop,4,3.2f)};
            ResetEffects(g);
            for(int step=1;step<=18;step++){
                foreach(var u in others)if(u.hp>0)g.shots.Add(new Shot{id=g.nextId++,card=Game.Pod,row=u.row,x=u.x-.22f});
                g.Step(null,null);CaptureEffects(g);yield return render;
                if(step==18)Capture("stages-costume-fall");
                foreach(var u in others){
                    int i=u.row;
                    if(u.hp>0){
                        var pic=art[Game.Cards[u.card].id];
                        if(!GetComponentsInChildren<SpriteRenderer>().Any(r=>r.enabled&&r.sprite.texture==pic.image))
                            throw new Exception("missing specific walk "+u.card);
                    }
                    if(g.events.Any(e=>e.tick==g.tick&&e.type=="fall"&&e.unitId==u.id)){
                        AssertStep(remnants.Count(r=>r.row==i&&r.kind=="topple"&&r.finalClip==Game.Cards[u.card].id&&r.tick==g.tick)==1&&
                            GetComponentsInChildren<SpriteRenderer>().Any(r=>r.enabled&&r.sprite.texture==art[Game.Cards[u.card].id].image&&
                            Mathf.Abs(ProjectAnchor(camera,r,art[Game.Cards[u.card].id]).y-MarchFeet(i))<1),"own costume fall / card "+u.card+" tick "+g.tick);
                        Capture("stages-own-"+u.card);
                    }
                }
            }
            AssertStep(others.All(z=>z.hp==0),"three non-armored special types observed");
            var protectedDoor=PlaceFixture(g,Game.Brute,1,0);
            ResetEffects(g);
            // Exclude earlier debris from the independent gate scenario.
            g.Step(null,null);CaptureEffects(g);yield return render;
            AssertStep(!g.gates[1]&&protectedDoor.hp==0&&remnants.Count==1&&remnants[0].kind=="topple"&&remnants[0].finalClip=="brute"&&remnants[0].layer==0&&
                GetComponentsInChildren<SpriteRenderer>().Any(r=>r.enabled&&r.sprite.texture==art["brute"].image),
                "instant gate kill does not synthesize armor and arm drops");
            Capture("stages-gate");
            // A normal walker need not lose its arm before the mower intercepts it.
            // Put two walkers in the same sweep: one intact, one with an observed arm loss.
            const int armRow=4;
            AssertStep(g.gates[armRow],"fresh gate for arm continuity");
            var wounded=PlaceFixture(g,Game.Walker,armRow,4.6f);
            ResetEffects(g);
            for(int n=0;n<4;n++){
                g.shots.Add(new Shot{id=g.nextId++,card=Game.Pod,row=armRow,x=wounded.x-.22f});
                g.Step(null,null);CaptureEffects(g);yield return render;
            }
            AssertStep(wounded.hp==104&&remnants.Count(r=>r.row==armRow&&r.kind=="sleeve")==1,
                "four real pea hits produced one arm drop before interception");
            var intact=PlaceFixture(g,Game.Walker,armRow,0f);
            ResetEffects(g); // Register both last live poses; do not guess wear from fatal hp=0.
            g.Step(null,null);CaptureEffects(g);yield return render;
            var deathsNow=g.events.Where(e=>e.tick==g.tick&&e.type=="fall").ToArray();
            AssertStep(!g.gates[armRow]&&intact.hp==0&&wounded.hp==0&&
                deathsNow.Count(e=>e.unitId==intact.id)==1&&deathsNow.Count(e=>e.unitId==wounded.id)==1&&
                !remnants.Any(r=>r.row==armRow&&r.tick==g.tick&&r.kind=="sleeve"),
                "one gate sweep, two deaths, no invented arm drops");
            var headlessPic=art["headless"];
            var renderers=GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled&&r.sprite!=null).ToArray();
            foreach(var body in new[]{intact,wounded}){
                int expectedLayer=body==wounded?1:0;
                Texture2D expectedSkin=expectedLayer==0?headlessPic.image:art.pieces["headless1"];
                AssertStep(remnants.Count(r=>r.row==armRow&&r.tick==g.tick&&r.kind=="collapse"&&
                    Mathf.Abs(r.x-body.x)<.001f&&r.layer==expectedLayer)==1&&
                    renderers.Any(r=>r.sprite.texture==expectedSkin&&Vector2.Distance(ProjectAnchor(camera,r,headlessPic),
                        new Vector2(ApproachX(body.row,body.x),MarchFeet(body.row)))<2f),
                    "gate: rendered last live arm state "+expectedLayer+" at the correct walker");
            }
            Capture("stages-gate-arm-continuity");
            // Use actual pea and frost collisions, then intercept the chilled eaters
            // with a second unit in each lane. Preserve their last rendered costume cuts.
            int[] costumeRows={0,2,3};
            int[] costumeCards={Game.Guard,Game.Brute,Game.Dash};
            var eaters=new Unit[costumeRows.Length];
            for(int n=0;n<eaters.Length;n++){
                int row=costumeRows[n];
                AssertStep(g.gates[row],"fresh gate for costume row "+row);
                PlaceFixture(g,Game.Bark,row,2.5f);
                eaters[n]=PlaceFixture(g,costumeCards[n],row,2.95f);
            }
            ResetEffects(g);
            for(int n=0;n<5;n++){
                foreach(var eater in eaters)g.shots.Add(new Shot{id=g.nextId++,card=n==4?Game.Frost:Game.Pod,
                    row=eater.row,x=eater.x-.22f});
                g.Step(null,null);CaptureEffects(g);yield return render;
            }
            var lastCuts=new Rect[eaters.Length];
            var lastFrames=new int[eaters.Length];
            var clips=new string[eaters.Length];
            var wearLayers=new int[eaters.Length];
            renderers=GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled&&r.sprite!=null).ToArray();
            for(int n=0;n<eaters.Length;n++){
                var eater=eaters[n];
                int row=eater.row;
                AssertStep(eater.hp==Game.Cards[eater.card].hp-4*Game.Cards[Game.Pod].damage-Game.Cards[Game.Frost].damage&&
                    eater.wait>0&&eater.slow==29&&g.events.Any(e=>e.unitId==eater.id&&e.type=="bite"),
                    "actual four pea hits, frost collision and bite row "+row);
                string clip=Game.Cards[eater.card].id+"_eat";
                var pic=art[clip];
                int wear=MarchLayer(eater,ref clip);
                AssertStep(clip==Game.Cards[eater.card].id+"_eat"&&wear==(n==0?(int)Wear.Dent:0),
                    "own protected or special bite clip row "+row);
                clips[n]=clip;wearLayers[n]=wear;
                Texture2D frozenSkin=art.Surface(clip,wear,true);
                AssertStep(frozenSkin!=art.Surface(clip,wear,false),"distinct frozen costume row "+row);
                float phase=Mathf.Clamp01(1-(float)eater.wait/Game.Cards[eater.card].interval);
                int expectedFrame=pic.Frame(phase*pic.length*.001f);
                var live=renderers.FirstOrDefault(r=>r.sprite.texture==frozenSkin&&
                    Vector2.Distance(ProjectAnchor(camera,r,pic),new Vector2(ApproachX(row,eater.x),MarchFeet(row)))<2f);
                AssertStep(live!=null,"visible chilled bite before gate row "+row);
                lastCuts[n]=live.sprite.rect;lastFrames[n]=expectedFrame;
                var cut=new Rect(expectedFrame%pic.cols*pic.w,
                    frozenSkin.height-(expectedFrame/pic.cols+1)*pic.h,pic.w,pic.h);
                AssertStep(lastCuts[n]==cut,"visible bite frame agrees with combat interval row "+row);
            }
            Capture("stages-frozen-costume-before");
            var gateCausers=costumeRows.Select(row=>PlaceFixture(g,Game.Walker,row,0f)).ToArray();
            // Do not reset the pose dictionary: it contains the actual previous sample.
            g.Step(null,null);CaptureEffects(g);yield return render;
            deathsNow=g.events.Where(e=>e.tick==g.tick&&e.type=="fall").ToArray();
            renderers=GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled&&r.sprite!=null).ToArray();
            for(int n=0;n<eaters.Length;n++){
                var eater=eaters[n];int row=eater.row,wear=wearLayers[n];string clip=clips[n];
                var pic=art[clip];var frozenSkin=art.Surface(clip,wear,true);
                AssertStep(!g.gates[row]&&eater.hp==0&&gateCausers[n].hp==0&&
                    deathsNow.Count(e=>e.unitId==eater.id)==1&&deathsNow.Count(e=>e.unitId==gateCausers[n].id)==1&&
                    !remnants.Any(r=>r.row==row&&r.tick==g.tick&&(r.kind=="sleeve"||r.kind=="pail"||r.kind=="frame")),
                    "gate costume scenario: unique deaths and no invented drops row "+row);
                AssertStep(remnants.Count(r=>r.row==row&&r.tick==g.tick&&r.kind=="topple"&&
                    Mathf.Abs(r.x-eater.x)<.001f&&r.finalClip==clip&&r.layer==wear&&r.icy&&r.frame==lastFrames[n])==1&&
                    renderers.Any(r=>r.sprite.texture==frozenSkin&&r.sprite.rect==lastCuts[n]&&
                        Vector2.Distance(ProjectAnchor(camera,r,pic),new Vector2(ApproachX(row,eater.x),MarchFeet(row)))<2f),
                    "gate: retained frozen bite costume, wear and frame row "+row);
            }
            Capture("stages-frozen-costume-after");
            Return(true);yield return render;
            AssertStep(match==null&&!book.hasSave,"discard only test game");
        }
    }
}
#endif