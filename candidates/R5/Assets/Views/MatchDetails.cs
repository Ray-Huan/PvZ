using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        const float RecordLeft=136, RecordRight=W-RecordLeft, RecordWidth=RecordRight-RecordLeft;
        const float RecordTop=80, TabWidth=172, RuleY=148, SeatHeight=204, FooterY=650;
        const int RecordTitle=26, RecordText=19, RecordNote=17, RecordNumber=33, RecordButton=21;
        const float SeatTextX=274, MetricX=602, MetricWidth=134;

        void MatchDetails(){
            var g=match.g;
            var r=match.record;
            Board(94,44,W-188,H-88);
            B(RecordLeft,RuleY,RecordWidth,2,Honey);
            RecordTab(Sheet.Details,RecordLeft,"overview","对局详情");
            RecordTab(Sheet.DamageStats,RecordLeft+TabWidth,"damage","伤害统计");
            string modeName=r.defense?"人机 · "+dayNames[r.Day]+" · "+skills[g.level]:
                r.plant.Bot&&r.zombie.Bot?"智能体 PK":"玩家与智能体 PK";
            T(487,RecordTop,302,58,(match.replay?"回放 · ":"")+modeName,RecordText,Ink,2,true);
            T(800,RecordTop,139,58,g.defense?"第 "+g.wave+" / "+g.waves+" 波":"自由出牌",RecordText,Quiet,2);
            T(952,RecordTop,83,58,"已用",RecordText,Quiet,2);
            T(1014,RecordTop,130,58,Clock(g.tick/Game.TicksPerSecond),HeaderSize,Forest,2,true);
            if(panel==Sheet.Details){
                SeatDetails(true,RuleY+2);
                B(RecordLeft,RuleY+SeatHeight,RecordWidth,1,Honey);
                SeatDetails(false,RuleY+SeatHeight+2);
                B(RecordLeft,RuleY+SeatHeight*2,RecordWidth,1,Honey);
                T(RecordLeft,573,705,52,"对局 ID     "+r.id,RecordText,Quiet,0);
                T(RecordRight-280,573,280,52,"种子     "+r.seed,RecordText,Quiet,2);
            }else DamageTable(g);
            B(RecordLeft,FooterY,RecordWidth,2,Honey);
            Btn("dismiss",RecordLeft,FooterY+21,152,50,"关闭",GoBack,Bark,RecordButton);
            T(RecordLeft+175,FooterY+21,218,50,"Esc  返回局内菜单",RecordNote,Quiet,0);
            string status=match.Metered?"模型局仍在运行，可能继续产生费用":
                match.replay?"回放已暂停，行动与伤害统计至当前进度":
                "对局已暂停，返回菜单后点“返回游戏”继续";
            T(RecordRight-604,FooterY+21,604,50,status,RecordText,match.Metered?Red:Forest,2,true);
        }

        void RecordTab(Sheet page,float x,string key,string title){
            bool active=page==panel;
            bool hover=Over(x,RecordTop,TabWidth,RuleY-RecordTop);
            if(!active&&hover)B(x,RecordTop,TabWidth,58,Pale,8);
            T(x,RecordTop,TabWidth,58,title,RecordTitle,active?Forest:hover?Fern:Quiet,1,true);
            if(active)B(x,RuleY-4,TabWidth,6,Fern,3);
            else Hotspot(key,x,RecordTop,TabWidth,RuleY-RecordTop,()=>panel=page);
        }

        // 回放共享完整 RoundLog。只读已执行的前缀，避免提前泄露下一步。
        int ActionCount(bool plant,out Turn latest){
            var g=match.g;
            int count=0;
            latest=null;
            foreach(var turn in match.record.moves){
                if(turn.tick>=g.tick)break;
                if(turn.plant!=plant)continue;
                ++count;
                latest=turn;
            }
            return count;
        }
        string LastAction(Turn move){
            if(move==null)return "尚无有效行动";
            string action=move.card==Game.Collect?"收集阳光":
                "第 "+(move.row+1)+" 行   "+(move.card==Game.Glove?"移位":
                move.card==Game.Shovel?"铲除":Game.Cards[move.card].name);
            return "最近行动    "+Clock(move.tick/Game.TicksPerSecond)+"    "+action;
        }
        void SeatDetails(bool plant,float top){
            var g=match.g;
            var seat=plant?match.record.plant:match.record.zombie;
            var brain=plant?match.left:match.right;
            bool automatic=!plant&&g.defense;
            int accent=plant?Fern:Slate;
            string role=AgentReadiness.SeatRole(seat,automatic);
            string name=string.IsNullOrWhiteSpace(seat.name)?"名称缺失":seat.name;
            var count=ActionCount(plant,out var latest);

            Image(art.shadow,RecordLeft+7,top+143,109,21);
            Thumb(plant?"pod":"walker",RecordLeft+62,top+(plant?101:94),112,plant?104:129,(float)Now);
            T(SeatTextX,top+25,310,34,(plant?"植物方":"僵尸方")+"   ·   "+role,RecordText,accent,0,true);
            RecordLine(SeatTextX,top+56,310,49,name,RecordTitle,Ink,true);
            Metric(0,top,automatic?"已入场":"有效行动",automatic?g.spawnIndex.ToString():count.ToString(),accent);
            Metric(1,top,plant?"在场植物":"在场僵尸",(plant?g.plants.Count:g.zombies.Count).ToString(),accent);
            Metric(2,top,plant?"剩余阳光":automatic?"待入场":"剩余墓能",automatic?g.incoming.ToString():Game.Amount(g.Money(plant)),accent);
            Metric(3,top,plant?"剩余拦截车":"已击退",plant?g.gates.Count(v=>v).ToString():g.plantKills.ToString(),accent);

            string action=automatic?(g.incoming>0?"出兵剩余    "+Clock(Math.Max(0,g.seconds-g.tick/Game.TicksPerSecond)):"出兵结束，清场中"):LastAction(latest);
            T(SeatTextX,top+114,398,37,action,RecordText,Ink,0);
            // 被拒绝的操作不能取代最近一次有效行动，也不能改变模型的计费提示。
            if(brain!=null&&brain.last.StartsWith("跳过",StringComparison.Ordinal))
                RecordLine(SeatTextX,top+151,398,35,brain.last,RecordNote,Red,false);
            if(!seat.Online)return;
            string usage=(match.replay?"原局总用量    ":"")+seat.bill.Line();
            RecordLine(676,top+114,RecordRight-676,37,usage,RecordNote,seat.bill.unknown?Red:Ink,false,2);
            bool problem=!string.IsNullOrEmpty(seat.bill.problem);
            string state=problem?(match.replay?"原局    ":"已停止调用    ")+seat.bill.problem:
                brain==null?"":brain.waiting?"模型决策中":brain.stopped?"已停止调用":"";
            RecordLine(676,top+151,RecordRight-676,35,state,RecordNote,problem?Red:Quiet,false,2);
        }

        void Metric(int index,float top,string label,string value,int color){
            float x=MetricX+index*MetricWidth;
            T(x,top+25,MetricWidth,34,label,RecordText,Quiet);
            T(x,top+56,MetricWidth,49,value,RecordNumber,color,1,true);
        }
        void RecordLine(float x,float y,float width,float height,string value,int size,int color,bool bold,int align=0){
            if(string.IsNullOrEmpty(value))return;
            value=value.Replace('\n',' ').Replace('\r',' ');
            var content=new GUIContent(value);
            while(size>RecordNote&&Style(size,bold,align).CalcSize(content).x>width)size--;
            if(Style(size,bold,align).CalcSize(content).x>width){
                int lo=0,hi=value.Length;
                while(lo+1<hi){
                    int mid=(lo+hi)/2;
                    content.text=value.Substring(0,mid)+"…";
                    if(Style(size,bold,align).CalcSize(content).x<=width)lo=mid;
                    else hi=mid;
                }
                if(lo>0&&char.IsHighSurrogate(value[lo-1]))--lo;
                content.text=value.Substring(0,lo)+"…";
            }
            T(x,y,width,height,content.text,size,color,align,bold);
        }

        const float CountRight=493, DamageRight=672, AverageRight=852, ShareLeft=900, BarWidth=144;
        const float TableTop=207, TableHeight=354, BarHeight=10, IconWidth=96, RowPad=7;
        const int RowTitle=21, RowValue=22, RowDamage=24;
        readonly int[] damageOrder=new int[Game.Walker];
        static string PerPlant(Game.PlantTotals totals){
            return totals.count==0?"—":((decimal)totals.damage/totals.count).ToString("0.##",CultureInfo.InvariantCulture);
        }
        void DamageTable(Game g){
            if(!g.HasPlantTotals){
                T(RecordLeft,317,RecordWidth,60,"缺少完整伤害记录",RecordTitle,Red,1,true);
                T(RecordLeft,383,RecordWidth,44,"无法核对累计伤害，本页暂不显示数值。",RecordText,Quiet);
                return;
            }
            int rows=0,total=0,count=0;
            // 只列入场过的种类，按实伤降序，同伤害保留卡号顺序。
            for(int card=0;card<Game.Walker;card++){
                var entry=g.TotalsFor(card);
                if(entry.count==0)continue;
                int index=rows++;
                while(index>0&&g.TotalsFor(damageOrder[index-1]).damage<entry.damage){
                    damageOrder[index]=damageOrder[index-1];--index;
                }
                damageOrder[index]=card;
                total+=entry.damage;count+=entry.count;
            }
            if(rows==0){
                T(RecordLeft,317,RecordWidth,60,"尚无植物入场",RecordTitle,Forest,1,true);
                T(RecordLeft,383,RecordWidth,44,"种下第一株植物后，这里会按种类统计伤害。",RecordText,Quiet);
                return;
            }
            T(RecordLeft+14,RuleY+3,212,53,"植物",RecordText,Quiet,0,true);
            DamageValue(CountRight,RuleY+3,53,"数量（株）",RecordText,Quiet);
            DamageValue(DamageRight,RuleY+3,53,"总伤害",RecordText,Quiet);
            DamageValue(AverageRight,RuleY+3,53,"平均伤害",RecordText,Quiet);
            T(ShareLeft,RuleY+3,RecordRight-ShareLeft,53,"伤害占比",RecordText,Quiet,0,true);
            float height=Math.Min(128,TableHeight/rows);
            for(int i=0;i<rows;i++){
                int card=damageOrder[i];
                var entry=g.TotalsFor(card);
                float y=TableTop+i*height,center=y+height/2;
                B(RecordLeft,y,RecordWidth,1,Honey);
                // 卡图上下两帧分别是彩色和灰色。只取彩色一帧，保持原宽高比。
                var packet=art.packets[card];
                float aspect=2f*packet.width/packet.height;
                float w=Math.Min(IconWidth,(height-2*RowPad)*aspect),h=w/aspect;
                GUI.DrawTextureWithTexCoords(new Rect(RecordLeft+(IconWidth-w)*.5f,center-h*.5f,w,h),packet,new Rect(0,.5f,1,.5f));
                T(RecordLeft+108,y,160,height,Game.Cards[card].name,RowTitle,Ink,0,true);
                DamageValue(CountRight,y,height,entry.count.ToString(),RowValue,Ink);
                DamageValue(DamageRight,y,height,entry.damage.ToString(),RowDamage,Forest);
                DamageValue(AverageRight,y,height,PerPlant(entry),RowValue,Ink);
                if(total>0){
                    float share=(float)entry.damage/total;
                    B(ShareLeft,center-BarHeight/2,BarWidth,BarHeight,Honey,BarHeight/2,.32f);
                    B(ShareLeft,center-BarHeight/2,BarWidth*share,BarHeight,Fern,BarHeight/2);
                    T(ShareLeft+BarWidth,y,RecordRight-ShareLeft-BarWidth,height,
                        (100*share).ToString("0.#",CultureInfo.InvariantCulture)+"%",RecordText,Ink,2);
                }else T(ShareLeft,y,BarWidth,height,"—",RecordText,Quiet,0);
            }
            B(RecordLeft,TableTop+height*rows,RecordWidth,1,Honey);
            T(RecordLeft,566,RecordWidth,41,"累计 "+count+" 株      植物总伤害  "+total+" 点"+
                (total==0?"      暂无伤害占比":""),RowTitle,Forest,0,true);
            T(RecordLeft,607,RecordWidth,34,"只计实际扣血，不含拦截车。平均伤害 = 总伤害 ÷ 累计株数，含初始和已离场的植物。",RecordNote,Quiet,0);
        }
        void DamageValue(float right,float y,float height,string text,int size,int color){
            T(right-153,y,153,height,text,size,color,2,true);
        }
    }
}
