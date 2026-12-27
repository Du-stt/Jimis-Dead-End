using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public sealed partial class Training
    {
        ArenaMap draft;
        readonly Stack<string> undoMap=new();
        string mapMessage;
        enum Brush { Platform, Terrain, Player, Solo, PairA, PairB }
        Brush brush;
        int drag=-1, edge;
        Vector2 anchor;
        Vector3 originalDeck;
        string MapPath=>Path.Combine(Application.persistentDataPath,"Maps",wide?"Arena.json":"Training.json");

        ArenaMap ReadMap()
        {
            try
            {
                if(File.Exists(MapPath))
                {
                    var map=JsonUtility.FromJson<ArenaMap>(File.ReadAllText(MapPath));
                    if(map==null || map.Error(player.HalfWidth,player.Ceiling)!=null)
                        throw new InvalidDataException("Invalid map");
                    return map;
                }
            }
            catch(Exception e){Debug.LogWarning(e);Notify("MAP INVALID / USING DEFAULT");}
            return new ArenaMap();
        }

        void OpenMap()
        {
            draft=JsonUtility.FromJson<ArenaMap>(JsonUtility.ToJson(player.Map));
            undoMap.Clear();drag=-1;mapMessage=null;
        }
        void RememberMap()
        {
            undoMap.Push(JsonUtility.ToJson(draft));
            mapMessage=null;
        }
        void UndoMap()
        {
            if(undoMap.Count>0)draft=JsonUtility.FromJson<ArenaMap>(undoMap.Pop());
            drag=-1;mapMessage=null;
        }
        void CloseMap(bool save)
        {
            if(save)
            {
                mapMessage=draft.Error(player.HalfWidth,player.Ceiling);
                if(mapMessage!=null)return;
                try
                {
                    string path=MapPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path+".tmp",JsonUtility.ToJson(draft,true));
                    if(File.Exists(path))File.Replace(path+".tmp",path,null);
                    else File.Move(path+".tmp",path);
                }
                catch(Exception e){mapMessage=e.Message;return;}
            }
            draft=null;undoMap.Clear();
            if(save){paused=false;ResetFight();Notify("MAP SAVED / RESET");}
            else ResetControls();
        }

        void EditMap(Rect area,float unit,Vector2 mouse)
        {
            var ev=Event.current;
            if(ev.type==EventType.MouseUp){drag=-1;return;}
            bool start=ev.type==EventType.MouseDown;
            var hitArea=new Rect(area.x-9,area.y,area.width+18,area.height+9);
            if(start && (!hitArea.Contains(mouse) || ev.button>1))return;
            if(!start && (drag<0 || ev.type!=EventType.MouseDrag))return;
            float half=player.HalfWidth,top=player.Ceiling;
            float Snap(float f)=>Mathf.Round(f*4)*.25f;
            Vector2 raw=new((mouse.x-area.center.x)/unit,(area.yMax-mouse.y)/unit);
            float x=Mathf.Clamp(Snap(raw.x),-half,half);
            float y=Mathf.Clamp(Snap(raw.y),0,top-1.25f);
            bool remove=ev.button==1;
            if(start)
            {
                drag=-1;
                anchor=new Vector2(x,y);
                if(brush==Brush.Platform)
                {
                    for(int i=draft.Decks.Count-1;i>=0;i--)
                    {
                        var d=draft.Decks[i];
                        if(Mathf.Abs(raw.y-d.y)*unit>12 || raw.x<d.x-10/unit || raw.x>d.z+10/unit)continue;
                        RememberMap();
                        if(remove){draft.Decks.RemoveAt(i);return;}
                        drag=i;originalDeck=d;
                        edge=Mathf.Abs(raw.x-d.x)*unit<9?-1:Mathf.Abs(raw.x-d.z)*unit<9?1:0;
                        return;
                    }
                    if(remove)return;
                    RememberMap();
                    drag=draft.Decks.Count;edge=2;
                    draft.Decks.Add(new Vector3(Mathf.Min(x,half-.5f),y,Mathf.Min(x+.5f,half)));
                }
                else if(brush==Brush.Terrain)
                {
                    var points=draft.Terrain;
                    for(int i=0;i<points.Count;i++)
                    {
                        if(Vector2.Distance(points[i],raw)*unit>12)continue;
                        if(remove && points.Count<=2)return;
                        RememberMap();
                        if(remove)points.RemoveAt(i);else drag=i;
                        return;
                    }
                    if(remove || points.Exists(p=>Mathf.Abs(p.x-x)<.24f))return;
                    RememberMap();
                    drag=points.FindIndex(p=>p.x>x);
                    if(drag<0)drag=points.Count;
                    points.Insert(drag,anchor);
                }
                else
                {
                    if(remove)return;
                    RememberMap();drag=0;
                }
            }
            if(brush==Brush.Platform)
            {
                var d=draft.Decks[drag];
                if(edge==2)
                {
                    d.x=Mathf.Min(x,anchor.x,half-.5f);
                    d.z=Mathf.Max(Mathf.Max(x,anchor.x),d.x+.5f);
                }
                else if(edge<0)d.x=Mathf.Min(x,d.z-.5f);
                else if(edge>0)d.z=Mathf.Max(x,d.x+.5f);
                else
                {
                    float dx=Mathf.Clamp(x-anchor.x,-half-originalDeck.x,half-originalDeck.z);
                    d=originalDeck+new Vector3(dx,Mathf.Clamp(originalDeck.y+y-anchor.y,0,top-1)-originalDeck.y,dx);
                }
                draft.Decks[drag]=d;
            }
            else if(brush==Brush.Terrain)
            {
                var points=draft.Terrain;
                x=Mathf.Clamp(x,drag==0?-half:points[drag-1].x+.25f,drag==points.Count-1?half:points[drag+1].x-.25f);
                points[drag]=new Vector2(x,y);
            }
            else
            {
                x=Mathf.Clamp(x,-half+.3f,half-.3f);
                switch(brush)
                {
                    case Brush.Player:draft.Spawn=x;break;
                    case Brush.Solo:draft.Single=x;break;
                    case Brush.PairA:draft.First=x;break;
                    case Brush.PairB:draft.Second=x;break;
                }
            }
            mapMessage=null;

        }

        void DrawMapEditor()
        {
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale,h=Screen.height/scale;
            float half=player.HalfWidth,top=player.Ceiling;
            float unit=Mathf.Min((w-104)/(2*half),(h-186)/top);
            var area=new Rect(w*.5f-half*unit,(h-top*unit)*.5f+7,2*half*unit,top*unit);
            Vector2 Point(float x,float y)=>new(area.center.x+x*unit,area.yMax-y*unit);
            void Bar(float x,float y,float width,float height,int color)=>Block(new Rect(x,y,width,height),Ink(color));
            var font=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold};
            void Text(float x,float y,string text,int size,int color)
            {
                font.fontSize=size;font.normal.textColor=Ink(color);
                GUI.Label(new Rect(x,y,w-x,32),text,font);
            }
            const int skyBlue=0x69e1eb,gold=0xffbf70,white=0xf5eedc;
            Bar(0,0,w,h,0x111322);
            Text(28,16,wide?"ARENA   /   MAP EDITOR":"TRAINING   /   MAP EDITOR",21,white);
            string[] tools={"Platform","Terrain","Player","Solo","Pair A","Pair B"};
            for(int i=0;i<tools.Length;i++)
            {
                GUI.backgroundColor=i==(int)brush?Ink(skyBlue):Color.gray;
                if(GUI.Button(new Rect(340+i*94,15,90,34),tools[i])){brush=(Brush)i;drag=-1;}
            }
            GUI.backgroundColor=Color.white;
            if(GUI.Button(new Rect(w-348,15,82,34),"Undo"))UndoMap();
            if(GUI.Button(new Rect(w-262,15,82,34),"Default")){RememberMap();draft=new ArenaMap();drag=-1;}
            if(GUI.Button(new Rect(w-176,15,148,34),"Save + Play")){CloseMap(true);if(draft==null)return;}
            var mouse=Event.current.mousePosition;
            EditMap(area,unit,mouse);
            Block(area,Ink(0x1c2238));
            for(int i=-(int)half;i<=half;i++)
                Bar(Point(i,0).x,area.y,1,area.height,i==0?0x667899:0x2c3652);
            for(int i=0;i<=top;i++)Bar(area.x,Point(0,i).y,area.width,1,0x2c3652);
            for(float px=0;px<area.width;px+=3)
            {
                float height=draft.Ground(px/unit-half)*unit;
                Bar(area.x+px,area.yMax-height,3,height,0x47364a);
                Bar(area.x+px,area.yMax-height,3,3,gold);
            }
            foreach(var p in draft.Terrain)
            {
                var pos=Point(p.x,p.y);
                Bar(pos.x-6,pos.y-6,12,12,gold);
            }
            foreach(var d in draft.Decks)
            {
                var p=Point(d.x,d.y);float length=(d.z-d.x)*unit;
                Bar(p.x,p.y-2,length,5,skyBlue);
                Bar(p.x-5,p.y-6,10,12,white);
                Bar(p.x+length-5,p.y-6,10,12,white);
            }
            void Marker(float x,string name,int color)
            {
                var p=Point(x,draft.Ground(x));
                Bar(p.x-3,p.y-unit,6,unit,color);
                Text(p.x-6,p.y-unit-25,name,16,color);
            }
            Marker(draft.Spawn,"P",0x96f3ae);
            if(brush==Brush.PairA || brush==Brush.PairB || dual && brush!=Brush.Solo)
            {
                Marker(draft.First,"A",0xff8396);Marker(draft.Second,"B",0xff8396);
            }
            else Marker(draft.Single,"T",0xff8396);
            string hint=brush==Brush.Platform?"Drag to draw  /  Move center or resize ends  /  Right-click to delete":
                brush==Brush.Terrain?"Click to add  /  Drag points  /  Right-click to delete  /  Keep at least two points":
                "Click or drag to place on ground   /   Solo and paired targets are independent";
            Text(28,55,hint,15,skyBlue);
            Text(w-336,55,$"{half*2:0.#} x {top:0.#}    GRID 0.25    ESC Cancel",15,white);
            if(area.Contains(mouse))
            {
                float x=Mathf.Round((mouse.x-area.center.x)*4/unit)/4;
                float y=Mathf.Round((area.yMax-mouse.y)*4/unit)/4;
                var snap=Point(x,y);
                Bar(snap.x-8,snap.y,17,1,white);Bar(snap.x,snap.y-8,1,17,white);
                Text(w-232,h-66,$"X   {x,6:0.00}      Y   {y,6:0.00}",16,skyBlue);
            }
            string error=mapMessage??draft.Error(half,top);
            Text(28,h-66,error??$"{draft.Terrain.Count} terrain points     {draft.Decks.Count} platforms     Ctrl+Z  Undo",17,error==null?white:0xff8396);
            Text(28,h-37,MapPath,13,0x99a8c8);
        }
    }
}
