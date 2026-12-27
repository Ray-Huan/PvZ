using System;
using System.Collections.Generic;

namespace Garden
{
    [Serializable]
    public class Move
    {
        public int card = -3, row = -1, col = -1, unit;
        public float x=-1;
        public Move() {}
        public Move(int card, int row, int col = -1)
        {
            this.card = card;
            this.row = row;
            this.col = col;
        }
    }

    [Serializable]
    public class Card
    {
        public string id, name, desc;
        public int cost, cd, hp, damage, interval;
        public float speed;
        public Card(string id, string name, int cost, int cd, int hp, string desc,
            int damage = 0, int interval = 0, float speed = 0)
        {
            this.id = id;
            this.name = name;
            this.cost = cost;
            this.cd = cd;
            this.hp = hp;
            this.desc = desc;
            this.damage = damage;
            this.interval = interval;
            this.speed = speed;
        }
    }
    [Serializable]
    public class Sun
    {
        public int id, row, col, born, land, expires, value;
        public float x;
    }
    [Serializable]
    public class Unit
    {
        public int id, card, row, col, hp, maxHp, wait, slow, volley, price, relocated=-1;
        public bool jumped;
        public float x;
    }
    [Serializable]
    public class Shot
    {
        public int id, row, card;
        public float x;
    }
    [Serializable]
    public class Fx
    {
        public int tick, card, row, unitId;
        public float x;
        public string type, text;
    }

    // 所有可变的战局数据都在实例的公开字段中，存档与重放不依赖外部随机源。
    [Serializable]
    public partial class Game
    {
        // 4、5 是两种可重放的阳光试算。1–3 的历史价格与节奏保持不变。
        public const int NearestSun=4,LowerSun=5,SunStep=25,SkyInterval=50;
        public static int DuelFirstSun(int duration){return duration==120?60:140;}
        public const int Rows = 5, Cols = 9, TicksPerSecond = 10, Cap = 500;
        public const int Collect = -2, Shovel = -1, Bloom = 0, Pod = 1, Bark = 2, Frost = 3, Burst = 4, Repeat = 5;
        public const int Walker = 6, Dash = 7, Guard = 8, Hop = 9, Brute = 10, Drum = 11;
        public static readonly Card[] Cards = {
            new Card("bloom", "向日葵", 55, 90, 90, "周期产出阳光，防守时需点击收集。", 0, 100),
            new Card("pod", "豌豆射手", 90, 50, 110, "每 1.3 秒发射一颗豌豆，命中伤害 14。", 14, 13),
            new Card("bark", "坚果墙", 50, 100, 480, "以 480 点生命阻挡同一行的僵尸。"),
            new Card("frost", "寒冰射手", 115, 80, 100, "每 1.6 秒射出冰豆，伤害 12，减速 40% 持续 3 秒。", 12, 16),
            new Card("burst", "樱桃炸弹", 110, 200, 1, "可种在敌人脚下。0.5 秒后引爆周围 3×3 格，各伤 240。", 240, 5),
            new Card("repeat", "双发射手", 165, 120, 100, "每 1.3 秒连发两颗豌豆，间隔 0.2 秒，每颗伤害 14。", 14, 13),
            new Card("walker", "普通僵尸", 60, 30, 160, "每秒前进 0.24 格，撕咬伤害 28。", 28, 10, .24f),
            new Card("dash", "橄榄球僵尸", 75, 50, 120, "冲刺速度每秒 0.52 格，撕咬伤害 22。", 22, 10, .52f),
            new Card("guard", "铁桶僵尸", 105, 70, 345, "铁桶计入生命。每秒前进 0.22 格，撕咬伤害 34。", 34, 10, .22f),
            new Card("hop", "撑杆僵尸", 125, 90, 225, "跨过首株阻挡。每秒前进 0.34 格，撕咬伤害 26。", 26, 10, .34f),
            new Card("brute", "铁门僵尸", 200, 160, 700, "大门计入生命。每秒前进 0.17 格，撕咬伤害 58。", 58, 10, .17f),
            new Card("drum", "旗帜僵尸", 110, 100, 210, "每秒前进 0.28 格，撕咬伤害 25。同行 2 格内其他友军移速 +35%，不叠加。", 25, 10, .28f)
        };

        public int seed, seconds, waves, tick, wave = 1, winner, nextId = 1;
        public string reason = "";
        public int plantEnergy = 150, zombieEnergy = 120;
        public int plantKills, zombieKills, plantSpent, zombieSpent, plantEarned, zombieEarned, plantDeployed, zombieDeployed;
        // 只随裁判从第 0 拍累积。续局和回放由 RoundLog 重建，不写入档案或模型观测。
        internal struct PlantTotals {
            public int count, damage;
        }
        [NonSerialized] readonly PlantTotals[] plantTotals = new PlantTotals[Walker];
        [NonSerialized] int countedTicks;
        internal bool HasPlantTotals { get { return countedTicks == tick; } }
        internal PlantTotals TotalsFor(int card) { return plantTotals[card]; }

