using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Garden
{
    [Serializable] class PromptMemo {public int[] weights;public string advice;public int games,wins;}
    [Serializable] class PublicBoard {
        public bool defense;public int secondLimit,waves,wave,tick,incoming,plantEnergy,zombieEnergy,plantPart,zombiePart;
        public int[] cd,hand;public bool[] gates;
        public Unit[] plants,zombies;public Shot[] shots;public Sun[] suns;
        public PublicBoard(Game g,bool p){
            defense=g.defense;secondLimit=g.seconds;waves=g.waves;wave=g.wave;tick=g.tick;incoming=g.incoming;
            plantEnergy=g.plantEnergy;zombieEnergy=g.zombieEnergy;plantPart=g.plantPart;zombiePart=g.zombiePart;
            cd=g.cd;hand=p?g.Hand():g.ZombieHand();gates=g.gates;
            plants=g.plants.ToArray();zombies=g.zombies.ToArray();shots=g.shots.ToArray();suns=g.suns.ToArray();
        }
    }
    [Serializable] class Prompt {
        public string match,agent,provider,side,mode,rules,instructions,memory;
        public Limits limits;
        public PublicBoard observation;
    }
    [Serializable] class PickList {public Move[] actions=Array.Empty<Move>();}
    [Serializable] class Reply {
        public bool ok=false,stop=false,unknown=false,estimated=false;
        public Bill usage=null;
        public string error="";
        public PickList decision=null;
    }
    sealed class PlayerBrain {
        public readonly Seat seat;
        readonly bool plant;
        readonly ModelLink link;
        readonly Profile agent;
        readonly DecisionQueue queue=new DecisionQueue();
        readonly Prompt prompt;
        public bool waiting {get{return queue.Waiting;}}
        public bool stopped;
        public string last="";
        double nextRequest;
        public PlayerBrain(bool isPlant,RoundLog r,Scrapbook b,Game game,ModelLink pipe){
            plant=isPlant;link=pipe;
            seat=plant?r.plant:r.zombie;
            if(!seat.Online)return;
            agent=b.roster.Find(a=>a.id==seat.id);
            string economy=r.defense?"自动波次全部清场后植物胜。无被动收入，点击阳光用card=-2,row=阳光id,col=-1，每颗25。向日葵每10秒产一颗。":
                (r.pkRules==Game.FreeDuelRules?"双方自由出牌，开局不预置单位；时限到且场上僵尸清空，植物胜。尚有僵尸时暂停，规则待定不结算。":"限时守住植物胜。")+(r.version>=Game.NearestSun?"植物每5秒+25，向日葵首次"+Game.DuelFirstSun(r.seconds)/10+"秒，之后每10秒+25。":"植物每秒+5，向日葵每10秒+15。")+
                "墓能分阶段恢复，不自动出兵，每秒从"+Game.GraveRate(r.seconds,r.waves,1,r.version)+"增至"+Game.GraveRate(r.seconds,r.waves,r.waves,r.version)+"。";
            string tools="墓能工具精确按原价25%，zombiePart是额外四分之一点数。";
            if(r.version>=Game.NearestSun){
                tools+="阳光只按25整份结算，按植物卡0至5顺序，工具金额为";
                for(int c=0;c<Game.Walker;c++)tools+=(c==0?"":"/")+Game.PlantToolSun(game.Cost(c),r.version);
                tools+="。";
            }else tools+="植物工具精确按25%，plantPart是额外四分之一点数。";
            string rules="你控制"+(plant?"植物":"僵尸")+"。每秒10帧，上限500资源。每行首次过线消耗车清行，失去车再过线僵尸胜。"+
                economy+tools+
                "只可使用本侧hand中的卡。行列从0起5行9列，植物在空格放置，僵尸必须col=-1从对应行马路x=10.1进入，cd为剩余帧。双方可用工具，铲除card=-1,unit=己方id,row=原行,col=原植物列或僵尸-1，返还工具金额且不超过上限。手套card=-4,unit=己方id,row=目标行，支付工具金额。植物col=空列。僵尸col=-1，x=-1保持原横坐标换行，或当前x到10.1之间，不能落在有植物的格或原地。"+
                "cost,冷却帧,效果如下。";
            for(int i=0;i<12;i++)rules+=i+" "+Game.Cards[i].name+" "+game.Cost(i)+"/"+game.Cooldown(i)+" "+Game.Cards[i].desc;
            rules+="只返回JSON {\"actions\":[{\"card\":"+(plant?(game.Packed(Game.Pod)?Game.Pod:game.SeedAt(0)):game.ZombieSeedAt(0))+",\"row\":0,\"col\":"+(plant?3:-1)+"}]}，零到六项，每秒尝试一项，同一批重复动作跳过。双方同拍先校验再扣费，同一落点冲突双方跳过。当前局面优先，有记忆时参考各行权重。";
            var lesson=b.Recall(Scrapbook.Key(seat.id,plant,r.defense),Scrapbook.Rival(plant?r.zombie:r.plant,r));
            if(lesson==null)lesson=b.Recall(Scrapbook.Key(seat.id,plant,r.defense),"");
            string memory=lesson==null?"":JsonUtility.ToJson(new PromptMemo{weights=seat.weights,advice=lesson.advice,games=lesson.games,wins=lesson.wins});
            prompt=new Prompt{match=r.id,agent=seat.id,provider=seat.alias,side=plant?"plant":"zombie",
                mode=r.defense?"human":"classic",instructions=agent.instructions,rules=rules,memory=memory,limits=agent.limits};
        }
        public void Ask(Game s,double now,double start){
            if(!seat.Online||stopped||waiting||now<nextRequest)return;
            if(!link.Ready){Stop("模型通道未连接");return;}
            prompt.observation=new PublicBoard(s,plant);
            if(Encoding.UTF8.GetByteCount(prompt.memory)>1024||Encoding.UTF8.GetByteCount(JsonUtility.ToJson(prompt.observation))>32768){
                Stop("观测或记忆过长，未发出");return;
            }
            var ticket=queue.Begin(s.tick,now,agent.limits.timeoutMs,plant&&s.revision>=3?s.plants:null);
            nextRequest=now+(agent.limits.intervalMs+45)/1000.0;
            link.Decide(JsonUtility.ToJson(prompt),raw=>{
                if(!queue.Owns(ticket))return;
                double received=Time.realtimeSinceStartupAsDouble;
                try {
                    var reply=JsonUtility.FromJson<Reply>(raw);
                    if(reply.usage!=null&&reply.usage.calls>0)seat.bill=reply.usage;
                    seat.bill.estimated=reply.estimated;seat.bill.unknown=reply.unknown;
                    bool ok=reply.ok&&!reply.unknown;
                    var result=queue.Submit(ticket,s.tick,received,start,ok?reply.decision.actions:null);
                    if(!ok){Stop(reply.error??"网关拒绝");return;}
                    if(result==DecisionQueue.Acceptance.Expired){Stop("回复迟到，未执行");return;}
                    if(reply.decision.actions==null)throw new FormatException();
                    stopped=reply.stop||seat.bill.calls>=agent.limits.maxCalls;
                }catch{queue.Cancel();seat.bill.unknown=true;Stop("无法核对回执");}
            });
        }
        void Stop(string problem){seat.bill.problem=problem;stopped=true;}
        public void Cancel(){if(waiting){seat.bill.unknown=true;seat.bill.problem="已取消，在途用量待核";}queue.Cancel();}
        public Move Choose(Game g,Queue<Move> input){
            if(!seat.Bot)return input.Count>0?input.Dequeue():null;
            return seat.Online?queue.Take(g.tick):g.Decide(plant,g.pkRules==Game.FreeDuelRules?Game.DuelPolicy:seat.level,seat.weights);
        }
        public void Show(Move act,string reason){
            if(reason!=""){last="跳过 · "+reason;return;}
            if(act==null)return;
            last=act.card==-2?"收集阳光":("第 "+(act.row+1)+" 行 · "+(act.card==-1?"铲除":act.card==Game.Glove?"移位":Game.Cards[act.card].name));
        }
    }
    sealed class Battle {
        public readonly Game g;
        public readonly RoundLog record;
        public readonly bool replay;
        public readonly PlayerBrain left,right;
        public readonly Queue<Move> player=new Queue<Move>();
        readonly ModelLink link;
        readonly Archive store;
        int cursor;
        public bool paused,failedSave,closed;
        public int speed=1;
        public bool Metered {get{return !replay&&record.Online;}}
        public bool Live {get{return !closed&&g.winner==0&&!g.AwaitingPkRuling;}}
        public bool HumanPlant {get{return !replay&&!record.plant.Bot;}}
        public bool HumanZombie {get{return !replay&&!g.defense&&!record.zombie.Bot;}}
        public static Seat Pick(Profile a){
            if(a==null)return new Seat{name="玩家"};
            return new Seat{id=a.id,name=a.name,level=a.level,alias=a.provider};
        }
        public Battle(Archive files,ModelLink pipe,RoundLog log,bool playback=false,bool restore=false){
            store=files;link=pipe;record=log;replay=playback;
            if(replay){log.Audit(true);g=log.Create();return;}
            if(restore&&log.Online)throw new InvalidOperationException();
            g=restore?log.Audit(false):log.Create();paused=restore;
            var book=store.book;
            if(!restore){book.Prepare(log.plant,log.zombie,true,log);book.Prepare(log.zombie,log.plant,false,log);}
            left=new PlayerBrain(true,log,book,g,link);
            if(!g.defense)right=new PlayerBrain(false,log,book,g,link);
            book.save=record;book.hasSave=true;
            if(!store.Write())failedSave=true;
        }
        public void Request(double now,double start){
            if(!Live||replay||paused)return;
            left.Ask(g,now,start);if(right!=null)right.Ask(g,now,start);
        }
        public void Step(){
            if(!Live||paused)return;
            if(replay){record.Apply(g,ref cursor);return;}
            var a=left.Choose(g,player);
            var z=right==null?null:right.Choose(g,player);
            int t=g.tick;
            var committed=g.ResolveTick(a,z);
            left.Show(committed.plant,committed.plantError);
            if(right!=null)right.Show(committed.zombie,committed.zombieError);
            record.Record(t,true,committed.plant);record.Record(t,false,committed.zombie);
            record.tick=g.tick;record.winner=g.winner;record.reason=g.reason;
            if(g.AwaitingPkRuling){
                // No extra actor or remote request after the unresolved boundary.
                StopCalls();
                store.book.HoldPkBoundary(record);
                failedSave=!store.Write();
            }else if(g.winner!=0){
                StopCalls();
                // 先留下可复算的终局。记忆和十场历史作为同一份替换写入。
                store.Write();
                if(!store.book.Close(record))throw new InvalidOperationException("未能核对局号");
                failedSave=!store.Write();
            }else if(!Metered&&(committed.plant!=null||committed.zombie!=null||g.tick%10==0))failedSave=!store.Write();
        }
        void StopCalls(){if(!Metered)return;left.Cancel();if(right!=null)right.Cancel();link.CancelAll();}
        public void Leave(bool giveUp){
            if(closed)return;
            if(!replay){
                StopCalls();
                if((giveUp||Metered)&&g.winner==0){store.book.hasSave=false;store.book.save=new RoundLog();}
                failedSave=!store.Write();
            }
            closed=true;
        }
    }
}
