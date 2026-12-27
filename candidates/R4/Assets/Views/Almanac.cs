using System;
using System.Collections.Generic;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        // Presentation order only. All choices and prices use the original card ids.
        const int AtlasIndex=-1,AtlasPlants=0,AtlasZombies=1;
        // List only categories with real local entries; no unimplemented reference shortcuts.
        static readonly (string label,int[] cards)[] plantShelves={
            ("已解锁",new[]{Game.Pod,Game.Bloom,Game.Burst,Game.Bark,Game.Frost,Game.Repeat}),
            ("坚果植物",new[]{Game.Bark}),
            ("射手植物",new[]{Game.Pod,Game.Frost,Game.Repeat}),
            ("阳光植物",new[]{Game.Bloom}),
            ("爆炸植物",new[]{Game.Burst})
        };
        static readonly (string label,int[] cards)[] zombieShelves={
            ("全部僵尸",new[]{Game.Walker,Game.Drum,Game.Hop,Game.Guard,Game.Brute,Game.Dash}),
            ("防具僵尸",new[]{Game.Guard,Game.Brute}),
            ("突进僵尸",new[]{Game.Hop,Game.Dash}),
            ("支援僵尸",new[]{Game.Drum})
        };
        (string label,int[] cards)[] Shelves => guideSide==AtlasPlants?plantShelves:zombieShelves;
        readonly List<int> guideMatches=new List<int>();
        readonly List<(string text,int ink)> guideLines=new List<(string,int)>();
        string guideQuery="";
        int guideGroup;
        float categoryScroll,gridScroll,descriptionScroll,descriptionLimit;
        bool skipAtlasFade,focusSearch,blurSearch,showZombieSearch,compactAtlas=true;
        bool releaseDrag,dragText;
        int atlasDrag;
        float scrollGrab;
        double atlasTurned;
        const float TurnSeconds=.16f;
        float AtlasFade => skipAtlasFade?0:Mathf.Clamp01(1-(float)(Now-atlasTurned)/TurnSeconds);

        void TurnAtlas(int side){
            guideSide=side;
            guideCard=-1;
            guideGroup=0;
            guideQuery="";
            guideMatches.Clear();
            guideLines.Clear();
            categoryScroll=gridScroll=descriptionScroll=descriptionLimit=0;
            focusSearch=showZombieSearch=false;
            blurSearch=true;
            atlasTurned=Now;
            if(side!=AtlasIndex)FilterAtlas();
        }
        void ChooseShelf(int index){
            guideGroup=index;
            guideQuery="";
            blurSearch=true;
            if(index==0)categoryScroll=0;
            FilterAtlas();
        }
        void SearchAtlas(string value){
            if(guideQuery==value)return;
            guideQuery=value;
            FilterAtlas();
        }
        void FilterAtlas(){
            var term=guideQuery.Trim();
            gridScroll=0;
            guideMatches.Clear();
            foreach(int id in Shelves[guideGroup].cards){
                var unit=Game.Cards[id];
                if(unit.name.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0||
                   unit.id.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)guideMatches.Add(id);
            }
            InspectCard(guideMatches.Contains(guideCard)?guideCard:guideMatches.Count==0?-1:guideMatches[0]);
        }
        bool AtlasDuel => match!=null?!match.g.defense:inSetup&&!Defense;
        Game AtlasPricing => match!=null?match.g:atlasDay;
        int AtlasVersion => match!=null?match.g.revision:AtlasDuel?sunPlan:Game.NearestSun;
        int AtlasCooldown(int card)=>match!=null?match.g.Cooldown(card):AtlasDuel?Game.Cards[card].cd:atlasDay.Cooldown(card);
        static string GuideSeconds(int ticks) => (ticks/(float)Game.TicksPerSecond).ToString("0.#")+" 秒";
        void InspectCard(int id){
            guideCard=id;
            releaseDrag=true;
            descriptionScroll=descriptionLimit=0;
            guideLines.Clear();
            if(id<0)return;
            bool plant=id<Game.Walker;
            var card=Game.Cards[id];
            var description=tips[id];
            bool duel=AtlasDuel,historic=duel&&AtlasVersion<Game.NearestSun;
            string first=historic&&id==Game.Bloom?"旧局每 10 秒产 15 阳光。":description[0];
            guideLines.Add((first,GuideBlue));
            guideLines.Add(("生命  "+card.hp,GuideRed));
            if(plant){
                guideLines.Add(("消耗 "+Price(AtlasPricing,id),Ink));
                guideLines.Add(("冷却 "+GuideSeconds(AtlasCooldown(id)),Ink));
            }else{
                guideLines.Add(("啃咬  "+card.damage+" 点 / "+GuideSeconds(card.interval),GuideRed));
                guideLines.Add(("移速  每秒 "+card.speed.ToString("0.##")+" 格",Ink));
                if(duel){
                    guideLines.Add(("消耗 "+Price(AtlasPricing,id),Ink));
                    guideLines.Add(("冷却 "+GuideSeconds(AtlasCooldown(id)),Ink));
                }
            }
            if(historic)guideLines.Add(("旧局沿用本局规则",GuideRed));
            for(int i=1;i<description.Length;i++){
                // Bloom's two source tips describe mutually exclusive economies.
                if(id==Game.Bloom){
                    if(!duel&&i==2||duel&&i==1||historic&&i==2)continue;
                    if(duel&&i==2){
                        int seconds=match!=null?match.g.seconds:period;
                        guideLines.Add(("首产 "+GuideSeconds(Game.DuelFirstSun(seconds))+"，之后每 10 秒自动到账。",Ink));
                        continue;
                    }
                }
                guideLines.Add((description[i],Ink));
            }
            if(!plant)guideLines.Add((duel?"选定行后从右侧入场。":"关卡中由来敌自动入场。",Ink));
            // Tactics follow Combat.PlantPhase / ZombiePhase and the active economy.
            switch(id){
                case Game.Pod:
                    guideLines.Add(("豌豆击中前方最近的僵尸后消失。把射手种在坚果墙后，能让它在僵尸啃食时继续攻击。",Ink));break;
                case Game.Bloom:
                    guideLines.Add((duel?"阳光储量上限为 "+Game.Cap+"，留意产出前的余量。":"阳光落地后只停留 8.5 秒。储量已满时，先种下植物再收集。",Ink));break;
                case Game.Bark:
                    guideLines.Add(("让坚果墙挡在射手前方。遇到撑杆僵尸时，前后留两道防线，第二道能拦下跳过来的僵尸。",Ink));break;
                case Game.Frost:
                    guideLines.Add(("减速只影响行走，不会延长啃咬的间隔。尽量在僵尸接近防线前命中它。",Ink));break;
                case Game.Burst:
                    guideLines.Add(("以种下的位置为中心，前后左右各覆盖一格，也能波及斜角的敌人。",Ink));break;
                case Game.Repeat:
                    guideLines.Add(("两颗豌豆分别判定命中。第一颗消灭前排目标后，第二颗还能击中后面的僵尸。",Ink));break;
                case Game.Walker:
                    guideLines.Add(("没有防具，也不能跳跃。遇到坚果墙时会停下来，直到前方不再有植物阻挡。",Ink));break;
                case Game.Hop:
                    guideLines.Add(("用前排植物消耗它的跳跃，再用后排坚果墙挡住它。",Ink));break;
                case Game.Dash:
                    guideLines.Add(("速度快，但生命比普通僵尸低。可用寒冰射手拖慢它的脚步。",Ink));break;
                case Game.Guard:
                case Game.Brute:
                    guideLines.Add(("防具破损后仍会前进。寒冰射手能在它靠近坚果墙前争取更多射击时间。",Ink));break;
                case Game.Drum:
                    guideLines.Add(("旗帜不会为自己加速。先消灭旗手，可以让附近的队伍慢下来。",Ink));break;
            }
        }

        // The reference fills a 1236 by 717 client. Keep the game's own transform for its other views.
        const float AtlasWidth=1236,AtlasHeight=717;
        Rect atlasFrame;
        float AtlasPadding=>guideSide==AtlasIndex?0:Mathf.Clamp((Screen.height/ratio*AtlasWidth/atlasFrame.width-AtlasHeight)*.5f,0,28);
        Vector2 atlasPointer;
        Rect OnBoard(Rect r){
            float sx=atlasFrame.width/AtlasWidth,sy=atlasFrame.height/AtlasHeight;
            return new Rect(atlasFrame.x+r.x*sx,atlasFrame.y+r.y*sy,r.width*sx,r.height*sy);
        }
        void AtlasHit(string id,Rect r,Action call){
            if(!repaint)return;
            var b=OnBoard(r);
            Hotspot(id,b.x,b.y,b.width,b.height,call);
        }
        void Atlas(){
            // Preserve card proportions on non-reference aspect ratios. Paper fills the margins.
            float scaleFactor=Mathf.Min(Screen.width/(AtlasWidth*ratio),Screen.height/(AtlasHeight*ratio));
            float w=AtlasWidth*scaleFactor,h=AtlasHeight*scaleFactor;
            if(repaint){
                float screenW=Screen.width/ratio,screenH=Screen.height/ratio;
                B((W-screenW)*.5f,(H-screenH)*.5f,screenW,screenH,0xc9a777);
            }
            atlasFrame=new Rect((W-w)/2,(H-h)/2,w,h);
            var scale=new Vector3(w/AtlasWidth,h/AtlasHeight,1);
            atlasPointer=new Vector2((mouse.x-atlasFrame.x)/scale.x,(mouse.y-atlasFrame.y)/scale.y);
            var original=GUI.matrix;
            GUI.matrix=original*Matrix4x4.TRS(atlasFrame.position,Quaternion.identity,scale);
#if GARDEN_TEST
            var originalEvent=Event.current;
            if(originalEvent.type==EventType.Layout&&probeAtlasInput!=null){
                Event.current=probeAtlasInput;
                probeAtlasInput=null;
            }
#endif
            try{
                if(repaint)AtlasPaper();
                if(guideSide==AtlasIndex){
                    if(repaint)AtlasCover();
                }else{
                    if(guideSide==AtlasPlants)PlantCategories();
                    else if(repaint)ZombieCategories();
                    AtlasSearch();
                    AtlasGrid();
                    if(guideCard>=0)AtlasDetails();
                }
                if(repaint){
                    AtlasButton("dismiss",new Rect(guideSide==AtlasIndex?1050:1032,666,guideSide==AtlasIndex?166:159,35),
                        "关闭",GoBack,true);
                    if(AtlasFade>0)B(0,-AtlasPadding,AtlasWidth,AtlasHeight+2*AtlasPadding,Deep,0,AtlasFade*.48f);
                }
            }finally{
#if GARDEN_TEST
                Event.current=originalEvent;
#endif
                GUI.matrix=original;
            }
        }
        void ReleaseAtlasInput(){
            if(!blurSearch&&!releaseDrag)return;
            if(blurSearch)GUIUtility.keyboardControl=0;
            if(atlasDrag!=0&&GUIUtility.hotControl==atlasDrag)GUIUtility.hotControl=0;
            atlasDrag=0;blurSearch=releaseDrag=dragText=false;
        }
        const string SearchControl="almanac-search";
        const int SearchLimit=32;
        GUIStyle searchStyle;
        void AtlasSearch(){
            var e=Event.current;
            bool shortcut=e.type==EventType.KeyDown&&e.control&&e.keyCode==KeyCode.F;
            if(shortcut){showZombieSearch=true;focusSearch=true;}
            bool plant=guideSide==AtlasPlants;
            if(!plant&&!showZombieSearch)return;
            var r=plant?new Rect(610,657,178,43):new Rect(816,657,178,43);
            bool clear=guideQuery.Length>0;
            var field=new Rect(r.x+10,r.y+5,r.width-(clear?52:20),r.height-10);
            if(searchStyle==null){
                searchStyle=new GUIStyle(Style(19,false,1)){padding=new RectOffset(5,5,0,0)};
                searchStyle.normal.textColor=C(Cream);
                searchStyle.focused.textColor=C(Cream);
            }
            if(e.type==EventType.MouseDown&&!r.Contains(e.mousePosition))GUIUtility.keyboardControl=0;
            B(r.x,r.y,r.width,r.height,Soil,2);
            B(r.x+2,r.y+2,r.width-4,r.height-4,GUI.GetNameOfFocusedControl()==SearchControl?Gold:Pale,1);
            B(r.x+6,r.y+4,r.width-12,r.height-8,Quiet,2);
            B(r.x+9,r.y+6,r.width-18,r.height-12,SearchBrown,1);
            GUI.SetNextControlName(SearchControl);
            string next=GUI.TextField(field,guideQuery,SearchLimit,searchStyle);
            if(focusSearch){GUI.FocusControl(SearchControl);focusSearch=false;}
            if(shortcut&&e.type!=EventType.Used)e.Use();
            if(e.type!=EventType.Repaint)SearchAtlas(next);
            if(!repaint)return;
            if(!clear&&GUI.GetNameOfFocusedControl()!=SearchControl)Pen(field,plant?"搜索植物":"搜索僵尸",GuideBody,Chalk);
            AtlasHit("search",field,()=>focusSearch=true);
            if(clear){
                var reset=new Rect(r.xMax-39,r.y+4,33,35);
                Pen(reset,"×",25,reset.Contains(atlasPointer)?Gold:Cream);
                AtlasHit("clearQuery",reset,()=>{SearchAtlas("");focusSearch=true;});
            }
        }

        // The scroll owner stays stable across layout and repaint, even for a short entry.
        void AtlasScroll(Rect view,Rect rail,float total,ref float offset,bool plant,bool pan=false){
            int id=GUIUtility.GetControlID((int)rail.x,FocusType.Passive,rail);
            float limit=Mathf.Max(0,total-view.height);
            if(limit<=0){
                if(atlasDrag==id){
                    if(GUIUtility.hotControl==id)GUIUtility.hotControl=0;
                    atlasDrag=0;
                }
                offset=0;return;
            }
            float thumb=Mathf.Clamp(rail.height*view.height/total,36,rail.height-8);
            float travel=rail.height-thumb;
            var e=Event.current;
            var p=e.mousePosition;
            if(e.type==EventType.ScrollWheel&&atlasDrag==0&&(view.Contains(p)||rail.Contains(p))){
                offset+=e.delta.y*16;e.Use();
            }
            if(e.type==EventType.MouseDown&&e.button==0&&GUIUtility.hotControl==0&&
               (rail.Contains(p)||pan&&view.Contains(p))){
                dragText=!rail.Contains(p);
                float local=p.y-rail.y-travel*offset/limit;
                scrollGrab=dragText?p.y+offset:local>=0&&local<=thumb?local:thumb*.5f;
                GUIUtility.hotControl=atlasDrag=id;
            }
            if(atlasDrag==id){
                if(GUIUtility.hotControl!=id)atlasDrag=0;
                else if(e.type==EventType.Ignore){GUIUtility.hotControl=atlasDrag=0;}
                else if(e.type==EventType.MouseDown||e.type==EventType.MouseDrag||e.type==EventType.MouseUp){
                    offset=dragText?scrollGrab-p.y:(p.y-rail.y-scrollGrab)*limit/travel;
                    if(e.type==EventType.MouseUp)GUIUtility.hotControl=atlasDrag=0;
                    e.Use();
                }
            }
            offset=Mathf.Clamp(offset,0,limit);
            float top=rail.y+travel*offset/limit;
            int track=plant?RailBrown:RailStone;
            B(rail.x,rail.y,rail.width,rail.height,track,4);
            B(rail.x+1,top+1,rail.width-2,thumb-2,plant?ThumbWood:ThumbStone,4);
            for(int i=-1;i<=1;i++)B(rail.x+4,top+thumb*.5f+i*5-1,rail.width-8,2,track,1);
        }
        const float ShelfStep=39;
        static readonly Rect categoryView=new Rect(32,158,131,12*ShelfStep);
        static readonly Rect plantText=new Rect(880,365,249,232),zombieText=new Rect(875,440,239,153);
        static readonly Rect plantRail=new Rect(1134,361,18,242),zombieRail=new Rect(1119,435,18,164);
        const float ParagraphGap=9;
        void PlantCategories(){
            B(26,112,146,537,AtlasTrayBrown,3);
            var title=new Rect(36,121,127,31);
            ShelfLabel(title,"分类查询",title.Contains(atlasPointer));
            AtlasHit("allPlants",title,()=>ChooseShelf(0));
            AtlasScroll(categoryView,new Rect(164,121,14,502),plantShelves.Length*ShelfStep,ref categoryScroll,true);
            if(!repaint)return;
            GUI.BeginGroup(categoryView);
            try{
                for(int n=0;n<plantShelves.Length;n++){
                    int index=n;
                    var row=new Rect(4,2+n*ShelfStep-categoryScroll,127,31);
                    var hit=new Rect(row.position+categoryView.position,row.size);
                    if(!categoryView.Overlaps(hit))continue;
                    ShelfLabel(row,plantShelves[n].label,hit.Contains(atlasPointer),n==guideGroup);
                    hit.yMin=Mathf.Max(hit.yMin,categoryView.yMin);
                    hit.yMax=Mathf.Min(hit.yMax,categoryView.yMax);
                    AtlasHit("shelf"+n,hit,()=>ChooseShelf(index));
                }
            }finally{GUI.EndGroup();}
        }
        void ZombieCategories(){
            for(int n=0;n<zombieShelves.Length;n++){
                int index=n;
                AtlasButton("shelf"+n,new Rect(38+n*195,666,155,35),zombieShelves[n].label,()=>ChooseShelf(index),false,n==guideGroup);
            }
            if(!showZombieSearch){
                var search=new Rect(790,666,229,35);
                Pen(search,"仅基础僵尸  Ctrl+F 搜索",GuideCategory,search.Contains(atlasPointer)?GuideBlue:Soil);
                AtlasHit("findZombie",search,()=>{showZombieSearch=focusSearch=true;});
            }
        }
        void AtlasDetails(){
            bool plant=guideSide==AtlasPlants;
            if(repaint)Portrait(plant);
            var view=plant?plantText:zombieText;
            float total=0;
            foreach(var line in guideLines)
                total+=DescriptionStyle(line.ink==GuideBlue).CalcHeight(new GUIContent(line.text),view.width)+ParagraphGap;
            total-=ParagraphGap;
            descriptionLimit=Mathf.Max(0,total-view.height);
            AtlasScroll(view,plant?plantRail:zombieRail,total,ref descriptionScroll,plant,true);
            if(!repaint)return;
            GUI.BeginGroup(view);
            try{
                float top=-descriptionScroll;
                foreach(var line in guideLines){
                    var content=DescriptionStyle(line.ink==GuideBlue);
                    float height=content.CalcHeight(new GUIContent(line.text),view.width);
                    content.normal.textColor=C(line.ink);
                    GUI.Label(new Rect(0,top,view.width,height),line.text,content);
                    top+=height+ParagraphGap;
                }
            }finally{GUI.EndGroup();}
        }
    }
}
