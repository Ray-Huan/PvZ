using System;
using System.Linq;
using System.Globalization;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        void ToggleAudio(){book.sound=!book.sound;if(!book.sound)sfx.Stop();else Play("select");Save();}
        void Option(string key,float x,float y,float w,string text,Action<int> change,bool pale=false){
            Btn(key+"-",x,y,39,41,"‹",()=>change(-1),Bark,25);
            Btn(key,x+42,y,w-84,41,text,()=>change(1),pale?Pale:Fern,16);
            Btn(key+"+",x+w-39,y,39,41,"›",()=>change(1),Bark,25);
        }
        void Preview(){
            float t=(float)Now;
            for(int i=0;i<10;i++){
                int row=i%5,col=i/5;
                string a=i==0||i==3?"bloom":i==2?"frost":i==4?"repeat":i==6||i==8?"bark":"pod";
                float x=732+col*101,y=Feet(row);
                Shadow(x,y);Actor(a,x,y,t+i*.26f);
                if(i==5||i==7||i==9)Image(i==7?art.ice:art.pea,x-8+Mathf.Repeat(240*t+31*i,166),y-71,56,34);
            }
            string[] ids={"walker","guard","drum","dash","brute"};
            for(int i=0;i<5;i++){
                float x=1106+46*(i%3)-Mathf.Repeat(t*(i==3?38:16)+i*35,125);
                var p=art[ids[i]];
                Shadow(x,MarchFeet(i),82);p.Draw(x,MarchFeet(i),MarchScale(p,i),p.Frame(t+i*.42f));
            }
            SunLight(924,208+Mathf.Sin(t*1.7f)*6,75,t,1);
        }
        void Menu(){
            if(!inSetup)Harbour();
            else if(Defense)SeedRoom();
            else DuelRoom();
        }

        void Modal(string title,int top=94,int height=612){
            Board(186,top,908,height);T(231,top+25,634,49,title,26,Forest,0,true);
            Btn("dismiss",981,top+25,75,40,"返回",GoBack,Bark,16);
        }
        void Panels(){
            switch(panel){
                case Sheet.GameMenu:BattleMenu();return;
                case Sheet.Settings:
                    Modal("设置",174,452);
                    T(239,267,762,36,"头顶生命值",18,Forest,0,true);
                    Btn("php",236,315,386,54,book.pHp?"植物   ·   显示":"植物   ·   隐藏",()=>ToggleHealth(true),book.pHp?Leaf:Bark,19);
                    Btn("zhp",648,315,398,54,book.zHp?"僵尸   ·   显示":"僵尸   ·   隐藏",()=>ToggleHealth(false),book.zHp?Leaf:Bark,19);
                    T(239,378,783,42,"H 键可同时切换两侧。显示设置不改变战斗结果和战报数据。",16,Quiet,0);
                    Btn("sound",236,451,386,54,book.sound?"音效   ·   开":"音效   ·   关",ToggleAudio,book.sound?Leaf:Bark,19);
                    if(match!=null)Btn("details",648,451,398,54,"查看对局记录",()=>panel=Sheet.Details,Bark,19);
                    T(239,540,770,40,match==null?"以上设置会保存在本机。":match.Metered?"模型局按真实时间继续运行，请留意调用预算。":"对局已冻结。回到菜单后，点“返回游戏”继续。",16,Quiet,0);
                    return;
                case Sheet.Details:
                case Sheet.DamageStats:MatchDetails();return;
                case Sheet.Agents:Agents();return;
                case Sheet.Editor:Edit();return;
                case Sheet.Atlas:Atlas();return;
                case Sheet.Records:History();return;
                case Sheet.Rules:
                    Modal("玩法与操作");
                    string[] lines={
                        "经典防守   ·   自制白天关卡",
                        "点选种子，再点击格子或拖到空地。天上的阳光和向日葵产出的阳光都可以点击收集。",
                        "阳光每颗 25 点，落地 8.5 秒消失。双方储量上限 500，右键取消操作。",
                        "僵尸会自动入场。首次过线消耗拦截车清行，失去车后该行再过线就会失败。",
                        "红旗标记阶段，头像从右向左推进。出兵结束仍需清场，倒计时结束不会自动获胜。",
                        "智能体对战   ·   自主出牌",
                        "各选一个身份，或将一侧切到玩家。僵尸下排从右向左选卡，点击草坪任意一行派兵。",
                        "初始 210 墓能，逐秒恢复。新僵尸从右侧马路入场。PK不预置敌人。",
                        "X 铲除返还，G 移位扣费。僵尸按原价 25%，可换行，不能向前移。植物按下方试算。",
                        "植物按原价四分之一折算成 25 的倍数，最少 25。A 就近取整，居中向上。B 向下取整。",
                        "双边每 5 秒入账 25 阳光。向日葵首产后每 10 秒再产 25。选工具后指向单位可查看金额。",
                        "僵尸入家则僵尸胜；到时已清场植物胜。到时仍有僵尸的规则待确认，不结算。",
                        "1–6 选牌，H 显血，Esc 或空格打开菜单。离线局可拖动调速，模型局实时运行，可能计费。",
                        "本机素材来自用户提供的 MissingYoung 图库，图片及音效的可分发权利未核实。"
                    };
                    for(int i=0;i<lines.Length;i++)T(233,175+i*36,817,34,lines[i],i==0||i==5?20:16,i==0||i==5?Fern:Ink,0,i==0||i==5);
                    return;
                case Sheet.Replace:
                    Modal("还保留着一局离线进度",230,315);
                    T(237,319,789,43,"另开一局将替换上一次的恢复点。历史战报和已学经验会保留。",19,Ink,0);
                    Btn("restore",350,421,255,55,"继续原进度",()=>OpenRound(book.save.id,true),Leaf,20);
                    Btn("replace",670,421,255,55,"另开新局",()=>Begin(true),Gold,20);return;
                case Sheet.Restart:
                case Sheet.Leave:ConfirmBattleExit();return;
                case Sheet.Consent:
                    Modal("本局将向选定的服务发送请求",166,473);
                    int yy=259;int side=0;
                    foreach(var a in new[]{Left,Right}){
                        string seatName=side++==0?"植物方":"僵尸方";if(a==null||!a.Api)continue;
                        // Identity text and the actual authorization limits must not compete for one line.
                        RecordLine(232,yy,810,22,seatName+" · "+a.name+" / "+a.provider,17,Fern,true);
                        T(232,yy+21,810,24,"最多 "+a.limits.maxCalls+" 次   ·   "+a.limits.maxTokens+" token   ·   估算 $"+a.limits.maxCost.ToString("0.######"),17,Ink,0,true);
                        yy+=46;
                    }
                    T(232,358,812,37,"仅发送公开局面、本侧策略与精简经验。计费按本机配置估算，可能与服务商账单不同。",16,Ink,0);
                    T(232,402,812,36,"按真实时间对局，不能暂停或加速。失败不会换成本地代理。未知用量会停止调用。",16,Ink,0);
                    T(232,447,812,36,"本机别名已读取，真实 API 联通未验证。不要在游戏内输入密钥。",17,Red,0,true);
                    Btn("confirm",481,529,318,56,"确认费用并开局",()=>Begin(true,true),Gold,20);return;
            }
        }
        static readonly string[][] tips={
            new[]{"每次产 25 阳光，间隔 10 秒。","防守首产 10 秒，点击收集。","双边首产 6 或 14 秒，自动到账。"},
            new[]{"攻击同一行迎面而来的敌人。","每 1.3 秒发射一颗豌豆。","每颗造成 14 点伤害。"},
            new[]{"挡住同一行的僵尸。","自身不攻击，受损后出现裂纹。","撑杆僵尸可越过第一株。"},
            new[]{"每 1.6 秒发射一颗冰豆。","命中造成 12 点伤害，减速 40%。","持续 30 拍，再次命中会刷新。"},
            new[]{"可直接种在僵尸脚下。","0.5 秒后在周围 3×3 格引爆。","各造成 240 点伤害，随后消失。"},
            new[]{"每 1.3 秒发起一次连射。","两颗豌豆相隔 0.2 秒。","每颗造成 14 点伤害。"},
            new[]{"沿选定的行向庭院进发。","靠近植物后停下啃食。"},
            new[]{"移动快，适合冲击空缺的行。","没有额外的跳跃能力。"},
            new[]{"铁桶的耐久计入总生命。","随受损凹陷，脱落后继续前进。"},
            new[]{"越过遇到的第一株阻挡。","用过撑杆后不能再跳跃。"},
            new[]{"门网破损后只剩门框。","大门计入总生命，不会挡住减速。"},
            new[]{"同行两格内其他僵尸加速 35%。","多面旗帜的加速不叠加。"}
        };
        readonly Game atlasDay=new Game(1,180,3,true,1,Game.NearestSun);
        void History(){
            Modal("最近战报    /    点击离线回放",62,676);
            if(book.recent.Count==0)T(218,304,844,70,"完成一局后，这里会保存最近十场战报",21,Quiet);
            for(int i=0;i<book.recent.Count;i++){
                var r=book.recent[i];string id=r.id;
                if(id==null||id.Length!=32||r.plant==null||r.zombie==null)continue;
                string names=r.plant.name+"  /  "+r.zombie.name;
                float y=150+i*52;
                B(228,y,825,45,i%2==0?Pale:Cream,8);
                T(244,y,120,45,r.when,15,Quiet,0);
                T(374,y,69,45,(r.defense?"防守":"对战")+(r.version<Game.NearestSun?" · 旧":r.version==Game.NearestSun?" · A":" · B"),15,Forest,0,true);
                T(444,y,306,45,names,16,Ink,0);
                T(752,y,96,45,r.winner==1?"植物胜":"僵尸胜",16,r.winner==1?Fern:Red,1,true);
                Btn("log"+i,860,y+3,184,36,"回放   "+id.Substring(0,8),()=>OpenRound(id,false),Fern,15);
            }
            T(228,680,800,29,"回放只执行已记录的行动，不发起请求，不写入经验。",16,Quiet,0);
        }
        void Result(){
            zones.Clear();var r=match.record;
            if(match.g.AwaitingPkRuling){PkRulingView();return;}
            B(0,0,W,H,Night,0,.56f);Board(228,112,824,580);
            T(275,151,730,63,(match.replay?"回放结束    ":"")+(r.winner==1?"植物守住了庭院":"僵尸突破了庭院"),32,r.winner==1?Fern:Red,1,true);
            T(257,217,766,39,r.reason+"    ·    "+Clock(r.tick/10)+"    ·    击退 "+match.g.plantKills,18,Ink);
            T(257,257,766,35,"种子 "+r.seed+"     /     对局 "+r.id,15,Quiet);
            for(int k=0;k<2;k++){
                var who=k==0?r.plant:r.zombie;int y=310+k*94;
                B(271,y,738,85,k==0?Fern:Slate,10);
                Thumb(k==0?"pod":"walker",317,y+42,66,75,(float)Now);
                RecordLine(368,y+1,606,28,AgentReadiness.SeatRole(who,k==1&&r.defense)+" · "+who.name,17,Paper,true);
                RecordLine(368,y+28,606,28,(k==1&&r.defense?"自动入场 "+match.g.spawnIndex:"有效行动 "+who.played)+(who.Online?"    "+who.bill.Line():""),16,Paper,false);
                var l=book.Recall(Scrapbook.Key(who.id,k==0,r.defense),"");
                string line=who.Online?(match.replay?"原局 · ":"")+AgentReadiness.ResultState(who)+(string.IsNullOrEmpty(who.bill.problem)?"":" · "+who.bill.problem):
                    match.replay?"按原行动回放":r.unrated?"无有效模型出牌，本局不计入学习":l!=null?l.advice:k==0?"手动防守":r.defense?"关卡自动攻势":"手动出兵";
                RecordLine(368,y+55,622,28,line,16,Cream,false);
            }
            T(264,514,749,45,match.failedSave?"未写入，请检查磁盘后重试":r.unrated?"模型无有效行动 · 未计入经验":match.replay?"回放完毕，经验未变":"已保存战报   ·   "+(r.Online?(AgentReadiness.ApiInterrupted(r.plant)||AgentReadiness.ApiInterrupted(r.zombie)?"API中断或用量待核 · 费用待核/估算":"有效行动已记录 · 费用按配置估算"):"本地离线对局"),17,match.failedSave?Red:Quiet);
            if(match.failedSave){Btn("retry",507,591,270,54,"重试保存",()=>match.failedSave=!Save(),Red,18);return;}
            Btn("home",273,592,227,52,"返回庭院",()=>{Return(false);inSetup=false;},Fern,19);
            Btn("watch",514,592,238,52,"回看本局",()=>OpenRound(r.id,false),Bark,19);
            bool next=r.defense&&r.winner==1&&r.Day<dayNames.Length-1&&!match.replay;
            Btn("again",766,592,239,52,next?"下一关":"回到选阵",()=>{Return(false);inSetup=true;if(next)SelectDay(r.Day+1);},Gold,19);
        }
        void Agents(){
            Modal("智能体名册",54,692);
            Option("identity",230,137,482,Label(agentIndex),q=>agentIndex=Cycle(agentIndex,0,book.roster.Count,q));
            Btn("edit",727,137,132,40,"编辑",()=>BeginEdit(false),Bark);
            Btn("create",869,137,184,40,"新建智能体",()=>BeginEdit(true),Fern);
            var a=book.roster[agentIndex];
            T(233,189,819,37,"身份 "+a.id.Substring(0,8)+"   ·   "+(a.Api?(AgentReadiness.AliasReady(a,link.Ready,link.Providers)?"API别名就绪 ":"API未就绪 ")+a.provider+"    每局至多 "+a.limits.maxCalls+" 次    估算 $"+a.limits.maxCost:"离线规则策略    ·    无需密钥"),17,Quiet,0);
            for(int k=0;k<3;k++){
                int y=240+85*k;
                string key=Scrapbook.Key(a.id,k!=2,k==0);
                var l=book.Recall(key,"");
                B(229,y,825,77,k==2?Slate:Forest,9);
                T(245,y,114,76,k==0?"经典防守":k==1?"对战植物":"对战僵尸",19,Paper,0,true);
                if(l==null){T(369,y,645,75,"暂无战斗经验",17,Cream,0);continue;}
                T(369,y+4,645,34,l.games+" 场    "+l.wins+" 胜    ·    各行优先级   "+string.Join("   ",l.weights),17,Gold,0,true);
                T(369,y+39,645,32,l.advice,16,Cream,0);
            }
            T(230,502,820,32,"按阵营和对手更新行优先级，每类最多保留 8 名对手。只调整策略，不训练模型权重。",16,Ink,0);
            T(230,545,820,34,"模型配置    /    "+link.Status,16,Quiet,0,true);
            T(230,582,821,33,System.IO.Path.Combine(folder,"models.env"),14,Quiet,0);
            Btn("connect",230,648,271,45,link.Ready?"已读取模型别名":"读取本机模型配置",()=>link.Open(System.IO.Path.Combine(Root,"Pipe"),folder),Bark);
            T(516,648,541,45,"别名就绪不代表真实 API 已联通；开局前确认预算。",16,Ink,0);
        }
        Profile draft;
        bool creating;
        string[] values;
        GUIStyle entry;
        void BeginEdit(bool create){
            creating=create;
            draft=create?Profile.New("新队员"+(book.roster.Count+1),1):JsonUtility.FromJson<Profile>(JsonUtility.ToJson(book.roster[agentIndex]));
            var l=draft.limits;
            values=new[]{l.intervalMs.ToString(),l.timeoutMs.ToString(),l.maxCalls.ToString(),l.maxTokens.ToString(),l.outputTokens.ToString(),l.maxCost.ToString(CultureInfo.InvariantCulture)};
            panel=Sheet.Editor;
        }
        string Field(float x,float y,float w,string value,int length){
            if(entry==null)entry=new GUIStyle(GUI.skin.textField){font=chinese,fontSize=17,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(9,9,2,2),richText=false};
            return GUI.TextField(new Rect(x,y,w,40),value??"",length,entry);
        }
        void Edit(){
            Modal(creating?"新建智能体":"编辑智能体",50,700);
            T(233,136,125,42,"名称",17,Ink,0,true);
            draft.name=Field(339,136,262,draft.name,10);
            var aliases=new[]{""}.Concat(link.Providers).Union(new[]{draft.provider??""}).ToList();
            Option("source",618,136,432,draft.Api?"API · "+draft.provider:"离线规则策略",q=>draft.provider=aliases[Cycle(aliases.IndexOf(draft.provider??""),0,aliases.Count,q)]);
            if(!draft.Api){
                if(Defense){
                    T(233,222,125,42,"防守策略",17,Ink,0,true);
                    Option("skill",339,222,262,skills[draft.level],q=>draft.level=Cycle(draft.level,0,3,q));
                    T(233,315,813,42,"简单留出反应时间，普通会按威胁布防或集火，困难会考虑跳跃、减速和爆破。",17,Forest,0);
                }else{
                    T(233,222,813,42,"PK 使用统一的离线规则策略，不设难度。",17,Forest,0,true);
                }
                T(233,378,813,42,"选择模型前，请返回名册读取本机配置。已保存的身份和经验不会随编辑丢失。",17,Quiet,0);
            }else{
                T(233,205,125,42,"策略提示",17,Ink,0,true);
                draft.instructions=Field(339,205,711,draft.instructions,80);
                T(233,252,820,38,"只填战术，不填密钥。策略和本侧经验将发送给所选服务。",16,Red,0,true);
                string[] labels={"间隔 ms","超时 ms","每局次数","总 token","单次输出","估算美元"};
                for(int k=0;k<6;k++){
                    float x=232+k%3*279,y=316+k/3*73;
                    T(x,y,101,40,labels[k],16,Ink,0,true);
                    values[k]=Field(x+100,y,150,values[k],11);
                }
                T(233,460,826,35,"间隔 500–120000 ms   ·   超时 200–60000 ms   ·   次数 1–500",16,Quiet,0);
                T(233,500,826,35,"总量 1–2,000,000 token   ·   单次输出 16–4096 token   ·   估算 0–100 美元",16,Quiet,0);
                T(233,552,826,34,"根据本机配置单价预扣，无法保证供应商最终账单。失败、迟到或用量未知时停止调用。",16,Red,0);
            }
            Btn("commit",478,644,316,51,"保存智能体",Commit,Gold,20);
        }
        void Commit(){
            draft.name=draft.name.Trim();
            if(draft.name.Length==0||book.roster.Any(a=>a.id!=draft.id&&a.name==draft.name)){Tell("请输入未重复的名称");return;}
            var v=new int[5];int[] lo={500,200,1,1,16},hi={120000,60000,500,2000000,4096};
            for(int k=0;k<5;k++)if(!int.TryParse(values[k],out v[k])||v[k]<lo[k]||v[k]>hi[k]){Tell("请按范围填写调用限制");return;}
            double price;
            if(!double.TryParse(values[5],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out price)||double.IsNaN(price)||price<0||price>100){Tell("请输入 0 至 100 美元");return;}
            draft.limits=new Limits{intervalMs=v[0],timeoutMs=v[1],maxCalls=v[2],maxTokens=v[3],outputTokens=v[4],maxCost=price};
            if(creating){book.roster.Add(draft);agentIndex=book.roster.Count-1;}else book.roster[agentIndex]=draft;
            panel=Sheet.Agents;Save();
        }
    }
}
