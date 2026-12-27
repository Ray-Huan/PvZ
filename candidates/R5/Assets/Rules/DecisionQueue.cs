using System;

namespace Garden
{
    // One seat in one live match. Only the main thread polls the pipe and dequeues moves.
    public sealed class DecisionQueue
    {
        public sealed class Ticket
        {
            public readonly int observation;
            public readonly double deadline;
            internal int[,] plants;
            internal Ticket(int tick,double limit){observation=tick;deadline=limit;}
        }
        public enum Acceptance { Ignored, Expired, Accepted }
        readonly Move[] plan=new Move[6];
        Ticket current;
        bool closed;
        int count,index,due,nextAttempt;
        public bool Waiting {get{return current!=null;}}
        public bool Owns(Ticket t){return t!=null&&current==t;}
        public Ticket Begin(int tick,double now,int timeoutMs,System.Collections.Generic.IEnumerable<Unit> plants=null)
        {
            if(closed||Waiting)return null;
            current=new Ticket(tick,now+timeoutMs/1000.0);
            if(plants!=null){
                current.plants=new int[Game.Rows,Game.Cols];
                foreach(var p in plants)current.plants[p.row,p.col]=p.id;
            }
            return current;
        }
        public void Cancel()
        {
            closed=true;current=null;count=0;
            Array.Clear(plan,0,plan.Length);
        }
        static bool Same(Move a,Move b)
        {
            if(a==null||b==null||a.card!=b.card||a.row!=b.row||a.col!=b.col)return false;
            if(a.card==Game.Shovel)return a.unit==b.unit;
            return a.card!=Game.Glove||(a.unit==b.unit&&(a.col>=0||a.x==b.x));
        }
        public Acceptance Submit(Ticket ticket,int tick,double received,double start,Move[] proposals)
        {
            if(!Owns(ticket))return Acceptance.Ignored;
            current=null;
            if(tick<ticket.observation||!(received<ticket.deadline)||received<start)return Acceptance.Expired;
            if(proposals==null)return Acceptance.Accepted; // Failed reply, no replacement plan.
            // During catch-up never backdate an answer to a tick before it arrived.
            int wallTick=(int)Math.Floor((received-start)*Game.TicksPerSecond);
            due=Math.Max(nextAttempt,Math.Max(tick,wallTick));
            index=0;count=Math.Min(plan.Length,proposals.Length);
            for(int i=0;i<count;i++){
                var a=proposals[i];
                var m=a==null?null:new Move(a.card,a.row,a.col){unit=a.unit,x=a.x};
                // 兼容仅传行列的旧铲除动作，但不得铲到观测后才进入该格的植物。
                if(m!=null&&m.card==Game.Shovel&&m.unit==0&&ticket.plants!=null){
                    if(m.row<0||m.row>=Game.Rows||m.col<0||m.col>=Game.Cols)m=null;
                    else if((m.unit=ticket.plants[m.row,m.col])==0)m=null;
                }
                for(int j=0;j<i&&m!=null;j++)if(Same(plan[j],m))m=null;
                plan[i]=m;
            }
            return Acceptance.Accepted;
        }
        public Move Take(int tick)
        {
            while(index<count&&tick>due){++index;due+=Game.TicksPerSecond;}
            if(index>=count||tick!=due)return null;
            due+=Game.TicksPerSecond;
            nextAttempt=due;
            return plan[index++];
        }
    }
}
