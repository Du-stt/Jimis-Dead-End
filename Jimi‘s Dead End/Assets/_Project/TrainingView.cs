using UnityEngine;

namespace Jimi
{
    public sealed partial class Training
    {
        Texture2D sky, cat;
        static Color Ink(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Texture2D Canvas(int w,int h) => new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
        void CreateArt()
        {
            sky = Canvas(640,360);
            for (int x=0;x<640;x++)
            for (int y=0;y<360;y++)
            {
                Color color = Color.Lerp(Ink(0xffad73),Ink(0x433664),Mathf.Clamp01((y-105)/245f));
                if ((x-414)*(x-414)+(y-193)*(y-193)<43*43) color = Ink(0xffeab1);
                if (Mathf.PerlinNoise(x*.008f,y*.16f)>.67f) color = Color.Lerp(color,Ink(0xfda583),.4f);
                for (int layer=0;layer<3;layer++)
                {
                    float ridge = 95-layer*25 + Mathf.PerlinNoise(x*.009f,layer*8.2f)*98
                        + Mathf.Abs(x-320)*.16f + Mathf.PerlinNoise(x*.07f,layer)*14;
                    if (y<ridge) color=Ink(layer==0?0xb46369:layer==1?0x754769:0x422e50);
                }
                if (y<92) color=Color.Lerp(color,Ink(0x251e39),1-y/100f);
                sky.SetPixel(x,y,color);
            }
            sky.Apply();
            string[] sprite = {
                "..##........##..","..#o#......#o#..","..#oo######oo#..","..#oooooooooo#..",
                ".#ooooowwwwooo#.",".#ooowwwwwwwww#.",".#oowww#www#ww#.",".#oowwwwwrwwww#.",
                "..#wwwwwwwwww#..","...#rrrrrrrr#...","....#bbbbbb#....","...#bbbyybbb#...",
                "...#obbbbbbo#...","....#yyyyyy#....","....#bb##bb#....","....#ww##ww#...."};
            cat=Canvas(16,16);
            int[] colors={0x1a172b,0xf89b42,0xffecc6,0xea4540,0x34425c,0xffc458};
            for (int y=0;y<16;y++)
            for (int x=0;x<16;x++)
            {
                int index="#owrby".IndexOf(sprite[y][x]);
                cat.SetPixel(x,15-y,index<0?Color.clear:Ink(colors[index]));
            }
            cat.Apply();
            spike=CreateSpike();
            cutLight=CreateCutLight();
        }
        void OnDestroy() { art.Clear(); Destroy(cat); Destroy(sky); Destroy(spike); Destroy(cutLight); Destroy(counterClip); }

        void Block(Rect rect, Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Box(float x,float y,float w,float h,int rgb)
        {
            Vector2 p=ScreenPoint(new Vector2(x,y+h));
            Block(new Rect(p.x,p.y,w*Unit,h*Unit),Ink(rgb));
        }
        void Line(Vector2 a,Vector2 b,Color color,float thick=.03f)
        {
            var p=ScreenPoint(a);
            var d=ScreenPoint(b)-p;
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,p);
            Block(new Rect(p.x,p.y-thick*Unit/2,d.magnitude+1,thick*Unit),color);
            GUI.matrix=matrix;
        }
        void Arc(Vector2 p,float r,float start,float end,Color color,float width=.025f)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(end-start)/8));
            Vector2 a=p+Katana.Dir(start)*r;
            for(int i=1;i<=n;i++)
            {
                Vector2 b=p+Katana.Dir(Mathf.Lerp(start,end,(float)i/n))*r;
                Line(a,b,color,width);
                a=b;
            }
        }

        bool DrawArt(string name,float x,float y,float width,float height)
        {
            var t=art[name];
            if(!t) return false;
            Vector2 at=ScreenPoint(new Vector2(x,y+height));
            GUI.DrawTexture(new Rect(at.x,at.y,Unit*width,Unit*height),t);
            return true;
        }

        void Landscape()
        {
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),art["Backdrop"]??sky);
            if(!DrawArt("Gate",-3.99f,0,5.28f,4.8f))
            {
                // Gate and hanging banners
                for(int i=-1;i<=1;i+=2)
                {
                    float x=-1.45f+i*1.65f;
                    Box(x,0,.22f,4.45f,0x49263b);
                    Box(x,0,.28f,.95f,0x281f36);
                    Box(x+.19f,1,.035f,3.3f,0xba5445);
                    Box(x+.36f,2.35f,.36f,1.45f,0x912e36);
                    Box(x+.51f,2.62f,.055f,.89f,0xffb56b);
                }
                Box(-3.56f,3.8f,4.45f,.14f,0x552538);
                Box(-3.82f,4.35f,4.96f,.23f,0x913d3a);
                Box(-3.95f,4.55f,5.2f,.18f,0x291e32);
                Box(-1.54f,3.76f,.38f,.66f,0x2d2236);
            }
            var points=player.Map.Terrain;
            float left=-player.HalfWidth;
            for(int i=0;i<=points.Count;i++)
            {
                float right=i==points.Count?player.HalfWidth:points[i].x;
                float start=player.Map.Ground(left),end=player.Map.Ground(right);
                int strips=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(end-start)*Unit/3));
                float step=(right-left)/strips;
                for(int j=0;j<strips;j++)
                {
                    float x=left+j*step,h=Mathf.Lerp(start,end,(j+.5f)/strips);
                    Box(x,-6,step+.01f,h+6,0x17162a);
                    Box(x,h-.25f,step+.01f,.25f,0x563241);
                }
                if(right>left)Line(new Vector2(left,start),new Vector2(right,end),Ink(0xffb268),.065f);
                left=right;
            }
            foreach(var deck in player.Map.Decks)
            {
                float width=deck.z-deck.x;
                if(DrawArt("Platform",deck.x,deck.y-.1875f,width,.1875f))continue;
                Box(deck.x,deck.y-.18f,width,.18f,0x302337);
                Box(deck.x,deck.y-.055f,width,.055f,0xf4bd79);
                for(float j=deck.x;j<deck.z;j+=.5f)Box(j,deck.y-.18f,.025f,.125f,0x996150);
            }
            float flash=1-Mathf.SmoothStep(0,1,(float)(Now-sword.HelmFlashMs)/105f);
            if(flash>0)Block(new Rect(0,0,Screen.width,Screen.height),Fade(White,flash));
            foreach (var target in targets)
            {
                float x=target.Center.x,baseY=target.Center.y-.55f;
                bool custom=DrawArt("Dummy",x-.54f,baseY,1.08f,1.25f);
                if(!custom)
                {
                    Box(x-.13f,baseY,.26f,1.25f,0x623744);
                    Box(x-.48f,baseY,.96f,.1f,0x352039);
                    Box(x-.54f,baseY+.58f,1.08f,.12f,0xc68451);
                }
                int tint=target.Id==2 ? 0x146274 : target.Mode switch
                {
                    TargetMode.Invincible => 0x7555bc, TargetMode.Guard => 0x34425c,
                    TargetMode.Immune => 0x787878, _ => 0xac3732
                };
                if(custom)
                {
                    Arc(target.Center,Radius,0,360,Now-target.LastHitMs<90?Color.white:Ink(tint),.04f);
                    continue;
                }
                for(int i=0;i<4;i++)
                    Arc(target.Center,.4f-i*.115f,0,360,Now-target.LastHitMs<90 && i==0?Color.white:Ink(i%2==0?tint:0xffd48c),.125f);
            }
        }

        void Fighter()
        {
            var p=view+Vector2.up*.5f;
            float angle=sword.Free?aim:sword.Angle;
            float face=sword.Face;
            var a=sword.Attack;
            bool live=a!=null && sword.To>sword.From;
            DrawPose(p,face,new AttackPose(sword,Now,aim));
            CombatEffects(p);
            DrawImpacts();
            if(!shapes)return;
            foreach(var target in targets)
                Arc(target.Center,Radius,0,360,target.Mode==TargetMode.Guard?Color.magenta:new Color(1,.55f,0));
            Arc(p,.45f,0,360,Color.cyan);
            Arc(p+Vector2.up*.25f,.25f,0,180,Color.green);
            Arc(p-Vector2.up*.25f,.25f,180,360,Color.green);
            for(int i=-1;i<=1;i+=2) Line(p+new Vector2(i*.25f,-.25f),p+new Vector2(i*.25f,.25f),Color.green);
            if(sword.Id is 9 or 11 or 13 or 15 || a==null || (!live && sword.State!=Phase.Startup))return;
            float reach=a.Length*.001f;
            var d=Katana.Dir(angle);
            var normal=new Vector2(-d.y,d.x);
            Color color=live?Color.red:Color.yellow;
            if(a.PhysicalType=="Slash")
            {
                float start=sword.Blade(live?sword.From:0),end=sword.Blade(live?sword.To:1);
                Line(p,p+Katana.Dir(start)*reach,color);
                Line(p,p+Katana.Dir(end)*reach,color);
                Arc(p,reach,start,end,color);
                Arc(p,reach+.04f,sword.Blade(0),sword.Blade(sword.To),Color.white);
            }
            else
            {
                float r=a.Radius*.001f;
                for(int i=-1;i<=1;i+=2)Line(p+normal*r*i,p+d*reach+normal*r*i,color);
                Arc(p+d*reach,r,angle-90,angle+90,color);
                Arc(p,r,angle+90,angle+270,color);
            }
        }

        void OnGUI()
        {
            if(player==null || cat==null)return;
            if(draft!=null){DrawMapEditor();return;}
            if(Event.current.type==EventType.Repaint) { Landscape(); Fighter(); }
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w=Screen.width/scale,h=Screen.height/scale;
            var style=new GUIStyle(GUI.skin.label){fontSize=17,fontStyle=FontStyle.Bold};
            style.normal.textColor=Ink(0xffefcf);
            void Label(float x,float y,string text) => GUI.Label(new Rect(x,y,620,270),text,style);
            void Panel(float x,float y,float width,float height) => Block(new Rect(x,y,width,height),new Color(.06f,.045f,.12f,.86f));
            Panel(22,20,345,95);
            Label(38,30,"JIMI   /   KATANA  01001    HP "+sword.Body.HP);
            Label(38,57,$"SPIRIT   {sword.Spirit}     /     {rules.MaxSpirit}");
            Block(new Rect(40,88,300,7),Ink(0x523954));
            Block(new Rect(40,88,300*sword.Spirit/rules.MaxSpirit,7),Ink(sword.ResourceFlashMs>Now?0xff6258:0x5ceadd));
            Panel(w-335,20,312,95);
            Label(w-320,31,$"HITS   {sword.Hits}       TOTAL   {sword.Total}");
            Label(w-320,60,$"DPS   {sword.Total*1000/ System.Math.Max(1000,Now-sword.FirstHitMs):0.0}     {sword.State}");
            if(sword.Attack!=null)
            {
                double start=sword.State switch
                {
                    Phase.Startup=>sword.StartMs, Phase.Active=>sword.ActiveMs,
                    Phase.Recovery=>sword.RecoveryMs, _=>sword.OpenMs
                };
                float progress=Mathf.Clamp01((float)((Now-start)/System.Math.Max(1,sword.PhaseEndMs-start)));
                bool thrustReady=sword.State==Phase.Link && sword.Attack.Id==100101;
                int tint=thrustReady?0x5ceadd:sword.State==Phase.Active?0xffffff:0xffbe57;
                Block(new Rect(w-318,94,276,6),Ink(0x523954));
                Block(new Rect(w-318,94,276*(thrustReady?1-progress:progress),6),Ink(tint));
            }
            foreach(var target in targets)
            {
                float age=(float)(Now-target.LastHitMs)*.001f;
                if(age<.48f)
                {
                    Vector2 point=ScreenPoint(target.Center+Vector2.up*(1.2f+age))/scale;
                    style.fontSize=28;
                    string damage=target.LastDamage+(target.Critical?" !":"");
                    style.normal.textColor=Ink(Outline);
                    Label(point.x-18,point.y+2,damage);
                    style.normal.textColor=Color.white;
                    Label(point.x-20,point.y,damage);
                    style.normal.textColor=Ink(0xffefcf);
                    style.fontSize=17;
                }
                if(stats || shapes || help)
                {
                    float x=w/2-177+(target.Id-1)*180;
                    Panel(x,160,176,95);
                    Block(new Rect(x+10,244,150*target.Stagger/rules.StaggerThreshold,4),Ink(0xffbe57));
                    Label(x+10,170,$"T{target.Id}   {target.Mode}\nHits  {target.Hits}\nTotal  {target.Total}");
                }
            }
            CombatHud(w,h,style);
            Label(32,h-43,"A D   MOVE      W / SPACE   JUMP x2      S   DROP");
            Label(478,h-43,$"{Binding(Keys.Foresight)}  FORESIGHT   {Binding(Keys.Sheathe)}  SHEATHE   {Binding(Keys.Guard)}  GUARD   {Binding(Keys.Dodge)}  ROLL");
            Label(w-334,h-43,"M   MAP     F12   DRILL    ESC   MENU");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!menu && GUI.Button(new Rect(w-195,h-92,155,38),"F1   /   TOOLS")) help=!help;
