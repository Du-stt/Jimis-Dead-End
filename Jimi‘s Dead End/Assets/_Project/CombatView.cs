using UnityEngine;
namespace Jimi
{
    public sealed partial class Training
    {
        AudioClip counterClip;
        AudioSource cue;
        void PlayCounter()
        {
            if(!cue)
            {
                cue=gameObject.AddComponent<AudioSource>();
                var samples=new float[4800];
                for(int i=0;i<samples.Length;i++)
                    samples[i]=.14f*Mathf.Exp(-i/950f)*(Mathf.Sin(.33f*i)+.45f*Mathf.Sin(.71f*i));
                counterClip=AudioClip.Create("Counter",samples.Length,1,24000,false);
                counterClip.SetData(samples,0);
            }
            cue.PlayOneShot(counterClip);
        }
        static readonly string[] names={"Ready","Slash","Thrust","Rise","Steel","Steel spin","Spirit I","Spirit II","Roundslash","Blue flurry","Foresight","Sheathe","Mark","Helm breaker","Iai cross","Iai counter"};
        string Binding(Keys key)
        {
            string KeyName(Keys k)=>k switch
            {
                Keys.Primary=>config.Primary,Keys.Secondary=>config.Secondary,Keys.Special=>config.Special,
                Keys.Guard=>rules.Guard,Keys.SheathA=>rules.SheatheA,_=>rules.SheatheB
            };
            string result="";
            for(int i=4;i<11;i++)
            {
                var k=(Keys)(1<<i);
                if((key&k)==0)continue;
                if(result.Length>0)result+="+";
                result+=KeyName(k).Replace("MouseLeft","LMB").Replace("MouseRight","RMB").Replace("MouseForward","M5")
                    .Replace("MouseBack","M4").Replace("leftShift","Shift").Replace("|","/");
            }
            return result.ToUpperInvariant();
        }
        void CombatHud(float w,float h,GUIStyle style)
        {
            var b=sword.Body;
            void Text(float x,float y,string str,int color=0xffefcf)
            {
                style.normal.textColor=Ink(color);
                GUI.Label(new Rect(x,y,360,26),str,style);
            }
            style.fontSize=15;
            Block(new Rect(380,20,244,95),new Color(.06f,.045f,.12f,.86f));
            Text(392,30,$"LV {sword.Level}    {System.Math.Max(0,sword.LevelEndMs-Now)*.001:0.0}s     {b.Result}");
            Text(392,56,$"STAMINA    {b.Stamina:0}  /  {b.MaxStamina}");
            Block(new Rect(394,88,215,7),Ink(0x523954));
            Block(new Rect(394,88,215*b.Stamina/Mathf.Max(1,b.MaxStamina),7),Ink(0xffbe57));
            if(practice)Text(w/2-100,122,$"F12   {new[]{"STRIKE","SHOT","LAUNCH"}[pattern%3]}   {(nextStrike-Now)*.001:0.00}s",0xffbf60);
            if(hints && !help && !menu)
            {
                float y=h-290;
                Block(new Rect(w-322,y,300,182),new Color(.06f,.045f,.12f,.82f));
                Text(w-309,y+7,$"{sword.Id:D2}   {names[sword.Id]}       Marks  {sword.Marks.Count}",0x5ceadd);
                foreach(var (key,id) in sword.Routes(sword.Id))
                {
                    y+=24;
                    int color=!sword.Enough(id,config)?0xff7f77:b.Locked(Now) || Now<sword.Ready(id)?0x9994a3:
                        sword.Success && (id==8 || sword.Id==15)?0xffbe57:0xffffff;
                    Text(w-309,y+10,Binding(key),color);
                    Text(w-165,y+10,names[id],color);
                }
            }
            style.fontSize=17;style.normal.textColor=Ink(0xffefcf);
        }
        void DrawHelmBeam(Katana.Cast a)
        {
            float age=Mathf.Clamp01((float)(Now-a.ColumnStartMs)/((a.Count-1)*80));
            float height=a.Rules.ColumnHeight*.001f;
            float width=a.Rules.ColumnWidth*.001f;
            float progress=Mathf.SmoothStep(0,1,.08f+age*1.34f);
            float life=1-Mathf.SmoothStep(0,1,(age-.58f)/.42f);
            var top=a.Origin+Vector2.up*(height*.5f);
            var head=top-Vector2.up*(height*progress);
            // Keep the leading edge bright while the old end tapers and catches up.
            float span=Mathf.Min(progress,.64f)*height*Mathf.Sqrt(life);
            float front=width*AttackPose.TrailWidth(1,life);
            for(int i=0;i<20;i++)
            {
                float u=i/20f;
                float taper=1-Mathf.SmoothStep(0,1,(i+.5f)/20);
                float size=front*taper;
                if(size*Unit<.8f)break;
                var a0=head+Vector2.up*(u*span);
                var a1=head+Vector2.up*((i+1)/20f*span);
                float alpha=life*Mathf.Sqrt(taper);
                Line(a0,a1,Fade(Outline,.72f*alpha),size*.76f);
                Line(a0,a1,Fade(Silver,.86f*alpha),size*.49f);
                Line(a0,a1,Fade(White,alpha),size*.21f);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 offset=Vector2.right*(side*front*.31f);
                    Line(a0+offset*(1-u),a1+offset*(.95f-u),Fade(White,alpha),.044f*alpha);
                }
            }
            for(int side=-1;side<=1;side+=2)
                Line(head+Vector2.right*(side*front*.5f),head-Vector2.up*(front*.25f),Fade(White,life),.09f*life);
            float flash=1-Mathf.Clamp01(Mathf.Abs(progress-.5f)*3);
            var ray=Vector2.right*(width*flash);
            if(flash>0)Line(a.Origin-ray,a.Origin+ray,Fade(White,flash),.105f*flash);
        }