        public int[] plantLost = new int[Rows], zombieLost = new int[Rows], zombieSent = new int[Rows];
        public int[] cd = new int[Cards.Length];
        public bool[] gates = { true, true, true, true, true };
        public List<Unit> plants = new List<Unit>();
        public List<Unit> zombies = new List<Unit>();
        public List<Shot> shots = new List<Shot>();
        public List<Fx> events = new List<Fx>();
        public bool defense;
        public int revision=1;
        // Independent of the sun price revision: absence in a historical record means the 05 rules.
        public const int LegacyDuelRules=0, FreeDuelRules=1, DuelPolicy=1;
        public int pkRules;
        // This is an unresolved outcome, not overtime, a draw or a win.
        public bool AwaitingPkRuling {get{return pkRules==FreeDuelRules && winner==0 && tick>=seconds*TicksPerSecond && zombies.Count>0;}}
        public int level, incoming, spawnIndex, nextSpawn, nextSky;
        public List<Sun> suns = new List<Sun>();

        public Game() : this(1, 180, 3) {}
        public Game(int seed, int seconds, int waves) : this(seed, seconds, waves, false, 1) {}
        public Game(int seed, int seconds, int waves, bool defense, int level) : this(seed,seconds,waves,defense,level,1) {}
        public Game(int seed,int seconds,int waves,bool defense,int level,int version)
            : this(seed,seconds,waves,defense,level,version,LegacyDuelRules) {}
        public Game(int seed,int seconds,int waves,bool defense,int level,int version,int duelRules)
        {
            if(duelRules<LegacyDuelRules||duelRules>FreeDuelRules||defense&&duelRules!=LegacyDuelRules)
                throw new ArgumentOutOfRangeException("duelRules");
            pkRules=duelRules;
            if(version<1||version>LowerSun)throw new ArgumentOutOfRangeException("version");
            revision=version;
            if (seconds < 120 || seconds > (defense ? 240 : 300) || seconds % 60 != 0) throw new ArgumentOutOfRangeException("seconds");
            if (waves < 2 || waves > 6) throw new ArgumentOutOfRangeException("waves");
            if (level < 0 || level > 2) throw new ArgumentOutOfRangeException("level");
            this.seed = seed;
            this.seconds = seconds;
            this.waves = waves;
            this.defense = defense;
            this.level = level;
            if (defense) {
                zombieEnergy = 0;
                BeginWaves();
                return;
            }
            if(revision>=3)zombieEnergy=210;
            // 06 PK starts empty. Both seats deploy their own cards; old logs retain all ten starters.
            if(pkRules==FreeDuelRules)return;
            Add(Bloom, 0, .5f); if(revision<3)Add(Pod, 0, 2.5f);
            Add(Frost, 1, 1.5f); if(revision<3)Add(Bark, 1, 3.5f);
            Add(Pod, 2, 1.5f);
            Add(Bloom, 3, .5f); Add(Pod, 3, 2.5f);
            if(revision<3)Add(Repeat, 4, 1.5f);
            int[] cards = {Walker, Dash, Guard, Walker, Dash};
            double[] starts = {6.3, 7.4, 8, 5.8, 7.1};
            for (int r = 0; r < Rows; ++r)
                Add(cards[r], r, revision>=3?Road:X(At(starts[r] + (Variation(0, r + 1) - .5) * .4)));
        }

        // 1/100000 格为最小步长。存档用 float，运算与边界比较都还原为整数。
        const int Grid = 100000;
        static int At(double x) { return (int)Math.Floor(x * Grid + .5); }
        static float X(int distance) { return (float)distance / Grid; }

        double Variation(int frame, int channel)
        {
            unchecked {
                uint n = (uint)seed ^ (0x9e3779b9U * (uint)(frame + 1)) ^ (0x51ed270bU * (uint)channel);
                n = (n ^ (n >> 16)) * 0x7feb352dU;
                n = (n ^ (n >> 15)) * 0x846ca68bU;
                return (n ^ (n >> 16)) / 4294967296.0;
            }
        }

