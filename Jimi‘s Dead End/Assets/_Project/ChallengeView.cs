using UnityEngine;

namespace Jimi
{
    public sealed partial class Training
    {
        void Dog(Vector2 p,float face,bool hot,bool biting)
        {
            void Tile(float x,float y,float width,float height,int color)
                =>Box(p.x+(face>0?x:-x-width),p.y+y,width,height,color);
            int fur=hot?0x852c35:0x43394b;
            const int dark=0x201b2a,white=0xffdfb0;
            float stride=Mathf.Sin((float)Now*.016f)*.15f;
            Tile(-1.16f,-.65f,1.94f,1.2f,dark);
            Tile(-1.06f,-.42f,1.74f,.95f,fur);
            Tile(-1.48f,.04f,.55f,.32f,fur);
            Tile(-1.55f,.29f,.3f,.4f,dark);
            Tile(-1.5f,.63f,.22f,.23f,white);
            for(int i=0;i<2;i++)
            {
                float x=i==0?-.95f+stride:.22f-stride;
                Tile(x,-1.03f,.36f,.72f,dark);Tile(x,-1.1f,.53f,.25f,white);
            }
            Tile(.03f,-.49f,.2f,1.14f,0xeb4c39);
            Tile(.1f,-.06f,.96f,.94f,fur);
            Tile(.12f,.79f,.34f,.33f,dark);Tile(.2f,1.04f,.26f,.19f,dark);
            Tile(.75f,.82f,.27f,.34f,dark);
            Tile(.52f,.39f,.38f,.19f,0xffb328);Tile(.72f,.4f,.1f,.18f,dark);
            Tile(.72f,.01f,.68f,.32f,white);Tile(1.22f,.21f,.24f,.19f,dark);
            Tile(.72f,biting?-.46f:-.23f,.63f,.19f,white);
            for(int i=0;i<3;i++)Tile(.8f+i*.19f,-.13f,.09f,.15f,0xffffff);
        }
        void DrawBattle()
        {
            var fire=Ink(0xff6142);
            foreach(var z in fight.Zones)
            {
                var pos=z.Pos;
                bool active=Now>=z.StartMs;
                var faint=Fade(0xff6142,active?.4f:.14f);
                if(z.Kind==Challenge.Shape.Beam)
                {
                    var tip=pos+z.Direction*z.Length;
                    Line(pos,tip,faint,z.Radius*2);
                    Line(pos,tip,active?Color.white:fire,active?.14f:.04f);
                    for(int i=-1;i<=1;i+=2)
                    {
                        var n=Vector2.Perpendicular(z.Direction)*z.Radius*i;
                        Line(pos+n,tip+n,fire,.05f);
                    }
                }
                else if(z.Kind==Challenge.Shape.Phone)
                {
                    Box(pos.x-.42f,pos.y-.65f,.84f,1.3f,0x1e192b);
                    Box(pos.x-.34f,pos.y-.48f,.68f,1,active?0xff6142:0x6bd5da);
                    Box(pos.x-.09f,pos.y-.6f,.18f,.07f,0xffffff);
                }
                else
                {
                    Arc(pos,z.Radius,0,360,fire,active?.12f:.035f);
                    if(z.Kind==Challenge.Shape.Force)
                    {
                        for(int i=-3;i<=3;i++)
                        {
                            var from=pos+Vector2.Perpendicular(z.Direction)*i*.7f+
                                z.Direction*((float)(Now%500)*.007f);
                            Line(from,from+z.Direction,fire,.05f);
                        }
                    }
                    else if(z.Kind!=Challenge.Shape.Ring)
                        Arc(pos,z.Radius*.5f,0,360,faint,z.Radius);
                }
            }
            foreach(var b in fight.Actors)
            {
                if(b.Dead)
                {
                    float fade=Mathf.Clamp01(1-(float)(Now-b.DeathMs)/760);
                    if(fade>0)
                    {
                        Arc(b.Pos,2.5f-2*fade,0,360,Fade(0xffdaa6,fade),.12f);
                        for(int j=0;j<12;j++)
                        {
                            var d=Katana.Dir(j*30);
                            Line(b.Pos+d*(1-fade),b.Pos+d*(3-2*fade),Fade(0xffdfad,fade),.08f);
                        }
                    }
                    continue;
                }
                var pos=b.Pos;
                if(intro>0)pos+=Vector2.up*(.6f*Mathf.Sin(intro*3));
                if(b.Action==Challenge.Act.Bark || b.Action==Challenge.Act.Roar || b.Action==Challenge.Act.Horn)
                    Arc(pos,b.Body.Radius+.45f*Mathf.Repeat((float)(Now-b.Since)/350,1),0,360,fire,.07f);
                if(b.Action==Challenge.Act.Slam && b.Pulse==0)
                    Arc(new Vector2(pos.x,player.Map.Ground(pos.x)),b.Hit(b.Sequence==4?2:1).Radius*.001f,0,180,fire,.06f);
                if(b.Action is Challenge.Act.Pounce or Challenge.Act.Dive && b.Pulse==0)
                {
                    Line(pos,b.Goal,Fade(0xff6142,.22f),b.Body.Radius*2);
                    Line(pos,b.Goal,fire,.05f);
                }
                if(b.Disabled)
                {
                    float down=b.Action==Challenge.Act.Break?Mathf.Clamp01((float)(Now-b.Since)/Mathf.Max(1,rules.FallDownMs)):
                        b.Action==Challenge.Act.Up?Mathf.Clamp01((float)(b.Until-Now)/Mathf.Max(1,rules.GetUpMs)):0;
                    pos.y-=.3f*down;
                }
                if(b.Stuck)pos.x+=.12f*Mathf.Sin((float)Now*.04f);
                if(b.Dog)Dog(pos,b.Face,b.Hot,b.Action==Challenge.Act.Bite);
                else DrawBird(pos);
                if(b.Hot || b.Disabled || Now-b.Body.LastHitMs<80)
                    Arc(pos,b.Body.Radius,0,360,Now-b.Body.LastHitMs<80?Color.white:b.Disabled?Ink(0xffdf60):fire,.045f);
            }
            if(sword.Body.SafeUntilMs>Now || fight.Drinking)Arc(Origin,.74f,0,360,Ink(0x7fffc3),.07f);
        }
        void BattleHud(float w,float h,GUIStyle style)
        {
            var label=new GUIStyle(style){fontSize=15,alignment=TextAnchor.MiddleCenter};
            label.normal.textColor=Color.white;
            void Text(float x,float y,float width,string s)=>GUI.Label(new Rect(x,y,width,25),s,label);
            if(fight==null)
            {
                if(!menu && !help)Text(w/2-245,h-84,490,"J   DUO     /     K   DOG     /     L   BIRD     /     P   SPLIT");
                return;
            }
            int i=0;
            Vector2 marker=new(-500,-500);
            foreach(var b in fight.Actors)
            {
                if(b.Dead && Now>b.DeathMs+760)continue;
                float x=w/2-180*fight.Actors.Count+360*i++;
                Block(new Rect(x,118,350,43),Ink(0x211c2e));
                Block(new Rect(x+5,146,340*b.HP/b.Max,6),Ink(b.Hot?0xff5338:0xf59549));
                Block(new Rect(x+5,155,340*Mathf.Clamp01(b.Gauge/b.Limit),3),Ink(0xffdd73));
                Text(x,119,350,$"{(b.Dog?"DOG":"BIRD")}   {b.HP}    {(b.Dead?"OUT":b.Name+" / "+b.Action)}");
                var screen=ScreenPoint(b.Pos)*(w/Screen.width);
                if(b.Dead || screen.x>=0 && screen.x<=w && screen.y>=0 && screen.y<=h)continue;
                var mid=new Vector2(w,h)*.5f;var d=(screen-mid).normalized;
                var at=mid+d*Mathf.Min((mid.x-56)/Mathf.Abs(d.x),(mid.y-60)/Mathf.Abs(d.y));
                if(Vector2.Distance(at,marker)<85)at+=Vector2.Perpendicular(d)*85;
                at.x=Mathf.Clamp(at.x,48,w-48);at.y=Mathf.Clamp(at.y,50,h-50);
                marker=at;
                Block(new Rect(at.x-15,at.y-13,30,26),Ink(b.Dog?0x43394b:0xffedd4));
                Block(new Rect(at.x-7,at.y-18,14,6),Ink(b.Dog?0x2a2637:0xef432c));
                Block(new Rect(at.x+4,at.y-6,5,5),Ink(b.Dog?0xffbc20:0x171323));
                Block(new Rect(at.x+10,at.y+1,10,5),Ink(b.Dog?0xffedd4:0xffbc20));
                var mat=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,at);
                for(int j=0;j<10;j++)Block(new Rect(at.x+26+j,at.y-10+j,2,20-2*j),Ink(0xffbc20));
                GUI.matrix=mat;Text(at.x-40,at.y+14,80,Vector2.Distance(Origin,b.Pos).ToString("0.0"));
            }
            Block(new Rect(20,h-73,337,56),Ink(0x211c2e));
            Text(20,h-70,337,$"1  HOLD / DRINK     2  FULL × {fight.Full}     F6  RETRY");
            Text(20,h-46,337,$"REVIVES   {fight.Natural} + {fight.Items}     /     {Now*.001:0.0} s");
            string banner=intro>0?"JIMI     /     "+(challengeMode==3?"DOUBLE TROUBLE":challengeMode==1?"DING DONG":"MAD DOG")+"     ·     SPACE":fight.Status switch
            {
                Challenge.Result.Down=>$"DOWN   {fight.ReviveProgress:P0}    HOLD E   /   3  REVIVE × {fight.Items}",
                Challenge.Result.Lost=>"DEFEAT     /     F6  RETRY",
                Challenge.Result.Complete=>$"VICTORY    {fight.WonMs*.001:0.0} s    {sword.Total} DMG    F6  RETRY",
                _=>null
            };
            if(banner==null)return;
            Block(new Rect(0,h*.42f,w,80),Fade(0x171224,.88f));
            label.fontSize=21;Text(0,h*.42f+27,w,banner);
        }
    }
}
