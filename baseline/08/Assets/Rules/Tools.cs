using System;
using System.Globalization;

namespace Garden {
    public partial class Game {
        public const int Glove=-4;
        public const float Road=10.1f;
        public float EntryX { get { return revision>=3?Road:8.95f; } }
        // Q 表示四分之一点。保留旧整点字段，卡牌仍以整点定价。
        public int plantPart,zombiePart,plantRefundQ,zombieRefundQ,plantMoveQ,zombieMoveQ;
        public int plantOverflowQ,zombieOverflowQ;
        public int Money(bool plant){return plant?plantEnergy*4+plantPart:zombieEnergy*4+zombiePart;}
        public static string Amount(int quarters){return (quarters*.25m).ToString("0.##",CultureInfo.InvariantCulture);}
        public Unit Own(bool plant,int id){
            foreach(Unit u in plant?plants:zombies)if(u.id==id&&u.hp>0)return u;
            return null;
        }
        // 同一单位移动和铲除使用相同报价，返还仍受储量上限限制。
        public static int PlantToolSun(int price,int version){
            int pack=4*SunStep;
            int bias=version==NearestSun?pack/2:0;
            return Math.Max(1,(price+bias)/pack)*SunStep;
        }
        public int ToolQ(Unit u){
            int price=u.price>0?u.price:Cost(u.card);
            return revision>=NearestSun&&u.card<Walker?4*PlantToolSun(price,revision):price;
        }
        public int RefundQ(Unit u){return Math.Min(ToolQ(u),Cap*4-Money(u.card<Walker));}
        public float Aim(Unit z,Move a){return a.x==-1?z.x:a.x;}
        Unit Source(bool plant,Move a){
            if(a.unit>0)return Own(plant,a.unit);
            if(plant&&a.card==Shovel&&a.unit==0)
                foreach(var p in plants)if(p.row==a.row&&p.col==a.col)return p;
            return null;
        }
        string ToolReason(bool plant,Move a){
            if(a.row<0||a.row>=Rows)return "请选择有效的行";
            var u=Source(plant,a);
            if(u==null)return "请选择仍在场的己方单位";
            if(a.card==Shovel){
                if(u.row!=a.row||(plant?u.col!=a.col:a.col!=-1))return "原单位位置已改变";
                return "";
            }
            int col=a.col;
            if(plant){
                if(col<0||col>=Cols)return "请选择草坪空格";
                foreach(var z in zombies)if(z.row==a.row&&(int)z.x==col)return "目标有僵尸";
            }else{
                if(col!=-1)return "僵尸手套使用横坐标";
                float x=Aim(u,a);
                if(float.IsNaN(x)||x>Road||x<0||x<u.x)return "只能移至当前横向位置和马路之间";
                if(a.row==u.row&&At(x)==At(u.x))return "请选择其他位置";
                col=(int)x;
            }
            foreach(var p in plants)if(p.row==a.row&&p.col==col)return "目标有植物";
            return Money(plant)<ToolQ(u)?(plant?"阳光不足":"墓能不足"):"";
        }
        public bool Conflict(Move plant,Move zombie){
            if(revision<3||plant==null||zombie==null||zombie.card!=Glove||plant.row!=zombie.row||
               (plant.card<0&&plant.card!=Glove))return false;
            var u=Own(false,zombie.unit);
            return u!=null&&plant.col==(int)Aim(u,zombie);
        }
        void Tool(bool plant,Move a){
            var u=Source(plant,a);
            int q=ToolQ(u),amount=Money(plant);
            if(a.card==Shovel){
                q=RefundQ(u);amount+=q;
                if(plant)plantRefundQ+=q;else zombieRefundQ+=q;
                Emit("dig",u,"+"+Amount(q));
                (plant?plants:zombies).Remove(u);
            }else{
                amount-=q;
                if(plant)plantMoveQ+=q;else zombieMoveQ+=q;
                u.row=a.row;
                u.x=plant?a.col+.5f:X(At(Aim(u,a)));
                u.col=(int)u.x;
                u.relocated=tick;
                Emit("move",u,"−"+Amount(q));
            }
            if(plant){plantEnergy=amount/4;plantPart=amount%4;}
            else {zombieEnergy=amount/4;zombiePart=amount%4;}
        }
    }
}
