using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        const float OriginAlpha=.36f,GloveSize=80,SpadeSize=89;
        const int GloveTint=0x47d94a;
        float SourceOpacity(Unit u)=>held==u.id&&ToolActive?OriginAlpha:1;

        // 初次拾起的原格不是可用落点。未尝试落下时，保留中性的原位提示。
        bool AtSource(ToolAim aim){
            var u=aim.source;
            var a=aim.action;
            return held!=0&&a!=null&&a.row==u.row&&Now>=toolRefusedUntil
                &&(match.HumanPlant?a.col==u.col:a.x==-1);
        }
        void DrawTrialIcon(int tool,Vector2 center,float scale){
            bool mallet=tool==MalletCursor;
            float w=(mallet?80:91)*scale,h=(mallet?80:64)*scale;
            Image(art.pieces[mallet?"hud_mallet":"hud_barrow"],center.x-w/2,center.y-h/2+(mallet?0:4*scale),w,h);
        }
        void DrawToolIcon(int tool,Vector2 center,float scale){
            if(tool==MalletCursor||tool==BarrowCursor){DrawTrialIcon(tool,center,scale);return;}
            var matrix=GUI.matrix;
            if(tool==Game.Shovel){
                RotateLocal(-47,center);
                Thumb("spade",center.x,center.y,SpadeSize*scale,60*scale);
            }else{
                RotateLocal(-19,center);
                float size=GloveSize*scale;
                var color=GUI.color;
                GUI.color=C(GloveTint);
                GUI.DrawTexture(new Rect(center.x-size*.5f,center.y-size*.5f,size,size),art.pieces["glove"]);
                GUI.color=color;
                B(center.x-size*.11f,center.y+size*.08f,size*.27f,size*.11f,Forest,size*.03f);
                B(center.x-size*.09f,center.y+size*.09f,size*.23f,size*.07f,Gold,size*.02f);
            }
            GUI.matrix=matrix;
        }
        void DrawToolAmounts(Game s,float tick){
            // 新发生的结算靠近脚下单位。较早的数字让开，避免连续移位、铲除显示成 ±25。
            const float width=70,height=26,gap=4;
            for(int i=s.events.Count-1;i>=0;i--){
                var e=s.events[i];
                if(e.text==""||(e.type!="move"&&e.type!="dig"&&e.type!="spawn"))continue;
                float age=(tick-e.tick)*.1f;
                if(age>=.8f)continue;
                var r=new Rect(X(e.x)-width*.5f,Mathf.Max(grass.y,Feet(e.row)-109-age*40),width,height);
                float shift=r.center.x<W*.5f?width+gap:-width-gap;
                for(int n=0;n<8&&labels.Exists(other=>r.Overlaps(other));n++){
                    if(r.y-height-gap>=grass.y)r.y-=height+gap;
                    else r.x+=shift;
                }
                labels.Add(r);
                B(r.x,r.y,width,height,Night,11,.9f);
                T(r.x,r.y-1,width,height,e.text,17,e.type=="dig"?Light:Gold,1,true);
            }
        }
        float ToolLift(ToolAim a)=>held!=0&&!a.Allowed&&a.action!=null?52:0;
        void DrawToolPointer(Game s){
            if(mouse.x<0||mouse.x>=W||mouse.y<0||mouse.y>=H)return;
            if(mouse.y<TrayH||mouse.y>=(s.defense?H-55:H-TrayH)){
                // 经过卡槽只跟随小工具，留出下面的牌价与按钮。
                var badge=new Vector2(mouse.x+(mouse.x<W-56?25:-25),mouse.y+(mouse.y<H/2?19:-19));
                DrawToolIcon(selected,badge,.48f);
                return;
            }
            if(HoldingTrialTool){
                var offset=new Vector2(mouse.x<W-72?36:-36,mouse.y<H-72?24:-24);
                DrawTrialIcon(selected,mouse+offset,.73f);
                return;
            }
            var aim=InspectTool(mouse);
            bool carrying=held!=0&&aim.source!=null;
            // 指针仍指向原点击格。被占用时抬高手中的单位，露出格内现有角色。
            float lift=ToolLift(aim);
            bool dig=selected==Game.Shovel;
            var center=mouse+(carrying?new Vector2(26,-2-lift):dig?new Vector2(31,-22):new Vector2(22,21));
            float scale=carrying?.48f:dig?.82f:.73f;
            DrawToolIcon(selected,center,scale);
            if(!aim.Allowed&&!AtSource(aim)&&(carrying||aim.source!=null||Now<toolRefusedUntil)){
                var pin=mouse+new Vector2(-20,10);
                float r=Now<toolRefusedUntil?15:12;
                B(pin.x-r,pin.y-r,r*2,r*2,Red,r);
                var matrix=GUI.matrix;
                RotateLocal(45,pin);
                B(pin.x-7,pin.y-1.5f,14,3,Cream,1);
                B(pin.x-1.5f,pin.y-7,3,14,Cream,1);
                GUI.matrix=matrix;
            }
        }
    }
}
