using System.Collections.Generic;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        readonly Dictionary<int,Vector2> pickups=new Dictionary<int,Vector2>();
        readonly Dictionary<int,Vector2> falling=new Dictionary<int,Vector2>();
        readonly List<int> expiredPickups=new List<int>();
        const int IceSpark=0x90e6ff,SeedSpark=0xd9fa70;
        const float ShotStep=.43f; // Combat advances a pea by 43000/100000 of a cell per tick.

        void ResetTrails(Game g){
            falling.Clear();pickups.Clear();
            CaptureTrails(g);
        }
        void CaptureTrails(Game g){
            // Pick removes the Sun before the view is notified. Use its last visible
            // position, or the tick position if several steps ran between renders.
            expiredPickups.Clear();
            foreach(var pair in pickups){
                bool visible=false;
                foreach(var e in g.events)
                    if(e.type=="earn"&&e.unitId==pair.Key&&g.tick-e.tick<7){visible=true;break;}
                if(!visible)expiredPickups.Add(pair.Key);
            }
            foreach(int id in expiredPickups)pickups.Remove(id);
            foreach(var e in g.events)
                if(e.tick==g.tick&&e.type=="earn"&&falling.TryGetValue(e.unitId,out var point))
                    pickups[e.unitId]=point;
            falling.Clear();
            foreach(var sun in g.suns)falling[sun.id]=SunAt(sun,g.tick);
        }
        Vector2 PickupOrigin(Fx e){
            return pickups.TryGetValue(e.unitId,out var point)?point:new Vector2(X(e.x),Feet(e.row)-43);
        }
        void DrawShot(Shot shot,float part){
            bool cold=shot.card==Game.Frost;
            float x=X(shot.x+part*ShotStep),y=Feet(shot.row)-46*PlantZoom;
            field.Tile(art.shadow,Centred(x,Feet(shot.row)+1,23,7),.35f);
            field.Fill(Centred(x-15,y,18,3),C(cold?IceSpark:SeedSpark,.45f));
            field.Tile(cold?art.ice:art.pea,new Rect(x-39,y-17,56,34));
        }
        void Impact(Game game,Fx hit,float x,float feet,float age){
            bool plant=hit.card<Game.Walker;
            var target=game.Own(plant,hit.unitId);
            bool cold=!plant&&target!=null&&target.slow>0;
            bool metal=!plant&&target!=null&&(hit.card==Game.Brute||hit.card==Game.Guard)
                &&target.hp>Game.Cards[Game.Walker].hp;
            int tint=plant?Light:cold?IceSpark:metal?Brass:SeedSpark;
            float phase=age/.28f,fade=1-phase;
            x+=plant?20:-18;
            float y=feet-(plant?45:64);
            if(airborne.TryGetValue(hit.unitId,out var body)){
                x=body.x-15;
                y=body.y;
            }
            // A small, repeatable spray in the contact plane. No game RNG or global shake.
            for(int i=0;i<5;i++){
                float a=1.257f*i+(hit.unitId%5)*.51f;
                float travel=5+(i%2==0?27:17)*(1-fade*fade);
                float px=x+Mathf.Cos(a)*travel,py=y+Mathf.Sin(a)*travel-8*phase+20*phase*phase;
                float w=(metal?13:8)*fade+1;
                field.Fill(Centred(px,py,w,metal?2:4),C(i%2==0?Cream:tint,fade),a*Mathf.Rad2Deg);
            }
        }
    }
}
