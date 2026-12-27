#if GARDEN_TEST
using System;
using System.Linq;
using System.Collections;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        Vector2 ProbePoint(Vector2 p){
            // Sample integer window pixels and use the same letterbox transform as physical input.
            return ToBoard(new Vector2(Mathf.Round(ox+ratio*p.x),Mathf.Round(Screen.height-oy-ratio*p.y)));
        }
        bool Fits(string value,Rect r,int size){
            var extent=Style(size,true,1).CalcSize(new GUIContent(value));
            return extent.x<=r.width&&extent.y<=r.height+1;
        }
        void CheckLawnProjection(bool withWalker){
            var camera=UnityEngine.Object.FindAnyObjectByType<Camera>();
            var layers=GetComponentsInChildren<SpriteRenderer>().Where(r=>r.enabled).ToArray();
            AssertStep(camera!=null&&camera.orthographic&&layers.Length>Game.Rows&&
                layers.All(r=>r.sprite!=null&&r.sharedMaterial.shader.isSupported)&&
                layers.Select(r=>r.sortingOrder).Distinct().Count()==layers.Length,"native layers and shader");
            foreach(int row in Enumerable.Range(0,Game.Rows)){
                Vector2 anchor=new Vector2(CartX(row),Feet(row)-2);
                bool aligned=layers.Where(r=>r.sprite.texture==art["cart"].image).Any(r=>
                    Vector2.Distance(ProjectAnchor(camera,r,art["cart"]),anchor)<.6f);
                AssertStep(aligned,"cart and logical lane "+row);
                AssertStep(MarchFeet(row)>Feet(row)&&MarchFeet(row)<grass.y+(row+1)*rh,"shoes in lane "+row);
            }
            foreach(string key in new[]{"walker","guard","brute","dash","hop","drum"}){
                Picture p=art[key];
                AssertStep(MarchFeet(0)-(p.anchorY-p.top)*MarchScale(p,0)>=PlantTray+1,
                    "top row clears tray "+key);
            }
            AssertStep(Mathf.Approximately(MarchScale(art["hop"],0),MarchScale(art["hop_jump"],0))&&
                Mathf.Approximately(MarchScale(art["hop"],0),MarchScale(art["hop_land"],0)),"vault scale continuity");
            if(!withWalker)return;
            var walker=art["walker"];
            var visible=layers.FirstOrDefault(r=>r.sprite.texture==walker.image&&
                Mathf.Abs(ProjectAnchor(camera,r,walker).y-MarchFeet(0))<.6f);
            AssertStep(visible!=null&&Mathf.Abs(visible.transform.lossyScale.y-MarchScale(walker,0))<.001f&&
                visible.transform.lossyScale.y>walker.scale*1.04f,"front walker enlarged at measured foot anchor");
        }
        Vector2 ProjectAnchor(Camera camera,SpriteRenderer layer,Picture clip){
            var sprite=layer.sprite;
            var pivot=new Vector2(clip.anchorX,clip.h-clip.anchorY)-sprite.pivot;
            return ToBoard(camera.WorldToScreenPoint(layer.transform.TransformPoint(pivot/sprite.pixelsPerUnit)));
        }
        void CheckToolbar(bool plant){
            var g=match.g;
            int[] prices=g.defense?new[]{50,100,50,175,150,200}:new[]{50,100,50,175,150,200,60,75,105,125,200,110};
            float top=RackTop(plant);
            var total=TotalSlot(plant);
            var line=TotalText(total);
            foreach(var q in new[]{0,1,2,3,399,1999,2000}){
                var text=Whole(q);
                if(text!=(q/4).ToString()||!Fits(text,line,g.defense?TotalSize:29))throw new Exception("total overflow "+text);
            }
            for(int q=0;q<=2000;q++)foreach(int cost in prices)
                if((int.Parse(Whole(q))>=cost)!=(q>=cost*4))throw new Exception("affordability");
            float span=g.defense?ClassicBankWidth:RackW;
            float edge=plant?total.xMax:W-span;
            for(int i=0;i<6;i++){
                int c=plant?i:11-i;
                Rect pkt=g.defense?Well(i):Packet(plant,plant?i:5-i,Game.DefaultSeedSlots);
                Rect pic=PictureSlot(pkt),fee=PriceSlot(pkt);
                var price=prices[c].ToString();
                if(pkt.width>=pkt.height||pic.yMax>=fee.y||fee.yMax>pkt.yMax||pkt.y<top||pkt.yMax>top+(g.defense?BattleTrayH:plant?PlantTray:TrayH)||
                   pkt.x<edge||pkt.xMax>(plant?span:total.x)||fee.center.x!=pkt.center.x||
                   PrintedCost(g,c)!=price||!Fits(price,PriceDigits(fee),PriceSize(pkt))||PriceDigits(fee).xMax>=fee.xMax-StampSize(fee)||pkt.Overlaps(grass))throw new Exception("packet geometry or price "+c);
                edge=pkt.xMax;
                if((plant?match.HumanPlant:match.HumanZombie)&&!zones.Any(z=>z.key=="card"+c&&z.rect==pkt))throw new Exception("hit "+c);
            }
            var tool=ToolSlot(0,top);var glove=ToolSlot(1,top);
            var track=Track(g.defense);
            var flags=new Rect(track.x-7,track.y-23,track.width+14,track.height+32);
            bool separated=plant?tool.x>span&&tool.xMax<glove.x:tool.xMax<W-span&&glove.xMax<tool.x;
            AssertStep(separated&&glove.yMax<=top+TrayH&&!flags.Overlaps(grass)&&
                (g.defense?flags.y>glove.yMax+ShortcutGap+ShortcutH:flags.x>glove.xMax)&&
                flags.yMax<(g.defense?H:H-TrayH)&&flags.xMax<=W&&flags.y>=grass.yMax,
                (plant?"plant":"zombie")+" card art, fee text and total fit / tools and flags clear");
        }
        IEnumerator LayoutProbe(){
            string name="window-"+Screen.width+"x"+Screen.height;
            foreach(var frame in ProbeNavigate("atlas"))yield return frame;
            for(int i=0;i<Game.Cards.Length;i++){
                if(i==6){Click("dismiss");yield return render;}
                if(i%6==0){Click(i<6?"plants":"zombies");yield return render;}
                Click("unit"+i);yield return render;
                if(guideCard!=i||art[Game.Cards[i].id].image==null)throw new Exception("atlas "+i);
                if(i==3||i==11)Capture(name+"-unit"+i);
            }
            AssertStep(guideCard==11,"opened all 12 entries");
            for(int card=0;card<Game.Cards.Length;card++){
                if(tips[card].Any(s=>!Fits(s,new Rect(0,0,324,29),17)))throw new Exception("guide description "+card);
            }
            AssertStep(tips.Length==Game.Cards.Length,"guide description lengths");
            Click("dismiss");yield return render;
            Click("dismiss");yield return render;
            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            var g=match.g;
            CheckToolbar(true);
            CheckLawnProjection(false);
            AssertStep(match.HumanPlant&&g.Money(true)==600&&zones.Any(z=>z.key=="menu")&&
                !zones.Any(z=>z.key=="pause"||z.key=="settings"||z.key=="speed"||z.key=="details"||z.key=="leave"),"only menu outside tray / sun 150");
            Click("card5");AssertStep(selected==-3,"double shooter unaffordable");
            Click("card1");Cell(0,0);
            while(g.tick<2)yield return render;
            AssertStep(g.plantEnergy==50&&g.plants[0].col==0,"pea -100");
            Click("glove");Cell(0,0);Cell(4,8);
            while(g.tick<4)yield return render;
            AssertStep(g.plants[0].row==4&&g.plants[0].col==8&&g.plantEnergy==25,"glove first to last cell");
            Click("dig");Cell(4,8);
            while(g.tick<6)yield return render;
            AssertStep(g.plants.Count==0&&g.plantEnergy==50,"shovel +25");
            Click("card2");Cell(2,3);
            while(g.tick<8)yield return render;
            Click("menu");yield return render;
            int frozen=g.tick;Capture(name+"-menu");
            Click("settings");yield return render;Click("dismiss");yield return render;
            AssertStep(panel==Sheet.GameMenu&&g.tick==frozen,"settings to frozen menu");
            AssertStep(match.paused&&panel==Sheet.GameMenu&&!RunClock,"explicit pause in menu");
            Click("dismissMenu");yield return render;
            AssertStep(!match.paused&&panel==Sheet.None&&RunClock,"resume directly from menu");
            Click("menu");yield return render;ClickSpeed(3);Click("dismissMenu");yield return render;
            AssertStep(RunClock&&match.speed==3,"resume 3x");
            var track=Track(true);
            float lastX=Front(track,Phase(g)),first=lastX;
            Capture(name+"-start");
            AssertStep(FlagLift(g,1,0)==0,"flag waiting");
            int checkedFlags=0;
            foreach(int seconds in new[]{120,180,240,300})for(int waves=2;waves<=6;waves++){
                var clock=new Game(1,seconds,waves,false,0,Game.NearestSun);
                for(int i=1;i<=waves;i++){
                    int end=i*seconds*Game.TicksPerSecond/waves;
                    clock.tick=end-1;
                    if(FlagLift(clock,i,.99f)!=0)throw new Exception("flag before marker");
                    clock.tick=end;
                    if(FlagLift(clock,i,0)!=0||FlagLift(clock,i,2)!=.5f||FlagLift(clock,i,4)!=1||
                        Math.Abs(Front(track,Phase(clock))-Front(track,(float)i/waves))>.01f)throw new Exception("flag marker "+i);
                    ++checkedFlags;
                }
            }
            AssertStep(checkedFlags==80,"20 duration / wave combinations, 80 flags aligned");
            int samples=0;
            while(g.tick<669&&match.Live){
                yield return render;
                float x=Front(track,Phase(g));
                if(x>lastX||x<track.x||x>track.xMax)throw new Exception("reversed progress");
                if(x<lastX)samples++;
                lastX=x;
            }
            AssertStep(samples>25&&first-lastX>150&&g.wave==2,"right to left / growing trail frames="+samples+" first="+first+" now="+lastX);
            AssertStep(FlagLift(g,1,0)==1&&FlagLift(g,2,0)==0,"only reached flag raised");
            Capture(name+"-late");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave,"return to lobby");
            foreach(var frame in ProbeNavigate("duel"))yield return frame;Click("right-");Click("right-");Click("right-");yield return render;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(match.HumanZombie&&match.g.zombieEnergy==210,"zombie controls / 210");
            CheckToolbar(true);CheckToolbar(false);
            Click("card11");Cell(4,8);
            while(match.g.tick<3)yield return render;
            var z=match.g.zombies.Last();
            AssertStep(z.card==11&&z.x>9&&z.row==4&&match.g.zombieEnergy==100,"leftmost flag -110 / road only");
            Click("glove");mouse=ProbePoint(new Vector2(X(z.x),Feet(4)-18));Tap(mouse);
            Click("menu");yield return render;Click("dismissMenu");yield return render;
            AssertStep(held==0&&selected==-3&&match.g.zombieMoveQ==0,"cancel without charge");
            Click("glove");mouse=ProbePoint(new Vector2(X(z.x),Feet(4)-18));Tap(mouse);
            var boundary=ProbePoint(new Vector2(X(z.x),Feet(0)-18));
            var road=ProbePoint(new Vector2(X(Game.Road),Feet(0)-18));
            var beyond=boundary-Vector2.right*(2/ratio);
            AssertStep(Destination(z,boundary).x==-1&&Destination(z,road).x==Game.Road&&
                match.g.Invalid(false,Destination(z,beyond))!="","rounded left and right / beyond refused");
            mouse=boundary;Tap(mouse);
            while(match.g.tick<6)yield return render;
            AssertStep(z.row==0&&match.g.zombieMoveQ==110&&Game.Amount(match.g.Money(false))=="72.5","zombie move -27.5");
            AssertStep(Whole(match.g.Money(false))=="72"&&match.g.zombiePart==2,"integer display retains hidden half");
            Capture(name+"-both");
            Click("dig");mouse=ProbePoint(new Vector2(X(z.x),Feet(0)-18));Tap(mouse);
            while(match.g.tick<9)yield return render;
            AssertStep(match.g.Own(false,z.id)==null&&match.g.zombieRefundQ==110,"zombie +27.5");
            Click("menu");yield return render;Click("leave");yield return render;Click("giveUp");yield return render;
            AssertStep(match==null&&!book.hasSave,"exit clean");
        }
    }
}
#endif
