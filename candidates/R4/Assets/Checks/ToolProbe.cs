#if GARDEN_TEST
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        // 只给受控检查包提供板面坐标。实际绘制仍经过 Resize、OnGUI 和整像素换算。
        Vector2? probePointer;
        void HoverTool(float col,int row,float offsetX=0,float offsetY=0){
            probePointer=new Vector2(X(col)+offsetX,Feet(row)-38+offsetY);
            mouse=ProbePoint(probePointer.Value);
        }
        bool ToolsResting=>!ToolActive&&selected==-3&&held==0&&!dragging;
        bool HasToolZones=>zones.Any(z=>z.key=="glove"||z.key=="dig");
        Color32[] ToolPixels(Rect area){
            var r=new Rect(Mathf.Round(ox+area.x*ratio),Mathf.Round(Screen.height-oy-area.yMax*ratio),
                Mathf.Round(area.width*ratio),Mathf.Round(area.height*ratio));
            var tex=new Texture2D((int)r.width,(int)r.height,TextureFormat.RGB24,false);
            tex.ReadPixels(r,0,0);tex.Apply();
            var colors=tex.GetPixels32();Destroy(tex);return colors;
        }
        static int PixelDelta(Color32[] before,Color32[] after){
            int changed=0;
            for(int i=0;i<before.Length;i++){
                var a=before[i];var b=after[i];
                if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>65)changed++;
            }
            return changed;
        }
        void CheckToolReplay(){
            var r=match.record;
            AssertStep(JsonUtility.ToJson(r.Audit(false))==JsonUtility.ToJson(match.g),"tool round replays with identical state");
        }
        void PointerButtons(bool down,bool up,bool right){
            if(right){CancelPointer();return;}
            if(down)BattlePointer(EventType.MouseDown,mouse);
            if(up)BattlePointer(EventType.MouseUp,mouse);
        }
        IEnumerator ToolProbe(){
            string dir="tools-"+Screen.width+"x"+Screen.height+"-"+DateTime.UtcNow.Ticks;
            Directory.CreateDirectory(Path.Combine(folder,dir));
            Debug.Log("TOOL_FRAMES "+dir);
            string prefix=dir+Path.DirectorySeparatorChar;
            foreach(var frame in ProbeNavigate("defense"))yield return frame;
            foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            var g=match.g;
            Click("card2");Cell(2,2);
            Click("card0");Cell(2,4);
            while(g.tick<12)yield return render;
            var nut=g.plants.Single(p=>p.card==Game.Bark);
            var flower=g.plants.Single(p=>p.card==Game.Bloom);
            AssertStep(match.HumanPlant&&g.defense&&g.revision==4&&g.plantEnergy==50&&g.plants.Count==2,"A defense seeded through card hotspots / 50 sun");
            HoverTool(3.5f,2,-22);yield return render;Capture(prefix+"01-rest");
            int initialMoves=match.record.moves.Count,initialMoney=g.Money(true);
            Click("glove");HoverTool(2.5f,2);yield return render;
            AssertStep(InspectTool(mouse).source==nut&&SelectionTip(g).Contains("25 阳光"),"hover selects the same nut and quotes before pick");
            Capture(prefix+"02-pick");
            PointerButtons(true,false,false);PointerButtons(false,true,false);
            AssertStep(held==nut.id&&SourceOpacity(nut)==OriginAlpha&&SourceOpacity(flower)==1&&match.player.Count==0,"release after pickup never drops / only source faded");
            HoverTool(3.5f,2,-22);yield return render;Capture(prefix+"03-carry-left");
            var a=InspectTool(mouse);
            Vector2 first=mouse;
            HoverTool(3.5f,2,22,-12);yield return render;Capture(prefix+"04-carry-right");
            var b=InspectTool(mouse);
            AssertStep(a.Allowed&&b.Allowed&&a.action.col==3&&b.action.col==3&&a.action.row==2&&b.action.row==2&&
                mouse.x-first.x>41&&mouse.y<first.y-9&&nut.col==2&&g.Money(true)==initialMoney,"two cursor positions in one target cell / unchanged source");
            PointerButtons(false,false,true);
            yield return render;Capture(prefix+"05-right-cancel");
            AssertStep(ToolsResting&&SourceOpacity(nut)==1&&nut==g.Own(true,nut.id)&&nut.row==2&&nut.col==2&&
                g.Money(true)==initialMoney&&g.plantMoveQ==0&&g.plantRefundQ==0&&match.player.Count==0&&
                match.record.moves.Count==initialMoves,"right button clears carry and ghost / same nut, slot, balance, queue and log");

            Choose(Game.Glove);Cell(2,2);HoverTool(4.5f,2);
            AssertStep(InspectTool(mouse).reason=="目标有植物"&&SelectionTip(g).Contains("目标有植物"),"local occupancy rejection shown before click");
            PointerButtons(true,false,false);yield return render;Capture(prefix+"06-occupied");
            AssertStep(held==nut.id&&g.plants.Count==2&&g.Own(true,flower.id)==flower&&match.player.Count==0&&g.Money(true)==initialMoney&&
                hint.Contains("未扣费"),"occupied target keeps both units and the carry");
            Cell(2,2);
            AssertStep(held==nut.id&&match.player.Count==0,"source cell rejected without cost");
            HoverTool(-.5f,2);PointerButtons(true,false,false);yield return render;
            AssertStep(!InspectTool(mouse).Allowed&&held==nut.id&&match.player.Count==0,"outside lawn ignored");
            GoBack();AssertStep(ToolsResting&&panel==Sheet.None,"Esc cancels before menu");
            Click("glove");Cell(2,2);Click("glove");AssertStep(ToolsResting,"click the selected tray to return tool");
            Choose(Game.Glove);Cell(2,2);OnApplicationFocus(false);
            AssertStep(ToolsResting&&!match.paused&&RunClock,"focus loss cancels a tool without toggling the clock");
            Choose(Game.Glove);Cell(2,2);HoverTool(3.5f,2);PointerButtons(true,false,true);
            AssertStep(ToolsResting&&match.player.Count==0,"simultaneous mouse buttons give priority to cancel");
            Choose(Game.Glove);Cell(2,2);Click("menu");yield return render;
            int t=g.tick;Choose(Game.Glove);yield return render;
            AssertStep(ToolsResting&&g.tick==t&&panel==Sheet.GameMenu&&!HasToolZones,"menu cancels uncommitted carry and freezes offline tick");
            Click("dismissMenu");yield return render;
            Choose(Game.Glove);Cell(2,2);BattleKey(KeyCode.Space);yield return render;
            t=g.tick;Choose(Game.Shovel);Cell(2,2);yield return render;Capture(prefix+"07-paused");
            AssertStep(!RunClock&&g.tick==t&&match.paused&&ToolsResting&&!HasToolZones&&!zones.Any(z=>z.key=="field")&&
                match.player.Count==0&&g.plantMoveQ==0,"explicit pause blocks tools and lawn");
            BattleKey(KeyCode.Space);yield return render;
            Click("glove");Cell(2,2);HoverTool(3.5f,3);PointerButtons(true,false,false);
            AssertStep(ToolsResting&&match.player.Count==1&&match.player.Peek().unit==nut.id&&g.Money(true)==initialMoney,"legal drop queues once and parks glove before settlement");
            while(match.player.Count>0)yield return render;
            AssertStep(nut==g.Own(true,nut.id)&&nut.row==3&&nut.col==3&&g.plantMoveQ==100&&g.plantEnergy==25&&
                match.record.moves.Count==initialMoves+1,"A nut moved once with identity preserved / minus 25");
            Capture(prefix+"08-placed");
            Click("dig");HoverTool(3.5f,3);yield return render;Capture(prefix+"09-dig");
            AssertStep(SelectionTip(g).Contains("返还 25 阳光"),"shovel preview quotes actual refund");
            PointerButtons(false,false,true);
            AssertStep(ToolsResting&&g.plantEnergy==25&&g.plants.Contains(nut)&&match.player.Count==0,"right button cancels shovel without removal");
            Choose(Game.Shovel);Cell(1,0);
            AssertStep(selected==Game.Shovel&&match.player.Count==0,"empty shovel click does not spend or exit");
            Cell(3,3);while(match.player.Count>0)yield return render;
            AssertStep(ToolsResting&&g.Own(true,nut.id)==null&&g.plantRefundQ==100&&g.plantEnergy==50&&
                g.plants.Count==1&&g.plants[0]==flower,"A nut dug / plus 25 / shovel returned");
            Capture(prefix+"10-dug");
            AssertStep(labels.Count>=2&&!labels[0].Overlaps(labels[1]),"rapid move and dig amounts do not overlap");
            while(g.suns.Count==0&&g.tick<110)yield return render;
            AssertStep(zones.Any(z=>z.key.StartsWith("sun")),"collectible sun after drop");
            Click("glove");yield return render;
            AssertStep(!zones.Any(z=>z.key.StartsWith("sun")),"sun cannot consume a tool click");
            PointerButtons(false,false,true);yield return render;
            AssertStep(zones.Any(z=>z.key.StartsWith("sun")),"cancel restores sun collection");
            Click("sun"+g.suns[0].id);
            while(g.tick<110)yield return render;
            // 等开场教学提示结束，右键前后均不暂停。两块空草面用于检测铲子是否真的移动。
            HoverTool(.5f,4);yield return render;
            var tray=ToolSlot(0,RackTop(true),g.SeedSlots);
            var leftPatch=new Rect(mouse.x-10,mouse.y-65,85,87);
            var rightPatch=new Rect(leftPatch.x+2*cw,leftPatch.y,leftPatch.width,leftPatch.height);
            var fullTray=ToolPixels(tray);var leftGrass=ToolPixels(leftPatch);var rightGrass=ToolPixels(rightPatch);
            int beforeCancel=match.record.moves.Count;
            AssertStep(g.plantEnergy==75&&g.plantEarned==25&&hint==""&&RunClock,"one sun collected / 75 before isolated shovel cancel");
            Click("dig");yield return render;Capture(prefix+"11-spade-left");
            int empty=PixelDelta(fullTray,ToolPixels(tray)),before=PixelDelta(leftGrass,ToolPixels(leftPatch));
            HoverTool(2.5f,4);yield return render;Capture(prefix+"12-spade-right");
            int moved=PixelDelta(rightGrass,ToolPixels(rightPatch)),cleared=PixelDelta(leftGrass,ToolPixels(leftPatch));
            AssertStep(empty>220&&before>150&&moved>150&&cleared<10&&hint.Contains("返还")&&RunClock,
                "rendered spade left tray and crossed two grass patches / changed pixels "+empty+","+before+","+moved+" left residue="+cleared);
            PointerButtons(false,false,true);yield return render;Capture(prefix+"13-spade-cancel");
            int restored=PixelDelta(fullTray,ToolPixels(tray)),residue=PixelDelta(rightGrass,ToolPixels(rightPatch));
            AssertStep(restored<10&&residue<10&&hint==""&&RunClock&&ToolsResting&&match.player.Count==0&&match.record.moves.Count==beforeCancel&&
                g.plantEnergy==75&&g.plantRefundQ==100&&g.Own(true,flower.id)==flower&&flower.col==4,
                "right button before pause / 75 still, same sunflower, no hint, tray and grass pixel residue="+restored+","+residue);
            Click("glove");
            // Deterministically model a sun hitbox left over from the last repaint, covering the source.
            // The real flower sun in the failed run consumed the tap before the field ever saw it.
            bool staleSunDispatched=false;
            Vector2 sourcePoint=ProbePoint(new Vector2(X(flower.col+.5f),Feet(flower.row)-38));
            zones.Add(new Hot{key="sun-probe-stale",rect=new Rect(sourcePoint.x-36,sourcePoint.y-36,72,72),
                exec=()=>staleSunDispatched=true});
            Cell(2,4);
            AssertStep(!staleSunDispatched&&held==flower.id&&SourceOpacity(flower)==OriginAlpha&&g.plantEnergy==75&&
                g.plantEarned==25&&g.plantMoveQ==100&&match.player.Count==0&&match.record.moves.Count==beforeCancel,
                "glove source tap bypasses cached sun hotspot / sunflower held, no collection or charge");
            HoverTool(5.5f,2);yield return render;Capture(prefix+"14-flower-carry");
            PointerButtons(false,false,true);yield return render;Capture(prefix+"15-flower-cancel");
            AssertStep(g.plantEnergy==75&&flower.col==4&&ToolsResting&&match.player.Count==0&&match.record.moves.Count==beforeCancel&&
                g.plantMoveQ==100&&RunClock,"sunflower cancel at 75 / same place, no additional charge");
            Choose(Game.Glove);Cell(2,4);Cell(2,5);
            while(match.player.Count>0)yield return render;
            AssertStep(flower.col==5&&g.plantEnergy==50&&g.plantMoveQ==200,"sunflower costs 25 on top of the earlier nut");
            CheckToolReplay();Return(true);yield return render;

            // 双边分别切换两方控制者，费用以工具账目为准，避免把同时发生的收入当作折扣。
            mode=Entrance.Duel;leftChoice=-1;rightChoice=2;sunPlan=Game.LowerSun;
            BeginLegacyProbeRound();yield return render;g=match.g;
            var frost=g.plants.Single(u=>u.card==Game.Frost);
            Click("glove");Cell(1,1);Click("card0");
            AssertStep(selected==Game.Bloom&&held==0&&SourceOpacity(frost)==1,"successful card change releases a previous tool source");
            Choose(Game.Glove);Cell(1,1);Choose(Game.Shovel);
            AssertStep(selected==Game.Shovel&&held==0&&SourceOpacity(frost)==1,"switching tools cannot reuse the previous source");
            Choose(Game.Glove);Cell(1,1);HoverTool(4.5f,0);yield return render;Capture(prefix+"16-pk-first-row");
            HoverTool(4.5f,2);yield return render;Capture(prefix+"17-pk-plant");
            PointerButtons(true,false,false);while(match.player.Count>0)yield return render;
            AssertStep(frost.col==4&&frost.row==2&&g.plantMoveQ==100&&g.revision==5,"PK plant B frost minus 25");
            CheckToolReplay();Return(true);yield return render;

            leftChoice=1;rightChoice=-1;BeginLegacyProbeRound();yield return render;g=match.g;
            while(g.tick<30)yield return render;
            var z=g.zombies.First(u=>u.card==Game.Dash);
            var origin=z.row;
            Click("glove");HoverTool(z.x,z.row);PointerButtons(true,false,false);
            AssertStep(held==z.id&&match.HumanZombie&&SourceOpacity(z)==OriginAlpha&&zones.Count(q=>q.key=="dig")==1,"human zombie seat and correct lower tray");
            HoverTool(z.x-1,4);PointerButtons(true,false,false);
            AssertStep(held==z.id&&match.player.Count==0&&InspectTool(mouse).reason.Contains("马路"),"forward leap rejected");
            HoverTool(z.x+.04f,4);yield return render;Capture(prefix+"18-pk-zombie");
            HoverTool(z.x,4);
            AssertStep(origin!=4&&InspectTool(mouse).action.x==-1&&Destination(z,ProbePoint(new Vector2(X(Game.Road),mouse.y))).x==Game.Road,"same-x boundary and road retained");
            PointerButtons(true,false,false);while(match.player.Count>0)yield return render;
            AssertStep(z.row==4&&g.zombieMoveQ==75&&ToolsResting,"same-x lane change / exact 18.75 grave energy");
            Click("dig");HoverTool(z.x,4);AssertStep(SelectionTip(g).Contains("18.75 墓能"),"exact shovel quote for zombie");
            PointerButtons(true,false,false);while(match.player.Count>0)yield return render;
            AssertStep(ToolsResting&&g.zombieRefundQ==75&&g.Own(false,z.id)==null,"zombie removed / exact 18.75 refunded");
            CheckToolReplay();Return(true);yield return render;

            leftChoice=1;rightChoice=2;BeginLegacyProbeRound();yield return render;
            Choose(Game.Glove);Choose(Game.Shovel);
            AssertStep(!match.HumanPlant&&!match.HumanZombie&&!HasToolZones&&ToolsResting,"offline bot PK has no player tools");
            while(match.Live)match.Step();
            var log=match.record;Return(false);
            Enter(new Battle(store,link,log,true));yield return render;
            Choose(Game.Glove);Choose(Game.Shovel);
            AssertStep(match.replay&&!HasToolZones&&ToolsResting&&match.player.Count==0,"completed PK replay rejects player tools");
            Return(false);yield return render;

            // 以下为显式构造的边界局面，不当作正常对局或可审计的战报。
            leftChoice=-1;BeginLegacyProbeRound();yield return render;g=match.g;
            g.plantEnergy=0;Click("glove");Cell(0,0);
            AssertStep(selected==Game.Glove&&held==0&&InspectTool(mouse).reason=="阳光不足"&&match.player.Count==0,"fixture / insufficient funds cannot pick");
            g.plantEnergy=500;Cell(0,0);
            var lost=g.Own(true,held);g.plants.Remove(lost);
            yield return render;yield return render;
            AssertStep(lost!=null&&ToolsResting&&g.plantMoveQ==0&&match.player.Count==0,"fixture / lost source clears before any drop");
            Click("dig");HoverTool(1.5f,1);
            AssertStep(SelectionTip(g).Contains("返还 0 阳光"),"fixture / full storage quotes zero");
            PointerButtons(true,false,false);while(match.player.Count>0)yield return render;
            AssertStep(g.plantEnergy==Game.Cap&&g.plantRefundQ==0&&g.plants.All(u=>u.card!=Game.Frost),"fixture / no overflow refund");
            Return(true);probePointer=null;
            AssertStep(!link.Ready&&!book.hasSave&&ToolsResting,"no model, outstanding save or selected tool");
        }
    }
}
#endif
