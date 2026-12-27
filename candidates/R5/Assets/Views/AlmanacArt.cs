using System;
using System.Collections.Generic;
using UnityEngine;

namespace Garden {
    public sealed partial class Courtyard {
        const int GuideBlue=0x102372,GuideRed=0x9b1f14,GuideYellow=0xffc415,GuideGreen=0x61e214,
                  AtlasTrayBrown=0x723417,StoneTray=0x51506b,RailBrown=0x582209,RailStone=0x3e3950,
                  SliderBrown=0x98512b,ThumbWood=0xcb8850,ThumbStone=0x9b96bc,SearchBrown=0x5b3c10,
                  ShelfGold=0xeaa51b,CardGreen=0x587241,PacketPaper=0xeaf2d2,TitleGrey=0xd4d2ce,
                  CoverWood=0x692f10,CoverStone=0x202434;
        const int GuideTitle=43,GuideSubhead=27,GuideButton=23,GuideCategory=19,GuideBody=20,GuidePrice=31;
        const float CardW=158,CardH=218;
        readonly Dictionary<int,GUIStyle> atlasFonts=new Dictionary<int,GUIStyle>();
        Font atlasFont;
        GUIStyle guideBody,guideLead;
        GUIStyle AtlasStyle(int size){
            if(atlasFonts.TryGetValue(size,out var style))return style;
            if(atlasFont==null)atlasFont=Font.CreateDynamicFontFromOSFont(new[]{"KaiTi","STKaiti","Microsoft YaHei UI","SimHei"},24);
            style=new GUIStyle(Style(size,true,1)){font=atlasFont};
            atlasFonts.Add(size,style);
            return style;
        }
        GUIStyle DescriptionStyle(bool lead=false){
            if(guideBody==null)guideBody=new GUIStyle(AtlasStyle(GuideBody)){
                fontStyle=FontStyle.Normal,alignment=TextAnchor.UpperLeft,wordWrap=true
            };
            if(!lead)return guideBody;
            if(guideLead==null)guideLead=new GUIStyle(guideBody){fontSize=GuideCategory};
            return guideLead;
        }
        void Pen(Rect rect,string text,int size,int ink,bool edge=false){
            if(!repaint)return;
            var style=AtlasStyle(size);
            if(edge){
                style.normal.textColor=C(Deep);
                var shadow=rect;shadow.position+=new Vector2(1.5f,2);
                GUI.Label(shadow,text,style);
            }
            style.normal.textColor=C(ink);
            GUI.Label(rect,text,style);
        }
        // Only sample the project's existing wood, paper and stone pieces. No screenshot textures.
        static void Section(Texture tex,Rect r,float x,float y,float w,float h){
            GUI.DrawTextureWithTexCoords(r,tex,new Rect(x/tex.width,1-(y+h)/tex.height,w/tex.width,h/tex.height));
        }
        void AtlasPaper(){
            bool index=guideSide==AtlasIndex,plant=guideSide==AtlasPlants;
            var skin=art.pieces[plant?"Almanac_PlantBack":"Almanac_ZombieBack"];
            if(!index){
                // Only extend the paper into the extra height of 16:10 windows.
                float pad=AtlasPadding;
                Section(skin,new Rect(0,-pad,AtlasWidth,96+pad),0,0,800,83);
                Section(skin,new Rect(0,96,AtlasWidth,AtlasHeight-96+pad),0,83,800,517);
                // Mirror clean paper under the plant footer without cutting the outer frame.
                if(plant){
                    float height=AtlasHeight-96+pad;
                    float start=83+517*16/height;
                    Section(skin,new Rect(26,112,592,height-16),783,start,-383,600-start);
                }
                Pen(new Rect(40,12-pad*.5f,AtlasWidth-80,68),plant?"图鉴——植物":"图鉴——僵尸",
                    plant?GuideTitle:34,plant?GuideYellow:GuideGreen,true);
                return;
            }
            // Mirror the plain half below the heading to keep the cover neutral.
            Section(skin,new Rect(0,0,20,106),0,0,15,83);
            Section(skin,new Rect(19,0,137,107),15,0,20,83);
            Section(skin,new Rect(1080,0,137,107),765,0,20,83);
            Section(skin,new Rect(154,0,928,107),35,0,730,83);
            Section(skin,new Rect(1216,0,20,106),785,0,15,83);
            Section(skin,new Rect(0,106,1236,151),0,83,800,127);
            Section(skin,new Rect(0,256,619,461),800,210,-400,390);
            Section(skin,new Rect(618,256,618,461),400,210,400,390);
            B(160,31,914,53,TitleGrey,6,.27f);
            Pen(new Rect(158,17,920,76),"图鉴——索引",GuideTitle,TitleGrey,true);
        }
        void AtlasButton(string id,Rect r,string label,Action action,bool close=false,bool chosen=false,bool unavailable=false){
            bool hot=r.Contains(atlasPointer);
            var tex=art.pieces["Almanac_CloseButton"];
            float row=hot?tex.height/2f:0;
            if(close)Section(tex,r,0,row,tex.width,tex.height/2f);
            else{
                Section(tex,new Rect(r.x,r.y,r.width/2,r.height),0,row,44,tex.height/2f);
                Section(tex,new Rect(r.center.x,r.y,r.width/2,r.height),44,row,-44,tex.height/2f);
            }
            if(chosen){
                B(r.x+3,r.y+2,r.width-6,r.height-4,Soil,7);
                B(r.x+5,r.y+4,r.width-10,r.height-8,Gold,6);
            }
            var caption=r;
            if(close)caption.width-=42;
            Pen(caption,label,GuideButton,unavailable?Quiet:chosen?Soil:GuideBlue);
            AtlasHit(id,r,action);
        }
        void ShelfLabel(Rect rect,string label,bool hot,bool selectedShelf=false){
            B(rect.x,rect.y+1,rect.width,rect.height,Deep,3,.64f);
            B(rect.x+1,rect.y+1,rect.width-2,rect.height-2,selectedShelf?Gold:hot?SliderBrown:RailBrown,2);
            B(rect.x+2,rect.y+2,rect.width-4,1,Honey,0,.37f);
            Pen(rect,label,GuideCategory,selectedShelf?Soil:hot?Gold:ShelfGold,!selectedShelf);
        }
        void AtlasCover(){
            CoverDoor(true,new Rect(29,204,580,302),new Rect(202,424,206,39));
            CoverDoor(false,new Rect(626,200,578,310),new Rect(826,423,213,41));
            // This build implements only the two real compendia, plus transition/close.
            // Redistribution notice remains in the existing Help page and the project documentation.
            AtlasButton("transitions",new Rect(872,666,163,35),skipAtlasFade?"启用转场动画":"禁用转场动画",
                ()=>{skipAtlasFade=!skipAtlasFade;});
        }
        void CoverDoor(bool plant,Rect r,Rect label){
            var tex=art.pieces[plant?"Almanac_PlantCard":"Almanac_ZombieCard"];
            bool hot=r.Contains(atlasPointer);
            B(r.x+4,r.y+5,r.width-3,r.height-3,Deep,24,.42f);
            // Stretch the rails, never the smaller portrait cut-out in the middle of the texture.
            float edge=plant?103:139;
            float corner=plant?79:82;
            float depth=plant?18:44;
            float breadth=plant?52:55;
            float rim=r.height*.5f*depth/edge;
            B(r.x+9,r.y+9,r.width-18,r.height-18,plant?CoverWood:CoverStone,19);
            for(int i=0;i<2;i++){
                float y0=i==0?r.y:r.center.y;
                float start=i==0?0:edge,span=i==0?edge:-edge;
                Section(tex,new Rect(r.x,y0,corner,r.height/2),0,start,breadth,span);
                Section(tex,new Rect(r.xMax-corner,y0,corner,r.height/2),tex.width-breadth,start,breadth,span);
                Section(tex,new Rect(r.x+corner,i==0?r.y:r.yMax-rim,r.width-2*corner,rim),
                    breadth,i==0?0:depth,tex.width-breadth*2,i==0?depth:-depth);
                if(plant){
                    float lip=r.height*.5f-rim;
                    Section(tex,new Rect(r.x+corner,i==0?r.y+rim:r.center.y,r.width-2*corner,lip),
                        47,i==0?depth:edge,6,i==0?edge-depth:depth-edge);
                }
            }
            float x=plant?309:928,y=plant?344:338;
            if(plant)ShelfLabel(label,"",hot);
            else Section(art.pieces["Almanac_ZombieBack"],label,36,22,726,48);
            Image(art.shadow,x-32,plant?367:380,64,17);
            float zoom=hot?1.08f:1;
            Thumb(Game.Cards[plant?Game.Bloom:Game.Walker].id,x,y,(plant?68:89)*zoom,(plant?70:118)*zoom,(float)Now);
            Pen(label,plant?"查看植物":"查看僵尸",GuideButton,hot?Cream:plant?GuideYellow:GuideGreen,true);
            AtlasHit(plant?"plants":"zombies",r,()=>TurnAtlas(plant?AtlasPlants:AtlasZombies));
        }
        static readonly Rect plantGrid=new Rect(185,112,608,537),zombieGrid=new Rect(33,112,747,537);
        static readonly Rect plantPanel=new Rect(850,129,327,491),zombiePanel=new Rect(836,125,330,504);
        // Reference at approximately 830×478 game pixels: 9 columns of 40×57 plant cards,
        // 7 columns of 64×90 zombie cards. Draw only the present real records, never placeholders.
        // Optional enlarged view still uses a dense shelf, not the former 3×2 demonstration layout.
        static Rect AtlasCardRect(bool plant,bool compact,int index){
            int columns=plant?(compact?9:7):(compact?7:5);
            float x=plant?196:46,y=plant?121:126;
            float pitchX=plant?(compact?64.5f:83f):(compact?102.5f:137f);
            float pitchY=plant?(compact?88f:114f):(compact?141f:190f);
            float width=plant?(compact?59f:76f):(compact?95f:128f);
            float height=plant?(compact?85f:107f):(compact?135f:180f);
            return new Rect(x+index%columns*pitchX,y+index/columns*pitchY,width,height);
        }
        void AtlasGrid(){
            bool plant=guideSide==AtlasPlants;
            var tray=plant?plantGrid:zombieGrid;
            var panelRect=plant?plantPanel:zombiePanel;
            var e=Event.current;
            if(e.type==EventType.ScrollWheel&&e.control&&tray.Contains(e.mousePosition)&&e.delta.y!=0){
                compactAtlas=e.delta.y>0;
                gridScroll=0;
                e.Use();
            }
            B(tray.x,tray.y,tray.width,tray.height,plant?AtlasTrayBrown:StoneTray,4);
            var viewport=new Rect(tray.x,tray.y+4,tray.width-22,tray.height-8);
            float bottom=guideMatches.Count==0?0:AtlasCardRect(plant,compactAtlas,guideMatches.Count-1).yMax;
            AtlasScroll(viewport,new Rect(tray.xMax-19,viewport.y,16,viewport.height),
                bottom+4-viewport.y,ref gridScroll,plant);
            if(!repaint)return;
            string hint="点选卡片查看介绍";
            if(guideMatches.Count==0){
                Pen(new Rect(tray.x,tray.center.y-72,tray.width,45),"没有找到匹配的卡片",GuideSubhead,Paper);
                var reset=new Rect(tray.center.x-96,tray.center.y+6,192,43);
                AtlasButton("resetShelf",reset,plant?"查看已解锁":"查看全部僵尸",()=>ChooseShelf(0));
                Pen(new Rect(panelRect.x,panelRect.center.y-22,panelRect.width,44),"暂无可预览的条目",GuideButton,Quiet);
                hint="清空搜索或更换分类后重试。";
            }else{
                var matrix=GUI.matrix;
                bool clip=bottom+4>viewport.yMax;
                if(clip)GUI.BeginGroup(viewport);
                try{
                    for(int i=0;i<guideMatches.Count;i++){
                        int id=guideMatches[i];
                        var r=AtlasCardRect(plant,compactAtlas,i);
                        r.y-=gridScroll;
                        if(!viewport.Overlaps(r))continue;
                        var hit=r;
                        hit.yMin=Mathf.Max(hit.yMin,viewport.yMin);
                        hit.yMax=Mathf.Min(hit.yMax,viewport.yMax);
                        bool hot=hit.Contains(atlasPointer);
                        var origin=clip?r.position-viewport.position:r.position;
                        GUI.matrix=matrix*Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(r.width/CardW,r.height/CardH,1));
                        SeedPrint(id,hot);
                        GUI.matrix=matrix;
                        if(hot)hint=Game.Cards[id].name+"  ·  Ctrl + 滚轮缩放";
                        AtlasHit("unit"+id,hit,()=>InspectCard(id));
                    }
                }finally{GUI.matrix=matrix;if(clip)GUI.EndGroup();}
            }
            if(plant)Pen(new Rect(14,665,585,39),"仅收录基础植物  ·  "+hint,GuideCategory,Deep);
        }
        void SeedPrint(int id,bool hot){
            Rect r=new Rect(0,0,CardW,CardH);
            bool selectedCard=guideCard==id,plant=id<Game.Walker;
            int fill=selectedCard?Gold:hot?Cream:CardGreen;
            B(r.x-3,r.y-3,r.width+6,r.height+6,fill,7);
            float inset=selectedCard?6:0;
            var face=new Rect(inset,inset,r.width-inset*2,r.height-inset*2);
            B(face.x-2,face.y-2,face.width+4,face.height+4,Forest,5);
            var lastColor=GUI.color;
            GUI.color=C(PacketPaper);
            GUI.DrawTexture(face,art.pieces["packet"]);
            GUI.color=lastColor;
            var unit=Game.Cards[id];
            if(hot){
                float left=selectedCard?44:2;
                B(left,2,CardW-left-4,25,PacketPaper,3);
                Pen(new Rect(left,2,CardW-left-4,25),unit.name,GuideCategory,Forest);
            }
            Image(art.shadow,r.center.x-44,r.y+141,88,17,.68f);
            Thumb(unit.id,r.center.x,r.y+94,133,126,hot||selectedCard?(float)Now:-1);
            B(r.x+4,r.y+171,r.width-8,42,selectedCard?Forest:CardGreen,4);
            if(!selectedCard)B(r.x+5,r.y+172,r.width-10,40,PacketPaper,4);
            int priceInk=selectedCard?Cream:Deep;
            if(plant){
                Pen(new Rect(r.x+6,r.y+171,101,41),AtlasPricing.Cost(id).ToString(),GuidePrice,priceInk);
                Thumb("sun",r.xMax-29,r.y+192,37,37,1.2f);
            }else Pen(new Rect(r.x+4,r.y+171,r.width-8,41),AtlasPricing.Cost(id).ToString(),GuidePrice,priceInk);
            if(selectedCard)SelectionMark(2,2);
        }
        void SelectionMark(float x,float y){
            // A vector check stays legible when the system's Chinese font lacks the glyph.
            B(x,y,42,42,Forest,21);
            var saved=GUI.matrix;
            RotateLocal(45,new Vector2(x+21,y+21));
            B(x+11,y+24,17,7,Gold,2);
            B(x+21,y+8,7,23,Gold,2);
            GUI.matrix=saved;
        }
        void Portrait(bool plant){
            var panelRect=plant?plantPanel:zombiePanel;
            var view=plant?new Rect(912,149,203,154):new Rect(899,171,208,197);
            var title=plant?new Rect(864,309,299,46):new Rect(850,386,303,44);
            var unit=Game.Cards[guideCard];
            B(panelRect.x+3,panelRect.y+4,panelRect.width,panelRect.height,Deep,20,.46f);
            GUI.DrawTextureWithTexCoords(view,art.pieces["Almanac_Ground"],new Rect(0,0,1/6f,1));
            Image(art.pieces[plant?"Almanac_PlantCard":"Almanac_ZombieCard"],panelRect.x,panelRect.y,panelRect.width,panelRect.height);
            float x=view.center.x,foot=plant?271:330;
            float h=plant?79:131;
            Image(art.shadow,x-38,foot-10,76,18);
            Thumb(unit.id,x,foot-h/2,plant?109:175,h,(float)Now);
            Pen(title,unit.name,GuideSubhead,plant?GuideYellow:GuideGreen,true);
        }
    }
}
