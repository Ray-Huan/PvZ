using System;

namespace Garden
{
    public partial class Game
    {
        sealed class Lane
        {
            public int row, plantCount, count, shooters;
            public double pressure, priority;
            public float front = Cols;
            public bool armor, frost, volley, reserve;
        }
        static readonly int[] Cadence = { 30, 15, 8 };
        static readonly int[][] Choices = {
            new[] { Walker, Walker, Dash, Guard, Hop },
            new[] { Walker, Dash, Guard, Hop, Brute, Drum, Guard },
            new[] { Guard, Hop, Brute, Dash, Drum, Guard, Hop }
        };

        Lane[] ReadLanes(bool plant, int skill, int[] weights)
        {
            Lane[] lanes = new Lane[Rows];
            for (int i = 0; i < Rows; ++i) lanes[i] = new Lane { row = i };
            foreach (Unit z in zombies) {
                Lane l = lanes[z.row];
                ++l.count;
                l.front = Math.Min(l.front, z.x);
                l.reserve |= z.x >= 6;
                l.pressure += z.hp * (1.4 - z.x * .09);
            }
            foreach (Unit p in plants) {
                Lane l = lanes[p.row];
                ++l.plantCount;
                if (At(p.x) > At(l.front) + 22000) continue;
                if (p.card == Pod || p.card == Frost || p.card == Repeat) ++l.shooters;
                l.armor |= p.card == Bark && p.hp > 100;
                l.frost |= p.card == Frost;
                l.volley |= p.card == Repeat;
            }
            foreach (Lane l in lanes) {
                double bias = weights != null && weights.Length == Rows ? Math.Max(-12, Math.Min(12, weights[l.row])) : 0;
                double noise = Variation(tick, (plant ? 11 : 21) + l.row);
                bool intact = gates[l.row];
                if (plant) {
                    l.priority = l.pressure - 150 * l.shooters - (l.armor ? 70 : 0) - (l.frost ? 45 : 0)
                        + (intact ? 0 : 110) + bias * 12 + noise * (skill == 0 ? (revision>=3&&!defense?440:540) : skill == 2 ? 30 : 160);
                    if (defense && l.count > 0 && l.shooters == 0) l.priority += 250 + (Cols - l.front) * 30;
                } else {
                    l.priority = (intact ? 0 : skill == 2 ? 380 : 210) - 95 * l.shooters - (l.armor ? 55 : 0)
                        - (l.frost ? 65 : 0) - (l.volley ? 40 : 0) + Math.Min(200, l.pressure * .44)
                        + bias * 12 + noise * (skill == 0 ? 800 : skill == 2 ? 110 : revision>=3?160:180);
                }
            }
            Array.Sort(lanes, (a,b) => a.priority == b.priority ? a.row.CompareTo(b.row) : b.priority.CompareTo(a.priority));
            return lanes;
        }

        Move Place(Lane lane, int card, int start = 0, int direction = 1)
        {
            for (int i = start; i >= 0 && i < Cols; i += direction) {
                Move move = new Move(card, lane.row, i);
                if (Invalid(true, move) == "") return move;
            }
            return null;
        }
        bool CanPay(int card) { return Packed(card) && cd[card] == 0 && Cost(card) <= plantEnergy; }

        Move BestBlast(int threshold, bool panic)
        {
            Move best = null;
            double score = threshold;
            foreach (Unit z in zombies) {
                Move blast = new Move(Burst, z.row, (int)z.x);
                if (Invalid(true, blast) != "") continue;
                double value = 0;
                foreach (Unit enemy in zombies) {
                    if (Math.Abs(enemy.row - blast.row) <= 1 && Math.Abs((int)enemy.x - blast.col) <= 1)
                        value += Math.Min(Cards[Burst].damage, enemy.hp) * (enemy.x < 1.5 ? 3 : enemy.x < 3 ? 1.5 : 1);
                    if (panic && !gates[enemy.row] && enemy.x < 2.5) value += 500;
                }
                if (value > score) { best = blast; score = value; }
            }
            return best;
        }

