using System;
using System.Linq;
namespace Garden {
    // Deterministic offline strategy, not a remote model. These scores only choose a starter loadout;
    // they never modify the existing card stats, resource prices, cooldowns, or duel rules.
    public static class DuelDeckPicker {
        static double Rank(Game board,bool plant,int skill,int card){
            var c=Game.Cards[card];
            double cost=Math.Max(1,board.Cost(card));
            double efficiency=100.0/cost;
            if(plant){
                int threats=board.zombies.Count;
                if(card==Game.Bloom) return 190+efficiency; // long-game sun economy
                if(card==Game.Bark) return 45+Math.Min(45,c.hp/cost*5)+(skill==0?14:0); // accessible blocker
                if(card==Game.Burst) return 42+c.damage/cost*11+Math.Min(18,threats*2)+(skill==2?18:0);
                double fire=c.damage*10.0/Math.Max(1,c.interval);
                if(card==Game.Repeat)fire*=2;
                return 96+fire*efficiency+(card==Game.Frost?12+skill*9:0)+(skill==0?efficiency*5:0);
            }
            double armor=c.hp*efficiency/9;
            double mobility=c.speed*75;
            double bite=c.damage*efficiency/4;
            double special=card==Game.Hop?12+board.plants.Count*2:card==Game.Drum?12+skill*8:0;
            return armor+mobility+bite+special+(skill==0?efficiency*32:skill==1?efficiency*14:0);
        }
        public static int[] PickFree(Game board,bool plant,int slots){
            if(board==null||board.pkRules!=Game.FreeDuelRules)throw new ArgumentException("需要自由出牌对局");
            int count=plant?Game.Walker:Game.Cards.Length-Game.Walker;
            int limit=Game.SeedLimit(slots,count);
            var pool=Enumerable.Range(plant?0:Game.Walker,count);
            // A one-slot suggestion needs repeatable damage. Manual decks still allow any card.
            if(plant&&limit==1)pool=pool.Where(c=>Game.Cards[c].damage>0&&c!=Game.Burst);
            return Pick(board,plant,Game.DuelPolicy,pool.ToArray()).Take(limit).ToArray();
        }
        public static int[] Pick(Game board,bool plant,int skill,int[] candidates){
            if(board==null||board.defense||board.tick!=0||skill<0||skill>2||
                !Game.ValidDuelHand(plant,candidates))throw new ArgumentException("自动选卡候选无效");
            // Compact easy/normal/hard starter strategies select up to 3/4/5 distinct cards.
            // This is an agent preference, not a gameplay restriction: human/manual can select all six.
            var ranked=candidates.OrderByDescending(c=>Rank(board,plant,skill,c)).ThenBy(c=>c).ToArray();
            return ranked.Take(Math.Min(ranked.Length,3+skill)).ToArray();
        }
    }
}

