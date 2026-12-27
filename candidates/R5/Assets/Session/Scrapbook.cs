using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Garden
{
    [Serializable] public class Limits {
        public int intervalMs=5000,timeoutMs=4000,maxCalls=4,maxTokens=60000,outputTokens=256;
        public double maxCost=0.15;
    }
    [Serializable] public class Profile {
        public string id="",name="",provider="",instructions="";
        public int level=1;
        public Limits limits=new Limits();
        public bool Api {get {return !string.IsNullOrEmpty(provider);}}
        public static Profile New(string name,int level) {return new Profile{id=Guid.NewGuid().ToString("N"),name=name,level=level};}
    }
    [Serializable] public class Turn {
        public int tick,card,row,col,unit;
        public float x=-1;
        public bool plant;
        public Move Get(){return new Move(card,row,col){unit=unit,x=x};}
    }
    [Serializable] public class Bill {
        public int calls;
        public long tokens;
        public double cost;
        public bool estimated,unknown;
        public string problem="";
        public string Line(){
            if(unknown)return "用量待核";
            if(calls==0)return "暂无回执";
            return calls+" 次 · "+(estimated?"预扣 ":"回执 ")+tokens+" token · 估 $"+cost.ToString("0.000000");
        }
    }
    [Serializable] public class Seat {
        public string id="",name="",alias="";
        public int[] weights=new int[5];
        public Bill bill=new Bill();
        public int level,played;
        public bool Bot {get{return !string.IsNullOrEmpty(id);}}
        public bool Online {get{return !string.IsNullOrEmpty(alias);}}
    }
    [Serializable] public class RoundLog {
        public int version=1,seed,seconds,waves,level,tick,winner;
        public bool defense,unrated;
        public int deckFormat,chapter;
        public int pkRules; // 0 for all packs prior to 06; never infer from deckFormat.
        // Missing in earlier format-1 logs. Replay must not depend on today's chapter settings.
        public int seedSlots;
        public int[] seeds;
        public int[] zombieSeeds; // formats 2 and 3
        public const int LimitedDuel=3;
        public int zombieSeedSlots; // absent in older records, paired with seedSlots only in format 3
        public string id="",when="",reason="";
        public Seat plant=new Seat(),zombie=new Seat();
        public List<Turn> moves=new List<Turn>();
        public bool Online {get{return plant.Online||zombie.Online;}}
        public int Day {get{return deckFormat==1?chapter:level;}}
        public Game Create(){
            var board=new Game(seed,seconds,waves,defense,level,version,pkRules);
            if(deckFormat!=LimitedDuel&&zombieSeedSlots!=0)throw new InvalidDataException();
            if(deckFormat==1){
                if(!defense||chapter<0||chapter>3||version<Game.NearestSun)throw new InvalidDataException();
                board.Pack(seeds,seedSlots==0?Game.DefaultSeedSlots:seedSlots);
                if(zombieSeeds!=null&&zombieSeeds.Length>0)throw new InvalidDataException();
            }else if(deckFormat==2||deckFormat==LimitedDuel){
                if(defense||chapter!=0||version<Game.NearestSun||
                   !Game.ValidDuelHand(true,seeds)||!Game.ValidDuelHand(false,zombieSeeds))throw new InvalidDataException();
                if(deckFormat==2){
                    if(seedSlots!=0)throw new InvalidDataException();
                    board.PackDuel(seeds,zombieSeeds);
                }else{
                    if(pkRules!=Game.FreeDuelRules)throw new InvalidDataException();
                    board.PackDuel(seeds,zombieSeeds,seedSlots,zombieSeedSlots);
                }
            }else if(deckFormat!=0||seedSlots!=0||(seeds!=null&&seeds.Length>0)||(zombieSeeds!=null&&zombieSeeds.Length>0))throw new InvalidDataException();
            return board;
        }
        public void Record(int t,bool plantMove,Move a){
            if(a==null)return;
            moves.Add(new Turn{tick=t,plant=plantMove,card=a.card,row=a.row,col=a.col,unit=a.unit,x=a.x});
            (plantMove?plant:zombie).played++;
        }
        public void Apply(Game s,ref int pos){
            Move p=null,z=null;
            int end=pos;
            while(end<moves.Count&&moves[end].tick==s.tick){
                var e=moves[end++];var a=e.Get();
                if((e.plant?p:z)!=null)throw new InvalidDataException();
                if(e.plant)p=a;else z=a;
            }
            s.ResolveTick(p,z,true);
            pos=end;
        }
        public Game Audit(bool ended){
            if((version<1||version>Game.LowerSun)||tick<0||tick>36000||string.IsNullOrEmpty(id)||id.Length!=32||plant==null||zombie==null||plant.bill==null||zombie.bill==null||ended!=(winner!=0)||moves==null)
                throw new InvalidDataException();
            var game=Create();int i=0;
            for(int t=0;t<tick;t++){
                if(game.winner!=0)throw new InvalidDataException();
                Apply(game,ref i);
            }
            if(i!=moves.Count||game.winner!=winner||game.reason!=reason)throw new InvalidDataException();
            return game;
        }
    }
    [Serializable] public class Lesson {
        public string owner,opponent,advice="";
        public int games,wins,last,important;
        public int[] weights=new int[5],pressure=new int[5];
    }
    [Serializable] public class Scrapbook {
        public int version=1,serial,chapter,unlocked;
        public bool pHp,zHp,sound=true,displaySet;
        public List<Profile> roster=new List<Profile>();
        public List<Lesson> lessons=new List<Lesson>();
        public List<RoundLog> recent=new List<RoundLog>();
        public bool hasSave;
        // Held games are not completed, ranked, learned from or resumed automatically.
        public List<RoundLog> pendingPkRulings=new List<RoundLog>();
        public void HoldPkBoundary(RoundLog r){
            if(r==null||r.winner!=0||r.pkRules!=Game.FreeDuelRules||r.defense||r.tick!=r.seconds*Game.TicksPerSecond||
                !hasSave||save==null||save.id!=r.id||!r.Audit(false).AwaitingPkRuling)
                throw new InvalidDataException("待裁决对局与终场证据不符");
            if(pendingPkRulings==null)pendingPkRulings=new List<RoundLog>();
            if(!pendingPkRulings.Any(old=>old!=null&&old.id==r.id))pendingPkRulings.Add(r);
            hasSave=false;save=new RoundLog();
        }
        public RoundLog save=new RoundLog();
        // Optional profile-scoped deck slots; no timestamp, game record, charge or learning side effect.
        public int[] savedPkPlants,savedPkZombies;
        public bool HasPkPreset(bool plant){return Game.ValidDuelHand(plant,plant?savedPkPlants:savedPkZombies);}
        public bool ReadPkPreset(bool plant,out int[] copy){
            var current=plant?savedPkPlants:savedPkZombies;
            copy=Game.ValidDuelHand(plant,current)?(int[])current.Clone():null;
            return copy!=null;
        }
        public bool StorePkPreset(bool plant,int[] cards){
            if(!Game.ValidDuelHand(plant,cards))return false;
            if(plant)savedPkPlants=(int[])cards.Clone();else savedPkZombies=(int[])cards.Clone();
            return true;
        }
        public static Scrapbook Start(){
            var b=new Scrapbook();
            b.roster.Add(Profile.New("松果",0));b.roster.Add(Profile.New("青芽",1));
            b.roster.Add(Profile.New("夜巡",1));b.roster.Add(Profile.New("荆棘",2));return b;
        }
        public static string Key(string id,bool plant,bool defense){
            return id+(defense?"/day":plant?"/left":"/right");
        }
        public Lesson Recall(string owner,string rival){return lessons.Find(l=>l.owner==owner&&l.opponent==rival);}
        public static string Rival(Seat other,RoundLog r){return r.defense?"wave"+r.Day:other.Bot?other.id:"player";}
        public void Prepare(Seat who,Seat other,bool plant,RoundLog r){
            if(!who.Bot)return;
            var key=Key(who.id,plant,r.defense);
            var common=Recall(key,"");var rival=Recall(key,Rival(other,r));
            for(int i=0;i<5;i++){
                double evidence=rival==null?0:rival.weights[i]*rival.games/(rival.games+3.0);
                who.weights[i]=(int)Math.Max(-12,Math.Min(12,(common==null?0:common.weights[i])+Math.Round(evidence)));
            }
        }
        void Learn(Game g,RoundLog r,bool plant,Seat who,Seat other){
            if(!who.Bot)return;
            string key=Key(who.id,plant,g.defense);
            bool won=g.winner==(plant?1:2);
            int[] early=new int[5],used=new int[5];
            foreach(var m in r.moves){
                if(m.tick>=300)break;
                if(m.card>=0)(m.plant==plant?used:early)[m.row]++;
            }
            foreach(string enemy in new[]{"",Rival(other,r)}){
                var l=Recall(key,enemy);
                if(l==null){
                    var pages=lessons.Where(x=>x.owner==key&&x.opponent!="").ToList();
                    if(enemy!=""&&pages.Count>=8)lessons.Remove(pages.OrderBy(x=>x.last+Math.Min(6,x.games)+x.important).First());
                    l=new Lesson{owner=key,opponent=enemy};lessons.Add(l);
                }
                l.games++;l.last=serial;if(won)l.wins++;
                l.important=Math.Max(l.important-1,g.gates.Count(v=>!v)+(won?0:2));
                int best=0;
                for(int i=0;i<5;i++){
                    int pressure=g.defense?g.zombieSent[i]:early[i];
                    l.pressure[i]=Math.Min(20,(int)Math.Round(l.pressure[i]*.6)+pressure);
                    int result=used[i]>0?(won?2:-2):0;
                    int need=plant?Math.Min(4,l.pressure[i])+g.plantLost[i]:-Math.Min(3,l.pressure[i])-g.zombieLost[i]/3;
                    l.weights[i]=Math.Max(-8,Math.Min(8,(int)Math.Round(l.weights[i]*.55)+(g.gates[i]?0:4)+result+need));
                    if(l.weights[i]>l.weights[best])best=i;
                }
                l.advice="第 "+(best+1)+" 行"+(g.gates[best]?"仍有车":"已失去拦截")+"，"+(plant?"损失 "+g.plantLost[best]+" 株，下次优先补防":"损失 "+g.zombieLost[best]+" 名，下次优先进攻")+"。";
            }
        }
        public bool Close(RoundLog r){
            if(!hasSave||r==null||save.id!=r.id||r.winner==0||recent.Exists(old=>old.id==r.id))return false;
            var game=r.Audit(true);
            serial++;
            r.unrated=(r.plant.Online&&r.plant.played==0)||(r.zombie.Online&&r.zombie.played==0);
            if(!r.unrated){Learn(game,r,true,r.plant,r.zombie);Learn(game,r,false,r.zombie,r.plant);}
            if(r.defense&&r.winner==1)unlocked=Math.Max(unlocked,Math.Min(3,r.Day+1));
            recent.Insert(0,r);if(recent.Count>10)recent.RemoveRange(10,recent.Count-10);
            hasSave=false;save=new RoundLog();return true;
        }
    }
    public sealed class Archive : IDisposable {
        readonly string path;
        readonly FileStream guard;
        public Scrapbook book;
        public string warning="";
        public const string SaveFile="garden-sun-preview.json";
        public Archive(string folder){
            Directory.CreateDirectory(folder);
            guard=new FileStream(Path.Combine(folder,"writer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            path=Path.Combine(folder,SaveFile);
            try {
                // The candidate forks the last local save once. Never write to the old game's files.
                bool legacy=!File.Exists(path)&&!File.Exists(path+".prior");
                string source=legacy?Path.Combine(folder,"garden.json"):path;
                if(!File.Exists(source)&&!File.Exists(source+".prior")){book=Scrapbook.Start();return;}
                try{book=Read(source);}
                catch{
                    book=Read(source+".prior");
                    if(!legacy&&File.Exists(path))File.Copy(path,path+".damaged-"+DateTime.UtcNow.Ticks);
                    warning="主档不可读，已从上次备份恢复，原档保留";
                }
                if(legacy&&warning=="")warning="沿用旧存档，试行版进度将单独保存";
            } catch {
                guard.Dispose();
                throw;
            }
        }
        static Scrapbook Read(string file){
            var b=JsonUtility.FromJson<Scrapbook>(File.ReadAllText(file));
            if(b==null||b.version!=1||b.roster==null||b.roster.Count<1||b.lessons==null||b.recent==null)
                throw new InvalidDataException();
            if(!b.displaySet){b.pHp=false;b.zHp=false;}
            return b;
        }
        public bool Write(){
            try{
                string temp=path+".writing";
                var content=System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(book));
                using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    f.Write(content,0,content.Length);f.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,path+".prior");
                else File.Move(temp,path);
                return true;
            }catch{return false;}
        }
        public void Dispose(){guard.Dispose();}
    }
}
