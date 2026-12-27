#if GARDEN_TEST
using System;
using System.IO;
using System.Text;
using System.Collections;
using System.Globalization;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        // This setup is excluded from the playable build. After setup only Game.Step can hit or move units.
        Action<Game> motionTrace;
        static Unit PlaceFixture(Game g,int card,int row,float x){
            var u=new Unit{id=g.nextId++,card=card,row=row,col=(int)x,x=x,price=g.Cost(card),
                hp=Game.Cards[card].hp,maxHp=Game.Cards[card].hp};
            (card<Game.Walker?g.plants:g.zombies).Add(u);
            return u;
        }
        // Real burst, mower and damage sequences are covered by StageProbe.
        IEnumerator MotionProbe(){

            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            Game g=match.g;
            AssertStep(g.defense&&match.HumanPlant&&match.speed==1&&!match.Metered&&g.tick==0,"fixture on empty lawn, offline 1x");
            var targets=new[]{
                PlaceFixture(g,Game.Walker,0,7.8f),PlaceFixture(g,Game.Guard,1,7.8f),
                PlaceFixture(g,Game.Brute,2,7.8f),PlaceFixture(g,Game.Walker,3,6.95f),
                PlaceFixture(g,Game.Brute,4,7.8f)
            };
            PlaceFixture(g,Game.Pod,0,1.5f);
            PlaceFixture(g,Game.Repeat,1,1.5f);PlaceFixture(g,Game.Pod,1,2.5f);
            for(int c=0;c<3;c++)PlaceFixture(g,Game.Repeat,2,c+.5f);
            PlaceFixture(g,Game.Pod,2,3.5f);
            PlaceFixture(g,Game.Bark,3,6.5f);PlaceFixture(g,Game.Repeat,3,2.5f);
            g.shots.Add(new Shot{id=g.nextId++,card=Game.Frost,row=4,x=7.48f});
            ResetEffects(g);
            var path=Directory.CreateDirectory(Path.Combine(folder,"Motion-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"))).FullName;
            var frameLog=new StringBuilder("frame,tick,wallSeconds,gameSeconds\n");
            var trace=new StringBuilder("tick,row,unit,card,hp,maxHp,x,step,slow,biting,stage,effects\n");
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var phases=new string[5];var prior=new string[5];var xs=new float[5];
            bool doorReleased=false,bucketReleased=false,biting=false,iced=false,normal=false;
            int lastTick=-1;var death=new int[5];var arms=new bool[5];
            motionTrace=board=>{
                if(board.tick!=lastTick+1)throw new Exception("missing tick");
                lastTick=board.tick;
                for(int row=0;row<5;row++){
                    Unit u=targets[row];
                    string label=u.hp>0?Appearance(u.card,u.hp,u.maxHp).ToString():"Dead";
                    float step=board.tick==0?0:xs[row]-u.x;xs[row]=u.x;
                    string pieces="";
                    foreach(var part in remnants)if(part.row==row&&part.tick==board.tick){
                        pieces+=part.kind+" ";
                        if(part.kind=="sleeve")arms[row]=true;
                        if(part.kind=="collapse")death[row]=board.tick;
                        if(part.kind=="frame"&&row==2)doorReleased=true;
                        if(part.kind=="pail"&&row==1)bucketReleased=true;
                    }
                    if(prior[row]!=label){
                        phases[row]+=(prior[row]==null?"":">")+label;
                        prior[row]=label;
                        Debug.Log("GARDEN_POSE tick="+board.tick+" lane="+(row+1)+" hp="+u.hp+" "+label+" "+pieces);
                    }
                    trace.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6:F5},{7:F5},{8},{9},{10},{11}\n",
                        board.tick,row+1,u.id,u.card,u.hp,u.maxHp,u.x,step,u.slow,u.wait>0,label,pieces.Trim());
                    if(board.tick==0||u.hp==0)continue;
                    if(row==3)biting|=u.wait>0&&label=="Sleeve";
                    if(row==2&&Math.Abs(step-.017f)>.00001f)throw new Exception("door movement changed at "+board.tick);
                    if(row==4){
                        if(Math.Abs(step-(board.tick<=30?.0102f:.017f))>.00001f||u.slow!=Math.Max(0,30-board.tick))
                            throw new Exception("unexpected freeze at "+board.tick);
                        bool cold=art.Surface("brute",0,u.slow>0)!=art["brute"].image;
                        iced|=cold&&board.tick==1;normal|=!cold&&board.tick==30;
                    }
                }
            };
            motionTrace(g);
            int n=0;sim=0;begin=last=Now;
            double next=begin;
            while(g.tick<184){
                yield return render;
                double time=Now;
                if(time<next&&g.tick<184)continue;
                next=Math.Max(time,next+.05);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(path,"frame"+n.ToString("D4")+".jpg"),image.EncodeToJPG(94));
                frameLog.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2:F6},{3:F6}\n",n++,g.tick,time-begin,g.tick*.1+sim);
            }
            motionTrace=null;Destroy(image);
            File.WriteAllText(Path.Combine(path,"frames.csv"),frameLog.ToString());
            File.WriteAllText(Path.Combine(path,"trace.csv"),trace.ToString());
            Debug.Log("GARDEN_MOTION "+Path.GetFileName(path)+" tick="+g.tick+" frames="+n+" wall="+(Now-begin));
            for(int i=0;i<4;i++){
                string expected=(i==1||i==2?"Sound>Dent>Split>":"")+"Bare>Sleeve>Dead";
                AssertStep(phases[i]==expected&&arms[i]&&death[i]>0&&g.tick-death[i]>=23,"lane "+(i+1)+" "+phases[i]+" collapse at "+death[i]);
            }
            AssertStep(g.plantKills==4&&doorReleased&&bucketReleased&&biting,"4 kills / pail and door detach / single arm bite / no door pause");
            AssertStep(iced&&normal&&targets[4].hp==688,"screen door chilled 30 steps then normal");
            AssertStep(n>=184&&Math.Abs(Now-begin-g.tick*.1)<.6,"wall and 1x clock");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave,"discard isolated fixture");
        }
    }
}
#endif
