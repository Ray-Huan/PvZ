using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Garden {
    public sealed partial class Courtyard : MonoBehaviour {
        const float W=1280,H=800;
        Archive store;
        Scrapbook book {get{return store.book;}}
        string folder,crash="",notice="";
        double noticeUntil;
        readonly ModelLink link=new ModelLink();
        readonly Dictionary<string,AudioClip> sounds=new Dictionary<string,AudioClip>();
        readonly Dictionary<string,double> played=new Dictionary<string,double>();
        AudioSource sfx;
        enum Entrance {Defense,Duel}
        enum Sheet {None,Atlas,Agents,Editor,Records,Rules,Leave,Consent,Replace,Restart,Settings,Details,GameMenu,DamageStats}
        Entrance mode;
        Sheet panel;
        Battle match;
        int sunPlan=Game.NearestSun;
        int plantChoice=-1,leftChoice=1,rightChoice=2,period=180,waves=3,seed=3427;
        readonly int[] days={120,180,240,180}, flags={3,4,5,2}, daySeeds={3427,9781,62716,42704}, ranks={0,1,2,1};
        // Adventure chapters only, ordered like days. A scenario can impose a tighter one-round limit.
        readonly int[] daySlots={Game.DefaultSeedSlots,Game.DefaultSeedSlots,Game.DefaultSeedSlots,Game.DefaultSeedSlots};
        int? roundSlotLimit;
        int difficulty=-1; // -1 follows the chapter. An explicit choice is independent of the pilot's strategy.
        int AdventureLevel => difficulty<0?ranks[book.chapter]:difficulty;
        readonly string[] dayNames={"晨光初至","午后突袭","暮色长阵","潮声迭起"},skills={"简单","普通","困难"};
        int selected=-3,guideSide=AtlasIndex,guideCard=-1,agentIndex=1;
        float ratio,ox,oy,sim;
        double last,begin;
        bool dragging,shutdown;
        Vector2 mouse;
        double Now { get{return Time.realtimeSinceStartupAsDouble;} }
        string Root {get{return Application.streamingAssetsPath;}}
        bool Defense {get{return mode==Entrance.Defense;}}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach(){
            if(SceneManager.GetActiveScene().name=="Courtyard")
                new GameObject("芽垒协议 · 晨露庭院").AddComponent<Courtyard>();
        }
        void Awake(){
            try{
                Application.targetFrameRate=60;
                QualitySettings.vSyncCount=0;
                Application.runInBackground=true;
#if GARDEN_TEST
                folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Probe06");
                if(string.IsNullOrEmpty(ProbeName()))throw new InvalidOperationException("仅用于受控验收");
#elif GARDEN_PORTABLE
                folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"PlayerData06");
#else
                folder=Application.persistentDataPath;
#endif
                store=new Archive(folder);
                book.chapter=Mathf.Clamp(book.chapter,0,dayNames.Length-1);
                if(book.hasSave&&book.save.winner!=0){
                    try{if(book.Close(book.save))Save();}
                    catch{store.warning="未能重算上局，请保留存档查验";}
                }
                if(book.hasSave&&book.save.Online&&book.save.winner==0){
                    book.hasSave=false;book.save=new RoundLog();Save();
                    store.warning="上局包含模型，已停止，不会自动续费";
                }
                art.Load(Root);
                field=new FieldSprites(transform,W,H);
                sfx=gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake=false;
                foreach(string key in "click select plant pick shot hit bite dig vault boom arrival mower".Split(' ')){
                    var clip=Resources.Load<AudioClip>("Sfx/"+key);
                    if(clip==null||!clip.LoadAudioData())throw new InvalidDataException("Sfx/"+key);
                    sounds.Add(key,clip);
                }
                if(!string.IsNullOrEmpty(store.warning))Tell(store.warning);
                last=Now;
#if GARDEN_TEST
                StartCoroutine(Probe());
#endif
            }catch(Exception e){
                crash="启动受阻 · 请检查游戏文件、存档写入权限或重复启动  "+e.GetType().Name;
#if GARDEN_TEST
                Debug.LogError(e.ToString());Application.Quit(21);
#endif
            }
        }
        void Tell(string info){notice=info;noticeUntil=Now+2.8;}
        bool Save(){
            bool ok=store.Write();if(!ok)Tell("存档写入失败，请检查磁盘后重试");return ok;
        }
        void Play(string key,float volume=.68f){
            if(!book.sound||sfx==null)return;
            double t; if(played.TryGetValue(key,out t)&&Now-t<.087)return;
            played[key]=Now;sfx.PlayOneShot(sounds[key],volume);
        }
        void AudioEvents(Game g){
            foreach(var fx in g.events)if(fx.tick==g.tick){
                switch(fx.type){
                    case "spawn":Play(fx.card<6?"plant":"arrival",fx.card<6?.75f:.42f);break;
                    case "gate": Play("mower");break;
                    case "fire": Play("shot",.37f);break;
                    case "bite": Play("bite",.48f);break;
                    case "jump": Play("vault");break;
                    case "earn": Play("pick");break;
                    case "dig": Play("dig");break;
                    case "move":Play("plant");break;
                    case "burst":Play("boom");break;
                    case "hit": if(fx.card>=6)Play("hit",.44f);break;
                }
            }
        }
        Profile Pilot(int index){return index<0?null:book.roster[index];}
        string Label(int n){
            var a=Pilot(n);
            if(!Defense&&a!=null&&!a.Api)return "离线规则 · "+a.name;
            return AgentReadiness.Choice(a,link.Ready,link.Providers,a==null||a.Api?"":skills[a.level]+"策略");
        }
        public static int Cycle(int value,int first,int count,int delta){
            return first+((value-first+count+delta)%count);
        }
        Profile Left {get{return Pilot(Defense?plantChoice:leftChoice);}}
        Profile Right {get{return Defense?null:Pilot(rightChoice);}}
        bool HasModels {get{return Left!=null&&Left.Api||Right!=null&&Right.Api;}}
        readonly List<int> duelPlants=Enumerable.Range(0,Game.Walker).ToList();
        readonly List<int> duelZombies=Enumerable.Range(Game.Walker,Game.Cards.Length-Game.Walker).ToList();
        int plantLimit=Game.Walker,zombieLimit=Game.Cards.Length-Game.Walker;
        int DuelCeiling(bool plant)=>Game.SeedLimit(roundSlotLimit??Game.MaxSeedSlots,plant?Game.Walker:Game.Cards.Length-Game.Walker);
        int DuelSlots(bool plant)=>Math.Min(plant?plantLimit:zombieLimit,DuelCeiling(plant));
        bool DuelDeckReady => duelPlants.Count>0&&duelZombies.Count>0&&
            duelPlants.Count<=DuelSlots(true)&&duelZombies.Count<=DuelSlots(false);
        void FitDuelDeck(bool plant){
            var cards=plant?duelPlants:duelZombies;
            int slots=DuelSlots(plant);
            if(cards.Count<=slots)return;
            cards.RemoveRange(slots,cards.Count-slots);
            ClearDuelPicker(plant);
            Tell((plant?"植物":"僵尸")+"卡槽已减少，保留前 "+slots+" 张，已存卡组不变");
        }
        void AdjustDuelLimit(bool plant,int change){
            int slots=Mathf.Clamp(DuelSlots(plant)+change,1,DuelCeiling(plant));
            if(plant)plantLimit=slots;else zombieLimit=slots;
            FitDuelDeck(plant);
        }
        string duelPlantPickerId="",duelZombiePickerId="";
        int duelPlantPickerSkill=-1,duelZombiePickerSkill=-1;
        bool LocalDeckPickerAvailable(bool plant){
            if(Defense)return false;
            var profile=plant?Left:Right;
            return profile!=null&&!profile.Api;
        }
        string DuelDeckChoiceLabel(bool plant){
            var profile=plant?Left:Right;
            if(profile==null)return "玩家接管 · 手动选卡";
            if(profile.Api)return "API赛前选卡未联调 · 使用当前卡组";
            string own=plant?duelPlantPickerId:duelZombiePickerId;
            int skill=plant?duelPlantPickerSkill:duelZombiePickerSkill;
            return own==profile.id&&skill==Game.DuelPolicy?"本地规则智能体已选卡":"手动/默认卡组 · 可由规则智能体选卡";
        }
        void ClearDuelPicker(bool plant){
            if(plant){duelPlantPickerId="";duelPlantPickerSkill=-1;}
            else{duelZombiePickerId="";duelZombiePickerSkill=-1;}
        }
        void AutoPickDuelDeck(bool plant){
            if(!LocalDeckPickerAvailable(plant)){
                Tell("仅本地规则智能体可自动选卡；API赛前选卡尚未联调");
                return;
            }
            var profile=plant?Left:Right;
            int[] picked=DuelDeckPicker.PickFree(PkDeckPricing(),plant,DuelSlots(plant));
            var deck=plant?duelPlants:duelZombies;
            deck.Clear();deck.AddRange(picked);
            if(plant){duelPlantPickerId=profile.id;duelPlantPickerSkill=Game.DuelPolicy;}
            else{duelZombiePickerId=profile.id;duelZombiePickerSkill=Game.DuelPolicy;}
            Tell((plant?"植物方":"僵尸方")+"规则智能体已选 "+picked.Length+" 张卡");Play("select",.58f);
        }

        void ToggleDuelCard(bool plant,int card){
            int first=plant?0:Game.Walker,last=plant?Game.Walker:Game.Cards.Length;
            if(card<first||card>=last)return;
            var cards=plant?duelPlants:duelZombies;
            if(cards.Contains(card)){
                if(cards.Count==1){Tell("每侧至少携带一张卡");return;}
                cards.Remove(card);
            }else if(DuelSlots(plant)==1){
                // Allow changing a one-card hand without ever making it empty.
                cards[0]=card;
            }else if(cards.Count>=DuelSlots(plant)){
                Tell("卡槽已满，先取下一张卡");return;
            }else cards.Add(card);
            ClearDuelPicker(plant);
            noticeUntil=0;Play("select",.58f);
        }
        void ResetDuelDeck(bool plant){
            ClearDuelPicker(plant);
            var cards=plant?duelPlants:duelZombies;
            int count=plant?Game.Walker:Game.Cards.Length-Game.Walker;
            int slots=DuelSlots(plant);
            // Full decks retain the original reset order. Filling a smaller hand keeps the user's picks.
            if(slots==count)cards.Clear();
            foreach(int card in Enumerable.Range(plant?0:Game.Walker,count)){
                if(cards.Count>=slots)break;
                if(!cards.Contains(card))cards.Add(card);
            }
            noticeUntil=0;Play("select",.58f);
        }

        void Begin(bool replace=false,bool confirm=false){
            if(!Defense&&(!DuelDeckReady||!Game.ValidDuelHand(true,duelPlants.ToArray())||!Game.ValidDuelHand(false,duelZombies.ToArray()))){
                Tell("请按双方卡槽上限各选至少一张有效卡");return;
            }
            if(Defense&&deck.Count==0){Tell("请至少选择一张植物卡");return;}
            if(Defense&&deck.Count>SelectionSlots){Tell("超出本关卡槽上限，请重新选卡");return;}
            if(book.hasSave&&!replace){panel=Sheet.Replace;return;}
            if(HasModels){
                string problem=AgentReadiness.StartBlocker(Left,Right,link.Ready,link.Providers);
                if(problem!=""){Tell(problem);panel=Sheet.None;return;}
                if(!confirm){panel=Sheet.Consent;return;}
            }
            int k=book.chapter;
            var r=new RoundLog{version=sunPlan,seed=Defense?daySeeds[k]:seed,level=Defense?AdventureLevel:Game.DuelPolicy,pkRules=Defense?Game.LegacyDuelRules:Game.FreeDuelRules,defense=Defense,seconds=Defense?days[k]:period,waves=Defense?flags[k]:waves,
                plant=Battle.Pick(Left),zombie=Defense?new Seat{name="自动攻势"}:Battle.Pick(Right),
                id=Guid.NewGuid().ToString("N"),when=DateTime.Now.ToString("MM/dd  HH:mm")};
            if(Defense){r.deckFormat=1;r.chapter=k;r.seedSlots=SelectionSlots;r.seeds=deck.ToArray();}
            else{
                // Never inherit a defense pilot's level in a new PK record.
                if(r.plant.Bot)r.plant.level=Game.DuelPolicy;
                if(r.zombie.Bot)r.zombie.level=Game.DuelPolicy;
                if(DuelSlots(true)<Game.Walker||DuelSlots(false)<Game.Cards.Length-Game.Walker){
                    r.deckFormat=RoundLog.LimitedDuel;r.seedSlots=DuelSlots(true);r.zombieSeedSlots=DuelSlots(false);
                }else if(!duelPlants.SequenceEqual(Enumerable.Range(0,Game.Walker))||!duelZombies.SequenceEqual(Enumerable.Range(Game.Walker,Game.Cards.Length-Game.Walker))){
                    r.deckFormat=2;
                }
                if(r.deckFormat!=0){r.seeds=duelPlants.ToArray();r.zombieSeeds=duelZombies.ToArray();}
            }
            Enter(new Battle(store,link,r));
            // R5 验证资格只属于这次新开的玩家冒险，不从存档或进度推断解锁。
            if(match.g.defense&&match.HumanPlant&&!match.Metered)toolTrial=match;
            roundSlotLimit=null;
        }
        void OpenRound(string id,bool resume){
            try{
                var r=resume?book.save:book.recent.Single(a=>a.id==id);
                if(r==null||r.id!=id||resume&&!book.hasSave)throw new InvalidDataException();
                Enter(new Battle(store,link,r,!resume,resume));
                if(r.version<Game.NearestSun)Tell("旧局沿用原价格、工具和阳光节奏");
            }catch{Tell("战报或存档已损坏，未启动对局");}
        }
        void Enter(Battle m){
            toolTrial=null;
            mode=m.g.defense?Entrance.Defense:Entrance.Duel;
            match=m;panel=m.paused?Sheet.GameMenu:Sheet.None;
            CancelSelection();speedHeld=false;sim=0;begin=last=Now;noticeUntil=0;ResetEffects(m.g);
        }
        void Return(bool giveUp){
            if(match!=null)match.Leave(giveUp);
            toolTrial=null;
            panel=Sheet.None;match=null;CancelSelection();speedHeld=false;last=Now;
            if(inSetup&&Defense)FitDeck();
        }
        bool Options {get{return match!=null&&match.Live&&!match.Metered;}}
        void ChangeHealth(){book.pHp=book.zHp=!(book.pHp||book.zHp);book.displaySet=true;Save();}
        void Overlay(Sheet target){panel=target;}
        void OpenMenu(){
            if(match==null||!match.Live||panel!=Sheet.None)return;
            CancelSelection();speedHeld=false;noticeUntil=0;panel=Sheet.GameMenu;
            if(!Options)return;
            match.paused=true;match.player.Clear();
            if(!match.replay)match.failedSave=!Save();
        }
        void ResumeGame(){
            if(panel!=Sheet.GameMenu||match==null||!match.Live)return;
            speedHeld=false;panel=Sheet.None;
            if(!Options)return;
            // Preserve the partial tick, but never charge the first frame for time in a menu.
            match.paused=false;last=Now;
        }
        void BattleKey(KeyCode key){
            if(key==KeyCode.Escape){GoBack();return;}
            if(key==KeyCode.Space&&Options){
                if(panel==Sheet.GameMenu)ResumeGame();
                else if(panel==Sheet.None)OpenMenu();
            }
        }
        // Metered seats keep the original real-time and billing contract even in subpages.
        bool RunClock {get{return match!=null&&match.Live&&!match.paused&&(panel==Sheet.None||match.Metered);}}
        void Choose(int card){
            if(match==null||!match.Live||match.paused||match.replay)return;
            if(card>=0&&(card<6?!match.HumanPlant:!match.HumanZombie))return;
            if(!match.HumanPlant&&!match.HumanZombie)return;
            if(selected==card){CancelSelection();return;}
            if(card==Game.Shovel||card==Game.Glove){
                if(match.g.revision<3&&(card==Game.Glove||match.HumanZombie)){Tell("旧版存档不支持该工具");return;}
                CancelSelection();selected=card;Play("select");return;
            }
            var s=match.g;
            if(card>=0&&(card<Game.Walker?!s.Packed(card):!s.ZombiePacked(card)))return;
            if(card>=0&&s.cd[card]>0){Tell(Game.Cards[card].name+" · 冷却中");return;}
            int need=s.Cost(card)*4-s.Money(card<6);
            if(need>0){Tell("还差 "+Game.Amount(need)+(card<6?" 阳光":" 墓能"));return;}
            held=0;selected=card;dragging=Input.GetMouseButtonDown(0)||Input.GetMouseButton(0);Play("select");
        }
        void PickSlot(int i){
            if(i<0||i>=(match.HumanPlant?match.g.SeedCount:match.g.ZombieSeedCount))return;
            int card=match.HumanPlant?match.g.SeedAt(i):match.g.ZombieSeedAt(i);
            if(card>=0)Choose(card);
        }
        void Send(Move move){
            if(match==null||!match.Live||match.paused||match.replay)return;
            var reason=match.g.Invalid(match.HumanPlant,move);
            if(reason!=""){Tell(reason);return;}
            if(match.player.Count>=8)return;
            if(move.card==-2&&match.player.Any(m=>m.card==-2&&m.row==move.row))return;
            match.player.Enqueue(move);noticeUntil=0;
            if(move.card!=-2)CancelSelection();
        }
        void Place(Vector2 v){
            if(selected==-3||!FieldBounds.Contains(v))return;
            if(UsingTool){UseTool(v);return;}
            Send(CardDestination(v));
        }
        void GoBack(){
            if(panel==Sheet.Atlas&&guideSide!=AtlasIndex){TurnAtlas(AtlasIndex);return;}
            if(panel==Sheet.None&&UsingTool){CancelSelection();return;}
            if(panel==Sheet.Editor){panel=Sheet.Agents;return;}
            if(panel==Sheet.GameMenu){ResumeGame();return;}
            if(panel!=Sheet.None){
                speedHeld=false;panel=match!=null?Sheet.GameMenu:Sheet.None;
                return;
            }
            if(match==null){inSetup=false;return;}
            if(!match.Live){Return(false);return;}
            OpenMenu();
        }
        Vector2 ToBoard(Vector2 pixel){
            return new Vector2((pixel.x-ox)/ratio,(Screen.height-pixel.y-oy)/ratio);
        }
        void Resize(){
            ratio=Mathf.Min(Screen.width/W,Screen.height/H);ox=(Screen.width-ratio*W)*.5f;oy=(Screen.height-ratio*H)*.5f;
            mouse=ratio>0?ToBoard(Input.mousePosition):new Vector2(-1,-1);
#if GARDEN_TEST
            if(probePointer.HasValue)mouse=ProbePoint(probePointer.Value);
#endif
        }
#if GARDEN_PORTABLE
        // Capture this player only. Never include the desktop, account pages or agent editor.
        System.Collections.IEnumerator CaptureWindow(){
            yield return new WaitForEndOfFrame();
            if(panel==Sheet.Editor||panel==Sheet.Agents||panel==Sheet.Consent||match?.Metered==true)yield break;
            var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            try{
                tex.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);
                tex.Apply();
                string shots=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Screenshots06");
                Directory.CreateDirectory(shots);
                string scene=panel!=Sheet.None?panel.ToString():match==null?inSetup?"Deck":"Home":
                    !match.Live?"Result":match.g.defense?"Lawn":"Duel";
                string name=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+scene+".png";
                byte[] bytes=tex.EncodeToPNG();
                using(var file=new FileStream(Path.Combine(shots,name),FileMode.CreateNew,FileAccess.Write))
                    file.Write(bytes,0,bytes.Length);
                Tell("已保存到 Screenshots06");
            }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){
                Tell("截图保存失败，请检查目录写入权限或可用空间");
            }finally{Destroy(tex);}
        }
