using System;

namespace Garden
{
    public partial class Game
    {
        static readonly int[] SunCost = { 50, 100, 50, 175, 150, 200 };
        static readonly int[] Recharge = { 75, 75, 200, 75, 350, 75 };
        public int Cost(int card)
        {
            if (card == Collect || card == Shovel || card == Glove) return 0;
            return (defense||revision>=NearestSun) && card < Walker ? SunCost[card] : Cards[card].cost;
        }
        public int Cooldown(int card)
        {
            if (card == Collect || card == Shovel || card == Glove) return 0;
            return defense && card < Walker ? Recharge[card] : Cards[card].cd;
        }

        void DropSun(int row, int col, float x)
        {
            int land = tick + (col < 0 ? 35 : 6);
            suns.Add(new Sun { id = nextId++, row = row, col = col, x = x, born = tick,
                land = land, expires = land + 85, value = SunStep });
        }

        void Pick(int id)
        {
            int i = suns.FindIndex(s => s.id == id);
            Sun sun = suns[i];
            suns.RemoveAt(i);
            int income = Harvest(sun.value);
            events.Add(new Fx { type = "earn", unitId = id, card = Bloom, x = sun.x, row = sun.row,
                tick = tick, text = "+" + income });
        }

        // Slot count is independent of card ids. Old logs and duels retain the original six.
        public const int MaxSeedSlots = 14, DefaultSeedSlots = 6;
        public static int SeedLimit(int requested, int available){
            if(requested<1||available<1)throw new ArgumentOutOfRangeException(requested<1?nameof(requested):nameof(available));
            return Math.Min(MaxSeedSlots,Math.Min(requested,available));
        }
        public int SeedSlots {get; private set;}=DefaultSeedSlots;
        int[] seedOrder={Bloom,Pod,Bark,Frost,Burst,Repeat};
        bool lockedDeck;
        public int SeedCount {get{return seedOrder.Length;}}
        public int SeedAt(int slot){return slot>=0&&slot<SeedCount?seedOrder[slot]:-3;}
        public bool Packed(int card){return card>=0&&card<Walker&&Array.IndexOf(seedOrder,card)>=0;}
        public int[] Hand(){return (int[])seedOrder.Clone();}
        public void Pack(int[] cards){Pack(cards,DefaultSeedSlots);}
        public void Pack(int[] cards,int slots){
            if(!defense||tick!=0||lockedDeck||slots<1||slots>MaxSeedSlots||
                cards==null||cards.Length<1||cards.Length>slots||cards.Length>Walker)
                throw new ArgumentException("选卡记录无效");
            int seen=0;
            foreach(int c in cards){
                if(c<0||c>=Walker||(seen&(1<<c))!=0)throw new ArgumentException("牌组有重复或越界");
                seen|=1<<c;
            }
            seedOrder=(int[])cards.Clone();SeedSlots=SeedLimit(slots,Walker);lockedDeck=true;
        }
        // New PK format freezes distinct non-empty card IDs for future deployments.
        // Preplaced units, tools, costs, cooldowns, timings and legacy full decks stay unchanged.
        static readonly int[] DefaultZombieHand={Walker,Dash,Guard,Hop,Brute,Drum};
        int[] zombieOrder=(int[])DefaultZombieHand.Clone();
        public int ZombieSeedSlots {get; private set;}=DefaultZombieHand.Length;
        public int ZombieSeedCount {get{return zombieOrder.Length;}}
        public int ZombieSeedAt(int slot){return slot>=0&&slot<ZombieSeedCount?zombieOrder[slot]:-3;}
        public bool ZombiePacked(int card){return card>=Walker&&card<Cards.Length&&Array.IndexOf(zombieOrder,card)>=0;}
        public int[] ZombieHand(){return (int[])zombieOrder.Clone();}
        public static bool ValidDuelHand(bool plant,int[] cards){
            int first=plant?0:Walker,last=plant?Walker:Cards.Length;
            if(cards==null||cards.Length<1||cards.Length>last-first)return false;
            int seen=0;
            foreach(int c in cards){
                if(c<first||c>=last||(seen&(1<<(c-first)))!=0)return false;
                seen|=1<<(c-first);
            }
            return true;
        }
        public void PackDuel(int[] plants,int[] zombies){
            PackDuel(plants,zombies,Walker,DefaultZombieHand.Length);
        }
        public void PackDuel(int[] plants,int[] zombies,int plantSlots,int zombieSlots){
            // Validate both hands before freezing either side. A cap is independent of the hand length.
            if(defense||tick!=0||lockedDeck||!ValidDuelHand(true,plants)||!ValidDuelHand(false,zombies)||
                plantSlots>SeedLimit(MaxSeedSlots,Walker)||zombieSlots>SeedLimit(MaxSeedSlots,DefaultZombieHand.Length)||
                plants.Length>plantSlots||zombies.Length>zombieSlots)
                throw new ArgumentException("双侧牌组或卡槽上限无效");
            seedOrder=(int[])plants.Clone();zombieOrder=(int[])zombies.Clone();
            SeedSlots=plantSlots;ZombieSeedSlots=zombieSlots;lockedDeck=true;
        }