        void DrawWave(Katana.Wave wave,float life)
        {
            float size=wave.Owner.Success?1.38f:1.25f;
            float alpha=Mathf.Sqrt(life);
            Vector2 Point(float u)=>wave.Center+(wave.Point(u)-wave.Center)*size;
            Vector2 a=Point(-1);
            for(int i=-10;i<10;i++)
            {
                var b=Point((i+1)/10f);
                float u=(i+.5f)/10f;
                float thickness=(wave.Owner.Success?.34f:.245f)*(1-u*u)*life;
                var back=wave.Forward*thickness;
                Line(a-back*.38f,b-back*.38f,Fade(Outline,.75f*alpha),thickness*1.3f);
                Line(a-back*.25f,b-back*.25f,Fade(Silver,alpha),thickness);
                Line(a+back*.12f,b+back*.12f,Fade(White,alpha),thickness*.4f);
                a=b;
            }
        }

        void CombatEffects(Vector2 p)
        {
            var b=sword.Body;
            if(b.Guarding)Arc(p,.82f,aim-90,aim+90,Color.white,.07f);
            if(b.Rolling(Now) || Now<b.PerfectEnd || sword.Success)Arc(p,.73f,0,360,Color.white,.04f);
            if(Now<b.StunEnd)Arc(p,.55f,0,360,Ink(0xff6258),.1f);
            if(sword.Id==10 && Now<sword.StartMs+200)Arc(sword.StartPoint,.46f,0,360,Color.gray);
            if(sword.Id is 14 or 15 && sword.To>0)
            {
                bool dash=sword.Id==15;
                float life=1-Mathf.SmoothStep(0,1,(float)(Now-sword.RecoveryMs)/(dash?100:80));
                var anchor=bladePath.At(sword.To,p);
                if(life>0)
                    Line(dash?sword.StartPoint:anchor,dash?anchor:anchor+Katana.Dir(sword.Angle+35)*1.7f,
                        Fade(White,Mathf.Sqrt(life)),(dash?.095f:.075f)*AttackPose.TrailWidth(1,life));
            }
            for(int i=0;i<sword.Level;i++)
            {
                var u=p+Katana.Dir((float)Now*.12f+120*i)*.61f;
                Line(u,u+Vector2.up*.12f,Ink(0x5ceadd),.055f);
            }
            foreach(var mark in sword.Marks)
            {
                Arc(mark,.24f,0,360,Color.white);
                Line(mark-Vector2.up*.4f,mark+Vector2.up*.4f,Color.white);
            }
            foreach(var a in sword.Columns)DrawHelmBeam(a);
            foreach(var wave in sword.Waves)
            {
                if(wave.Reflected){Arc(wave.Center,.15f,0,360,Color.white,.12f);continue;}
                float range=wave.Owner.Skill.WaveRange*.001f;
                float life=Mathf.Clamp01((range-wave.Distance)/(.18f*range));
                DrawWave(wave,life);
            }
            foreach(var shot in shots)Arc(shot.Position,.15f,0,360,Ink(0xff6142),.13f);
            if(practice && nextStrike-Now<600 && pattern%3!=1)Arc(targets[0].Center,2.35f,0,360,Ink(0xff6142),.055f);
        }
    }
}