#endif
        void Update(){
            Resize();
            if(crash!="")return;
#if GARDEN_PORTABLE
            if(Input.GetKeyDown(KeyCode.F9))StartCoroutine(CaptureWindow());
#endif
            link.Poll();
            if(Input.GetMouseButtonDown(1))CancelPointer();
            else if(Input.GetMouseButtonDown(0))PrimaryDown(mouse);
            if(Input.GetKeyDown(KeyCode.Escape))BattleKey(KeyCode.Escape);
            else if(Input.GetKeyDown(KeyCode.Space))BattleKey(KeyCode.Space);
            if(panel==Sheet.None&&match!=null&&match.Live){
                ReadTrialKeys();
                if(Input.GetKeyDown(KeyCode.H))ChangeHealth();
                if(Input.GetKeyDown(KeyCode.X))Choose(-1);
                if(Input.GetKeyDown(KeyCode.G))Choose(Game.Glove);
                for(int i=0;i<Math.Min(9,match.HumanPlant?match.g.SeedCount:match.g.ZombieSeedCount);i++)
                    if(Input.GetKeyDown(KeyCode.Alpha1+i))PickSlot(i);
            }
            double now=Now,delta=now-last;last=now;
            if(RunClock){
                match.Request(now,begin);
                sim+=(float)(match.Metered?delta:Math.Min(delta,.25))*match.speed;
                for(int n=0;sim>=.1f&&match.Live&&n<120;n++){
                    match.Step();sim-=.1f;CaptureEffects(match.g);AudioEvents(match.g);
                }
                if(held!=0&&match.g.Own(match.HumanPlant,held)==null){CancelSelection();Tell("单位已离场，未扣费");}
                if(!match.Live){CancelSelection();speedHeld=false;panel=Sheet.None;noticeUntil=0;}
            }
        }
        void OnApplicationFocus(bool focused){
            trialFocus=focused;
            trialKeysReady=false;
            if(!focused){speedHeld=false;if(dragging||UsingTool)CancelSelection();}
        }
        void OnApplicationQuit(){Shut();}
        void OnDestroy(){Shut();}
        void Shut(){
            if(shutdown)return;shutdown=true;
            field?.Dispose();
            if(match!=null)match.Leave(false);
            link.Dispose();if(store!=null)store.Dispose();
        }
    }
}