#endif
            Label(32,h-84,$"TRAINING   /   01      {(paused?"PAUSED":speed+"x")}     {(noticeTime>0?notice:"")}");
            if(inputs)
            {
                Panel(22,125,412,335);
                double remaining=sword.Buffered==0?0:System.Math.Max(0,sword.BufferUntilMs-Now);
                double phaseMs=System.Math.Max(0,sword.PhaseEndMs-Now);
                Label(36,137,$"{ticks}   {held}\n{sword.State}  {phaseMs:0} ms   wait {sword.Pending}\nBuffer {(sword.AssistQueued?"Assist":sword.Buffered.ToString())}  {remaining:0} ms\nBattle ms  /  R = real ms\n"+string.Join("\n",sword.History));
            }
            if(stats || shapes)
            {
                Panel(w-335,124,312,159);
                string hit="";
                foreach(var target in targets)
                    if(sword.Attack!=null && target.LastHitMs>=sword.StartMs) hit+=" T"+target.Id;
                Label(w-320,132,$"ATK {config.ATK}   CRIT {config.CritRate/10f}%   RNG {config.Seed}\nPos {Origin:F2}   Floor {player.Floor}\nAim {aim:0}   Lock {sword.Angle:0}\nID {sword.Attack?.Id:D7}   Part 01\nReach {sword.Attack?.Length}   Arc {sword.Attack?.Arc}\nHit {hit}   Armor {sword.Armor}   -{sword.Body.LastDamage}\nStun {System.Math.Max(0,sword.Body.StunEnd-Now):0}   Safe {System.Math.Max(0,sword.Body.ProtectionEnd-Now):0}");
            }
            if(help)
            {
                Panel(w-335,285,312,354);
                Label(w-320,604,$"Tab: {(wide?"Arena":"Training")}   Wheel: {zoom*.001f:0.00}x");
                if(!menu && GUI.Button(new Rect(w-320,562,136,30),"Level +1"))sword.SetLevel(sword.Level+1,Now);
                if(!menu && GUI.Button(new Rect(w-176,562,136,30),"F12 Drill"))Tool(12);
                string[] actions={"F2 Stats","F3 Input","F4 Shapes","F5 Reload","F6 Reset","F7 Half","F8 Quarter","F9 Pause","F10 Step"};
                for(int i=0;i<actions.Length;i++)
                    if(!menu && GUI.Button(new Rect(w-320+i%2*144,296+i/2*36,136,32),actions[i])) Tool(i+2);
                if(!menu && GUI.Button(new Rect(w-176,440,136,32),dual?"Targets: 2":"Targets: 1"))
                {
                    dual=!dual;
                    ResetFight();
                    Notify("TARGETS CHANGED / RESET");
                }
                if(!menu && GUI.Button(new Rect(w-320,476,280,30),"T1   /   "+firstMode+"   >"))
                {
                    firstMode=(TargetMode)(((int)firstMode+1)%4);
                    targets[0].Mode=firstMode;
                }
                sword.Infinite=GUI.Toggle(new Rect(w-320,512,140,28),sword.Infinite,"Infinite spirit");
                if(!menu && GUI.Button(new Rect(w-176,508,136,28),"F11 Art")) Tool(11);
                speed=GUI.HorizontalSlider(new Rect(w-320,540,260,25),speed,.1f,1);
            }
            if(menu)
            {
                Panel(w/2-130,h/2-98,260,205);
                hints=GUI.Toggle(new Rect(w/2-90,h/2+72,180,26),hints,"Combo hints");
                Label(w/2-90,h/2-82,"TRAINING   /   PAUSED");
                if(GUI.Button(new Rect(w/2-90,h/2-34,180,42),"Resume"))menu=false;
                if(GUI.Button(new Rect(w/2-90,h/2+22,180,42),"Quit")){
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying=false;
#else
                    Application.Quit();
#endif
                }
            }
        }
    }
}
