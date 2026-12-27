using System;
namespace Garden
{
    public partial class Game
    {
        void Hit(Unit target, int amount, int plantCard = -1)
        {
            int damage = Math.Min(amount, target.hp);
            target.hp -= damage;
            // 弹丸和爆炸携带来源。啃咬和拦截车不归于任何植物。
            if (plantCard >= 0) plantTotals[plantCard].damage += damage;
            Emit("hit", target, "-" + damage);
            if (target.hp != 0) return;
            if (target.card < Walker) {
                ++zombieKills;
                ++plantLost[target.row];
            } else {
                ++plantKills;
                ++zombieLost[target.row];
            }
            Emit("fall", target);
        }

        void Fire(Unit p)
        {
            shots.Add(new Shot { row = p.row, card = p.card, id = nextId++, x = p.x });
            Emit("fire", p);
        }

        void PlantPhase()
        {
            foreach (Unit p in plants) {
                if(p.relocated==tick)continue;
                if (p.volley > 0 && --p.volley == 0) Fire(p);
                if (p.wait > 0 && --p.wait > 0) continue;
                Card c = Cards[p.card];
                if (p.card == Bark) continue;
                if (p.card == Bloom) {
                    if (defense) DropSun(p.row, p.col, p.x);
                    else {
                        int income = Harvest(revision>=NearestSun?SunStep:15);
                        if (income > 0) Emit("earn", p, "+" + income);
                    }
                    p.wait = c.interval;
                } else if (p.card == Burst) {
                    Emit("burst", p);
                    foreach (Unit z in zombies)
                        if (z.hp > 0 && Math.Abs(z.row - p.row) <= 1 && Math.Abs((int)z.x - p.col) <= 1) Hit(z, c.damage, p.card);
                    p.hp = 0;
                } else {
                    foreach (Unit z in zombies) {
                        if (z.hp == 0 || z.row != p.row || At(z.x) < At(p.x) - 22000) continue;
                        Fire(p);
                        p.wait = c.interval;
                        if (p.card == Repeat) p.volley = 2;
                        break;
                    }
                }
            }
            int keep = 0;
            for (int i = 0; i < shots.Count; ++i) {
                Shot shot = shots[i];
                int start = At(shot.x), end = start + 43000;
                Unit target = null;
                foreach (Unit z in zombies) {
                    if (z.hp == 0 || z.row != shot.row || At(z.x) < start - 22000 || At(z.x) > end + 12000) continue;
                    if (target == null || z.x < target.x) target = z;
                }
                if (target != null) {
                    if (shot.card == Frost) target.slow = 30;
                    Hit(target, Cards[shot.card].damage, shot.card);
                } else if (end < (revision>=3?At(Road):Cols * Grid)) {
                    shot.x = X(end);
                    shots[keep++] = shot;
                }
            }
            if (keep < shots.Count) shots.RemoveRange(keep, shots.Count - keep);
        }