        Move Defend(Lane[] lanes, int skill)
        {
            bool easy = skill == 0, hard = skill == 2;
            double roll = Variation(tick, 31);
            Lane top = lanes[0];
            if (!easy && CanPay(Burst)) {
                Move blast = BestBlast(defense && hard ? 490 : hard ? 300 : 420, defense && hard);
                if (blast != null) return blast;
            }
            int flowers = 0;
            foreach (Unit p in plants) if (p.card == Bloom) ++flowers;
            bool urgent = defense && top.count > 0 && top.shooters == 0;
            int target = defense ? (easy ? 3 : hard ? 6 : 5) : easy ? 2 : hard ? 5 : 3;
            if (tick < 700 && CanPay(Bloom) && !urgent && top.front > 2.5 && flowers < target) {
                for (int i = lanes.Length - 1; i >= 0; --i) {
                    Lane safe = lanes[i];
                    if (safe.front > 4 && safe.plantCount < 4) return Place(safe, Bloom);
                }
            }
            if (CanPay(Bark) && !top.armor && top.shooters > 0 && top.front < (easy ? 5 : 3.5)) {
                Move wall = Place(top, Bark, Math.Max(0, (int)top.front - 1), -1);
                if (wall != null && wall.col >= 1) return wall;
            }
            if (easy && roll < .25) return null;
            foreach (Lane l in lanes) {
                if (l.shooters >= 4 && l.count == 0) continue;
                int card = Pod;
                if (!easy && l.count > 1 && !l.volley && cd[Repeat] == 0 && l.front > 3.5) card = Repeat;
                else if (!l.frost && l.shooters > 0 && cd[Frost] == 0 && roll < (hard ? .85 : .38)) card = Frost;
                if (defense) {
                    if (!CanPay(card)) card = Pod;
                    if (!CanPay(card) && CanPay(Frost)) card = Frost;
                    if (!CanPay(card) && CanPay(Repeat)) card = Repeat;
                }
                if (!CanPay(card)) return null;
                Move shot = Place(l, card);
                if (shot != null && shot.col < l.front) return shot;
            }
            return null;
        }

        Move Invade(Lane[] lanes, int skill)
        {
            Lane top = lanes[0];
            bool hard = skill == 2;
            int[] choices = Choices[skill];
            int card = choices[(int)(Variation(zombieDeployed, 41) * choices.Length)];
            if (card == Drum && !top.reserve) card = Guard;
            if (hard) {
                if (gates[top.row] && top.front < 2.5 && top.shooters == 0 && zombieEnergy < 380) return null;
                if (top.shooters <= 1 || top.armor) card = Hop;
                if (!gates[top.row] && top.shooters == 0 && top.count > 0) card = Dash;
            }
            if (cd[card] > 0) card = hard && cd[Guard] == 0 ? Guard : Walker;
            Move a = new Move(card, top.row);
            return Invalid(false, a) == "" ? a : null;
        }

        // 规则代理只在明显的换线时机使用工具。人类和模型不受此策略约束。
        Move Reposition(bool plant,Lane[] lanes){
            if(revision<3||defense||tick<160||tick%120!=0)return null;
            var urgent=lanes[0];
            if(plant){
                if(urgent.count>0&&urgent.shooters==0&&urgent.front>=1.5){
                    foreach(var p in plants){
                        if(p.card!=Pod&&p.card!=Frost&&p.card!=Repeat)continue;
                        if(p.row==urgent.row||zombies.Exists(z=>z.row==p.row))continue;
                        var pos=Place(urgent,p.card);
                        if(pos==null||pos.col+.5>=urgent.front)continue;
                        var a=new Move(Glove,urgent.row,pos.col){unit=p.id};
                        if(Invalid(true,a)=="")return a;
                    }
                }
                foreach(var p in plants)if(p.card==Bark&&p.hp<50&&plantEnergy<40)
                    return new Move(Shovel,p.row,p.col){unit=p.id};
            }else{
                foreach(var z in zombies){
                    if(z.hp<=12&&z.x>7&&zombieEnergy<40)return new Move(Shovel,z.row){unit=z.id};
                    if(z.row==urgent.row||z.x>=Cols||z.x<1||z.hp<60||!gates[z.row])continue;
                    if(gates[urgent.row]||urgent.shooters>0)continue;
                    var a=new Move(Glove,urgent.row){unit=z.id};
                    if(Invalid(false,a)=="")return a;
                }
            }
            return null;
        }

        public Move Decide(bool plant, int level, int[] weights)
        {
            if (winner != 0 || (!plant && defense)) return null;
            if (level < 0 || level > 2) throw new ArgumentOutOfRangeException("level");
            if (defense && suns.Count > 0 && plantEnergy < Cap) {
                Sun first = suns[0];
                if (tick - first.born >= (level == 0 ? 18 : level == 1 ? 8 : 3)) return new Move(Collect, first.id);
            }
            int cadence=revision>=3&&!defense&&level==2?12:Cadence[level];
            if (tick % cadence != 0) return null;
            Lane[] lanes = ReadLanes(plant, level, weights);
            Move tool=level>0?Reposition(plant,lanes):null;
            if(tool!=null)return tool;
            Move planned=plant?Defend(lanes,level):Invade(lanes,level);
            if(planned!=null||defense)return planned;
            // Only restricted PK decks need fallback. Full historical hands use exactly the old algorithm.
            if(plant&&SeedCount<Walker){
                foreach(int c in seedOrder)if(CanPay(c)){
                    foreach(var lane in lanes){
                        var alternative=Place(lane,c);
                        if(alternative!=null)return alternative;
                    }
                }
            }else if(!plant&&ZombieSeedCount<Cards.Length-Walker){
                foreach(int c in zombieOrder){
                    var alternative=new Move(c,lanes[0].row);
                    if(Invalid(false,alternative)=="")return alternative;
                }
            }
            return null;
        }
    }
}
