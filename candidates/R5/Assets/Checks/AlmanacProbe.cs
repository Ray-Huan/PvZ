#if GARDEN_TEST
using System;
using System.Linq;
using System.Collections;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        // Inject events into this Player's own IMGUI pass. No system input or clipboard.
        Event probeAtlasInput;
        void PageTargets(){
            foreach(var hit in zones){
                var point=ProbePoint(hit.rect.center);
                if(ox+hit.rect.x*ratio<0||oy+hit.rect.y*ratio<0||
                   ox+hit.rect.xMax*ratio>Screen.width||oy+hit.rect.yMax*ratio>Screen.height||
                   !hit.Contains(point)||zones.Any(other=>other.key!=hit.key&&other.rect.Overlaps(hit.rect)))
                    throw new Exception("off-screen or overlapping "+hit.key+" "+hit.rect);
            }
            if(zones.Any(z=>z.key=="field"||z.key=="start"||z.key=="defense"||z.key.StartsWith("card")))
                throw new Exception("underlying UI is active");
        }
        void GuidePoint(int x,int y,string target){
            var point=ProbePoint(OnBoard(new Rect(x,y,0,0)).position);
            if(zones.Single(a=>a.Contains(point)).key!=target)throw new Exception("reference target "+target);
            Tap(point);
        }
        void GuideEvent(EventType kind,float x,float y,float delta=0){
            probeAtlasInput=new Event{type=kind,mousePosition=new Vector2(x,y),button=0,delta=new Vector2(0,delta)};
        }
        void GuideCharacter(char c){
            probeAtlasInput=new Event{type=EventType.KeyDown,character=c,keyCode=KeyCode.None};
        }
        void GuideZoom(float delta){
            GuideEvent(EventType.ScrollWheel,345,331,delta);
            probeAtlasInput.modifiers=EventModifiers.Control;
        }
        Color32[] PortraitPixels(){
            var r=OnBoard(guideSide==AtlasPlants?new Rect(929,169,170,122):new Rect(925,182,163,170));
            var sample=new Texture2D(Mathf.RoundToInt(r.width*ratio),Mathf.RoundToInt(r.height*ratio),TextureFormat.RGB24,false);
            sample.ReadPixels(new Rect(ox+r.x*ratio,Screen.height-oy-r.yMax*ratio,sample.width,sample.height),0,0);
            var colors=sample.GetPixels32();
            Destroy(sample);
            return colors;
        }
        void CheckEntry(int id){
            int[] costs={50,100,50,175,150,200,60,75,105,125,200,110};
            string price=costs[id]+(id<Game.Walker?" 阳光":" 墓能");
            bool plant=id<Game.Walker;
            if(guideCard!=id||art[Game.Cards[id].id].image==null||art[Game.Cards[id].id].ms.Length<2||
                guideLines[0].text!=tips[id][0]||!guideLines.Any(s=>s.text.Contains("生命  "+Game.Cards[id].hp))||
                AtlasPricing.Cost(id)!=costs[id]||descriptionScroll!=0||
                ((plant||AtlasDuel)&&!guideLines.Any(s=>s.text.Contains("消耗 "+price)))||
                (!plant&&!guideLines.Any(s=>s.text.Contains("移速")))||
                (!AtlasDuel&&guideLines.Any(s=>s.text.Contains("PK")||s.text.Contains("工具 A")||s.text.Contains("工具 B")||s.text.Contains("双边")||s.text.Contains("墓能"))))
                throw new Exception("preview, real stats, context or scroll "+id);
            foreach(var line in guideLines){
                if(line.text.Contains("冷却")&&DescriptionStyle().CalcSize(new GUIContent(line.text)).x>
                   (id<Game.Walker?plantText:zombieText).width)throw new Exception("wrapped cost "+id+" "+line.text);
            }
        }
        IEnumerator AlmanacProbe(){
            string prefix="atlas-"+Screen.width+"x"+Screen.height+"-";
            var initial=JsonUtility.ToJson(book);
            var hand=deck.ToArray();
            Click("atlas");yield return render;
            PageTargets();
            AssertStep(guideSide==AtlasIndex&&panel==Sheet.Atlas&&guideCard==-1&&zones.Count==4&&
                zones.All(z=>new[]{"plants","zombies","transitions","dismiss"}.Contains(z.key)),
                "home to index / two real doors, transition, close, no unavailable targets");
            Capture(prefix+"index");
            GuidePoint(951,684,"transitions");yield return render;
            AssertStep(skipAtlasFade,"disable transitions");
            GuidePoint(298,440,"plants");yield return render;
            PageTargets();
            AssertStep(guideSide==AtlasPlants&&guideMatches.Count==6&&guideCard==Game.Pod&&AtlasFade==0,"plant sheet / six local cards / instant turn");
            Capture(prefix+"plants");
            var still=PortraitPixels();
            for(int n=0;n<9;n++)yield return render;
            AssertStep(!PortraitPixels().SequenceEqual(still)&&guideCard==Game.Pod,"plant preview pixels change without another click");
            AssertStep(compactAtlas&&zones.Count(z=>z.key.StartsWith("unit"))==6&&
                AtlasCardRect(true,true,0).width==59&&AtlasCardRect(true,true,0).height==85,"reference plant packet size at first open");
            Capture(prefix+"plants-small");
            AssertStep(AtlasCardRect(true,true,8).y==AtlasCardRect(true,true,0).y&&
                AtlasCardRect(true,true,9).y>AtlasCardRect(true,true,0).y&&
                AtlasCardRect(true,true,8).xMax<plantGrid.xMax-19,"nine plant columns leave room for the rail");
            GuideEvent(EventType.ScrollWheel,968,476,60);yield return render;
            AssertStep(descriptionLimit>0&&descriptionScroll==descriptionLimit&&gridScroll==0&&categoryScroll==0,
                "plant text reaches end independently of shelves and grid");
            Capture(prefix+"plant-bottom");
            GuidePoint(283,156,"unit0");yield return render;CheckEntry(0);
            GuideZoom(-3);yield return render;PageTargets();
            AssertStep(!compactAtlas&&guideCard==Game.Bloom&&zones.Count(z=>z.key.StartsWith("unit"))==6&&
                AtlasCardRect(true,false,0).width>59,"zoom larger, retain actual entries and selection");
            Capture(prefix+"plants-large");
            GuideZoom(3);yield return render;PageTargets();
            AssertStep(compactAtlas&&guideCard==Game.Bloom,"restore reference-size rack");
            for(int i=0;i<Game.Walker;i++){
                Click("unit"+i);yield return render;CheckEntry(i);
                if(i==Game.Frost)Capture(prefix+"frost");
            }
            AssertStep(guideMatches.Distinct().Count()==6&&plantShelves.Length==5&&
                plantShelves.All(x=>x.cards.Length>0)&&!zones.Any(z=>z.key=="shelf5"),
                "all six plant entries, only implemented groups");
            Click("shelf1");yield return render;PageTargets();
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Bark})&&guideCard==Game.Bark&&!zones.Any(z=>z.key=="unit1"),"nut filter drops hidden selection and hits");
            Capture(prefix+"nut");
            Click("shelf3");yield return render;PageTargets();
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Bloom})&&guideCard==Game.Bloom,"sunflower filter exact");
            Click("shelf4");yield return render;PageTargets();
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Burst})&&guideCard==Game.Burst,"explosive filter exact");
            Click("allPlants");yield return render;PageTargets();
            GuidePoint(700,680,"search");yield return render;
            GuideEvent(EventType.MouseDown,700,677);yield return render;
            GuideEvent(EventType.MouseUp,700,677);yield return render;
            GuideCharacter('豌');yield return render;
            AssertStep(guideQuery=="豌"&&guideCard==Game.Pod&&guideMatches.Count==1,"first text event refilters without enter / "+guideQuery+" id="+guideCard);
            GuideCharacter('豆');yield return render;
            AssertStep(guideQuery=="豌豆"&&guideMatches.SequenceEqual(new[]{Game.Pod})&&guideGroup==0,"two Chinese characters in TextField");
            Capture(prefix+"query");
            Click("clearQuery");yield return render;
            AssertStep(guideQuery==""&&guideMatches.Count==6,"clear restores plant results");
            foreach(char c in " 射手 "){GuideCharacter(c);yield return render;}
            AssertStep(guideMatches.OrderBy(x=>x).SequenceEqual(new[]{1,3,5}),"trimmed three-shooter search");
            Click("unit3");yield return render;
            GuideCharacter('冰');yield return render;
            AssertStep(guideCard==-1&&guideMatches.Count==0&&guideLines.Count==0,"miss clears both selected card and text");
            for(int n=0;n<35;n++){GuideCharacter('长');yield return render;}
            AssertStep(guideQuery.Length==SearchLimit&&guideMatches.Count==0,"long input bounded / empty results");
            PageTargets();Capture(prefix+"empty");
            Click("resetShelf");yield return render;
            AssertStep(guideQuery==""&&guideCard==Game.Pod,"reset from empty");
            GuideEvent(EventType.ScrollWheel,65,304,99);yield return render;
            AssertStep(categoryScroll==0&&zones.Any(z=>z.key=="shelf4")&&!zones.Any(z=>z.key=="shelf5"),"no false scrolling categories");
            Click("shelf2");yield return render;
            AssertStep(guideMatches.OrderBy(x=>x).SequenceEqual(new[]{1,3,5}),"local ranged group");
            Capture(prefix+"shooters");
            Click("unit5");yield return render;
            Click("search");yield return render;
            foreach(char c in "RePeAt"){GuideCharacter(c);yield return render;}
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Repeat})&&guideCard==Game.Repeat,"case-insensitive code / matching selection retained");
            GuidePoint(1112,685,"dismiss");yield return render;
            AssertStep(panel==Sheet.Atlas&&guideSide==AtlasIndex&&guideQuery==""&&categoryScroll==0,"plant close to index resets query and scroll");
            Click("transitions");yield return render;
            GuidePoint(926,337,"zombies");
            AssertStep(!skipAtlasFade&&AtlasFade>0,"turn animation enabled");
            yield return render;
            for(int n=0;AtlasFade>0&&n<32;n++)yield return render;
            AssertStep(AtlasFade==0&&guideSide==AtlasZombies&&guideMatches.Count==6&&guideCard==Game.Walker,"zombie page starts with walker");
            PageTargets();Capture(prefix+"zombies");
            still=PortraitPixels();
            for(int n=0;n<9;n++)yield return render;
            AssertStep(!PortraitPixels().SequenceEqual(still)&&guideCard==Game.Walker,"zombie preview pixels change without another click");
            AssertStep(compactAtlas&&zones.Count(z=>z.key.StartsWith("unit"))==6&&
                AtlasCardRect(false,true,0).width==95&&AtlasCardRect(false,true,0).height==135,
                "reference zombie packet size, real cards only");
            Capture(prefix+"zombies-small");
            AssertStep(AtlasCardRect(false,true,6).y==AtlasCardRect(false,true,0).y&&
                AtlasCardRect(false,true,7).y>AtlasCardRect(false,true,0).y&&
                AtlasCardRect(false,true,6).xMax<zombieGrid.xMax-19,"seven zombie columns leave room for the rail");
            GuidePoint(189,204,"unit11");yield return render;CheckEntry(11);
            GuideZoom(-3);yield return render;PageTargets();
            AssertStep(!compactAtlas&&guideCard==Game.Drum&&zones.Count(z=>z.key.StartsWith("unit"))==6,
                "zombie zoom preserves selection and all six");
            Capture(prefix+"zombies-large");
            GuideZoom(3);yield return render;PageTargets();
            for(int i=Game.Walker;i<Game.Cards.Length;i++){
                Click("unit"+i);yield return render;CheckEntry(i);
                if(i==Game.Hop)Capture(prefix+"pole");
            }
            AssertStep(guideLines.Any(a=>a.text.Contains("移速"))&&
                !guideLines.Any(a=>a.text.Contains("墓能")||a.text.Contains("PK")||a.text.Contains("工具")),
                "classic zombie details show real stats, no PK economy");
            Click("unit10");yield return render;CheckEntry(10);
            AssertStep(descriptionLimit>0,"scrollable real shield description");
            GuideEvent(EventType.ScrollWheel,998,533,60);yield return render;
            AssertStep(descriptionScroll==descriptionLimit&&descriptionScroll>0,"description wheel bottom clamps");
            Capture(prefix+"scrolled");
            Click("unit6");yield return render;CheckEntry(6);
            AssertStep(descriptionLimit>0,"walker text overflows before attempting rail drag / limit="+descriptionLimit);
            GuideEvent(EventType.MouseDown,1128,442);yield return render;
            AssertStep(atlasDrag!=0&&!dragText,"walker rail captured at top");
            GuideEvent(EventType.MouseDrag,1128,593);yield return render;
            GuideEvent(EventType.MouseUp,1128,593);yield return render;
            AssertStep(descriptionScroll==descriptionLimit&&descriptionLimit>0,"description rail drag");
            AssertStep(atlasDrag==0,"release clears scroll ownership");
            GuideEvent(EventType.MouseDown,952,451);yield return render;
            GuideEvent(EventType.MouseDrag,952,698);yield return render;
            GuideEvent(EventType.MouseUp,952,698);yield return render;
            AssertStep(descriptionScroll==0&&atlasDrag==0,"pan down beyond view clamps to top and releases");
            AssertStep(zombieShelves.Length==4&&zones.Count(z=>z.key.StartsWith("shelf"))==4&&
                zombieShelves.All(s=>s.cards.Length>0&&s.cards.All(c=>c>=Game.Walker&&c<Game.Cards.Length)),
                "four populated local categories, no empty or unavailable targets");
            GuidePoint(116,685,"shelf0");yield return render;
            AssertStep(guideMatches.Count==6&&guideCard==Game.Walker,"zombie tabs return to real set");
            Click("shelf1");yield return render;PageTargets();CheckEntry(Game.Guard);
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Guard,Game.Brute})&&
                zones.Count(z=>z.key.StartsWith("unit"))==2&&!zones.Any(z=>z.key=="unit6"),"armour filters cards and hits");
            Click("unit10");yield return render;CheckEntry(Game.Brute);
            Capture(prefix+"armour");
            Click("shelf2");yield return render;PageTargets();CheckEntry(Game.Hop);
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Hop,Game.Dash}),"vault and speed group");
            Click("shelf3");yield return render;PageTargets();CheckEntry(Game.Drum);
            AssertStep(guideMatches.SequenceEqual(new[]{Game.Drum}),"flag support group");
            Click("shelf0");yield return render;
            AssertStep(guideMatches.Count==6&&guideCard==Game.Drum,"all retains a still-visible choice");
            probeAtlasInput=new Event{type=EventType.KeyDown,keyCode=KeyCode.F,modifiers=EventModifiers.Control};
            yield return render;GuideCharacter('铁');yield return render;
            AssertStep(guideQuery=="铁"&&guideMatches.SequenceEqual(new[]{Game.Guard,Game.Brute}),
                "Ctrl+F searches zombies / field="+showZombieSearch+" text="+guideQuery+" ids="+string.Join(",",guideMatches));
            Capture(prefix+"zombie-query");
            GuideEvent(EventType.MouseDown,1128,442);yield return render;
            AssertStep(atlasDrag!=0,"description drag in progress");
            GoBack();yield return render;
            AssertStep(panel==Sheet.Atlas&&guideSide==AtlasIndex&&atlasDrag==0,"Escape path back to index releases drag");
            GuidePoint(1123,685,"dismiss");yield return render;
            AssertStep(panel==Sheet.None&&!inSetup&&match==null&&JsonUtility.ToJson(book)==initial,"home restored, archive unchanged");
            Click("defense");yield return render;Click("atlas");yield return render;
            Click("plants");yield return render;Click("unit4");yield return render;
            GoBack();yield return render;GoBack();yield return render;
            AssertStep(inSetup&&Defense&&panel==Sheet.None&&deck.SequenceEqual(hand),"defense selection and order retained");
            if(!zones.Any(z=>z.key=="duel")&&zones.Any(z=>z.key=="back")){
                Click("back");yield return render;
            }
            Click("duel");yield return render;
            int left=leftChoice,right=rightChoice;
            if(!zones.Any(z=>z.key=="sunPlan")&&zones.Any(z=>z.key=="pkOptions")){
                Click("pkOptions");yield return render;
            }
            Click("sunPlan");yield return render;Click("atlas");yield return render;
            Click("plants");yield return render;Click("unit3");yield return render;
            AssertStep(AtlasDuel&&sunPlan==Game.LowerSun&&guideLines.Any(a=>a.text.Contains("消耗 175 阳光"))&&
                guideLines.Any(a=>a.text=="冷却 8 秒")&&!guideLines.Any(a=>a.text.Contains("工具 B")),
                "duel atlas uses actual card price and cooldown without leaking trial labels");
            Click("dismiss");yield return render;Click("dismiss");yield return render;
            AssertStep(inSetup&&!Defense&&panel==Sheet.None&&left==leftChoice&&right==rightChoice&&sunPlan==Game.LowerSun,"PK settings retained");
            if(!zones.Any(z=>z.key=="start")&&zones.Any(z=>z.key=="pkOptions")){
                Click("pkOptions");yield return render;
            }
            Click("start");yield return render;
            if(panel==Sheet.Replace){Click("replace");yield return render;}
            Click("menu");yield return render;
            var state=JsonUtility.ToJson(match.g);bool wasPaused=match.paused;
            AssertStep(panel==Sheet.GameMenu&&!match.Metered&&!RunClock,"offline PK menu");
            // Exercise the integrated pause menu.
            Click("atlas");yield return render;
            AssertStep(guideSide==AtlasIndex,"menu handoff starts at index");
            Click("zombies");yield return render;Click("unit10");yield return render;
            Click("findZombie");yield return render;PageTargets();
            AssertStep(showZombieSearch&&zones.Any(z=>z.key=="search")&&!zones.Any(z=>z.key=="findZombie"),
                "clickable zombie search hint opens the same field while paused");
            for(int n=0;n<15;n++)yield return render;
            Click("dismiss");yield return render;
            AssertStep(panel==Sheet.Atlas&&guideSide==AtlasIndex&&!RunClock,"battle details close to frozen index");
            Click("dismiss");yield return render;
            AssertStep(panel==Sheet.GameMenu&&match.paused==wasPaused&&!RunClock&&JsonUtility.ToJson(match.g)==state,
                "sheet handoff returns to menu / full offline PK board unchanged");
            Return(true);yield return render;
            AssertStep(!link.Ready&&match==null,"no model link");
        }
    }
}
#endif
