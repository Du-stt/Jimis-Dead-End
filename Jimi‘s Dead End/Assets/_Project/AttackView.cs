using UnityEngine;

namespace Jimi
{
    // All pose values are cosmetic. Contact stays in the simulation's coordinate system.
    public readonly struct AttackPose
    {
        public readonly float Angle, Pull, Drive, Trail, Reach;
        public readonly bool Slash;
        public AttackPose(Katana sword, double timeMs, float aim)
        {
            Angle=aim;
            Pull=Drive=Trail=0;
            Reach=1.32f;
            Slash=false;
            if (sword.Free) return;
            if(sword.Id==11){Angle=sword.Face>0?-155:-25;Pull=1;return;}

            var move=sword.Attack;
            Slash=move.PhysicalType=="Slash";
            if(sword.Id==13)
            {
                Slash=true;
                float rise=Progress(timeMs,sword.StartMs,sword.HelmPeakMs);
                float fall=Progress(timeMs,sword.HelmPeakMs,sword.HelmLandMs);
                float cut=Mathf.SmoothStep(0,1,fall*2.25f);
                float rest=Mathf.SmoothStep(0,1,Progress(timeMs,sword.RecoveryMs,sword.OpenMs));
                float swing=Mathf.Lerp(-38,112,Mathf.SmoothStep(0,1,rise*1.32f))*(1-cut);
                Angle=sword.Angle==180?180-swing:swing;
                Pull=Mathf.Sin(rise*Mathf.PI*.5f)*(1-cut);
                Drive=cut*(1-rest);
                Reach=Mathf.Lerp(1.32f,move.Length*.001f,Mathf.Max(Pull,Drive));
                Trail=cut*(1-Mathf.SmoothStep(0,1,Progress(timeMs,sword.HelmLandMs,sword.HelmLandMs+160)));
                return;
            }
            float wind=Progress(timeMs,sword.StartMs,sword.ActiveMs);
            float strike=Progress(timeMs,sword.ActiveMs,sword.RecoveryMs);
            float recovery=Progress(timeMs,sword.RecoveryMs,sword.OpenMs);
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,1,recovery));
            float load=Mathf.SmoothStep(0,1,wind);
            float release=Mathf.SmoothStep(0,1,strike*(Slash?1.55f:3.5f));
            Pull=load*(1-release);
            Drive=release*(1-settle);
            Trail=strike>0 ? 1-Mathf.SmoothStep(0,1,recovery*1.95f) : 0;
            float face=Mathf.Sign(Katana.Dir(sword.Angle).x);
            float end=Slash ? sword.Blade(strike) : sword.Angle;
            Angle=Mathf.Lerp(Mathf.Lerp(sword.Angle,end,load),sword.Angle,settle);
            if (!Slash) Angle-=face*12*Pull;
            Reach=Mathf.Lerp(1.32f,move.Length*.001f,Drive);
        }

        // Distance along the trail runs from the oldest tip (0) to the blade (1).
        // The silver body collapses faster than the white cutting edge on release.
        public static float TrailWidth(float position,float strength)
        {
            float life=Mathf.Clamp01(strength);
            return Mathf.SmoothStep(0,1,position)*life*(.35f+.65f*life);
        }

        static float Progress(double now,double start,double end) =>
            end<=start ? (now>=start?1:0) : Mathf.Clamp01((float)((now-start)/(end-start)));
    }

    // Sample the actual sweep path, including any sliding along terrain.
    public sealed class BladePath
    {
        readonly System.Collections.Generic.List<(float Progress,Vector2 Center)> points=new(32);
        public void Record(Katana sword,Vector2 before,Vector2 after)
        {
            if(sword.To<=sword.From)return;
            if(sword.From==0 || points.Count==0)
            {
                points.Clear();
                points.Add((sword.From,before));
            }
            points.Add((sword.To,after));
        }

        public Vector2 At(float progress,Vector2 fallback)
        {
            if(points.Count==0)return fallback;
            int lo=0,hi=points.Count-1;
            while(hi-lo>1)
            {
                int mid=(lo+hi)/2;
                if(points[mid].Progress<=progress)lo=mid;else hi=mid;
            }
            var a=points[lo];var b=points[hi];
            return Vector2.Lerp(a.Center,b.Center,Mathf.InverseLerp(a.Progress,b.Progress,progress));
        }
    }

    public sealed partial class Training
    {
        readonly BladePath bladePath=new();
        // Keep base attacks neutral so special effects can own their accent colors.
        const int Outline=0x161616, Steel=0x929292, Silver=0xdadada, White=0xffffff;
        Texture2D spike;

        // A narrow, notched lance with a bright core and two trailing edges.
        static Texture2D CreateSpike()
        {
            var texture=Canvas(256,64);
            for(int x=0;x<256;x++)
            for(int y=0;y<64;y++)
            {
                float u=x/255f, v=Mathf.Abs(y-31.5f)/32;
                float edge=1-u-v;
                Color color=Color.clear;
                if(edge>=0 && u>.42f*(1-v))
                    color=edge<.075f || u<.42f*(1-v)+.035f ? Ink(Outline) :
                        edge<.18f ? Ink(Steel) : Ink(Silver);
                if(v<.085f*(1-u)+.018f) color=Color.white;
                texture.SetPixel(x,y,color);
            }
            texture.Apply();
            return texture;
        }

        static Color Fade(int rgb,float opacity)
        {
            var c=Ink(rgb);
            c.a=Mathf.Clamp01(opacity);
            return c;
        }

        void DrawThrust(Vector2 origin,float length,float strength)
        {
            Vector2 d=Katana.Dir(sword.Angle), n=new Vector2(-d.y,d.x);
            var tip=origin+d*length;
            float width=AttackPose.TrailWidth(1,strength);
            Line(origin+d*.12f,tip,Fade(Outline,.42f*strength),.22f*width);
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 offset=n*(side*.105f*length*width);
                Line(origin+offset+d*(.28f*length),origin+offset*.22f+d*(.89f*length),Fade(White,strength),.035f*strength);
            }
            var matrix=GUI.matrix;
            var point=ScreenPoint(tip);
            GUIUtility.RotateAroundPivot(-sword.Angle,point);
            float size=length*Unit;
            GUI.color=Fade(White,strength);
            GUI.DrawTexture(new Rect(point.x-size*.77f,point.y-size*.16f*width,size*.77f,size*.32f*width),art["Thrust"]??spike);
            GUI.matrix=matrix;
            GUI.color=Color.white;
        }

        void DrawSlash(Vector2 origin,float length,float strength)
        {
            float end=sword.Blade(sword.To);
            float first=Mathf.Max(0,sword.To-.82f*Mathf.Sqrt(strength));
            DrawCrescent(origin,length*1.08f,sword.Blade(first),end,strength,first);
        }

        void DrawCrescent(Vector2 origin,float length,float start,float end,float strength,float first=-1)
        {
            float span=Mathf.Abs(end-start);
            if(span<.1f)return;
            int count=Mathf.CeilToInt(span/4f);
            Vector2 a=Katana.Dir(start)*length;
            Vector2 from=first<0?origin:bladePath.At(first,origin);
            for(int i=1;i<=count;i++)
            {
                float u=(i-.5f)/count;
                float t=(float)i/count;
                float progress=Mathf.Lerp(first,sword.To,t);
                Vector2 to=first<0?origin:bladePath.At(progress,origin);
                Vector2 b=Katana.Dir(first<0?Mathf.Lerp(start,end,t):sword.Blade(progress))*length;
                float width=AttackPose.TrailWidth(u,strength);
                float edge=Mathf.Sqrt(width);
                float light=Mathf.Sqrt(strength)*Mathf.SmoothStep(0,1,u*3);
                // Anchor all layers to the outer edge so the tail converges to a point.
                void Band(float radius,float thickness,int color,float alpha)
                {
                    if(thickness*Unit<.35f)return;
                    Line(from+a*radius,to+b*radius,Fade(color,alpha),thickness);
                }
                Band(1-.225f*width,length*.44f*width,Outline,.72f*light);
                Band(1-.102f*width,length*.195f*width,Silver,.94f*light);
                Band(1-.03f*edge,length*.06f*edge,White,light);
                Band(1-.33f*width,.035f*edge,White,light*width);
                a=b;from=to;
            }
        }

        void DrawHelmTrail(Vector2 origin,Vector2 tip,float face,AttackPose pose)
        {
            float life=pose.Trail;
            if(life<=0)return;
            float raised=face>0?112:68;
            float sweep=Mathf.Lerp(raised,pose.Angle,1-life);
            DrawCrescent(origin,pose.Reach*1.08f,sweep,pose.Angle,life);
            float drop=Mathf.Min(2.4f,Mathf.Max(0,sword.HelmPeakY-view.y))*Mathf.Sqrt(life);
            float width=pose.Reach*AttackPose.TrailWidth(1,life);
            // A tapering curtain behind the horizontal blade, anchored at its tip.
            for(int i=0;i<12;i++)
            {
                float u=i/12f;
                var from=tip+Vector2.up*(drop*u);
                var to=tip+Vector2.up*(drop*(i+1)/12f);
                float fade=(1-u)*life;
                var inward=Vector2.left*(face*width*(1-u));
                Line(from+inward*.43f,to+inward*.43f,Fade(Outline,.42f*fade),width*.86f*(1-u));
                Line(from+inward*.16f,to+inward*.16f,Fade(Silver,.7f*fade),width*.32f*(1-u));
                Line(from,to,Fade(White,fade),.085f*fade);
            }
            for(int i=1;i<=3;i++)
            {
                var at=tip-Vector2.right*(face*width*i*.22f);
                Line(at,at+Vector2.up*(drop*(1-i*.21f)),Fade(White,.75f*life),.032f*life);
            }
            Line(origin,tip,Fade(White,life),.13f*life);
        }

        void DrawPose(Vector2 origin,float face,AttackPose pose)
        {
            Vector2 forward=Katana.Dir(sword.Free?aim:sword.Angle);
            float sway=Mathf.Sin(ticks*.32f)*.07f;
            float lean=pose.Drive*(pose.Slash?.16f:.27f)-pose.Pull*.14f;
            float height=1+Mathf.Abs(player.Velocity.x)*sway*.09f-.13f*pose.Pull-.09f*pose.Drive;
            Vector2 shoulder=view+new Vector2(lean*face,height*.51f);
            Vector2 scarf=shoulder+new Vector2(-face*(.85f+.45f*pose.Drive),sway+.12f+.16f*pose.Drive);
            Line(shoulder,scarf,Ink(0xe83f3b),.1f);
            Line(scarf,scarf+new Vector2(-face*.23f,sway-.09f),Ink(0xff7538),.06f);
            var pivot=ScreenPoint(view);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(lean*face*55,pivot);
            GUI.DrawTextureWithTexCoords(new Rect(pivot.x-Unit*.5f,pivot.y-height*Unit,Unit,height*Unit),
                art["Jimi"]??cat,new Rect(face<0?1:0,0,face,1));
            GUI.matrix=matrix;

            var d=Katana.Dir(pose.Angle);
            var normal=new Vector2(-d.y,d.x);
            float length=(sword.Attack?.Length??1550)*.001f;
            Vector2 grip=origin+forward*(pose.Drive*.29f-pose.Pull*.42f)+Vector2.up*(pose.Slash?.16f:-.08f)*pose.Pull;
            Vector2 tip=origin+d*pose.Reach-forward*.42f*pose.Pull;
            if(sword.Id==13 && !sword.Free)
            {
                grip=origin+Vector2.right*face*(.26f*pose.Drive-.08f*pose.Pull)+Vector2.up*(.36f*pose.Pull);
                tip=grip+d*(pose.Reach-.26f*pose.Drive);
                DrawHelmTrail(origin,tip,face,pose);
            }
            if(pose.Trail>0 && pose.Slash && sword.Id is not (9 or 13 or 15)) DrawSlash(origin,length,pose.Trail);
            Line(shoulder,grip,Ink(0x263552),.14f);
            Vector2 guard=grip+d*.26f;
            var blade=art["Katana"];
            if(blade)
            {
                var at=ScreenPoint(grip);
                float width=Vector2.Distance(grip,tip)*Unit*256/230;
                var axis=tip-grip;
                GUIUtility.RotateAroundPivot(-Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg,at);
                GUI.DrawTexture(new Rect(at.x-width*26/256,at.y-Unit*.1f,width,Unit*.2f),blade);
                GUI.matrix=matrix;
                guard=Vector2.Lerp(grip,tip,44f/230);
            }
            else
            {
                Line(grip,tip,Ink(Outline),.105f);
                Line(grip,tip,Color.Lerp(Ink(Silver),Ink(White),pose.Pull),.062f);
                Line(grip-d*.15f,grip+d*.26f,Ink(Outline),.085f);
                Line(guard-normal*.12f,guard+normal*.12f,Ink(Steel),.056f);
            }
            if(pose.Pull>.1f)
            {
                Vector2 glint=Vector2.Lerp(guard,tip,pose.Pull);
                Line(glint-normal*.15f,glint+normal*.15f,Fade(White,pose.Pull),.045f);
            }
            if(pose.Trail>0 && !pose.Slash) DrawThrust(bladePath.At(sword.To,origin),length,pose.Trail);
            foreach(var target in targets)
            {
                float age=(float)(Now-target.LastHitMs)/160;
                if(age>=1 || target.LastDamage==0) continue;
                for(int i=0;i<6;i++)
                {
                    var ray=Katana.Dir(30+i*60+target.Id*13);
                    var start=target.Center+ray*(.13f+.52f*age);
                    Line(start,start+ray*(.36f*(1-age)),Fade(i%2==0?Silver:White,1-age),.052f);
                }
            }
        }
    }
}
