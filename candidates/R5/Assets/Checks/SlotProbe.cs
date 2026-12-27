#if GARDEN_TEST
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        bool showTrayStudy;
        // Standalone layout sheet. No capacity override touches the selection page, HUD or saved hand.
        void DrawTrayStudy(){
            int n=Game.MaxSeedSlots;
            B(0,0,W,H,Deep);
            AdventureTray();
            Meter(match.g,true);
            for(int i=0;i<n;i++){
                var rect=Well(i);
                int c=match.g.SeedAt(i);
                if(c>=0)CardFace(rect,c,false,false,match.g.cd[c],true,match.g);
                else{EmptySlot(rect);DrawTestSlot(rect,i);}
            }
            ToolTray(true,0,n);DrawInactiveTools(0,n);DrawMenuButton(n);
            T(0,168,W,65,"14 槽布局测试",33,Gold,1,true);
            T(0,242,W,45,"前 6 格用基础卡，后 8 格只测尺寸、价格与工具间距。",21,Cream);
            T(0,294,W,45,"测试格不参与选卡、战斗或存档。",20,Paper);
        }
        void DrawTestSlot(Rect r,int index){
            var face=PictureSlot(r);var fee=PriceSlot(r);
            B(face.x,face.y,face.width,face.height,Granite,4);
            T(face.x,face.y,face.width,face.height/2,"测试",15,Paper,1,true);
            T(face.x,face.center.y,face.width,face.height/2,(index+1).ToString(),18,Gold,1,true);
            B(fee.x,fee.y,fee.width,fee.height,Paper,3);
            PriceLabel(r,true,"200",Soil);
        }
        void CheckSlotGeometry(){
            Debug.Log("SLOT_TEXT 200="+Style(CompactFeeSize,true,1).CalcSize(new GUIContent("200"))+
                " 35s="+Style(19,true,1).CalcSize(new GUIContent("35s"))+" remove="+Style(19,true,1).CalcSize(new GUIContent("取下")));
            for(int n=1;n<=Game.MaxSeedSlots;n++){
                var spade=ToolSlot(0,0,n);var glove=ToolSlot(1,0,n);var menu=MenuRect(n);
                float edge=TotalSlot(true).xMax;
                for(int i=0;i<n;i++){
                    var r=Packet(true,i,n);var picture=PictureSlot(r);var fee=PriceSlot(r);
                    if(fee.center.x!=r.center.x)throw new Exception("off-centre seed cost "+n);
                    if(r.x<edge+PacketGap||r.xMax>=RackWidth(n)||r.width*ratio<32||!r.Contains(ProbePoint(r.center))||
                       r.y<0||r.yMax>=PlantTray||picture.yMax>=fee.y||!Fits("200",PriceDigits(fee),PriceSize(r))||
                       !Fits("35s",picture,19)||!Fits("取下",picture,19))
                        throw new Exception("seed bounds "+n+" pos "+i+" "+r+" font area "+fee);
                    edge=r.xMax;
                }
                if(spade.x<=RackWidth(n)||spade.xMax>=glove.x||glove.xMax>=menu.x||menu.xMax>W||
                   glove.yMax>PlantTray||spade.yMax>PlantTray||menu.yMax>PlantTray)throw new Exception("tools or menu "+n);
            }
            AssertStep(true,"1..14 geometry / all prices, cooldowns, tool clearance and menu");
        }
        void CheckAdventureTray(){
            float edge=TotalSlot(true).xMax;
            for(int i=0;i<Game.MaxSeedSlots;i++){
                Rect r=Well(i),pic=PictureSlot(r),fee=PriceSlot(r);
                if(r.x<=edge||r.xMax>ClassicBankWidth||r.width*ratio<32||!r.Contains(ProbePoint(r.center))||
                   r.y<0||r.yMax>=BattleTrayH||pic.yMax>=fee.y||fee.yMax>r.yMax||fee.center.x!=r.center.x||
                   !Fits("200",PriceDigits(fee),PriceSize(r))||!Fits("35s",pic,19)||!Fits("取下",pic,19))
                    throw new Exception("adventure seed bounds "+i+" "+r);
                edge=r.xMax;
            }
            var dig=ToolSlot(0,0);var glove=ToolSlot(1,0);var menu=MenuRect(match.g.SeedSlots);
            var mallet=ToolSlot(2,0);var barrow=ToolSlot(3,0);
            // This tray follows a fresh player start. The standalone study below remains inert.
            bool interactive=Application.isFocused&&trialFocus&&match.Live&&!match.paused&&match.HumanPlant
                &&match.g.defense&&!match.Metered&&panel==Sheet.None;
            var extra=zones.Where(z=>z.key=="mallet"||z.key=="barrow"||z.rect.Overlaps(mallet)||z.rect.Overlaps(barrow)).ToArray();
            bool toolBounds=interactive
                ?extra.Length==2&&extra.Any(z=>z.key=="mallet"&&z.rect==mallet)&&extra.Any(z=>z.key=="barrow"&&z.rect==barrow)
                :extra.Length==0;
            AssertStep(dig.x>ClassicBankWidth&&dig.xMax<glove.x&&glove.xMax<=W&&
                Mathf.Max(dig.yMax,glove.yMax)+ShortcutGap+ShortcutH<=PlantTray&&
                glove.xMax<mallet.x&&mallet.xMax<barrow.x&&barrow.xMax<menu.x&&
                barrow.yMax+ShortcutGap+ShortcutH<=PlantTray&&menu.xMax<=W&&
                menu.y>=0&&menu.yMax<=PlantTray&&menu.yMax<grass.y&&menu.Contains(ProbePoint(menu.center))&&
                Fits("主菜单",menu,BankMenuSize)&&Fits("快捷键：X",new Rect(0,0,dig.width,ShortcutH),ShortcutSize)&&
                Fits("快捷键：G",new Rect(0,0,glove.width,ShortcutH),ShortcutSize)&&
                toolBounds,"four tools clear upper-right menu, exact pickup zones only in the active trial");
        }
        void CheckForecast(int chapter){
            var s=new Game(daySeeds[chapter],days[chapter],flags[chapter],true,ranks[chapter],sunPlan);
            int[] seen=new int[Game.Cards.Length];
            // Keep this isolated scheduler alive past a loss to observe even the last simultaneous pair.
            while(s.incoming>0&&s.tick<=s.seconds*Game.TicksPerSecond){
                for(int r=0;r<Game.Rows;r++)s.gates[r]=true;
                s.Step(null,null);
                foreach(var fx in s.events)if(fx.tick==s.tick&&fx.type=="spawn")seen[fx.card]++;
            }
            AssertStep(s.incoming==0&&forecastDay==chapter&&seen.SequenceEqual(forecast),"chapter "+(chapter+1)+" preview matches all scheduled spawns");
        }
        void RejectHand(int slots,params int[] ids){
            var g=new Game(123,120,3,true,0,Game.NearestSun);
            try{g.Pack(ids,slots);}catch(ArgumentException){return;}
            throw new Exception("invalid hand accepted with capacity "+slots);
        }
        int[] CheckHand(bool picking,int slots){
            var actual=new int[deck.Count];
            for(int i=0;i<deck.Count;i++){
                string key=picking?"pack"+i:"card"+deck[i];
                var z=zones.Single(b=>b.key==key);
                var expected=picking?ClassicPickedRect(i):match.g.defense?Well(i):Packet(true,i,slots);
                if(z.rect!=expected||!z.Contains(ProbePoint(z.rect.center))||z.rect.xMin<0||z.rect.xMax>W)
                    throw new Exception("wrong hotspot "+key);
                actual[i]=picking?deck[i]:match.g.SeedAt(i);
            }
            if(zones.Count(b=>b.key.StartsWith(picking?"pack":"card"))!=deck.Count)throw new Exception("non-card is clickable");
            return actual;
        }
        IEnumerator SlotProbe(){
            string prefix="slots-"+Screen.width+"x"+Screen.height+"-";
            CheckSlotGeometry();
            AssertStep(Game.SeedLimit(99,22)==14&&Game.SeedLimit(14,6)==6&&Game.SeedLimit(3,6)==3,"cap 14, actual six, reduced limit");
            RejectHand(0,1);RejectHand(15,1);RejectHand(1,1,0);RejectHand(6,2,2);RejectHand(14,Game.Walker);
            AssertStep(true,"reject invalid limits, overflow, duplicates and zombies");
            foreach(var frame in ProbeNavigate("defense"))yield return frame;
            for(int d=0;d<days.Length;d++){
                foreach(var frame in ProbeNavigate("day"+d))yield return frame;CheckForecast(d);
                foreach(var frame in ProbeNavigate("all"))yield return frame;
                AssertStep(SelectionSlots==6&&deck.Count==6&&SeedCounter.EndsWith("6 / 6"),"default chapter "+(d+1)+" count and ceiling");
                var selectedRects=CheckHand(true,6);
                Capture(prefix+"chapter-"+(d+1)+"-preview");
                foreach(var frame in ProbeNavigate("pick2"))yield return frame;
                AssertStep(!deck.Contains(2)&&deck.Count==5,"full remove from library");
                foreach(var frame in ProbeNavigate("pick2"))yield return frame;
                foreach(var frame in ProbeNavigate("pack5"))yield return frame;
                AssertStep(!deck.Contains(2)&&deck.Count==5,"full remove from upper tray");
                foreach(var frame in ProbeNavigate("pick2"))yield return frame;
                foreach(var frame in ProbeNavigate("start"))yield return frame;
                AssertStep(match.record.seedSlots==6&&match.g.SeedSlots==6&&match.g.Hand().SequenceEqual(deck)&&
                    match.g.SeedCount==deck.Distinct().Count()&&selectedRects.SequenceEqual(CheckHand(false,6)),
                    "default chapter "+(d+1)+" saved slots, actual order, HUD and hit zones");
                var board=match.g;
                int firstWave=board.nextSpawn;
                while(board.tick<firstWave){match.Step();CaptureEffects(board);}
                yield return render;
                AssertStep(board.zombies.Count>0&&board.winner==0,"chapter "+(d+1)+" entry tick "+firstWave);
                var leader=board.zombies[0];
                int freeCol=Enumerable.Range(0,3).First(col=>!zones.Any(z=>z.key.StartsWith("sun")&&
                    z.Contains(ProbePoint(new Vector2(X(col+.5f),Feet(leader.row)-38)))));
                Click("card1");Cell(leader.row,freeCol);
                AssertStep(match.player.Any(m=>m.card==Game.Pod),"shot lane planting queued clear of sun hotspots");
                int firedAt=board.tick;
                while(board.tick<firedAt+7){match.Step();CaptureEffects(board);}
                yield return render;
                AssertStep(board.plants.Any(u=>u.card==Game.Pod&&u.row==leader.row)&&board.shots.Count>0,
                    "chapter "+(d+1)+" real projectile / tick "+board.tick);
                Capture(prefix+"chapter-"+(d+1)+"-combat");
                Return(true);yield return render;
            }
            foreach(var frame in ProbeNavigate("day0"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{0,1,2,3,4,5})&&SelectionSlots==6,"original six and order");
            foreach(var frame in ProbeNavigate("pack1"))yield return frame;foreach(var frame in ProbeNavigate("pick1"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{0,2,3,4,5,1}),"remove and add at end");
            foreach(var frame in ProbeNavigate("empty"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(deck.Count==0&&match==null&&!link.Ready,"clear and reject empty");
            foreach(var frame in ProbeNavigate("preset"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{1,0,4,2}),"original four");
            daySlots[1]=2;
            foreach(var frame in ProbeNavigate("day1"))yield return frame;
            AssertStep(SelectionSlots==2&&deck.SequenceEqual(new[]{1,0}),"lower chapter preserves first two");
            foreach(var frame in ProbeNavigate("pick2"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{1,0})&&notice.Contains("已满"),"full slot rejection");
            foreach(var frame in ProbeNavigate("all"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{0,1}),"limited all");
            foreach(var frame in ProbeNavigate("preset"))yield return frame;
            AssertStep(deck.SequenceEqual(new[]{1,0}),"limited preset");
            foreach(var frame in ProbeNavigate("pick0"))yield return frame;foreach(var frame in ProbeNavigate("pick2"))yield return frame;
            var two=CheckHand(true,2);CheckScreen();Capture(prefix+"two-select");
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            var g=match.g;
            AssertStep(g.defense&&match.HumanPlant&&g.SeedSlots==2&&g.Hand().SequenceEqual(new[]{1,2})&&
                two.SequenceEqual(CheckHand(false,2))&&new PublicBoard(g,true).hand.SequenceEqual(g.Hand()),"same two selection, battle and public hand");
            daySlots[1]=6;
            PickSlot(2);AssertStep(selected==-3&&g.Invalid(true,new Move(0,0,0))=="未携带这张种子","empty number key and missing seed refused");
            Click("card2");Cell(2,2);
            while(g.plants.Count==0&&g.tick<15)yield return render;
            AssertStep(g.plants.Count==1&&g.plants[0].card==Game.Bark&&g.plantEnergy==100,"walnut planted / actual cost");
            Capture(prefix+"two-nut");Click("dig");Cell(2,2);
            while(g.plants.Count>0&&g.tick<24)yield return render;
            AssertStep(g.plants.Count==0&&g.plantEnergy==125&&g.plantRefundQ==100,"shovel removes walnut and refunds per local scheme A");
            Capture(prefix+"two-dig");
            var saved=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(match.record));
            AssertStep(saved.Audit(false).SeedSlots==2&&saved.Create().Hand().SequenceEqual(g.Hand()),"saved limit independent of changed chapter");
            saved.seedSlots=0;AssertStep(saved.Create().SeedSlots==6,"pre-limit deck format one keeps six");
            saved.deckFormat=0;saved.seeds=null;AssertStep(saved.Create().SeedCount==6,"legacy no deck");
            Return(true);yield return render;
            foreach(var frame in ProbeNavigate("day0"))yield return frame;Configure(Entrance.Defense,1);yield return render;
            foreach(var frame in ProbeNavigate("all"))yield return frame;
            AssertStep(deck.Count==1&&SelectionSlots==1,"one-round ceiling");
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(match.g.SeedSlots==1&&match.g.SeedCount==1&&roundSlotLimit==null,"one-round limit consumed");
            Return(true);yield return render;
            foreach(var frame in ProbeNavigate("all"))yield return frame;CheckScreen();
            var six=CheckHand(true,6);Capture(prefix+"six-select");
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(match.g.SeedSlots==6&&match.g.SeedCount==6&&six.SequenceEqual(CheckHand(false,6)),"same six cards/order; verified selector and battle geometry separately");
            Capture(prefix+"six-battle");Return(true);yield return render;
            daySlots[0]=14;yield return render;
            AssertStep(SelectionSlots==6&&deck.Count==deck.Distinct().Count(),"requested 14 with only six real kinds");
            var originalHand=deck.ToArray();
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            Click("card2");Cell(2,3);while(match.g.plants.Count==0&&match.g.tick<10)yield return render;
            AssertStep(match.g.plants.Count==1&&match.g.cd[2]>0,"six real seeds and cooldown with limit of 14");
            CheckAdventureTray();
            showTrayStudy=true;yield return render;
            AssertStep(zones.Single(z=>z.key=="dig").rect==ToolSlot(0,0,14)&&zones.Single(z=>z.key=="glove").rect==ToolSlot(1,0,14)&&
                zones.Single(z=>z.key=="menu").rect==MenuRect(14)&&zones.Count==3,"standalone 14-slot layout / no clickable samples");
            CheckScreen();Capture(prefix+"14-study");
            showTrayStudy=false;yield return render;
            var copy=JsonUtility.FromJson<RoundLog>(JsonUtility.ToJson(match.record));
            AssertStep(match.g.SeedSlots==6&&match.g.SeedCount==6&&copy.seedSlots==6&&copy.seeds.SequenceEqual(originalHand)&&
                copy.Create().Hand().SequenceEqual(originalHand)&&six.SequenceEqual(CheckHand(false,6)),"display samples absent from game and round trip");
            Click("dig");Cell(2,3);
            while(match.g.plants.Count!=0&&match.g.tick<16)yield return render;
            AssertStep(match.g.plants.Count==0,"shovel reachable after layout page");
            Return(true);yield return render;
            daySlots[0]=2;yield return render;foreach(var frame in ProbeNavigate("duel"))yield return frame;foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(!match.g.defense&&!match.Metered&&match.g.SeedSlots==6&&match.g.SeedCount==6&&
                !match.HumanPlant&&!match.HumanZombie&&match.record.deckFormat==0&&match.record.seedSlots==0,"PK unaffected by two-slot adventure");
            Return(true);yield return render;
            foreach(var frame in ProbeNavigate("defense"))yield return frame;foreach(var frame in ProbeNavigate("all"))yield return frame;foreach(var frame in ProbeNavigate("pilot"))yield return frame;
            foreach(var frame in ProbeNavigate("start"))yield return frame;
            AssertStep(!match.HumanPlant&&match.g.SeedSlots==2,"offline agent uses chapter limit");
            while(match.Live)match.Step();
            AssertStep(match.record.plant.played>0&&match.record.moves.Where(m=>m.card>=0).All(m=>match.g.Packed(m.card))&&
                match.record.Audit(true).SeedSlots==2,"completed two-seed bot replay");
        }
    }
}
#endif
