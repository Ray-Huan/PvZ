using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        bool inSetup;
        readonly List<int> deck=new List<int>{Game.Pod,Game.Bloom,Game.Burst,Game.Bark};
        static readonly int[] rackOrder={Game.Pod,Game.Bloom,Game.Burst,Game.Bark,Game.Frost,Game.Repeat};
        static readonly int[] fullOrder=rackOrder.Distinct().OrderBy(c=>c).ToArray();
        int SelectionSlots => Game.SeedLimit(Math.Min(daySlots[book.chapter],roundSlotLimit??Game.MaxSeedSlots),fullOrder.Length);
        int[] forecast;
        int forecastDay=-1,forecastLevel=-1;
        int focusedSeed=Game.Pod;
        const int Carved=0x161522,EdgeLight=0xd8deed,HighWater=0xd5fff4,NewLeaf=0xc2ed63;
        const int HeaderSize=30,SlabSize=42,ButtonSize=19;
        const float DeckX=17,DeckWidth=644;
        // Reference observation: left bank occupies 43.9% of its client, with nine candidate columns.
        // Keep only the six cards that actually exist. Geometry is in the 1280 x 800 logical canvas.
        const int ShelfColumns=9;
        const float ShelfWidth=562,ShelfInset=24,ShelfTop=181,ShelfPitchX=58.5f,ShelfPitchY=88,ShelfCardW=54,ShelfCardH=84;
        const float ClassicBankWidth=858,ClassicBankHeight=100; 
        bool classicAdvanced,homeUpdates;
        static Rect ShelfPacket(int index){
            return new Rect(ShelfInset+(index%ShelfColumns)*ShelfPitchX,ShelfTop+(index/ShelfColumns)*ShelfPitchY,ShelfCardW,ShelfCardH);
        }
        static float ShelfBottom(int count){
            return ShelfTop+Mathf.Max(0,(count-1)/ShelfColumns)*ShelfPitchY+ShelfCardH;
        }

        void HighlightText(Rect r,string text,int size,int fill,int stroke=Carved,int depth=2){
            for(int n=0;n<8;n++){
                float angle=Mathf.PI*n*.25f;
                T(r.x+Mathf.Cos(angle)*depth,r.y+Mathf.Sin(angle)*depth+1,r.width,r.height,text,size,stroke,1,true);
            }
            T(r.x,r.y,r.width,r.height,text,size,fill,1,true);
        }
        void StoneDoor(string key,float x,float y,float width,float height,float angle,string title,Action action){
            Rect r=new Rect(x,y,width,height);
            bool available=action!=null,hot=available&&new Hot{rect=r,angle=angle}.Contains(mouse);
            var matrix=GUI.matrix;var color=GUI.color;
            RotateLocal(angle,r.center);
            // The source here is our earlier procedural stone plate, not a reference screenshot.
            // Crop off the independent thick side/base, darken the face to sit in the existing tombstone.
            GUI.color=hot?new Color(.77f,.80f,.93f,1):new Color(.65f,.68f,.82f,1);
            GUI.DrawTextureWithTexCoords(r,art.pieces["studio_carved_door"],new Rect(0,22/116f,1,94/116f));
            GUI.color=color;
            int size=height<45?17:height>=100?43:height>=90?37:34;
            var label=new Rect(x+8,y+3,width-16,available?height-7:height*.74f);
            Pen(new Rect(label.x+.8f,label.y+1.7f,label.width,label.height),title,size,0x9298ac);
            Pen(label,title,size,hot?0x131b1d:0x171a27);
            if(!available)Pen(new Rect(x+14,y+height*.70f,width-28,height*.23f),"未开放",14,0xd5d0c6);
            GUI.matrix=matrix;
            if(available)Hotspot(key,x,y,width,height,action,angle);
        }
        void HomeProp(string key,Rect r,string label,Action action,float angle=0){
            if(new Hot{rect=r,angle=angle}.Contains(mouse))
                HighlightText(new Rect(r.center.x-92,r.y-36,184,39),label,23,Gold);
            Hotspot(key,r.x,r.y,r.width,r.height,action,angle);
        }
        void Configure(Entrance entry,int? slotLimit=null){
            if(slotLimit<1)throw new ArgumentOutOfRangeException(nameof(slotLimit));
            mode=entry;inSetup=true;noticeUntil=0;roundSlotLimit=slotLimit;
            pkAdvanced=false;classicAdvanced=false;homeUpdates=false;
            if(Defense)FitDeck();else{FitDuelDeck(true);FitDuelDeck(false);}
        }
        void ClassicUpdates(){
            Board(299,111,682,565);
            T(323,135,634,56,"更新公告",29,Forest,1,true);
            T(347,215,586,47,"2026-12-27 · 0.4.0 本机试玩",22,Ink,0,true);
            T(347,279,586,39,"冒险：现有四个关卡与六张植物卡。",18,Ink,0,true);
            T(347,328,586,39,"图鉴：已收录六种植物与六种僵尸。",18,Ink,0,true);
            T(347,377,586,39,"对局：铲子、手套、对局详情与回放。",18,Ink,0,true);
            T(347,426,586,39,"本批源码：双方独立选卡与本地规则选卡。",18,Ink,0,true);
            T(347,475,586,39,"挑战、解谜、生存及完整融合卡库尚未开放。",17,Quiet,0,true);
            T(347,527,586,39,"这些是本机项目变更记录，并非官方活动公告。",16,Quiet,0);
            Btn("updatesBack",730,597,217,43,"关闭",()=>homeUpdates=false,Bark,19);
        }
        void Harbour(){
            // Reference home places a large tombstone on the right, over an open sea and beach.
            // Retain the user's existing stone-and-bag art, and extend the left landscape with an
            // independently generated plain sea. The photographed reference is never a texture.
            Image(art.pieces["classic_home_sea"],0,0,W,H);
            Image(art.pieces["Surface"],0,0,1184,H);
            Image(art.pieces["classic_home_sea_left"],0,0,W,H);
            if(homeUpdates){ClassicUpdates();return;}
            var tr=GUI.matrix;var color=GUI.color;
            // Two hanging boards are actual local player/storage information, not a fake multi-profile switch.
            GUI.color=new Color(.72f,.89f,.97f,1);
            GUI.DrawTexture(new Rect(48,23,345,214),art.pieces["plank"]);
            GUI.color=color;
            Pen(new Rect(56,82,329,45),"Player",26,Cream,true);
            Pen(new Rect(59,163,323,44),book.hasSave?"本机存档 · 有未完成对局":"本机存档",19,Cream,true);

            StoneDoor("defense",638,105,410,102,6,"冒险模式",()=>Configure(Entrance.Defense));
            StoneDoor("challenge-unavailable",646,243,390,93,6,"挑战模式",null);
            StoneDoor("puzzle-unavailable",653,350,362,87,6,"解谜模式",null);
            StoneDoor("survival-unavailable",660,452,336,82,6,"生存模式",null);
            if(book.hasSave)StoneDoor("resume",775,213,180,29,6,"继续上局",()=>OpenRound(book.save.id,true));
            else{
                Rect level=new Rect(777,215,176,25);
                RotateLocal(6,level.center);
                B(level.x,level.y,level.width,level.height,0x343849,4,.93f);
                T(level.x,level.y,level.width,level.height,"第 "+(book.chapter+1)+" 关",15,Cream,1,true);
                GUI.matrix=tr;
            }

            // AI extension: a single separate, honestly named entry. Other AI tools remain in its page.
            Rect pk=new Rect(45,642,232,76);
            RotateLocal(-5,pk.center);
            GUI.color=new Color(.85f,.90f,.88f,1);
            GUI.DrawTextureWithTexCoords(pk,art.pieces["plank"],new Rect(0,0,1,.39f));
            GUI.color=color;
            Pen(pk,"智能体对战",24,Soil,true);
            GUI.matrix=tr;
            HomeProp("duel",pk,"智能体对战",()=>Configure(Entrance.Duel),-5);

            // Book and three baked bags stay in the tombstone foot area.
            Rect atlas=new Rect(712,633,104,116);
            float bookY=atlas.Contains(mouse)?atlas.y-5:atlas.y;
            Image(art.shadow,atlas.x+3,atlas.yMax-23,atlas.width-6,23,.80f);
            GUI.DrawTextureWithTexCoords(new Rect(atlas.x,bookY,atlas.width,atlas.height),art.pieces["SelectorScreen_Almanac_32"],new Rect(0,bookY<atlas.y?0:.5f,1,.5f));
            HomeProp("atlas",atlas,"图鉴",()=>panel=Sheet.Atlas);
            HomeProp("settings",new Rect(822,607,129,110),"选项",()=>panel=Sheet.Settings);
            HomeProp("rules",new Rect(952,627,99,126),"帮助",()=>panel=Sheet.Rules);
            HomeProp("closeGame",new Rect(1053,595,109,151),"退出",()=>Application.Quit());
            StoneDoor("updates",1180,695,98,41,0,"更新公告",()=>homeUpdates=true);
            // This local game has one real settings page; both corresponding entrances open it.
            StoneDoor("homeSettings",1180,745,98,41,0,"设置",()=>panel=Sheet.Settings);
        }

        void EmptySlot(Rect r){
            B(r.x,r.y,r.width,r.height,Deep,5,.76f);
            B(r.x+2,r.y+3,r.width-4,r.height-5,Bark,4);
            B(r.x+5,r.y+7,r.width-10,r.height-10,Wood,4,.32f);
        }
        void DuelHeading(){
            // Small navigation to the right of the upper plant bank.
            Btn("back",704,60,82,39,"返回",()=>{if(pkAdvanced)pkAdvanced=false;else inSetup=false;},Bark,17);
            Btn("defense",792,60,112,39,"冒险",()=>Configure(Entrance.Defense),Bark,17);
            Btn("pkOptions",1124,60,126,39,pkAdvanced?"返回选卡":"设置",()=>pkAdvanced=!pkAdvanced,Bark,17);
        }
        void SelectSeed(int card){
            if(Array.IndexOf(rackOrder,card)<0)return;
            focusedSeed=card;
            if(!deck.Remove(card)){
                if(deck.Count>=SelectionSlots){Tell("卡槽已满，先取下一张种子");return;}
                deck.Add(card);
            }
            noticeUntil=0;
            Play("select",.58f);
        }
        void Preset(IEnumerable<int> cards){
            deck.Clear();
            deck.AddRange(cards.Distinct().Take(SelectionSlots));
            noticeUntil=0;
            Play("select");
        }
        void StartArea(){
            bool ready=Defense?deck.Count>0:DuelDeckReady;
            string title=!ready?(Defense?"请选择种子":"双方至少一张卡"):Defense?(plantChoice<0?"开始防守":"观看防守"):(Left==null||Right==null?"开始对决":"开始观战");
            if(Defense){
                Btn("atlas",27,741,141,41,"查看图鉴",()=>panel=Sheet.Atlas,Pale,17);
                Btn("start",186,731,188,54,"一起摇滚吧！",()=>{classicAdvanced=false;Begin();},ready?Bark:Steel,21);
                Btn("lastDeck",388,741,147,41,"重选上次卡牌",RestoreLastAdventure,LastAdventureLog()==null?Steel:Pale,16);
                if(HasModels)T(21,696,520,29,"API 对战可能产生费用，开局前还需确认",16,Warn,1,true);
                return;
            }
            Btn("start",930,746,320,46,title,()=>Begin(),ready?Leaf:Steel,23);
            if(HasModels)HighlightText(new Rect(690,635,560,19),"API 对战可能产生费用，开局前还需确认",15,Warn);
        }
        string SeedCounter => "出战种子   "+deck.Count+" / "+SelectionSlots;
        void FitDeck(){
            int limit=SelectionSlots;
            if(deck.Count<=limit)return;
            deck.RemoveRange(limit,deck.Count-limit);
            Tell("本局最多携带 "+limit+" 张，已按顺序保留前 "+limit+" 张");
        }
        void SelectDay(int d){
            book.chapter=d;noticeUntil=0;FitDeck();Save();
        }
        RoundLog LastAdventureLog(){
            if(book.hasSave&&book.save!=null&&book.save.defense)return book.save;
            // Completed records are kept newest-first; ignore PK and missing records.
            return book.recent.FirstOrDefault(log=>log!=null&&log.defense);
        }
        void RestoreLastAdventure(){
            var previous=LastAdventureLog();
            if(previous==null){Tell("暂无上一局冒险卡组");return;}
            try{
                // Create uses the record's own legal hand, including legacy records.
                int[] old=previous.Create().Hand().Where(id=>Array.IndexOf(rackOrder,id)>=0).Distinct().ToArray();
                if(old.Length==0){Tell("上一局卡组为空");return;}
                Preset(old);
                if(old.Length>SelectionSlots)Tell("本关卡槽较少，已按上次顺序保留前 "+SelectionSlots+" 张");
            }catch{Tell("无法读取上一局的有效卡组");}
        }
        static Rect ClassicPickedRect(int index){
            return new Rect(90+index*ShelfPitchX,8,ShelfCardW,ShelfCardH);
        }
        void ClassicResource(){
            Rect r=new Rect(8,6,76,88);
            B(r.x,r.y,r.width,r.height,Soil,7);B(r.x+2,r.y+2,r.width-4,r.height-4,Honey,6);
            B(r.x+4,r.y+4,r.width-8,r.height-8,Bark,4);
            B(r.center.x-21,r.y+5,42,42,Deep,21,.55f);
            SunLight(r.center.x,r.y+26,40,(float)Now,1);
            B(r.x+5,r.yMax-34,r.width-10,29,Paper,4);
            T(r.x+5,r.yMax-35,r.width-10,29,Whole(atlasDay.Money(true)),23,Ink,1,true);
        }
        void ClassicSetupSettings(){
            // An optional page in the same selector footprint, never shown by default.
            HighlightText(new Rect(24,132,ShelfWidth-48,42),"冒险设置",23,Gold);
            for(int j=0;j<days.Length;j++){
                int day=j;
                Btn("day"+j,28+(j%2)*256,195+(j/2)*51,243,43,"第 "+(j+1)+" 关 · "+dayNames[j],()=>SelectDay(day),j==book.chapter?Gold:Bark,17);
            }
            Btn("preset",28,323,166,41,SelectionSlots<4?"基础 "+SelectionSlots+" 张":"基础四张",()=>Preset(rackOrder.Take(4)),Bark,17);
            Btn("all",204,323,166,41,SelectionSlots<fullOrder.Length?"一键选满":"携带全部",()=>Preset(fullOrder),Bark,17);
            Btn("empty",380,323,148,41,"清空",()=>Preset(Array.Empty<int>()),Bark,17);
            Option("difficulty",28,389,500,"关卡难度 · "+(difficulty<0?"随关卡（"+skills[AdventureLevel]+"）":skills[AdventureLevel]),
                q=>difficulty=Cycle(difficulty,-1,skills.Length+1,q),true);
            T(28,450,500,37,"操控方",18,Paper,0,true);
            Option("pilot",28,490,500,Label(plantChoice),q=>plantChoice=Cycle(plantChoice,-1,book.roster.Count+1,q));
            Btn("sunPlan",28,554,243,43,sunPlan==Game.NearestSun?"工具 A · 就近":"工具 B · 向下",
                ()=>sunPlan=sunPlan==Game.NearestSun?Game.LowerSun:Game.NearestSun,Bark,17);
            Btn("agents",284,554,244,43,"智能体名册",()=>panel=Sheet.Agents,Fern,17);
        }
        void SeedRoom(){
            int d=book.chapter,limit=SelectionSlots;
            if(forecastDay!=d||forecastLevel!=AdventureLevel){
                forecast=new Game(daySeeds[d],days[d],flags[d],true,AdventureLevel,sunPlan).Forecast();
                forecastDay=d;forecastLevel=AdventureLevel;
            }
            PreviewRanks(d,limit);
            Band(0,ClassicBankHeight,ClassicBankWidth);
            ClassicResource();
            for(int j=0;j<limit;j++){
                Rect r=ClassicPickedRect(j);
                if(j>=deck.Count){EmptySlot(r);continue;}
                int c=deck[j];bool hot=r.Contains(mouse);
                CardFace(r,c,false,hot,0,true,atlasDay);
                if(hot){
                    focusedSeed=c;
                    Rect pic=PictureSlot(r);
                    B(pic.x,pic.y,pic.width,pic.height,Night,3,.52f);
                    HighlightText(pic,"取下",14,Cream);
                }
                Hotspot("pack"+j,r.x,r.y,r.width,r.height,()=>SelectSeed(c));
            }
            // Reference ratio: the original vertical tray fills almost all the left side beneath the bank.
            // The unused space is genuinely empty, not 48 fictitious seed cards.
            Image(art.tray,0,127,ShelfWidth,H-127);
            Btn("classicOptions",969,13,116,43,classicAdvanced?"返回选卡":"设置",()=>classicAdvanced=!classicAdvanced,Bark,16);
            Btn("back",1118,8,138,48,"主菜单",()=>{classicAdvanced=false;inSetup=false;},Slate,19);
            if(classicAdvanced)ClassicSetupSettings();
            else{
                HighlightText(new Rect(24,130,ShelfWidth-48,43),"选择你的植物",22,Gold);
                HighlightText(new Rect(24,280,ShelfWidth-48,34),dayNames[d]+" · "+skills[AdventureLevel]+"    "+SeedCounter,17,Cream);
                for(int j=0;j<rackOrder.Length;j++){
                    int c=rackOrder[j],slot=deck.IndexOf(c);
                    Rect r=ShelfPacket(j);
                    bool over=r.Contains(mouse);
                    if(over)focusedSeed=c;
                    CardFace(r,c,slot<0&&c==focusedSeed,over,0,true,atlasDay);
                    if(slot>=0){
                        Rect pic=PictureSlot(r);
                        B(pic.x,pic.y,pic.width,pic.height,Night,3,over?.23f:.48f);
                    }
                    Hotspot("pick"+c,r.x,r.y,r.width,r.height,()=>SelectSeed(c));
                }
            }
            StartArea();
        }
        void PreviewRanks(int d,int slots){
            // Keep the user's existing complete drive/yard asset; only superimpose turf over the soil.
            // The reference places enemies on the right road, not on a newly painted all-green field.
            B(0,0,W,H,0x000000);
            Image(art.pieces["background1unsodded"],0,52,1188,H-52);
            Image(art.pieces["meadow"],207,128,646,642);
            float t=(float)Now;
            int count=0,index=0;
            for(int c=Game.Walker;c<Game.Cards.Length;c++)if(forecast[c]>0)count++;
            for(int c=Game.Walker;c<Game.Cards.Length;c++){
                if(forecast[c]==0)continue;
                int rows=(count+1)/2;
                float x=925+(index%2)*148+(index==count-1&&count%2==1?74:0);
                float y=225+(index/2)*134+(index%2)*37;
                var p=art[Game.Cards[c].id];
                Image(art.shadow,x-65,y-12,130,27,.86f);
                p.Draw(x,y,Mathf.Min((rows==3?122f:142f)/(p.anchorY-p.top),170f/(p.right-p.left)),p.Frame(t+c*.61f));
                index++;
            }
        }
        // PK selection is independent of the adventure hand.
        Game pkDeckPricing;
        bool pkAdvanced;
        int pkPlantFocus=Game.Pod,pkZombieFocus=Game.Walker;
        GUIStyle pkDeckDescription;
        Game PkDeckPricing(){
            if(pkDeckPricing==null||pkDeckPricing.revision!=sunPlan||pkDeckPricing.seconds!=period||
                pkDeckPricing.waves!=waves||pkDeckPricing.seed!=seed)
                pkDeckPricing=new Game(seed,period,waves,false,Game.DuelPolicy,sunPlan,Game.FreeDuelRules);
            return pkDeckPricing;
        }
        static float PkBankTop(bool plant){return plant?0:H-PlantTray;}
        Rect PkPickedRect(bool plant,int index){
            // Same horizontal arrangement, card shape and spacing for both sides.
            Rect r=Packet(true,index,DuelSlots(plant));
            r.y+=PkBankTop(plant);
            return r;
        }
        static Rect PkDeckCard(bool plant,int index){
            return new Rect((plant?178:818)+(index%3)*104,192+(index/3)*156,76,108);
        }
        void PkDeckDescription(Rect r,string text,int color){
            if(!repaint)return;
            if(pkDeckDescription==null)pkDeckDescription=new GUIStyle(Style(17,false,0)){
                wordWrap=true,alignment=TextAnchor.UpperLeft};
            pkDeckDescription.normal.textColor=C(color);
            GUI.Label(r,text,pkDeckDescription);
        }
        void PkBank(bool plant,Game price){
            int slots=DuelSlots(plant);
            float y=PkBankTop(plant),span=RackWidth(slots);
            var cards=plant?duelPlants:duelZombies;
            string prefix=plant?"pkPlant":"pkZombie";
            if(plant){Band(y,PlantTray,span);Meter(price,true);}
            else{
                // Same resource pocket position/size and same bank geometry as the plant bank,
                // but use the existing zombie-side stone style and actual grave energy.
                Image(art.pieces["slate"],0,y,span,PlantTray);
                Rect total=TotalSlot(true);total.y+=y;
                StonePocket(total);
                GUI.DrawTextureWithTexCoords(new Rect(total.center.x-28,total.y+4,56,53),art.stones,new Rect(267/430f,1/273f,73/430f,83/273f));
                Rect line=TotalText(total);
                B(line.x,line.y+1,line.width,34,Fog,5);
                T(line.x,line.y,line.width,line.height,Whole(price.Money(false)),29,Night,1,true);
            }
            for(int j=0;j<slots;j++){
                Rect r=PkPickedRect(plant,j);
                if(j>=cards.Count){
                    if(plant)EmptySlot(r);else StonePocket(r);
                    continue;
                }
                int id=cards[j];
                bool hot=r.Contains(mouse);
                CardFace(r,id,false,hot,0,true,price);
                if(hot){
                    if(plant)pkPlantFocus=id;else pkZombieFocus=id;
                    Rect pic=PictureSlot(r);
                    B(pic.x,pic.y,pic.width,pic.height,Night,3,.52f);
                    HighlightText(pic,cards.Count==1?"已选":"取下",17,Cream);
                }
                Hotspot(prefix+"Pack"+j,r.x,r.y,r.width,r.height,()=>ToggleDuelCard(plant,id));
            }
            // Necessary identity controls occupy the space beside the corresponding bank.
            B(700,y+4,554,47,Night,5,.78f);
            T(704,y+7,110,40,(plant?"植物方 ":"僵尸方 ")+cards.Count+"/"+slots,17,Cream,0,true);
            if(plant)Option("left",820,y+7,430,Label(leftChoice),q=>{leftChoice=Cycle(leftChoice,-1,book.roster.Count+1,q);if(leftChoice==-1&&rightChoice==-1)rightChoice=2;});
            else Option("right",820,y+7,430,Label(rightChoice),q=>{rightChoice=Cycle(rightChoice,-1,book.roster.Count+1,q);if(rightChoice==-1&&leftChoice==-1)leftChoice=1;});
            string fill=slots<(plant?Game.Walker:Game.Cards.Length-Game.Walker)?"选满":"全选";
            if(plant){
                Btn("pkPlantAll",910,60,92,39,fill,()=>ResetDuelDeck(true),Bark,16);
                if(LocalDeckPickerAvailable(true))Btn("pkPlantAuto",1008,60,110,39,"AI选卡",()=>AutoPickDuelDeck(true),Leaf,16);
            }else{
                Btn("pkZombieAll",704,751,92,39,fill,()=>ResetDuelDeck(false),Bark,16);
                if(LocalDeckPickerAvailable(false))Btn("pkZombieAuto",804,751,111,39,"AI选卡",()=>AutoPickDuelDeck(false),Fern,16);
            }
            // Label is based on the real selected identity/state, not a fake API invocation.
            HighlightText(new Rect(698,plant?111:656,558,27),DuelDeckChoiceLabel(plant),16,Cream);
        }
        void SavePkPreset(bool plant){
            var cards=plant?duelPlants:duelZombies;
            var old=plant?book.savedPkPlants:book.savedPkZombies;
            if(cards.Count>DuelSlots(plant)||!book.StorePkPreset(plant,cards.ToArray())){Tell("牌组无效，未保存");return;}
            if(!Save()){
                if(plant)book.savedPkPlants=old;else book.savedPkZombies=old;
                return;
            }
            Tell((plant?"植物":"僵尸")+"卡组已保存");
        }
        void LoadPkPreset(bool plant){
            int[] saved;
            if(!book.ReadPkPreset(plant,out saved)){Tell("没有可载入的有效卡组");return;}
            if(saved.Length>DuelSlots(plant)){
                Tell("卡组有 "+saved.Length+" 张，超过本局 "+DuelSlots(plant)+" 槽，当前选择未变");return;
            }
            var list=plant?duelPlants:duelZombies;
            list.Clear();list.AddRange(saved);ClearDuelPicker(plant);
            Tell((plant?"植物":"僵尸")+"卡组已载入");
        }
        void PkCatalog(bool plant,Game price){
            var cards=plant?duelPlants:duelZombies;
            int first=plant?0:Game.Walker,last=plant?Game.Walker:Game.Cards.Length;
            string prefix=plant?"pkPlant":"pkZombie";
            float cx=plant?320:960;
            string title=plant?"植物":"僵尸";
            HighlightText(new Rect(cx-200,143,400,41),title+(DuelSlots(plant)==1?" · 点卡替换":"选卡"),26,Cream);
            for(int card=first;card<last;card++){
                int id=card;Rect r=PkDeckCard(plant,id-first);
                bool hot=r.Contains(mouse),included=cards.Contains(id);
                if(hot){if(plant)pkPlantFocus=id;else pkZombieFocus=id;}
                // Unselected entries stay bright; selected entries are also visible in their own bank.
                CardFace(r,id,!included&&hot,hot,0,true,price);
                if(included){
                    Rect pic=PictureSlot(r);
                    B(pic.x,pic.y,pic.width,pic.height,Night,3,.48f);
                    B(pic.x+3,pic.y+3,Mathf.Min(42,pic.width-6),20,Night,3,.90f);
                    T(pic.x+3,pic.y+2,Mathf.Min(42,pic.width-6),20,"已选",13,Cream,1,true);
                }
                HighlightText(new Rect(r.x-12,r.yMax+5,r.width+24,27),Game.Cards[id].name,16,Cream);
                Hotspot(prefix+id,r.x,r.y,r.width,r.height,()=>{
                    if(plant)pkPlantFocus=id;else pkZombieFocus=id;
                    ToggleDuelCard(plant,id);
                });
            }
            // Compact inspection line and description; no large permanent backing panel.
            int focus=plant?pkPlantFocus:pkZombieFocus;
            var unit=Game.Cards[focus];
            float x=cx-239;
            B(x,520,478,82,Night,6,.80f);
            T(x+10,523,458,30,unit.name+"  ·  "+Price(price,focus)+"  冷却 "+(price.Cooldown(focus)*.1f).ToString("0.#")+" 秒",17,Cream,1,true);
            PkDeckDescription(new Rect(x+11,556,456,43),unit.desc,Cream);
            Btn(prefix+"Save",cx-152,601,145,33,"保存卡组",()=>SavePkPreset(plant),Bark,16);
            Btn(prefix+"Load",cx+7,601,145,33,"载入卡组",()=>LoadPkPreset(plant),book.HasPkPreset(plant)?Fern:Steel,16);
        }
        void PkRulingView(){
            zones.Clear();var r=match.record;
            B(0,0,W,H,Night,0,.56f);Board(228,185,824,414);
            T(255,211,770,63,"时间到，暂不判胜负",32,Ink,1,true);
            T(258,282,764,45,"场上还有 "+match.g.zombies.Count+" 只僵尸。这种情况的规则尚未确定。",20,Quiet,1);
            T(258,337,764,42,"双方行动已停止；本局不计输赢，也不计入智能体经验。",18,Quiet,1);
            T(258,389,764,42,match.failedSave?"记录尚未写入，请点击重试":"已保留本局记录  ·  "+r.id,16,match.failedSave?Red:Forest,1);
            if(match.failedSave)Btn("retry",488,486,304,57,"重试保存",()=>match.failedSave=!Save(),Red,20);
            else Btn("home",488,486,304,57,"返回主菜单",()=>{Return(false);inSetup=false;},Fern,20);
        }
        void PkAdvancedSettings(){
            // Settings are a separate optional center view. They do not replace either selected bank.
            B(365,157,550,433,Night,8,.91f);
            HighlightText(new Rect(375,167,530,42),"对战设置",25,Cream);
            Option("period",390,216,500,"对局时长 · "+period+" 秒",q=>period=Cycle(period/60,2,4,q)*60,true);
            Option("waves",390,270,500,"墓能恢复 · "+waves+" 个阶段",q=>waves=Cycle(waves,2,5,q),true);
            Option("plantLimit",390,324,243,"植物上限 "+DuelSlots(true)+" 张",q=>AdjustDuelLimit(true,q),true);
            Option("zombieLimit",647,324,243,"僵尸上限 "+DuelSlots(false)+" 张",q=>AdjustDuelLimit(false,q),true);
            Btn("seed",390,379,500,40,"种子 "+seed+" · 更换",()=>seed=1+Math.Abs(Guid.NewGuid().GetHashCode()%99999),Bark,18);
            Btn("sunPlan",390,429,500,40,sunPlan==Game.NearestSun?"工具 A · 就近":"工具 B · 向下",
                ()=>sunPlan=sunPlan==Game.NearestSun?Game.LowerSun:Game.NearestSun,Bark,17);
            Btn("agents",390,486,155,40,"智能体名册",()=>panel=Sheet.Agents,Fern,ButtonSize);
            Btn("atlas",562,486,155,40,"图鉴",()=>panel=Sheet.Atlas,Bark,ButtonSize);
            Btn("history",735,486,155,40,"战报",()=>panel=Sheet.Records,Bark,ButtonSize);
            T(378,538,524,35,"入家僵尸胜；到时清场植物胜，未清场暂不判胜负",15,Cream,1,true);
        }
        void DuelRoom(){
            // The native field remains behind the two banks. No second home/menu or decorative painted scene.
            Game price=PkDeckPricing();
            PkBank(true,price);
            PkBank(false,price);
            DuelHeading();
            if(pkAdvanced)PkAdvancedSettings();
            else{
                PkCatalog(true,price);
                PkCatalog(false,price);

            }
            StartArea();
        }
    }
}
