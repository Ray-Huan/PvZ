using System;
using System.Collections.Generic;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        // Presentation only. Nothing here adds units, writes health or schedules combat.
        enum Wear { Sound,Dent,Split,Bare,Sleeve }
        static string NutSkin(Unit u)=>u.hp*3<=u.maxHp?"bark2":u.hp*3<=u.maxHp*2?"bark1":"bark";
        static Wear Appearance(int card,int hp,int maxHp){
            int body=Game.Cards[Game.Walker].hp;
            if((card==Game.Guard||card==Game.Brute)&&hp>body){
                int left=hp-body,extra=maxHp-body;
                return left*3>extra*2?Wear.Sound:left*3>extra?Wear.Dent:Wear.Split;
            }
            if(card==Game.Guard||card==Game.Brute||card==Game.Walker)
                return hp*3>body*2?Wear.Bare:Wear.Sleeve;
            return Wear.Sound;
        }
        struct Pose {
            public Wear stage;
            public bool biting,jumped,icy;
            public int biteLeft;
            public float from,x,stride,jumpStart;
            public Pose(Unit z){
                stage=Appearance(z.card,z.hp,z.maxHp);biting=z.wait>0;jumped=z.jumped;
                icy=z.slow>0;biteLeft=z.wait;
                from=x=jumpStart=z.x;stride=z.id*.487f;
            }
        }
        struct Remnant {
            public string kind;
            public int row,tick;
            public float x;
            public bool biting,scorched;
            public string finalClip;
            public int layer,frame;
            public bool icy;
        }
        readonly Dictionary<int,Pose> poses=new Dictionary<int,Pose>();
        readonly List<Remnant> remnants=new List<Remnant>();
        const float FinalFrames=2.24f,HeadlessSeconds=.64f;
        double endedAt=-1,showUntil=-1;
        bool ShowingTail {get{return match!=null&&!match.Live&&Now<showUntil;}}
        float RenderTail(Game g){
            if(g.winner==0||endedAt<0)return Mathf.Clamp01(sim*10);
            return Mathf.Max(0,(float)(Now-endedAt)*10);
        }
        void ResetEffects(Game g){
            poses.Clear();remnants.Clear();endedAt=showUntil=-1;
            ResetTrails(g);
            foreach(var z in g.zombies)poses[z.id]=new Pose(z);
        }
        void Drop(string kind,int tick,int row,float x,bool biting=false,int layer=0){
            remnants.Add(new Remnant{kind=kind,tick=tick,row=row,x=x,biting=biting,layer=layer});
        }
        void Shed(Wear before,Wear after,int card,int tick,int row,float x,bool biting){
            if(before<Wear.Bare&&after>=Wear.Bare&&(card==Game.Guard||card==Game.Brute))
                Drop(card==Game.Guard?"pail":"frame",tick,row,x);
            if(before<Wear.Sleeve&&after==Wear.Sleeve)
                Drop("sleeve",tick,row,x,biting);
        }
        // PlantPhase applies each burst before resolving projectiles. A later pea or
        // mower can kill a survivor in the same tick without burning that unit.
        static bool BurstKilled(Game g,Fx fall){
            int blasts=0,hits=0;
            foreach(var e in g.events){
                if(ReferenceEquals(e,fall))break;
                if(e.tick!=fall.tick)continue;
                if(e.type=="gate"&&e.row==fall.row)return false;
                if(e.type=="hit"&&e.unitId==fall.unitId)hits++;
                if(e.type=="burst"&&Math.Abs(e.row-fall.row)<=1&&Math.Abs((int)e.x-(int)fall.x)<=1)blasts++;
            }
            return blasts>0&&hits==blasts;
        }
        int LastCostumeFrame(Game g,Fx fall,Pose pose,bool tracked,ref string clip){
            // DrawUnit uses the recent jump event before any bite or walk clip.
            // The last completed simulation sample is fall.tick-1, not the lethal tick.
            int card=fall.card;
            if(tracked&&card==Game.Hop){
                int jump=99;
                foreach(var ev in g.events){
                    if(ev.unitId!=fall.unitId||ev.tick>=fall.tick)continue;
                    if(ev.type=="jump")jump=fall.tick-1-ev.tick;
                    else if(ev.type=="spawn"||ev.type=="move")jump=99;
                }
                if(jump>=0&&jump<9){
                    bool rising=jump<5;
                    clip=rising?"hop_jump":"hop_land";
                    int count=art[clip].ms.Length;
                    return Mathf.Clamp((int)((rising?jump/5f:(jump-5)/4f)*count),0,count-1);
                }
            }
            if(tracked&&pose.biting)clip+="_eat";
            else if(tracked&&card==Game.Hop&&pose.jumped)clip="hop_walk";
            var pic=art[clip];
            float time=pose.stride;
            // Match DrawUnit at part=0: use the bite interval, not the walk clock.
            if(tracked&&pose.biting)
                time=Mathf.Clamp01(1-(float)pose.biteLeft/Game.Cards[card].interval)*pic.length*.001f;
            return pic.Frame(time);
        }
        void CaptureEffects(Game g){
            CaptureTrails(g);
            for(int i=remnants.Count-1;i>=0;i--)if(g.tick-remnants[i].tick>=23)remnants.RemoveAt(i);
            foreach(var e in g.events){
                if(e.tick!=g.tick||e.card<Game.Walker)continue;
                if(e.type=="dig"){poses.Remove(e.unitId);continue;}
                if(e.type!="fall")continue;
                bool tracked=poses.TryGetValue(e.unitId,out var pose);poses.Remove(e.unitId);
                bool blast=BurstKilled(g,e);
                // Only observed live transitions shed equipment or limbs. An instant kill
                // does not prove that either was removed by ordinary projectile damage.
                bool armor=e.card==Game.Guard||e.card==Game.Brute;
                if(e.card==Game.Walker||(armor&&tracked&&pose.stage>=Wear.Bare))
                    Drop(blast?"burn":"collapse",g.tick,e.row,e.x,pose.biting,
                        tracked&&pose.stage==Wear.Sleeve?1:0);
                else{
                    // No dedicated death sheets exist for these costumes. Keep the
                    // same actor, including an intact shield at a sudden interception.
                    string clip=Game.Cards[e.card].id;
                    int frame=LastCostumeFrame(g,e,pose,tracked,ref clip);
                    remnants.Add(new Remnant{kind="topple",tick=g.tick,row=e.row,x=e.x,finalClip=clip,
                        layer=armor?(int)pose.stage:0,frame=frame,icy=tracked&&pose.icy,scorched=blast});
                }
            }
            foreach(var u in g.zombies){
                Pose before;var now=new Pose(u);
                if(poses.TryGetValue(u.id,out before)){
                    bool jumped=u.jumped&&!before.jumped;
                    now.jumpStart=jumped?before.x:before.jumpStart;
                    if(u.relocated==g.tick)now.jumpStart=u.x;
                    else if(!jumped)now.from=before.x;
                    now.stride=before.stride+(u.slow>0?.065f:.1f);
                    Shed(before.stage,now.stage,u.card,g.tick,u.row,u.x,now.biting);
                }
                poses[u.id]=now;
            }
#if GARDEN_TEST
            motionTrace?.Invoke(g);
#endif
            if(g.winner!=0){
                endedAt=Now;
                showUntil=endedAt+(g.tick>=g.seconds*Game.TicksPerSecond?.48:0);
                foreach(var piece in remnants)
                    showUntil=Math.Max(showUntil,endedAt+FinalFrames-(g.tick-piece.tick)*.1);
            }
        }
        int MarchLayer(Unit u,ref string key){
            var wear=Appearance(u.card,u.hp,u.maxHp);
            int layer=0;
            if(wear>=Wear.Bare){
                key=u.wait>0?"walker_eat":"walker";
                if(wear==Wear.Sleeve)layer=1;
            }else if(wear==Wear.Dent||wear==Wear.Split)layer=(int)wear;
            return layer;
        }
        void PaintDebris(int row){
            foreach(var e in remnants){
                if(e.row!=row)continue;
                float age=(fieldTick-e.tick)*.1f;
                if(age<0||age>FinalFrames)continue;
                float x=ApproachX(e.row,e.x),y=MarchFeet(e.row);
                if(e.kind=="topple"){
                    var pic=art[e.finalClip];
                    float phase=Mathf.Clamp01(age/.62f);
                    float turn=phase*phase*(2-phase);
                    float angle=(x>W-160?-1:1)*(78*turn-5*Mathf.Sin(phase*Mathf.PI));
                    float fade=Mathf.Clamp01((1.38f-age)*2.3f);
                    field.Tile(art.shadow,Centred(x+Mathf.Sign(angle)*34*turn,y-3,85+22*turn,18),.72f*fade);
                    field.Frame(pic,x,y-turn*17,MarchScale(pic,row),e.frame,fade,
                        art.Surface(e.finalClip,e.layer,e.icy),e.scorched?C(Deep,.8f*fade):default,angle);
                    continue;
                }
                if(e.kind=="burn"){
                    float phase=Mathf.Clamp01(age/1.48f);
                    var p=art[e.kind];
                    field.Frame(p,x,y,p.scale*MarchZoom,(int)(p.ms.Length*phase),Mathf.Clamp01((1.62f-age)*4));
                    continue;
                }
                if(e.kind=="collapse"){
                    float fade=Mathf.Clamp01((FinalFrames-age)*2.6f);
                    field.Tile(art.shadow,new Rect(x-44,y-9,88,17),fade*.8f);
                    if(age<HeadlessSeconds){
                        const string id="headless"; // Never continue the bite pose after decapitation.
                        var p=art[id];
                        field.Frame(p,x-9*age,y,p.scale*MarchZoom,p.Frame(age*1.45f),1,art.Surface(id,e.layer,false));
                    }else{
                        float phase=Mathf.Clamp01((age-HeadlessSeconds)/1.19f);
                        var p=art["fall"];
                        field.Frame(p,x-6,y,p.scale*MarchZoom,Mathf.FloorToInt(phase*p.ms.Length),fade);
                    }
                    if(age<1.47f){
                        var p=art["tumble"];
                        field.Frame(p,x+Mathf.SmoothStep(0,22,age/.55f),y-6,p.scale*MarchZoom,
                            Mathf.FloorToInt(age/1.12f*p.ms.Length),Mathf.Clamp01((1.47f-age)*3.2f));
                    }
                    continue;
                }
                float k=Mathf.Clamp01(age/.94f);
                float alpha=Mathf.Clamp01((1.22f-age)*3.8f);
                if(alpha<=0)continue;
                var image=art.pieces[e.kind];
                float zoom=MarchZoom/1.04f;
                if(e.kind=="pail"){
                    field.Tile(art.shadow,new Rect(x+80*k-34,y-7,46,10),k*alpha);
                    field.Tile(image,Centred(x+80*k-11,y-Mathf.Lerp(101*zoom,16,k*k)-26*Mathf.Sin(Mathf.PI*k),45*zoom,46*zoom),alpha,195*k);
                }else if(e.kind=="frame"){
                    float lean=Mathf.SmoothStep(0,1,k);
                    field.Tile(art.shadow,new Rect(x-67+91*lean,y-8,92,13),lean*alpha);
                    field.Tile(image,Centred(x-21+91*lean,y-Mathf.Lerp(48*zoom,13,lean),44*zoom,88*zoom),alpha,88*lean);
                }else{
                    float sy=y-(e.biting?51:38)*zoom+36*k*k-17*Mathf.Sin(Mathf.PI*k);
                    field.Tile(image,Centred(x-(e.biting?27:14)-35*k,sy,21*zoom,30*zoom),alpha,-112*k);
                }
            }
        }
    }
}
