using System;
using System.IO;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Jimi
{
    public static class TrainingChecks
    {
        static void Check(bool ok, string test)
        {
            if (!ok) throw new Exception("Training failed: "+test);
        }

        static void CheckPreview()
        {
            var art=new TrainingArt();
            string root=Path.Combine(Application.temporaryCachePath,"TrainingPreview-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string path=Path.Combine(root,"Jimi.png");
            var sample=new Texture2D(128,128,TextureFormat.RGBA32,false);
            try
            {
                Check(art.Reload(root)==0,"art fallback");
                File.WriteAllBytes(path,sample.EncodeToPNG());
                Check(art.Reload(root)==1 && art["Jimi"].width==128,"art preview");
                var previous=art["Jimi"];
                File.WriteAllBytes(path,new byte[16]);
                bool rejected=false;
                try { art.Reload(root); } catch(InvalidDataException) { rejected=true; }
                Check(rejected && art["Jimi"]==previous,"keep old art");
            }
            finally
            {
                art.Clear();
                UnityEngine.Object.DestroyImmediate(sample);
                File.Delete(path);
                Directory.Delete(root);
            }
        }

        [MenuItem("Jimi/Check training")]
        public static void Run()
        {
            TrainingArtImporter.Check();
            var preview=UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/SampleScene.unity");
            try
            {
                TrainingScenery stage=null;
                foreach(var root in preview.GetRootGameObjects())
                    if(root.TryGetComponent(out TrainingScenery found))stage=found;
                Check(stage && stage.View && stage.View.orthographic && stage.SkyFrame,"editable scenery and orthographic camera");
                foreach(var renderer in stage.GetComponentsInChildren<SpriteRenderer>(true))
                    Check(renderer.sprite && renderer.sharedMaterial,"sprite or material missing: "+renderer.name);
            }
            finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
            CheckPreview();
            var events=new InputTimeline();
            events.Record(2,0,true,5);
            events.Record(2,1,true,6);
            events.Record(2,0,false,8);
            events.Record(2,1,false,9);
            Check(!events.Take(4,out _) && events.Take(7,out var jump) && jump.Held==Keys.Jump &&
                !events.Take(8,out _) && events.Take(9,out var up) && up.Held==Keys.None,"timestamp and multi-bind");
            events.Record(1,0,true,10);
            events.Record(0,0,true,11);
            events.Record(0,0,false,12);
            Check(events.Take(15,out var right) && right.Key==Keys.Right &&
                events.Take(15,out var left) && left.Key==Keys.Left &&
                events.Take(15,out var back) && back.Held==Keys.Right,"same frame direction order");
            var aliases=new InputTimeline();
            aliases.Record(11,0,true,1);aliases.Record(12,0,true,2);
            Check(aliases.Take(2,out var qEdge) && qEdge.Key==Keys.Foresight &&
                aliases.Take(2,out var vEdge) && vEdge.Key==Keys.Sheathe,"alias binding indices");
            foreach(int fps in new[]{30,60,144})
            {
                var clock = new BattleClock();
                int steps=0;
                for(int i=0;i<fps;i++)steps+=clock.Advance(1000d/fps,1,false,false);
                Check(steps==60 && clock.Advance(500,1,true,false)==0 && clock.Advance(500,1,true,true)==1
                    && clock.Advance(1,1,false,false)==0,"clock "+fps);
            }
            var json=File.ReadAllText(Training.ConfigPath);
            SpaceChecks(Training.Parse(json));
            var c=new TrainingConfig {
                JumpCount=2,JumpHeight=3000,AirJumpHeight=3000,RiseMs=360,FallMs=290,MaxFallSpeed=21000,
                MoveSpeed=6000,AccelMs=100,ReverseMs=100,BrakeMs=67,DropRepeatMs=280,
                AttackSpeed=1000,ATK=120,Slash=1000,Pierce=1000,ComboWindowMs=50,NormalBufferMs=133,ComboBufferMs=133,
                Actions=new[]{
                    new Move{Id=100101,PhysicalType="Slash",StartupMs=150,ActiveMs=120,RecoveryMs=300,
                        ReturnDelayMs=600,Arc=120,Length=1850,MotionValue=800,Gain=12},
                    new Move{Id=100102,PhysicalType="Pierce",StartupMs=90,ActiveMs=100,RecoveryMs=220,
                        ReturnDelayMs=600,Length=2250,MotionValue=650,Gain=8}
                }
            };
            bool rejected=false;
            try{Training.Parse("{}");}catch(Exception){rejected=true;}
            Check(rejected,"invalid config");
            c.MaxStamina=0;
            var r=new Runner();
            double t=0;
            void Step(bool jump=false,bool drop=false,bool down=false,int dir=0)
            {
                r.Tick(c,t,dir,jump,true,drop,down,true,1);
                t+=BattleClock.StepMs;
            }
            Step(true);
            for(int i=0;i<22;i++)Step();
            Check(r.Foot.y>2.9f && r.Foot.y<3.1f,"jump");
            Step(true);
            Check(r.Used==2 && r.Velocity.y>0,"air jump");
            r=new Runner{Foot=new Vector2(5,4),Floor=2};
            Step(false,true);
            for(int i=0;i<30;i++)Step();
            Check(r.Floor==1,"tap drop");
            r=new Runner{Foot=new Vector2(5,4),Floor=2};
            for(int i=0;i<60;i++)Step(false,i==0,true);
            Check(r.Grounded && r.Foot.y==0,"hold drop");
            r=new Runner();
            for(int i=0;i<75;i++){Step(dir:-1);Check(r.Grounded,"slope");}
            Check(r.Foot.y==2,"summit");
            for(int i=0;i<70;i++){Step(dir:1);Check(r.Grounded,"descent");}
            Check(r.Foot.y==0,"flat");
            c.MaxHP=325;c.MaxStamina=100;
            c.CritRate=0;
            var s=new Katana(42);
            void Press(double now, Keys key=0, Keys held=0) => s.Tick(now,c,key,held,0);
            Press(0,Keys.Primary);
            Check(s.OpenMs==570 && s.EndMs==1170,"timing");
            var updated=JsonUtility.FromJson<TrainingConfig>(JsonUtility.ToJson(c));
            updated.ATK=300;
            c=updated;
            Press(150);
            Check(s.Contact(Katana.Dir(52)*1.5f,.001f),"fan between frames");
            var dummy=new TrainingTarget(1,1.45f);
            for(int i=0;i<10;i++){
                Press(150+i*BattleClock.StepMs);
                s.Resolve(150+i*BattleClock.StepMs,Vector2.up*.5f,Training.Radius,c,dummy);
            }
            Check(s.Total==96 && s.Hits==1 && s.Spirit==12,"snapshot / dedup / spirit");
            c.Slash=1250;
            Check(Katana.Damage(s.Snapshot,s.Attack,c,false)==120,"weak");
            c.Slash=0;
            Check(Katana.Damage(s.Snapshot,s.Attack,c,false)==0,"immune");
            Press(1150,Keys.Special);
            Press(1171);
            Check(s.State==Phase.Idle,"return");
            Press(1180,Keys.Secondary);
            Check(s.Attack.Id==100110 && s.Snapshot.ATK==300,"cross return");
            s=new Katana(42);
            Press(0,Keys.Primary);
            Press(50,Keys.Secondary);
            Press(101);
            Press(570);
            Check(s.State==Phase.Link && s.Buffered==0,"expiry");
            Press(700,Keys.Secondary);
            Press(749);
            Check(s.State==Phase.Link,"chord wait");
            Press(751);
            Check(s.Attack.Id==100102,"delayed thrust");
            s=new Katana(42);
            Press(0,Keys.Primary);
            s.Spirit=1;Press(600,Keys.Secondary,Keys.Special);
            Check(s.Id==10,"preheld");
            c.Actions[1].Cost=20;
            s=new Katana(42);
            Press(0,Keys.Primary);
            Press(549,Keys.Secondary);Press(600);
            Check(s.Buffered!=0,"resource wait");
            s.Spirit=25;
            Press(650);
            Check(s.Spirit==5 && s.Attack.Id==100102,"resource retry");
            c.AttackSpeed=1500;
            s=new Katana(42);
            Press(0,Keys.Primary);
            Check(s.OpenMs==380 && s.EndMs==980,"attack speed");
            c.AttackSpeed=1000;
            c.Slash=1000;
            c.ATK=120;
            foreach(TargetMode mode in Enum.GetValues(typeof(TargetMode)))
            {
                s=new Katana(42);
                var first=new TrainingTarget(1,.9f,mode);
                var second=new TrainingTarget(2,2);
                Press(0,Keys.Primary);
                Press(200);
                void Strike(TrainingTarget target) => s.Resolve(200,Vector2.up*.5f,Training.Radius,c,target);
                Strike(first);
                Check(s.Spirit==(mode==TargetMode.Invincible ? 0 : 12),"first spirit "+mode);
                Strike(second);
                Strike(first);
                Strike(second);
                Check(first.Total==(mode==TargetMode.Normal ? 96 : 0) && second.Total==96 &&
                    s.Spirit==12 && s.Hits==(mode==TargetMode.Invincible ? 1 : 2),"two targets "+mode);
            }
            var ledger=new HitLedger(42);
            for(int segment=1;segment<=5;segment++)
            for(int part=1;part<=3;part++)
            {
                Check(ledger.TryHit(1,part,segment,1,segment==1?1000:0,false,out bool crit,out bool gain)
                    && crit && gain==(part==1),"reuse critical and gain once");
                Check(!ledger.TryHit(1,part,segment,1,0,false,out _,out _),"shared region");
                Check(ledger.TryHit(2,part,segment,1,0,false,out bool other,out bool extra)
                    && !other && !extra,"independent entity");
            }
            ledger.BeginCast();
            Check(ledger.TryHit(1,1,1,1,0,false,out bool next,out bool reset) && !next && reset,"new cast");
            // Check the visual clock against the same fixed-step boundaries used by combat.
            s=new Katana(42);
            c.Actions[1].Cost=0;
            Press(0,Keys.Primary);
            var wind=new AttackPose(s,75,0);
            Check(wind.Angle>0 && wind.Angle<60 && wind.Pull>0 && wind.Trail==0,"slash windup");
            Press(200);
            Check(new AttackPose(s,200+BattleClock.StepMs,0).Trail>0,"slash arc");
            Press(300);
            var stop=new AttackPose(s,300,0);
            float late=new AttackPose(s,370,0).Trail;
            Check(AttackPose.TrailWidth(0,1)==0 && AttackPose.TrailWidth(1,1)==1 &&
                AttackPose.TrailWidth(.2f,1)<AttackPose.TrailWidth(.8f,1),"taper from cutting edge to tail");
            Check(late>0 && late<stop.Trail && AttackPose.TrailWidth(1,late)<late &&
                AttackPose.TrailWidth(1,0)==0,"thin before fading out");
            Press(500);
            var recover=new AttackPose(s,500,0);
            Check(stop.Angle==-60 && recover.Angle>stop.Angle && recover.Drive<stop.Drive,"slash recovery");
            Press(549,Keys.Secondary);Press(600);
            Check(new AttackPose(s,680,0).Pull>.9f,"thrust pull");
            Press(725);
            var pierce=new AttackPose(s,725,0);
            Check(!pierce.Slash && pierce.Drive==1 && pierce.Trail==1 && Mathf.Approximately(pierce.Reach,2.25f),"thrust extension");
            Press(960);
            var retract=new AttackPose(s,960,0);
            Check(retract.Drive<.25f && retract.Trail==0 && retract.Reach<pierce.Reach,"thrust recovery");
            foreach(int delay in new[]{30,50,51})
            {
                s=new Katana(42);
                Press(0,Keys.Primary);
                s.Spirit=100;
                s.Recognize(Keys.Special,Keys.Special,600,c,2400);
                s.Recognize(Keys.Secondary,Keys.Secondary,600,c,2400+delay);
                s.Tick(600,c,Keys.None,Keys.Secondary,0,2460);
                Check(s.Attack.Id==(delay<=50 ? 100110 : 100106),"real-time chord "+delay);
                if(delay<=50)
                {
                    Press(850);
                    Check(s.State==Phase.Active && s.To>0 && s.PhaseEndMs==980,"first active sweep HUD");
                }
            }
            MapChecks(c);
            MotionChecks(c);
            AssistChecks(c);
            ThirdChecks(c);
            ProjectileChecks(c);
            BirdChecks(c);
            MonsterTableChecks(c);
            AttackRateChecks(c);
            ChallengeChecks(c);
            CombatChecks(c);
            Debug.Log("JIMI CHECKS PASSED");
        }

        static void SpaceChecks(TrainingConfig c)
        {
            var rules=CombatRules.Load(Resources.Load<TextAsset>("Combat").text);
            var player=new Runner{HalfWidth=18,Ceiling=15.3f};
            var camera=new ArenaCamera();
            foreach(var size in new[]{new Vector2(1600,900),new Vector2(1024,768),new Vector2(2560,1080)})
            foreach(int zoom in new[]{1000,1300,1600})
            foreach(int sign in new[]{-1,1})
            {
                player.Foot=new Vector2(sign*20,sign>0?18:0);
                player.Constrain();
                Check(Math.Abs(player.Foot.x-sign*17.7f)<.001 && player.Foot.y<=14.301f,"air wall");
                camera.Follow(player,rules,size,size,zoom,1);
                Vector2 half=size/(2*camera.Unit);
                Check(Math.Abs(camera.Center.x)<=Math.Max(0,18-half.x)+.001 &&
                    Math.Abs(camera.Center.y-7.65f)<=Math.Max(0,7.65f-half.y)+.001,"camera bounds");
                Check(Vector2.Distance(player.Foot,camera.WorldPoint(camera.ScreenPoint(player.Foot)))<.0001f,"mouse projection");
            }
            player=new Runner();
            for(int j=0;j<2;j++)
            {
                float start=player.Foot.y;
                for(int i=0;i<22;i++)player.Tick(c,(22*j+i)*BattleClock.StepMs,0,i==0,true,false,false,true,1);
                float expected=(j==0?c.JumpHeight:c.AirJumpHeight)*.001f;
                Check(Math.Abs(player.Foot.y-start-expected)<.02,"jump height "+j);
            }
            var katana=new Katana(2,rules){Spirit=100};
            player=new Runner();
            for(int i=0;i<3;i++)katana.Tick(katana.OpenMs,c,Keys.Assist,Keys.Assist,0);
            for(int i=0;i<90;i++)
            {
                double now=katana.StartMs+i*BattleClock.StepMs;
                katana.Tick(now,c,0,0,0);
                katana.MovePlayer(player,c,now,0,0);
            }
            Check(Math.Abs(player.Foot.x-1.2f)<.001,"stage displacement "+player.Foot.x);
        }

        static void MapChecks(TrainingConfig c)
        {
            var map=new ArenaMap();
            Check(map.Error(9,10.2f)==null && map.Ground(-5)==1,"default terrain");
            map.Terrain=new(){new(-2,0),new(2,2),new(4,0)};
            map.Decks=new(){new(-2,5,2),new(-2,3,2),new(-1,4,1)};
            map.Spawn=-1;
            var copy=JsonUtility.FromJson<ArenaMap>(JsonUtility.ToJson(map));
            Check(copy.Error(9,10.2f)==null && copy.Ground(copy.Spawn)==.5f,"custom map roundtrip");
            Check(copy.Support(0,4.5f,out int id)==4 && id==3,"unordered platform support");
            var p=new Runner{Map=copy,Foot=new Vector2(0,4.01f),Grounded=false,Velocity=Vector2.down*3};
            p.Tick(c,0,0,false,false,false,false,true,1);
            Check(p.Grounded && p.Floor==3 && p.Foot.y==4,"edited platform landing");
            for(int i=1;i<40;i++)p.Tick(c,i*BattleClock.StepMs,0,false,false,i==1,false,true,1);
            Check(p.Floor==2 && p.Foot.y==3,"drop to edited lower deck");
            var point=new Vector2(0,0);
            copy.Slide(ref point);
            Check(point.x<0 && Mathf.Abs(point.y-copy.Ground(point.x))<.001f,"ascending ramp slide");
            copy.Decks.Add(new Vector3(-3,1,3));
            Check(copy.Error(9,10.2f)!=null && map.Decks.Count==3,"reject buried platform and isolate draft");
        }

        static void MotionChecks(TrainingConfig c)
        {
            if(Application.isBatchMode)
            {
                var keyboard=InputSystem.AddDevice<Keyboard>();
                try
                {
                    var buttons=new[]{keyboard.wKey,keyboard.spaceKey};
                    var timeline=new InputTimeline();
                    var player=new Runner();
                    var sword=new Katana(2);
                    for(int i=0;i<2;i++)
                    {
                        InputState.Change(keyboard,new KeyboardState(Key.Space));
                        timeline.SyncJump(buttons,40*i);
                        timeline.SyncJump(buttons,40*i+1);
                        Check(timeline.Take(40*i+1,out var edge) && edge.Key==Keys.Jump && !timeline.Take(40*i+1,out _),"space press once");
                        sword.Tick(40*i,c,edge.Key,edge.Held,0);
                        sword.MovePlayer(player,c,40*i,edge.Key,edge.Held);
                        Check(player.Used==i+1 && player.Velocity.y>0,"space jump "+i);
                        InputState.Change(keyboard,new KeyboardState());
                        timeline.SyncJump(buttons,40*i+20);
                        Check(timeline.Take(40*i+20,out var up) && up.Held==0,"space release");
                    }
                    foreach(int source in new[]{0,1,2})
                    {
                        player=new Runner();sword=new Katana(2){Spirit=100};
                        var path=new BladePath();
                        void Tick(double t,Keys key)
                        {
                            var before=player.Foot;
                            sword.Tick(t,c,key,key,0);
                            sword.MovePlayer(player,c,t,key,key);
                            path.Record(sword,before,player.Foot);
                        }
                        Tick(0,Keys.Special);Tick(500,Keys.Special);Tick(551,0);
                        Tick(1120,Keys.Special);Tick(1171,0);Tick(2700,Keys.Special);Tick(2751,0);
                        Check(sword.Id==8,"roundslash before jump");
                        double start=sword.StartMs;
                        for(int j=1;j<=46;j++)Tick(start+j*BattleClock.StepMs,0);
                        Check(player.Foot.x>4.49f && Mathf.Abs(path.At(.5f,Vector2.zero).x-2.25f)<.01f,"world path midpoint");
                        double t=start+800;
                        if(source==2)timeline.SyncJump(buttons,t,true);
                        else
                        {
                            InputState.Change(keyboard,new KeyboardState(source==0?Key.Space:Key.W));
                            timeline.SyncJump(buttons,t);
                        }
                        Check(timeline.Take(t,out var jump) && jump.Key==Keys.Jump,"jump after roundslash "+source);
                        Tick(t,jump.Key);
                        Check(player.Used==1 && player.Velocity.y>0,"roundslash jump velocity "+source);
                        InputState.Change(keyboard,new KeyboardState());
                        timeline.SyncJump(buttons,t+20,false);
                        Check(timeline.Take(t+20,out var released) && released.Held==0,"release after roundslash");
                    }
                }
                finally { InputSystem.RemoveDevice(keyboard); }
            }
            Vector2 Dash(Vector2 start,float angle)
            {
                var runner=new Runner{Foot=start,Grounded=start.y==new ArenaMap().Ground(start.x)};
                var s=new Katana(2);
                s.Tick(0,c,Keys.Primary,Keys.Primary,angle);
                s.Tick(300,c,Keys.SheathA|Keys.SheathB,0,angle);
                s.Tick(660,c,Keys.Guard,Keys.Guard,angle);
                Check(s.Id==15,"dash start");
                for(int i=0;i<12;i++)
                {
                    double t=660+i*BattleClock.StepMs;
                    if(i!=0)s.Tick(t,c,0,0,angle);
                    s.MovePlayer(runner,c,t,0,0);
                }
                return runner.Foot;
            }
            var slide=Dash(Vector2.zero,-5);
            Check(Mathf.Abs(slide.x-6.75f*Mathf.Cos(5*Mathf.Deg2Rad))<.001f && slide.y==0,"shallow ground slide");
            var fall=Dash(Vector2.up,-30);
            Check(Mathf.Abs(fall.x-6.75f*Mathf.Cos(30*Mathf.Deg2Rad))<.001f && fall.y==0,"land mid dash");
            var wall=Dash(new Vector2(8.5f,0),30);
            Check(Mathf.Abs(wall.x-8.7f)<.001f && Mathf.Abs(wall.y-3.375f)<.001f,"wall slide");
            var ramp=Dash(new Vector2(-4.5f,.5f),-170);
            Check(ramp.x<-5 && Mathf.Abs(ramp.y-new ArenaMap().Ground(ramp.x))<.001f,"ramp tangent");
        }

        static void MonsterTableChecks(TrainingConfig c)
        {
            string source=Resources.Load<TextAsset>("Combat").text;
            var rules=CombatRules.Load(source);
            Array.Reverse(rules.Monsters);
            Array.Reverse(rules.BossActions);
            Array.Reverse(rules.Combos);
            rules.Monster(2001).MaxHP=4321;
            rules.Monster(2001).SoloWaitMs=0;
            var row=rules.Combo(2001,1);
            row.First=rules.MoveFor(2001,"Phones").ActionId;
            row.Second=rules.MoveFor(2001,"Dive").ActionId;
            row.Third=row.Fourth=row.Fifth=row.Sixth=0;
            rules.MoveFor(row.First).StartupMs=321;
            var player=new Runner();
            var sword=new Katana(1){Bounds=player,Body=new Defense(c),Rules=rules};
            var fight=new Challenge(1,player,sword,new System.Collections.Generic.List<Projectile>(),1);
            var hits=new System.Collections.Generic.List<Strike>();
            fight.Step(0,Vector2.zero,Vector2.zero,hits);
            var bird=fight.Actors[0];
            Check(bird.Max==4321 && bird.Move.StartupMs==321,"monster IDs and explicit zero");
            fight.Rules=CombatRules.Load(source);
            fight.Step(100,Vector2.zero,Vector2.zero,hits);
            Check(bird.Rules==rules && bird.Move.StartupMs==321 && bird.Max==4321,"active combo snapshot");
            fight.Step(bird.Until+1,Vector2.zero,Vector2.zero,hits);
            Check(bird.Rules==fight.Rules && bird.Action==Challenge.Act.Dive && bird.Max==4321,"next action reload");
            row.First=rules.MoveFor(2002,"Bite").ActionId;
            bool rejected=false;
            rules.CheckMonsters((record,key,message)=>{if(record==row && key=="First")rejected=true;});
            Check(rejected,"cross-owner AI rejected");
        }

        static void AttackRateChecks(TrainingConfig c)
        {
            double Cycle(int mode,int rate)
            {
                var player=new Runner{HalfWidth=18};
                var sword=new Katana(1){Bounds=player,Body=new Defense(c)};
                sword.Body.SafeUntilMs=999999;
                sword.Rules.BossAttackRate=rate;
                var fight=new Challenge(mode,player,sword,new System.Collections.Generic.List<Projectile>(),7);
                var boss=fight.Actors[0];
                var hits=new System.Collections.Generic.List<Strike>();
                double start=-1;
                for(int i=0;i<3600;i++)
                {
                    hits.Clear();
                    double now=i*BattleClock.StepMs;
                    fight.Step(now,Vector2.up,Vector2.up,hits);
                    if(boss.Count==1 && start<0)start=now;
                    if(boss.Count==2)return now-start;
                }
                throw new Exception("No second attack");
            }
            for(int mode=1;mode<=2;mode++)
            {
                double rate=Cycle(mode,1000)/Cycle(mode,300);
                Debug.Log("JIMI BOSS RATE "+mode+" "+rate);
                Check(Math.Abs(rate-.3)<.015,"30 percent cycle");
            }
        }

        static void ChallengeChecks(TrainingConfig c)
        {
            var shots=new System.Collections.Generic.List<Projectile>();
            var hits=new System.Collections.Generic.List<Strike>();
            var player=new Runner{HalfWidth=18};
            var sword=new Katana(1){Bounds=player,Body=new Defense(c)};
            var body=sword.Body;
            var fight=new Challenge(3,player,sword,shots,1);
            var a=fight.Actors[0];var b=fight.Actors[1];
            Check(a.Max==9000 && b.Max==11000,"split HP");
            a.Body.Total=2969;b.Body.Total=3629;
            fight.Finish();
            Check(!a.Disabled && !b.Disabled,"below 33 percent");
            a.Body.Total=2970;b.Body.Total=3630;
            fight.Finish();
            Check(a.Disabled && b.Disabled && a.Gauge==0,"independent 33 percent");
            a.Body.Total=5500;
            fight.Finish();
            Check(!a.Hot && a.Gauge==0,"break defers phase");
            body.HP=10;fight.Heal(true,false,false,false);
            Check(fight.Drinking,"drink lock");
            fight.Heal(false,true,false,false);
            Check(body.HP==body.MaxHP && fight.Full==1,"instant potion");
            body.HP=0;fight.Finish();fight.Heal(false,false,false,true);
            Check(body.HP>0 && fight.Items==0 && fight.Natural==3,"manual revive");
            body.HP=0;fight.Finish();
            for(int i=0;i<151;i++)fight.Heal(false,false,true,false);
            Check(body.HP>0 && fight.Natural==2,"natural revive");
            body.SafeUntilMs=999999;
            var seen=new System.Collections.Generic.HashSet<Challenge.Act>();
            for(int i=0;i<36000;i++)
            {
                hits.Clear();var hero=new Vector2(Mathf.Sin(i*.007f)*6,.5f);
                sword.Origin=hero;
                fight.Step(i*BattleClock.StepMs,hero,hero,hits);
                seen.Add(a.Action);seen.Add(b.Action);
                Check(shots.Count<500 && fight.Zones.Count<80 && Mathf.Abs(a.Pos.x)<=18,"encounter bounds");
            }
            Check(a.Hot && fight.Advanced && fight.Links>=3 && seen.Contains(Challenge.Act.Exhaust) &&
                seen.Contains(Challenge.Act.Bite) && seen.Contains(Challenge.Act.Slam),"extended fight "+fight.Links);
            b.Action=Challenge.Act.Wait;a.Body.Total=a.Max;fight.Finish();
            Check(a.Dead && b.Solo && !b.Hot,"survivor");
            b.Body.Total=b.Max;body.HP=0;fight.Finish();
            Check(fight.Status==Challenge.Result.Victory && shots.Count==0 && fight.Zones.Count==0,"simultaneous victory");
            fight.Step(fight.WonMs+2200,heroAtRest(),heroAtRest(),hits);
            Check(fight.Status==Challenge.Result.Complete,"results delay");
            Vector2 heroAtRest()=>Vector2.up*.5f;
            // A live partner keeps already scheduled attacks after an owner's death.
            var next=new Challenge(3,player,sword,shots,4);
            var owner=next.Actors[0];
            shots.Add(Projectile.Plan(1,Vector2.up*4,heroAtRest(),sword.Rules,0,500));
            owner.Body.Total=owner.Max;
            next.Finish();
            Check(shots.Count==1 && next.Status==Challenge.Result.Active,"solo death retains delayed shot");
            shots.Clear();
            var test=new Challenge(2,player,sword,shots,8);
            test.Natural=test.Items=0;body.HP=0;test.Finish();
            Check(test.Status==Challenge.Result.Lost,"exhausted lives");
            body.HP=body.MaxHP;body.SafeUntilMs=999999;
            test=new Challenge(2,player,sword,shots,9);
            var dog=test.Actors[0];
            dog.Body.Total=dog.Max/2;
            test.Finish();
            seen.Clear();
            for(int i=0;i<2400;i++)
            {
                hits.Clear();
                sword.Origin=heroAtRest();
                test.Step(i*BattleClock.StepMs,sword.Origin,sword.Origin,hits);
                seen.Add(dog.Action);
            }
            Check(dog.Hot && seen.Contains(Challenge.Act.Exhaust) && seen.Contains(Challenge.Act.Roar),"hound hunt");
            Check(body.HP==body.MaxHP,"revive immunity");
            shots.Clear();
            var restart=new Challenge(1,player,sword,shots,10);
            Check(restart.Full==2 && restart.Items==1 && restart.Natural==3,"fresh stock");
        }

        static void BirdChecks(TrainingConfig c)
        {
            var rules=new Katana(3).Rules;
            var player=new Runner();
            var bird=new BirdTrial(player,rules);
            var shots=new System.Collections.Generic.List<Projectile>();
            var incoming=new System.Collections.Generic.List<Strike>();
            var hero=Vector2.up*.5f;
            void Step(double t)=>bird.Step(t,player,hero,hero,rules,shots,incoming);
            Step(700);
            Step(1300);
            hero+=Vector2.right;
            for(int i=1;i<5;i++)Step(1300+250*i);
            Check(shots.Count==10 && shots[0].Velocity!=shots[1].Velocity,"phones retarget");
            hero-=Vector2.right;
            Step(2800);
            Check(shots.Count==16 && Mathf.Abs(Vector2.Angle(shots[5].Velocity,shots[10].Velocity)-10)<.01f,"interleaved fans");
            Step(4000);Step(5500);
            Check(shots.Count==22 && shots[16].MoveMs==6500 && shots[21].MoveMs==7500,"swab timeline");
            Step(6150);
            for(int i=1;i<=40;i++)Step(6150+i*BattleClock.StepMs);
            Check(bird.State==BirdTrial.Phase.Recover && incoming.Count==1,"dive stops once");
            var sword=new Katana(1){Bounds=player,Body=new Defense(c),Origin=hero};
            var swab=shots[16];
            var start=swab.Position;
            swab.Advance(6499,sword,hero,incoming);
            Check(swab.Position==start,"swab holds");
            swab.Advance(6500,sword,hero-Vector2.right*3,incoming);
            Check(Vector2.Angle(swab.Velocity,hero-Vector2.right*3-start)<.1f,"swab retargets");
            bird=new BirdTrial(player,rules);
            shots.Clear();incoming.Clear();
            Step(700);
            for(int i=0;i<5;i++)Step(1300+250*i);
            Step(2800);Step(4000);Step(5500);
            hero+=Vector2.right*6;
            Step(6150);
            for(int i=1;i<=40;i++)Step(6150+i*BattleClock.StepMs);
            Check(bird.Stuck && incoming.Count==0,"missed dive sticks");
            hero=sword.Origin;
            shots.Clear();
            Projectile.Emit(shots,rules,3005,1,Vector2.up*5,Vector2.right,0);
            var parent=shots[0];
            parent.Advance(0,sword,hero,incoming);
            Check(parent.Velocity.y<0 && Vector2.Angle(parent.Velocity,Vector2.right)<2,"limited tracking");
            parent.Split(799,shots);
            Check(shots.Count==1,"no premature split");
            parent.Split(800,shots);parent.Split(801,shots);
            Check(shots.Count==4 && parent.Consumed && shots[1].Depth==1,"one split");
            rules.MaxActiveProjectiles=4;
            Check(!Projectile.Emit(shots,rules,3001,1,hero,Vector2.up,0) && shots.Count==4,"keep active at limit");
            shots.Clear();rules.MaxProjectilesPerSpawn=2;
            Check(!Projectile.Emit(shots,rules,3006,1,hero,Vector2.up,0),"atomic spawn limit");
            rules.MaxSplitDepth=0;
            Check(!Projectile.Emit(shots,rules,3001,1,hero,Vector2.up,0,0,1),"depth limit");
        }

        static void ProjectileChecks(TrainingConfig c)
        {
            var origin=Vector2.up*.5f;
            var s=new Katana(7){Origin=origin,Bounds=new Runner(),Body=new Defense(c)};
            var hits=new System.Collections.Generic.List<Strike>();
            var rules=s.Rules;
            Projectile Shot(float x)=>Projectile.Plan(1,origin+Vector2.right*x,origin,rules,0,0);
            void Tick(Projectile shot,double now)
            {
                hits.Clear();
                shot.Advance(now,s,origin,hits);
                s.Body.Receive(now,origin,0,s,hits);
            }
            var slow=Shot(.4f);
            s.Body.ProtectionEnd=100;
            Tick(slow,99);Tick(slow,101);
            Check(!slow.Consumed && s.Body.HP==c.MaxHP,"protection overlap");
            slow.Position=origin+Vector2.right;
            slow.Velocity=Vector2.left*120;
            Tick(slow,120);
            Check(slow.Consumed && s.Body.HP<c.MaxHP,"fast reentry");
            var delayed=Projectile.Plan(1,origin+Vector2.right,origin,rules,0,300,100,200);
            Tick(delayed,299);Tick(delayed,399);
            Check(delayed.Position.x==1 && !delayed.Consumed,"pending move delay");
            Tick(delayed,400);
            Check(delayed.Position.x<1 && hits.Count==0,"independent movement");
            var snapshot=delayed.Damage;
            s.Rules=new Katana(8).Rules;
            s.Rules.TestDamage++;
            Check(delayed.Damage==snapshot && delayed.Damage!=s.Rules.TestDamage,"pending uses release damage");
            var outside=Shot(s.Bounds.HalfWidth+rules.CleanupMargin*.001f+1);
            Tick(outside,401);
            Check(outside.Consumed,"forced cleanup");
            var expired=Shot(1);
            Tick(expired,3000);
            Check(expired.Consumed && hits.Count==0,"life end");
            foreach(int mode in new[]{0,1,2,3})
            {
                s=new Katana(7){Origin=origin,Bounds=new Runner(),Body=new Defense(c)};
                if(mode==3)s.Body.Dodge(0,1);
                else s.Body.Block(0,true);
                if(mode==2)s.Body.Stamina=1;
                var shot=Shot(.5f);
                Tick(shot,mode==0 || mode==3?50:200);
                Check(mode==3?!shot.Consumed && s.Body.PerfectEnd>0:shot.Consumed &&
                    s.Body.Result==(mode==0?"Perfect guard":mode==1?"Blocked":"Guard break"),"projectile defense "+mode);
            }
            var map=new ArenaMap();
            Check(Projectile.GroundTime(map,new Vector2(-3,1),Vector2.left*4,.1f)<1,"ramp intercept");
            Check(Projectile.GroundTime(map,new Vector2(5,5),Vector2.down*4,.1f)>1,"platform pass");
            var camera=new ArenaCamera{Pixels=new Vector2(800,600),Unit=50,Center=Vector2.one};
            Check(Projectile.Source(ShotOrigin.ScreenEdge,origin,origin,Vector2.zero,s.Bounds,camera)==new Vector2(1,7),"screen edge");
            Check(Projectile.Source(ShotOrigin.ArenaEdge,origin,origin,Vector2.zero,s.Bounds,camera).y==s.Bounds.Ceiling,"arena edge");
            s=new Katana(7){Origin=origin,Bounds=new Runner(),Spirit=100};
            s.Tick(0,c,Keys.Primary,Keys.Primary,0);
            s.Tick(600,c,Keys.Primary,Keys.Primary,0);
            s.Tick(s.OpenMs,c,Keys.Primary,Keys.Primary,0);
            Check(s.Id==5,"reflect setup");
            s.From=.5f;s.To=.501f;
            var fast=Shot(4);fast.Velocity=Vector2.left*360;
            Tick(fast,1500);
            Check(fast.Consumed && s.Waves.Count==1 && s.Waves[0].Center.x>2 && hits.Count==0,"blade first");
            float spirit=s.Spirit;
            var far=new TrainingTarget(1,6);
            var near=new TrainingTarget(2,4);
            s.ResolveAll(1500,origin,c,new[]{far,near});
            Check(near.Hits==1 && far.Hits==0 && s.Waves.Count==0 && s.Spirit==spirit,"reflection first target no gain");
            var tie=Shot(.3f);
            Tick(tie,1501);
            Check(tie.Consumed && s.Waves.Count==1 && hits.Count==0,"blade tie");
            var back=Shot(-2);back.Velocity=Vector2.right*240;
            Tick(back,1502);
            Check(back.Consumed && hits.Count==1 && s.Waves.Count==1,"body first");
        }

        static void ThirdChecks(TrainingConfig c)
        {
            var sword=new Katana(9){Spirit=80};
            var pair=new[]{new TrainingTarget(1,.8f),new TrainingTarget(2,.9f)};
            void Tick(double t,Keys key=0)
            {
                sword.Tick(t,c,key,key,0);
                sword.ResolveAll(t,Vector2.up*.55f,c,pair);
            }
            foreach(int remaining in new[]{70,52,44})
            {
                Tick(sword.OpenMs,Keys.Assist);
                for(double t=sword.StartMs+BattleClock.StepMs;t<sword.OpenMs-.01;t+=BattleClock.StepMs)Tick(t);
                Check(sword.Spirit==remaining,"shared blade refund "+remaining+" got "+sword.Spirit);
            }
            Check(sword.Hits==24,"two targets, twelve contacts each "+sword.Hits);
            Tick(sword.OpenMs,Keys.Assist);
            Check(sword.Id==8 && sword.Spirit==0,"assist finisher");
            pair=new[]{new TrainingTarget(1,5f)};
            sword=new Katana(9){Spirit=80};
            for(int i=0;i<3;i++)
            {
                Tick(sword.OpenMs,Keys.Assist);
                for(double t=sword.StartMs+BattleClock.StepMs;t<sword.OpenMs-.01;t+=BattleClock.StepMs)Tick(t);
            }
            Check(sword.Hits==6 && sword.Spirit==20,"waves never refund");
            Tick(sword.OpenMs,Keys.Assist);
            Check(sword.Id==16,"insufficient after waves");
            foreach(var key in new[]{Keys.Foresight,Keys.Sheathe})
            {
                sword=new Katana(9){Spirit=100};
                for(int i=0;i<3;i++)Tick(sword.OpenMs,Keys.Assist);
                double start=sword.StartMs;
                Tick(start+200);Tick(start+450,key);
                Check(sword.Id==(key==Keys.Foresight?10:11),"between cuts");
                Tick(start+1100);
                Check(sword.Id!=16,"abandoned cuts");
            }
        }

        static void AssistChecks(TrainingConfig c)
        {
            var events=new InputTimeline();
            events.Record(13,0,true,1);events.Record(13,0,true,2);
            Check(events.Take(2,out var edge) && edge.Key==Keys.Assist && !events.Take(2,out _),"one assist edge");
            var s=new Katana(2);
            void Press(double t,Keys key=Keys.Assist,Keys held=0)=>s.Tick(t,c,key,key|held,0);
            var dummy=new TrainingTarget(1,.9f);
            for(int i=0;i<9;i++)
            {
                Press(s.OpenMs);
                Check(s.Id==(i==0?1:i%2==1?2:3),"assist light route "+i);
                double t=s.ActiveMs+s.Attack.ActiveMs*.5;
                Press(t,0);
                s.Resolve(t,Vector2.up*.5f,Training.Radius,c,dummy);
            }
            Check(s.Spirit==84,"light loop gain");
            Press(s.OpenMs);Check(s.Id==6 && s.Spirit==69,"open spirit chain");
            Press(s.OpenMs);Check(s.Id==7 && s.Spirit==44,"continue spirit chain");
            Press(s.OpenMs);Check(s.Id==16 && s.Spirit==24,"third cut cost");
            Press(s.OpenMs);Check(s.Id==16,"miss cannot finish");
            Press(s.EndMs-10);Press(s.EndMs+1,0);Check(s.Id==0 && !s.AssistQueued,"wait for neutral");

            s=new Katana(2){Spirit=79};Press(0);Press(s.OpenMs,0,Keys.Assist);
            Check(s.Id==1 && s.Spirit==79,"hold and miss");
            Press(600);Check(s.Id==2,"miss keeps light route");
            Press(s.OpenMs-100);s.Spirit=80;Press(s.OpenMs,0);
            Check(s.Id==6,"choose at link time");
            s.Spirit=24;Press(s.OpenMs);Check(s.Id==6,"check current cost");
            s.Spirit=25;Press(s.OpenMs+10,0);Check(s.Id==7,"remaining cost paid");
            s.Spirit=20;Press(s.OpenMs);Check(s.Id==16 && s.Spirit==0,"third exact");
            s.Spirit=39;Press(s.OpenMs);Check(s.Id==16,"no free finisher");
            s.Spirit=40;Press(s.OpenMs+10,0);Check(s.Id==8,"exact finisher cost");

            s=new Katana(2){Spirit=80};s.Rules.AssistStart++;
            Press(0);Check(s.Id==1,"cost from table");
            s=new Katana(2){Spirit=100};s.SetLevel(3,0);
            Press(0);Check(s.Id==1,"full level opener");
            Press(s.OpenMs);Check(s.Id==4,"full level steel");
            Press(s.OpenMs);Check(s.Id==5 && s.Level==3,"reserve levels");
            s=new Katana(2){Spirit=1};Press(0);Press(300,Keys.Foresight);
            s.Counter(320);s.Spirit=40;Press(s.RecoveryMs);Check(s.Id==8,"counter link");

            s=new Katana(2);Press(0);s.Spirit=100;Press(480);Press(500,Keys.Secondary);
            Press(510);Press(570,0);Check(s.Id==2,"manual beats assist during chord wait");
            s=new Katana(2);Press(0);Press(480);
            Check(s.AssistQueued,"early assist");
            s.Body.BonusArmor=2;
            s.Body.Receive(490,Vector2.zero,0,s,new(){new Strike(50,Vector2.right)});
            Check(!s.AssistQueued,"armored hit cancels assist");
            s=new Katana(2);Press(0);Press(400);Press(570,0);
            Check(s.Id==1 && !s.AssistQueued,"assist expires");
            Press(600,Keys.Assist|Keys.Sheathe);Press(s.ActiveMs,Keys.Assist);
            Check(s.Id==11 && !s.AssistQueued,"manual sheath and no automatic mark");
        }

        static void CombatChecks(TrainingConfig c)
        {
            const Keys l=Keys.Primary,r=Keys.Secondary,k=Keys.Special,shift=Keys.Dodge|Keys.SheathB,hold=k|Keys.SheathA;
            var s=new Katana(1);
            var point=new Vector2(0,.5f);
            var jumper=new Runner();
            var target=new TrainingTarget(1,.8f);
            var targets=new[]{target};
            void Step(double t,Keys down=0,Keys held=0)
            {
                s.Origin=point;s.Cursor=target.Center;
                s.Tick(t,c,down,held|down,0);
                if(s.Id==13)s.MovePlayer(jumper,c,t,down,held|down);
                s.ResolveAll(t,point,c,targets);
            }
            void Begin()
            {
                s=new Katana(2){Spirit=100};s.SetLevel(3,0);Step(0,l);
            }
            void Sheathe()
            {
                Begin();Step(300,hold|shift);Check(s.Id==11,"sheathe");
                Step(660,0,hold);Check(s.Id==11,"held C");
            }
            // Scheme A aliases follow exactly the original route and resource gates.
            const Keys q=Keys.Foresight,v=Keys.Sheathe;
            s=new Katana(2){Spirit=100};Step(0,q);Step(50,v);
            Check(s.Id==0,"no neutral aliases");
            Begin();s.Spirit=0;Step(300,q);Check(s.Id==1 && s.Buffered==10,"Q respects cost");
            Begin();Step(300,q);Check(s.Id==10 && s.Spirit==0,"Q foresight");
            Begin();Step(300,v);Step(660);Check(s.Id==11,"V sheathe");
            Step(700,r);Step(750);Check(s.Id==11,"right waits for C");
            Step(751);Check(s.Id==15,"right iai");
            Sheathe();Step(700,k);Step(751);Check(s.Id==15,"single C iai");
            Sheathe();Step(700,r);Step(730,k);Check(s.Id==11 && s.Marks.Count==1,"right then C");
            Step(850,l);Step(880,k);Check(s.Id==13 && s.Marks.Count==1,"left then C");
            Sheathe();Step(700,l,hold);Step(760);Check(s.Id==11 && s.Marks.Count==0,"no mark no fallback");
            Sheathe();Step(700,r,hold);Step(820,r,hold);Step(940,r,hold);Step(990,l,hold);
            Check(s.Id==13 && s.Marks.Count==3,"held C right right right left");
            Begin();Step(600,l);Check(s.Id==4,"left steel");Step(s.OpenMs,l);Check(s.Id==5,"left spin");
            Begin();s.Spirit=9;Step(600,l);Step(s.OpenMs,l);Check(s.Id==4,"spin still costs 10");
            s=new Katana(2);Step(0,r);Step(450,r);Step(501);
            Check(s.Id==3,"right rise");Step(s.OpenMs,r);Step(s.OpenMs+51);Check(s.Id==2,"right thrust loop");
            s=new Katana(2){Spirit=61};s.SetLevel(3,0);Step(0,k);Step(500,k);Step(551);Step(1120,k);Step(1171);Step(s.OpenMs,l);
            Check(s.Id==9 && s.Level==2,"left blue flurry");
            Check(s.RecoveryMs-s.ActiveMs==120,"one blue interval");
            Begin();Step(300,q);s.Counter(420);Check(!s.Success,"foresight exclusive end");
            Sheathe();Step(700,Keys.Guard);s.Counter(879);Check(s.Success,"iai 179");
            Sheathe();Step(700,Keys.Guard);s.Counter(880);Check(!s.Success,"iai exclusive end");
            s=new Katana(2){Spirit=80};s.SetLevel(3,0);Step(0,k);Step(500,k);Step(551);Step(1120,k|l|r);
            Check(s.Id==10,"foresight beats blue");
            Begin();Step(600,shift);Step(610,hold,shift);Check(s.Body.Rolling(611) && s.Id==0,"shift first");
            Begin();Step(600,hold|shift|r);Check(s.Id==10,"foresight wins");
            s.Body.Receive(620,point,0,s,new(){new Strike(50,Vector2.right){Virtual=true}});
            Step(630,k);Step(690);Step(850);Step(867);Step(884);Step(981);
            Check(s.Id==8 && s.Spirit==0,"early foresight followup");
            Begin();Step(600,l|r);Check(s.Id==4,"steel");Step(s.OpenMs,k);Step(s.OpenMs+51);Check(s.Id==5,"spin");
            s.Reflect(point,Vector2.left);Step(s.StartMs+20);
            Check(s.Waves.Count==1 && s.Waves[0].Reflected && s.Waves[0].Center.x>0,"reverse projectile");
            Begin();Step(400,r);Step(456,Keys.Guard);Step(470);Step(701);
            Check(s.Id==0 && s.Buffered==0 && s.Pending==0,"guard clears thrust");
            Sheathe();Step(700,r,hold);Step(760,0,hold);Step(30100);
            Check(s.Level==2 && s.LevelEndMs==75000,"natural level drop");
            Begin();Step(600,r);Step(651);Step(s.OpenMs,l);Check(s.Id==3,"rise");
            c.HelmDelayMs=300;
            Sheathe();Step(700,k,r);Step(751,0,k|r);Step(755,l,k|r);
            Check(s.Id==13 && s.Marks.Count==1,"held right then mark then release");
            Step(s.HelmPeakMs);
            Check(!jumper.Grounded && jumper.Foot.y>2 && s.Columns.Count==0 && s.Level==3,"helm rise without consuming marks");
            Check(new AttackPose(s,s.HelmPeakMs,0).Angle>90,"helm raised blade");
            Step(1120);
            Check(jumper.Foot.y>0 && jumper.Foot.y<s.HelmPeakY && Mathf.Abs(new AttackPose(s,1120,0).Angle)<.01f &&
                s.Hits==0 && s.Marks.Count==1,"helm horizontal descent");
            Step(1176);
            Check(jumper.Grounded && jumper.Foot.y==0 && s.Hits==0 && s.Level==3,"helm landed, no early hit");
            Step(1475);
            Check(s.Marks.Count==1 && s.Hits==0 && new AttackPose(s,1475,0).Trail==0,"299ms hold");
            Step(1476);
            Check(s.Columns.Count==1 && s.Hits==0 && s.HelmFlashMs==1476,"300ms column and flash");
            Step(1525);Check(s.Hits==0 && s.Columns[0].Recorded.Count==0,"no hit in sweep");
            for(int i=0;i<5;i++)
            {
                Step(1526+i*80);
                Check(s.Hits==i+1 && s.Columns[0].Sent==i+1,"stationary pulse "+i);
            }
            Check(s.Level==2 && s.Hits==5,"one mark from three levels");
            Sheathe();Step(700,r,hold);Step(751,0,hold);Step(755,l,k);Step(950);
            s.Interrupt(960);Step(1200);
            Check(s.Level==2 && s.Marks.Count==0 && s.Hits==0,"helm interrupted before landing");
            Sheathe();Step(700,r,hold);Step(751,0,hold);Step(755,l,k);Step(1176);
            s.Interrupt(1250);Step(1500);
            Check(s.Level==2 && s.Hits==0 && s.Columns.Count==0,"interrupted in landing delay");
            Sheathe();Step(700,r,hold);Step(751,0,hold);Step(755,l,k);
            s.LevelEndMs=855;Step(1176);Step(1476);
            Check(s.Level==1 && s.Columns.Count==1 && s.Columns[0].Level==3,"free level decays, snapshot held");
            s.Interrupt(1477);Step(1526);
            Check(s.Level==1 && s.Hits==1,"no second payment");
            c.HelmDelayMs=0;
            point=new Vector2(5,3.5f);
            Sheathe();Step(700,r,hold);Step(751,0,hold);Step(755,l,k);Step(1176);
            Check(!jumper.Grounded && s.Hits==0 && s.ActiveMs>1176,"air helm waits for floor");
            Step(s.ActiveMs+1);
            Check(jumper.Grounded && jumper.Floor==1 && jumper.Foot.y==2 && s.Hits==0,"helm lands on deck");
            Step(s.HelmFlashMs+Katana.SweepMs);
            Check(s.Hits==1,"deck sweep reaches bottom");
            c.HelmDelayMs=300;
            point=new Vector2(0,.5f);
            Sheathe();Step(700,Keys.Guard);Check(s.Id==15 && !s.Body.Guarding,"instant iai");
            s.ResolveAll(700,new Vector2(1,.55f),c,targets);s.Counter(710);
            s.Origin=new Vector2(1,.55f);
            s.Tick(800,c,0,0,0);
            s.ResolveAll(800,new Vector2(4.5f,.55f),c,targets);
            Step(900);Step(1399);
            Check(s.Impacts.Active.Count==0 && s.Hits==0,"no early iai burst");
            Step(1400);
            int crosses=0;
            foreach(var effect in s.Impacts.Active)
                if(effect.Type==ImpactEffects.Kind.Cross)crosses++;
            Check(s.Hits==1 && crosses>=16 && s.Impacts.Active.Count==crosses+1,"successful iai path and one hit");
            Step(1700);Check(s.Impacts.Active.Count==0,"effects expire");
            Sheathe();Step(700,Keys.Guard);s.ResolveAll(700,new Vector2(1,.55f),c,targets);Step(1401);
            Check(s.Hits==1 && s.Impacts.Active.Count==1 && s.Impacts.Active[0].Type==ImpactEffects.Kind.Slash,"failed iai no crosses");
            Sheathe();Step(700,l);Step(751);Step(850);
            Check(s.Id==14 && s.BuffEndMs>0,"iai buff");
            Sheathe();Step(700,l,hold);Step(730,r,hold|l);Step(790);
            Check(s.Id==11 && s.Marks.Count==0,"empty triple");
            for(int i=0;i<3;i++){Step(800+i*120,r,hold);Step(855+i*120,0,hold);}
            Check(s.Marks.Count==3,"three marks");
            Step(1230,l|r,hold);
            Check(s.Id==13 && s.Marks.Count==3 && s.Level==3,"triple priority");
            s.LevelEndMs=1330;Step(1651);Check(s.Level==3,"reserve three");Step(1951);s.Interrupt(1952);
            Step(2000);Check(s.Hits==0,"interrupted sweep persists");
            for(int i=0;i<7;i++)
            {
                Step(2001+i*80);
                Check(s.Hits==3*(i+1) && s.Columns.Count==3 && s.Columns[0].Sent==i+1,"seven stationary pulses");
                Check(s.Impacts.Active.Count==(i==0?3:6),"independent overlapping slashes");
            }
            Check(s.Hits==21 && s.Level==0,"overlap persists");
            Step(2610);Check(s.Columns.Count==0,"column fade complete");
            var feedback=new ImpactEffects();
            foreach(var type in new[]{"Slash","Pierce","Blunt","None"})feedback.Contact(0,point,type,25,true);
            Check(feedback.Active.Count==3 && feedback.Active[0].Angle>=0 && feedback.Active[0].Angle<360 &&
                feedback.Active[1].Type==ImpactEffects.Kind.Pierce && feedback.Active[1].Angle==25 &&
                feedback.Active[2].Type==ImpactEffects.Kind.Blunt,"physical effect mapping");
            foreach(int initial in new[]{79,80,100})
            {
                s=new Katana(3){Spirit=initial};
                Step(0,k);Step(500,k);Step(551);
                Check(s.Id==7 && s.Spirit==initial-40,"spirit chain cost");
                Step(1120,k);Step(1171);
                Check(s.Id==16 && s.Spirit==initial-60,"third cost");
                Step(2700,k);Step(2751);
                Check(initial<100 ? s.Id==16 : s.Id==8 && s.Spirit==0,"spin threshold "+initial);
            }
            s=new Katana(3){Spirit=100};s.SetLevel(3,0);Step(0,k);
            Check(s.Id==6 && s.Spirit==85,"spirit one");
            Step(500,k);Step(551);Check(s.Id==7 && s.Spirit==60,"spirit two");
            for(int i=0;i<12;i++)Step(701+i*BattleClock.StepMs);
            Check(s.Hits==4,"four contacts");
            Step(1120,l|r);Check(s.Id==7,"no blue skip");
            Step(1171);Step(1190,k);Step(1241);Step(s.OpenMs,l|r);Check(s.Id==9 && s.Level==2 && s.Spirit==0,"blue");
            var b=s.Body;
            s.Interrupt(1200);b.Block(1200,true);b.Stamina=40;
            var hits=new System.Collections.Generic.List<Strike>{new(81,Vector2.right),new(80,Vector2.right)};
            b.Receive(1250,point,0,s,hits);Check(b.HP==325 && b.Stamina==60,"precise batch");
            b.Receive(1400,point,0,s,hits);Check(b.HP==284 && b.ProtectionEnd==0,"guard batch");
            b.Receive(1410,point,0,s,hits);Check(b.HP==203 && b.Stamina==0 && b.StunEnd==2010,"break batch");
            b.Stamina=100;b.Dodge(2200,1);b.Receive(2300,point,0,s,hits);
            Check(b.PerfectEnd==7300 && !b.Dodge(2699,1) && b.Dodge(2700,1),"roll timing");
        }

        [MenuItem("Jimi/Build training")]
        public static void Build()=>BuildWindows(true);

        [MenuItem("Jimi/Build playtest")]
        public static void BuildPlaytest()=>BuildWindows(false);

        static void BuildWindows(bool development)
        {
            Run();
            string path=Path.GetFullPath(development?"../Builds/Training/Jimi.exe":"../Builds/Playtest/Jimi.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/SampleScene.unity"},path,
                BuildTarget.StandaloneWindows64,development?BuildOptions.Development:BuildOptions.None);
            Check(report.summary.result==BuildResult.Succeeded,"Windows x64");
            Debug.Log("JIMI BUILD PASSED "+path);
        }
    }
}