        // Use a separate scheduler, including its RNG seed and final simultaneous pair.
        public int[] Forecast(){
            if(!defense)throw new InvalidOperationException("自由出兵无预定波次");
            var copy=new Game(seed,seconds,waves,true,level,revision);
            int[] counts=new int[Cards.Length];
            while(copy.incoming>0){
                copy.tick=copy.nextSpawn;
                copy.SendAttacker();
                ++counts[copy.zombies[copy.zombies.Count-1].card];
            }
            return counts;
        }

        void BeginWaves()
        {
            nextSky = 30;
            nextSpawn = 170 - level * 15;
            incoming = seconds / 60 * (level == 0 ? 7 : level == 1 ? 13 : 15) + 2;
        }

        // 第 1 波到第 n 波线性增量，末波额外保留两名。累计取整消除分段误差。
        int ThroughWave(int number)
        {
            if (number >= waves) return spawnIndex + incoming;
            int baseCount = spawnIndex + incoming - 2;
            return Math.Max(number, (baseCount * number * (number + waves) + waves * waves) / (2 * waves * waves));
        }

        int SpawnWave()
        {
            int n = 1;
            while (n < waves && spawnIndex >= ThroughWave(n)) ++n;
            return n;
        }

        void ScheduleNext()
        {
            if (incoming == 0) { nextSpawn = 0; return; }
            int n = SpawnWave();
            int offset = spawnIndex - ThroughWave(n - 1);
            int count = ThroughWave(n) - ThroughWave(n - 1);
            int span = seconds * TicksPerSecond / waves;
            int start = n == 1 ? 170 - level * 15 : (n - 1) * span + 1;
            // 最后两人同时发动冲锋，前面几人也会在短时间内集结。
            if (n == waves && incoming <= 2) nextSpawn = seconds * TicksPerSecond;
            else if (n == waves && incoming <= 4) nextSpawn = Math.Max(tick + 1, seconds * TicksPerSecond - (incoming - 2) * 16);
            else nextSpawn = start + (n * span - start) * offset / count;
        }

        void SendAttacker()
        {
            int n = SpawnWave();
            int r = (int)(Variation(spawnIndex, 90) * Rows);
            double roll = Variation(spawnIndex, 91);
            int card = Walker;
            if (n > 1 && spawnIndex == ThroughWave(n - 1)) card = Drum;
            else if (spawnIndex >= 2) {
                double strength = (double)spawnIndex / (spawnIndex + incoming);
                double rank = roll + .28 * strength + .07 * level;
                if (rank >= 1.27) card = Brute;
                else if (rank >= 1) card = Guard;
                else if (rank >= .87) card = Hop;
                else if (rank >= .71) card = Dash;
            }
            ++spawnIndex;
            --incoming;
            ++zombieDeployed;
            ++zombieSent[r];
            Emit("spawn", Add(card, r, EntryX));
            ScheduleNext();
        }

        void AdvanceWaves()
        {
            for (int i = suns.Count - 1; i >= 0; --i)
                if (suns[i].expires <= tick) suns.RemoveAt(i);
            if (tick == nextSky) {
                int row = (int)(Rows * Variation(tick, 51));
                float x = X(At(.55 + Variation(tick, 52) * 7.9));
                DropSun(row, -1, x);
                nextSky += 60;
            }
            while (incoming > 0 && nextSpawn <= tick) SendAttacker();
        }
    }
}
