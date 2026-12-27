using System;
using UnityEngine;
namespace Garden {
    public sealed partial class Courtyard {
        int held;
        double toolRefusedUntil;
        // 只用于界面选中态。不能当作 Move.card，也不能复用手套的 held 存放植物。
        const int MalletCursor=-5,BarrowCursor=-6;
        Battle toolTrial;
        bool trialFocus=true,trialKeysReady;
        bool HoldingTrialTool=>selected==MalletCursor||selected==BarrowCursor;
        bool UsingTool=>selected==Game.Glove||selected==Game.Shovel||HoldingTrialTool;
        bool CanLiftTrialTool {
            get{
#if GARDEN_TEST
                if(showTrayStudy)return false;
#endif
                return match!=null&&match==toolTrial&&match==drawnMatch&&drawnPanel==Sheet.None
                    &&match.g.defense&&match.HumanPlant&&!match.replay&&!match.Metered&&FieldInput
                    &&trialFocus&&Application.isFocused;
            }
        }
        void ToggleTrialTool(Battle owner,int tool){
            if(owner!=match||!CanLiftTrialTool||dragging)return;
            bool putDown=selected==tool;
            CancelSelection();
            if(putDown)return;
            selected=tool;
            Play("select");
        }
        void ReadTrialKeys(){
            if(!trialKeysReady||!CanLiftTrialTool)return;
            bool mallet=Input.GetKeyDown(KeyCode.J),barrow=Input.GetKeyDown(KeyCode.K);
            if(mallet==barrow||Input.GetMouseButton(0)||Input.GetMouseButton(1)
                ||Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))return;
            if(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)
                ||Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)
                ||Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)
                ||Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand)
                ||Input.GetKey(KeyCode.LeftWindows)||Input.GetKey(KeyCode.RightWindows))return;
            if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.H)
                ||Input.GetKeyDown(KeyCode.X)||Input.GetKeyDown(KeyCode.G))return;
            for(int i=0;i<9;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i))return;
            ToggleTrialTool(match,mallet?MalletCursor:BarrowCursor);
        }
        bool ToolActive=>UsingTool&&match!=null&&match.Live&&!match.paused&&!match.replay
            &&panel==Sheet.None&&(match.HumanPlant||match.HumanZombie)&&(!HoldingTrialTool||CanLiftTrialTool);
        Rect FieldBounds {get{return match.HumanZombie?new Rect(grass.x,grass.y,W-grass.x,grass.height):grass;}}
        void CancelSelection(){selected=-3;held=0;dragging=false;toolRefusedUntil=0;}
        Unit Target(Vector2 v){
            if(!FieldBounds.Contains(v))return null;
            int row=(int)((v.y-grass.y)/rh);
            if(match.HumanPlant){
                int col=(int)((v.x-grass.x)/cw);
                foreach(var p in match.g.plants)if(p.row==row&&p.col==col&&p.hp>0)return p;
                return null;
            }
            Unit result=null;float best=49;
            foreach(var z in match.g.zombies){
                float distance=Mathf.Abs(v.x-X(z.x));
                if(z.hp>0&&z.row==row&&distance<=best){best=distance;result=z;}
            }
            return result;
        }
        Move Destination(Unit source,Vector2 v){
            int r=(int)((v.y-grass.y)/rh);
            if(match.HumanPlant)return new Move(Game.Glove,r,(int)((v.x-grass.x)/cw)){unit=source.id};
            float destination=(v.x-grass.x)/cw;
            // 鼠标只能落在整像素上。边界像素映回精确横坐标，绝不把越线值传给裁判。
            float start=X(source.x),road=X(Game.Road),halfPixel=.501f/ratio;
            if(Mathf.Abs(v.x-start)<=halfPixel)destination=-1;
            else if(Mathf.Abs(v.x-road)<=halfPixel)destination=Game.Road;
            else if(v.x>=start&&v.x<=Mathf.Min(start+12,road))destination=-1;
            return new Move(Game.Glove,r){unit=source.id,x=destination};
        }
        // 预览和点击从当前棋盘取值。只保留原单位编号，直到玩家提交前不改动战局。
        struct ToolAim {
            public Unit source;
            public Move action;
            public string reason;
            public bool Allowed=>reason=="";
        }
        ToolAim InspectTool(Vector2 v){
            // 工具拿放与战斗生效分开。不能把锤击映射到单格，或把暂存映射到移位。
            if(selected==MalletCursor)return new ToolAim{reason="锤子仅可拿放，暂不能敲击"};
            if(selected==BarrowCursor){
                var plantAtCursor=Target(v);
                return new ToolAim{source=plantAtCursor,reason=plantAtCursor==null
                    ?"手推车仅可拿放，暂不能装载":"手推车暂不能装载"+Game.Cards[plantAtCursor.card].name};
            }
            bool plant=match.HumanPlant;
            var s=match.g;
            var u=held==0?Target(v):s.Own(plant,held);
            var aim=new ToolAim{source=u,reason=""};
            if(u==null)aim.reason=held!=0?"单位已离场，未扣费":plant?"请选择己方植物":"请选择己方僵尸";
            else if(!FieldBounds.Contains(v))aim.reason=plant?"请移到草坪空格":"请移到金色区域";
            else if(held==0&&selected==Game.Glove){
                if(s.Money(plant)<s.ToolQ(u))aim.reason=plant?"阳光不足":"墓能不足";
            }else{
                aim.action=selected==Game.Shovel
                    ?new Move(Game.Shovel,u.row,plant?u.col:-1){unit=u.id}:Destination(u,v);
                aim.reason=s.Invalid(plant,aim.action);
                if(aim.Allowed&&match.player.Count>=8)aim.reason="操作队列已满，请稍后再试";
            }
            return aim;
        }
        void UseTool(Vector2 v){
            if(!ToolActive)return;
            var aim=InspectTool(v);
            if(!aim.Allowed){
                if(HoldingTrialTool){Tell(aim.reason);return;}
                if(held!=0&&aim.source==null){CancelSelection();Tell(aim.reason);}
                else toolRefusedUntil=Now+.18;
                return;
            }
            if(aim.action!=null){Send(aim.action);return;}
            held=aim.source.id;toolRefusedUntil=0;Play("select");
        }
        string placementReason="";
        Move CardDestination(Vector2 point){
            int row=(int)((point.y-grass.y)/rh);
            int col=match.HumanPlant?(int)((point.x-grass.x)/cw):-1;
            return new Move(selected,row,col);
        }
        void Brackets(float x,int row,bool valid){
            float y=grass.y+rh*row;
            int edge=valid?Cream:Red;
            field.Fill(new Rect(x-cw*.5f,y,cw,rh),C(valid?Light:Red,.24f));
            for(int dx=-1;dx<=1;dx+=2)for(int dy=-1;dy<=1;dy+=2){
                float ax=x+dx*(cw*.5f-4),ay=y+rh*.5f+dy*(rh*.5f-4);
                field.Fill(Centred(ax-dx*8,ay,19,3),C(edge));
                field.Fill(Centred(ax,ay-dy*8,3,19),C(edge));
            }
        }
        void Selection(Game s,float t){
            if(selected==-3||HoldingTrialTool)return;
            var area=FieldBounds;
            bool plant=match.HumanPlant;
            bool inside=area.Contains(mouse);
            Move move;
            Unit source=null;
            float x;
            if(UsingTool){
                source=held==0?(inside?Target(mouse):null):s.Own(plant,held);
                if(source==null){
                    if(inside)placementReason="请选择己方单位";
                    return;
                }
                float baseY=plant?Feet(source.row):MarchFeet(source.row);
                float baseX=plant?X(source.x):ApproachX(source.row,source.x);
                field.Tile(art.pieces["halo"],Centred(baseX,baseY-12,114,70),.84f);
                if(held==0){
                    if(selected==Game.Glove&&s.Money(plant)<s.ToolQ(source))
                        placementReason=plant?"阳光不足":"墓能不足";
                    Brackets(baseX,source.row,placementReason=="");
                    return;
                }
                if(!plant){
                    float a=X(source.x),b=X(Game.Road);
                    field.Fill(new Rect(a,grass.y,Mathf.Max(1,b-a),grass.height),C(Gold,.18f));
                    field.Fill(new Rect(a,grass.y,3,grass.height),C(Gold,.85f));
                    field.Fill(new Rect(b,grass.y,2,grass.height),C(Gold,.85f));
                }
                if(!inside)return;
                move=Destination(source,mouse);
                x=plant?X(move.col+.5f):ApproachX(move.row,s.Aim(source,move));
            }else{
                if(!plant)for(int r=0;r<Game.Rows;r++)
                    field.Fill(new Rect(ApproachX(r,s.EntryX)-44,grass.y+r*rh+6,88,rh-12),C(Gold,.26f));
                if(!inside)return;
                if(CanPickSun&&!dragging){
                    foreach(var sun in s.suns)
                        if(SunBounds(SunAt(sun,fieldTick)).Contains(mouse))return;
                }
                move=CardDestination(mouse);
                x=plant?X(move.col+.5f):ApproachX(move.row,s.EntryX);
            }
            placementReason=s.Invalid(plant,move);
            bool valid=placementReason=="";
            field.Fill(new Rect(grass.x,grass.y+move.row*rh,area.width,rh),C(valid?Cream:Red,plant?.09f:.19f));
            Brackets(x,move.row,valid);
            if(!valid||source!=null)return;
            var p=art[Game.Cards[selected].id];
            float feet=plant?Feet(move.row):MarchFeet(move.row);
            field.Frame(p,x,feet,plant?p.scale*PlantZoom:MarchScale(p,move.row),p.Frame(t),.56f);
        }
        static string ToolPolicy(Game g,bool plant){
            if(!plant||g.revision<Game.NearestSun)return "原价的 25%";
            return g.revision==Game.NearestSun?"25 或 50 阳光（A 就近）":"25 或 50 阳光（B 向下）";
        }
        string SelectionTip(Game s){
            if(HoldingTrialTool)return InspectTool(mouse).reason+"   ·   右键或 Esc 放下工具";
            bool plant=match.HumanPlant;
            if(!UsingTool&&placementReason!="")return placementReason+"   ·   右键取消";
            if(!UsingTool)return selected<0?"":Game.Cards[selected].name+(plant?" · 点击草坪种植":" · 选行后从马路入场")+" · 右键取消";
            var aim=InspectTool(mouse);
            var u=aim.source;
            const string cancel="   ·   右键或 Esc 取消";
            bool dig=selected==Game.Shovel;
            if(u==null)return aim.reason+(s.revision<3?"":"   ·   "+(dig?"返还至多 ":"移动消耗 ")+ToolPolicy(s,plant))+cancel;
            string cost=dig&&s.revision<3?"旧局不返还":(dig?"返还 ":"落位扣 ")+
                Game.Amount(dig?s.RefundQ(u):s.ToolQ(u))+(plant?" 阳光":" 墓能");
            string action=dig?"点击铲除":held==0?"点击拾起":plant?"点击空格放下":"点击金色区域放下";
            if(!aim.Allowed&&!AtSource(aim)){
                action=aim.reason;
                if(held!=0||dig)cost="未扣费";
            }
            return Game.Cards[u.card].name+"   ·   "+action+"   ·   "+cost+cancel;
        }
        void ToolTray(bool plant,float y,int slots){
            bool use=match.Live&&!match.replay&&(plant?match.HumanPlant:match.HumanZombie)&&!match.paused&&panel==Sheet.None;
            for(int i=0;i<2;i++){
                Rect r=ToolSlot(i,y,slots);
                float scale=r.width/ToolWidth;
                int tool=i==0?Game.Shovel:Game.Glove;
                bool hot=r.Contains(mouse),picked=use&&selected==tool;
                if(plant&&AdventureHud)DrawBankTool(r,i,hot&&use,picked);
                else{
                    B(r.x,r.y+4,r.width,r.height,Deep,9,.68f);
                    B(r.x-1,r.y-1,r.width+2,r.height+2,picked?Gold:hot&&use?Brass:Soil,8);
                    Image(art.spadeTray,r.x+2,r.y+2,r.width-4,r.height-4);

                    if(!picked)DrawToolIcon(tool,r.center,scale*(hot&&use?1.05f:1));
                }
                if(!use)B(r.x,r.y,r.width,r.height,Deep,8,.20f);
                else Hotspot(i==0?"dig":"glove",r.x,r.y,r.width,r.height,()=>Choose(tool));

                if(hot)hint=(i==0?"铲子  ·  移除己方单位，返还":"手套  ·  移动己方单位，消耗")+ToolPolicy(match.g,plant)+(use?"":"   ·   由该侧控制者操作");
            }
        }
    }
}
