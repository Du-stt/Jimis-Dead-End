using System;
using System.IO;
using UnityEditor;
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
            foreach(int fps in new[]{30,60,144})
            {
                var clock = new BattleClock();
                int steps=0;
                for(int i=0;i<fps;i++)steps+=clock.Advance(1000d/fps,1,false,false);
                Check(steps==60 && clock.Advance(500,1,true,false)==0 && clock.Advance(500,1,true,true)==1
                    && clock.Advance(1,1,false,false)==0,"clock "+fps);
            }
            var json=File.ReadAllText(Training.ConfigPath);
            Training.Parse(json); // User tuning must not change regression expectations.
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
            Check(s.Attack.Id==100102 && s.Snapshot.ATK==300,"cross return");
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
            Press(600,Keys.Secondary,Keys.Special);
            Check(s.Attack.Id==100102,"preheld");
            c.Actions[1].Cost=20;
            s=new Katana(42);
            Press(0,Keys.Primary);
            Press(600,Keys.Secondary,Keys.Special);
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
            Press(500);
            var recover=new AttackPose(s,500,0);
            Check(stop.Angle==-60 && recover.Angle>stop.Angle && recover.Drive<stop.Drive,"slash recovery");
            Press(600,Keys.Secondary,Keys.Special);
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
                s.Recognize(Keys.Special,Keys.Special,600,c,2400);
                s.Recognize(Keys.Secondary,Keys.Secondary,600,c,2400+delay);
                s.Tick(600,c,Keys.None,Keys.Secondary,0,2460);
                Check(s.Attack.Id==(delay<=50 ? 100102 : 100101),"real-time chord "+delay);
                if(delay<=50)
                {
                    Press(683);
                    Check(s.State==Phase.Active && s.To>0 && s.PhaseEndMs==790,"first active sweep HUD");
                }
            }
            Debug.Log("JIMI CHECKS PASSED");
        }

        [MenuItem("Jimi/Build training")]
        public static void Build()
        {
            Run();
            string path=Path.GetFullPath("../Builds/Training/Jimi.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/SampleScene.unity"},path,
                BuildTarget.StandaloneWindows64,BuildOptions.Development);
            Check(report.summary.result==BuildResult.Succeeded,"Windows x64");
            Debug.Log("JIMI BUILD PASSED "+path);
        }
    }
}