        Unit Add(int card, int row, float x)
        {
            Card c = Cards[card];
            Unit u = new Unit { id = nextId++, card = card, row = row, col = (int)x, x = x,
                hp = c.hp, maxHp = c.hp, price=Cost(card),
                wait = card==Bloom&&!defense&&revision>=NearestSun ? DuelFirstSun(seconds) :
                    card == Bloom || card == Burst ? c.interval : 0 };
            (card < Walker ? plants : zombies).Add(u);
            // 双边开局的预置植物也会造成伤害。铲除和阵亡不抹去出场，移位不重复计数。
            if (card < Walker) ++plantTotals[card].count;
            return u;
        }

        public string Invalid(bool plant, Move a)
        {
            if (winner != 0) return "对局已结束";
            if (AwaitingPkRuling) return "到时仍有僵尸，等待规则确认";
            if (defense && !plant) return "防守模式由关卡派兵";
            if(revision>=3&&a!=null&&(a.card==Shovel||a.card==Glove))return ToolReason(plant,a);
            if(revision>=3&&!plant&&a!=null&&a.col!=-1)return "新僵尸只能从马路入场";
            if (a == null || a.card < Collect || a.card >= Cards.Length) return "卡牌无效";
            if (plant != (a.card < Walker)) return "不能使用对手的卡牌";
            if(plant&&a.card>=0&&!Packed(a.card))return "未携带这张种子";
            if(!plant&&a.card>=Walker&&!ZombiePacked(a.card))return "未携带这张僵尸卡";
            if (a.card == Collect) {
                if (!defense || a.col != -1) return "收集指令无效";
                if (plantEnergy == Cap) return "阳光已满";
                foreach (Sun sun in suns) if (sun.id == a.row && sun.expires > tick) return "";
                return "阳光已消失";
            }
            if (a.row < 0 || a.row >= Rows) return "请选择有效的行";
            if (plant) {
                if (a.col < 0 || a.col >= Cols) return "请选择有效的列";
                foreach (Unit p in plants)
                    if (p.row == a.row && p.col == a.col) return a.card == Shovel ? "" : "这里已有植物";
                if (a.card == Shovel) return "此格没有植物";
                if (a.card != Burst) {
                    foreach (Unit z in zombies)
                        if (z.row == a.row && (int)z.x == a.col) return "此格有僵尸";
                }
            }
            if (cd[a.card] > 0) return "卡牌冷却中";
            if ((plant ? plantEnergy : zombieEnergy) < Cost(a.card)) return plant ? "阳光不足" : "墓能不足";
            return "";
        }

        void Emit(string type, Unit u, string text = "")
        {
            events.Add(new Fx { type = type, card = u.card, row = u.row, x = u.x, tick = tick, unitId = u.id, text = text });
        }

        void Deploy(Move a,bool plant)
        {
            if(revision>=3&&(a.card==Shovel||a.card==Glove)){Tool(plant,a);return;}
            if (a.card == Collect) { Pick(a.row); return; }
            if (a.card == Shovel) {
                int i = plants.FindIndex(p => p.row == a.row && p.col == a.col);
                Emit("dig", plants[i]);
                plants.RemoveAt(i);
                return;
            }
            int cost = Cost(a.card);
            cd[a.card] = Cooldown(a.card);
            if (a.card < Walker) {
                plantEnergy -= cost;
                plantSpent += cost;
                ++plantDeployed;
                Emit("spawn", Add(a.card, a.row, a.col + .5f));
            } else {
                zombieEnergy -= cost;
                zombieSpent += cost;
                ++zombieDeployed;
                ++zombieSent[a.row];
                Emit("spawn", Add(a.card, a.row, EntryX));
            }
        }

        int Harvest(int amount)
        {
            if(revision>=NearestSun&&amount%SunStep!=0)throw new InvalidOperationException("阳光必须整份入账");
            int income = Math.Min(Cap - plantEnergy, amount);
            plantEnergy += income;
            plantEarned += income;
            if(plantEnergy==Cap){plantOverflowQ+=plantPart;plantPart=0;}
            return income;
        }

        // 旧记录保留初版曲线。新版只按赛制定价，局内不看阵容、输赢或身份。
        public static int GraveRate(int seconds,int waves,int stage,int version=3){
            int bonus=0;
            if(version>=3)bonus=seconds==120?4:2;
            else if(version>=2){
                if(seconds==120)bonus=1;
                else if(seconds==180)bonus=waves==2?1:0;
                else if(seconds==240)bonus=waves<4?2:waves==4?1:0;
                else if(seconds==300)bonus=waves<5?2:1;
            }
            return Fog(stage,waves)+bonus;
        }
        public static int Fog(int wave, int waves)
        {
            double r = (double)(wave - 1) / (waves - 1);
            return (int)Math.Floor(.5 + (r <= .5 ? 10 + 10 * r : 15 + 14 * (r - .5)));
        }
    }
}