        void ZombiePhase()
        {
            // 依进场顺序读取当前位置。靠后的单位可能已经看到旗手在本帧移动。
            foreach (Unit z in zombies) {
                if (z.hp == 0||z.relocated==tick) continue;
                if (z.wait > 0) --z.wait;
                int position = At(z.x);
                Unit obstacle = null;
                foreach (Unit p in plants) {
                    if (p.hp == 0 || p.card == Burst || p.row != z.row) continue;
                    int distance = position - At(p.x);
                    if (distance >= -22000 && distance <= 60000) {
                        obstacle = p;
                        break;
                    }
                }
                if (obstacle != null) {
                    if (z.card == Hop && !z.jumped) {
                        z.x = X(obstacle.col * Grid + 5000);
                        z.jumped = true;
                        Emit("jump", z);
                    } else if (z.wait == 0) {
                        Emit("bite", z);
                        Hit(obstacle, Cards[z.card].damage);
                        z.wait = Cards[z.card].interval;
                    }
                } else {
                    int step = At(Cards[z.card].speed) / TicksPerSecond;
                    foreach (Unit flag in zombies) {
                        if (flag == z || flag.hp == 0 || flag.card != Drum || flag.row != z.row) continue;
                        if (Math.Abs(At(flag.x) - position) <= 2 * Grid) {
                            step = step * 135 / 100;
                            break;
                        }
                    }
                    if (z.slow > 0) step = step * 60 / 100;
                    z.x = X(Math.Max(0, position - step));
                }
                z.col = (int)z.x;
                if (z.slow > 0) --z.slow;
            }
            for (int row = 0; row < Rows; ++row) {
                bool reached = false;
                foreach (Unit z in zombies)
                    if (z.row == row && z.hp > 0 && z.x <= 0) { reached = true; break; }
                if (!reached) continue;
                events.Add(new Fx { type = gates[row] ? "gate" : "breach", tick = tick, row = row, x = 0,
                    text = gates[row] ? "拦截" : "突破", card = -1 });
                if (gates[row]) {
                    gates[row] = false;
                    foreach (Unit z in zombies)
                        if (z.row == row && z.hp > 0) Hit(z, z.hp);
                } else if (winner == 0) {
                    winner = 2;
                    reason = "第 " + (row + 1) + " 行防线被突破";
                }
            }
        }

        public struct Verdict
        {
            public string plantError,zombieError;
            public Move plant,zombie;
        }

        public void Step(Move plant, Move zombie) { ResolveTick(plant,zombie); }

        // Validate both against the same pre-tick board. A rejected replay never advances the clock.
        public Verdict ResolveTick(Move plant,Move zombie,bool strictReplay=false)
        {
            var accepted=new Verdict {
                plantError=plant==null?"":Invalid(true,plant),
                zombieError=zombie==null?"":Invalid(false,zombie)
            };
            if(accepted.plantError==""&&accepted.zombieError==""&&Conflict(plant,zombie))
                accepted.plantError=accepted.zombieError="同拍争用落点，均未扣费";
            if(strictReplay&&(winner!=0||AwaitingPkRuling||accepted.plantError!=""||accepted.zombieError!=""))
                throw new System.IO.InvalidDataException("行动日志与对局不符");
            if(winner!=0||AwaitingPkRuling)return accepted;
            if(accepted.plantError=="")accepted.plant=plant;
            if(accepted.zombieError=="")accepted.zombie=zombie;
            ++tick;
            int expired = 0;
            while (expired < events.Count && events[expired].tick <= tick - 15) ++expired;
            if (expired > 0) events.RemoveRange(0, expired);
            if (accepted.plant!=null) Deploy(accepted.plant,true);
            if (accepted.zombie!=null) Deploy(accepted.zombie,false);
            for (int i = 0; i < cd.Length; ++i)
                if (cd[i] > 0) --cd[i];
            int limit = seconds * TicksPerSecond;
            if (defense) AdvanceWaves();
            else if (tick % TicksPerSecond == 0) {
                if(revision<NearestSun)Harvest(5);
                else if(tick%SkyInterval==0)Harvest(SunStep);
                int prior = 1 + (tick - 1) * waves / limit;
                int income = Math.Min(Cap - zombieEnergy, GraveRate(seconds,waves,prior,revision));
                zombieEnergy += income;
                zombieEarned += income;
                if(zombieEnergy==Cap){zombieOverflowQ+=zombiePart;zombiePart=0;}
            }
            wave = Math.Min(waves, 1 + tick * waves / limit);
            PlantPhase();
            ZombiePhase();
            plants.RemoveAll(u => u.hp == 0);
            zombies.RemoveAll(u => u.hp == 0);
            ++countedTicks;
            if (winner == 0 && (defense ? incoming == 0 && zombies.Count == 0 : tick >= limit && (pkRules==LegacyDuelRules||zombies.Count==0))) {
                winner = 1;
                reason = defense ? "所有来敌均已消灭" : pkRules==FreeDuelRules ? "时间到，场上僵尸已清空" : "守满 " + seconds + " 秒，防线未被突破";
            }
            if(AwaitingPkRuling)reason="到时仍有僵尸，胜负规则待确认";
            return accepted;
        }
    }
}
