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
        static readonly string[] names={"Ready","Slash","Thrust","Rise","Steel","Steel spin","Spirit I","Spirit II","Roundslash","Blue flurry","Foresight","Sheathe","Mark","Helm breaker","Iai cross","Iai counter","Spirit III"};
        string Binding(Keys key)
        {
            string KeyName(Keys k)=>k switch
            {
                Keys.Primary=>config.Primary,Keys.Secondary=>config.Secondary,Keys.Special=>config.Special,
                Keys.Guard=>rules.Guard,Keys.SheathA=>rules.SheatheA,Keys.SheathB=>rules.SheatheB,
                Keys.Foresight=>rules.ForesightKey,Keys.Sheathe=>rules.SheatheKey,Keys.Assist=>rules.AssistKey,_=>rules.Dodge
            };
            string result="";
            foreach(var k in new[]{Keys.Special,Keys.Primary,Keys.Secondary,Keys.Guard,Keys.Dodge,Keys.SheathA,Keys.SheathB,Keys.Foresight,Keys.Sheathe,Keys.Assist})
            {
                if((key&k)==0)continue;
                if(result.Length>0)result+="+";
                result+=KeyName(k).Replace("MouseLeft","LMB").Replace("MouseRight","RMB").Replace("MouseForward","M5")
                    .Replace("MouseBack","M4").Replace("leftCtrl","LCtrl").Replace("leftShift","Shift").Replace("|","/");
            }
            return result.ToUpperInvariant();
        }
        readonly System.Collections.Generic.Dictionary<int,string> hintsByAction=new();
        int hintFrom=-1;
        bool hintSuccess;
        CombatRules hintRules;
        void RefreshHints()
        {
            if(hintFrom==sword.Id && hintSuccess==sword.Success && hintRules==rules)return;
            hintFrom=sword.Id;hintSuccess=sword.Success;hintRules=rules;
            hintsByAction.Clear();
            foreach(var (key,id) in sword.Routes(hintFrom))
            {
                string label=Binding(key);
                if(hintsByAction.TryGetValue(id,out var other))label=other+"  |  "+label;
                hintsByAction[id]=label;
            }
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
            if(bird!=null)
            {
                var screen=ScreenPoint(bird.Target.Center)*(w/Screen.width);
                if(!bird.Defeated && (screen.x<0 || screen.x>w || screen.y<0 || screen.y>h))
                {
                    var mid=new Vector2(w,h)*.5f;
                    var d=(screen-mid).normalized;
                    var at=mid+d*Mathf.Min((mid.x-50)/Mathf.Abs(d.x),(mid.y-40)/Mathf.Abs(d.y));
                    Block(new Rect(at.x-15,at.y-13,30,25),Ink(0xfff4dd));
                    Block(new Rect(at.x-6,at.y-19,12,6),Ink(0xe73b32));
                    Block(new Rect(at.x+4,at.y-7,4,5),Color.black);
                    Block(new Rect(at.x+11,at.y,9,4),Ink(0xffae32));
                    var matrix=GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,at);
                    for(int i=0;i<9;i++)Block(new Rect(at.x+23+i,at.y-9+i,1.5f,18-2*i),Ink(0xffbf60));
                    GUI.matrix=matrix;
                    var label=at-d*54;
                    Text(label.x-15,label.y-12,Vector2.Distance(Origin,bird.Target.Center).ToString("0.0"));
                }
                string status=bird.Defeated?"DOWN / F6":bird.Stuck?"STUCK":bird.State.ToString();
                Block(new Rect(w/2-155,112,310,9),Ink(0x352039));
                Block(new Rect(w/2-155,112,310f*bird.HP/bird.MaxHP,9),Ink(0xff6142));
                Text(w/2-155,126,$"02001   {status}    {bird.HP} / {bird.MaxHP}",0xffbf60);
            }
            if(splitDrill)Text(w/2-105,122,"P   /   HOMING + SPLIT",0xffbf60);
            if(practice)Text(w/2-100,122,$"F12   {new[]{"STRIKE","SHOT","LAUNCH"}[pattern%3]}   {(nextStrike-Now)*.001:0.00}s",0xffbf60);
            if(hints && !help && !menu)
            {
                RefreshHints();
                float y=h-290;
                Block(new Rect(w-410,y,388,182),new Color(.06f,.045f,.12f,.82f));
                Text(w-398,y+7,$"{sword.Id:D2}   {names[sword.Id]}       Marks  {sword.Marks.Count}",0x5ceadd);
                int assist=sword.AssistAction(config);
                foreach(var entry in hintsByAction)
                {
                    int id=entry.Key;
                    y+=24;
                    int color=!sword.Enough(id,config)?0xff7f77:b.Locked(Now) || !sword.CanLink(id,Now)?0x9994a3:
                        sword.Success && (id==8 || sword.Id==15)?0xffbe57:0xffffff;
                    string label=id==assist?entry.Value+"  |  "+Binding(Keys.Assist):entry.Value;
                    Text(w-398,y+10,label,color);
                    Text(w-165,y+10,names[id],color);
                }
            }
            style.fontSize=17;style.normal.textColor=Ink(0xffefcf);
        }
        Texture2D cutLight;
        static Texture2D CreateCutLight()
        {
            var texture=Canvas(256,32);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            for(int x=0;x<256;x++)
            for(int y=0;y<32;y++)
            {
                float weight=1-Mathf.Abs((x-127.5f)/127.5f);
                float edge=Mathf.Abs((y-15.5f)/16f);
                float v=edge/Mathf.Max(.001f,weight);
                Color color=v<.33f?Ink(White):v<.57f?Ink(Silver):Ink(Outline);
                color.a=Mathf.Clamp01((weight-edge)*14)*(v<.57f?1:.84f);
                texture.SetPixel(x,y,color);
            }
            texture.Apply(false,true);
            return texture;
        }

        void Cut(Vector2 center,float angle,float length,float width,float opacity)
        {
            var at=ScreenPoint(center);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(-angle,at);
            GUI.color=Fade(White,opacity);
            GUI.DrawTexture(new Rect(at.x-length*Unit*.5f,at.y-width*Unit*.5f,length*Unit,width*Unit),cutLight);
            GUI.color=Color.white;
            GUI.matrix=matrix;
        }

        void DrawImpacts()
        {
            foreach(var e in sword.Impacts.Active)
            {
                float age=Mathf.Clamp01((float)(Now-e.StartMs)/e.DurationMs);
                float life=1-Mathf.SmoothStep(0,1,age);
                float reach=e.Size*Mathf.Lerp(.72f,1.12f,Mathf.SmoothStep(0,1,age*3));
                float alpha=e.Opacity*Mathf.Sqrt(life);
                var p=e.Position;
                var d=Katana.Dir(e.Angle);
                switch(e.Type)
                {
                    case ImpactEffects.Kind.Slash:
                        Cut(p,e.Angle,2.15f*reach,.19f*life,alpha);
                        Cut(p+Vector2.Perpendicular(d)*.07f-d*.19f,e.Angle,1.05f*reach,.046f*life,alpha*.8f);
                        break;
                    case ImpactEffects.Kind.Pierce:
                        Cut(p+d*(age*.7f-.1f),e.Angle,1.65f*reach,.15f*life,alpha);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var exit=Katana.Dir(e.Angle+sign*19);
                            Cut(p+exit*(.28f+.52f*age),e.Angle+sign*19,.65f*reach,.08f*life,alpha);
                        }
                        break;
                    case ImpactEffects.Kind.Blunt:
                        Arc(p,(.13f+.43f*age)*e.Size,0,360,Fade(White,alpha),.09f*life);
                        for(int i=0;i<7;i++)
                        {
                            float angle=e.Angle+i*360f/7;
                            Cut(p+Katana.Dir(angle)*(.27f+.46f*age),angle,.49f*life,.16f*life,alpha);
                        }
                        break;
                    case ImpactEffects.Kind.Cross:
                        Cut(p,e.Angle,1.56f*reach,.17f*life,alpha);
                        Cut(p,e.Angle+90,1.24f*reach,.13f*life,alpha);
                        break;
                }
            }
        }

        void DrawHelmBeam(Katana.Cast a)
        {
            float progress=Mathf.Clamp01((float)(Now-a.ColumnStartMs)/Katana.SweepMs);
            float height=a.Rules.ColumnHeight*.001f;
            float width=a.Rules.ColumnWidth*.001f;
            float life=1-Mathf.SmoothStep(0,1,(float)(Now-a.LastPulseMs)/Katana.ColumnFadeMs);
            var top=a.Origin+Vector2.up*(height*.5f);
            var head=top-Vector2.up*(height*progress);
            // Keep the leading edge bright while the old end tapers and catches up.
            float span=progress*height*Mathf.Sqrt(life);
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
                float thickness=(wave.Owner.Success?.34f:.245f)*wave.Width/300f*(1-u*u)*life;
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
            if(sword.Id==10 && Now<sword.StartMs+rules.ForesightWindowMs)Arc(sword.StartPoint,.46f,0,360,Color.gray);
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
                if(wave.Reflected){Arc(wave.Center,wave.Radius,0,360,Color.white,.12f);continue;}
                float range=wave.Owner.Skill.WaveRange*.001f;
                float life=Mathf.Clamp01((range-wave.Distance)/(.18f*range));
                DrawWave(wave,life);
            }
            foreach(var shot in shots)
            {
                if(Now<shot.SpawnMs)
                {
                    Arc(shot.Position,.3f,0,360,Ink(0xff6142),.04f);
                    Line(shot.Position,shot.Position+shot.Velocity.normalized*1.2f,Ink(0xff6142),.04f);
                }
                else if(shot.Spec?.ProjectileId==3004)
                {
                    var d=shot.Velocity.normalized*.38f;
                    Line(shot.Position-d,shot.Position+d,Ink(0xff6142),.08f);
                    for(int sign=-1;sign<=1;sign+=2)Arc(shot.Position+d*sign,.1f,0,360,Ink(0xffeedc),.12f);
                }
                else Arc(shot.Position,shot.Radius,0,360,Ink(0xff6142),shot.Radius*.86f);
            }
            if(practice && nextStrike-Now<600 && pattern%3!=1)Arc(targets[0].Center,2.35f,0,360,Ink(0xff6142),.055f);
        }
    }
}
