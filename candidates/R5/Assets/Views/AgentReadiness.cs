using System;
using System.Linq;

namespace Garden {
    // Displays provenance, not a claim that a local alias authenticated against its upstream.
    // No calls, mutable state, storage, or provider credentials are accessed here.
    public static class AgentReadiness {
        public static bool AliasReady(Profile profile,bool pipeReady,string[] aliases){
            return profile!=null&&profile.Api&&pipeReady&&aliases!=null&&aliases.Contains(profile.provider);
        }
        public static string Choice(Profile profile,bool pipeReady,string[] aliases,string skill){
            if(profile==null)return "玩家操作";
            if(!profile.Api)return "离线规则 · "+profile.name+" · "+skill;
            return (AliasReady(profile,pipeReady,aliases)?"API别名就绪":"API未就绪")+" · "+profile.name+" · "+profile.provider;
        }
        public static string StartBlocker(Profile plant,Profile zombie,bool pipeReady,string[] aliases){
            bool p=plant!=null&&plant.Api&&!AliasReady(plant,pipeReady,aliases);
            bool z=zombie!=null&&zombie.Api&&!AliasReady(zombie,pipeReady,aliases);
            if(!p&&!z)return "";
            return (p&&z?"双方":p?"植物方":"僵尸方")+" API未就绪 · 请到智能体名册读取配置";
        }
        public static string SeatRole(Seat seat,bool automatic=false){
            return automatic?"关卡":seat.Online?"API 模型":seat.Bot?"离线规则":"玩家操作";
        }
        public static string ResultState(Seat seat){
            if(!seat.Online)return "";
            string action=seat.played==0?"API无有效行动":"API有有效行动";
            if(seat.bill.unknown)return action+" · 用量待核";
            if(!string.IsNullOrEmpty(seat.bill.problem))return action+" · 调用中断";
            return action;
        }
        public static bool ApiInterrupted(Seat seat){
            return seat.Online&&(seat.bill.unknown||!string.IsNullOrEmpty(seat.bill.problem));
        }
    }
}

