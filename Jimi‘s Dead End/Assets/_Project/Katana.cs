using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public enum Phase { Idle, Startup, Active, Recovery, Link }
    [Flags] public enum Keys { None=0, Left=1, Right=2, Jump=4, Drop=8, Primary=16, Secondary=32, Special=64, Guard=128, Dodge=256, SheathA=512, SheathB=1024, Foresight=2048, Sheathe=4096, Assist=8192 }

    public sealed partial class Katana
    {
        public Move Attack;
        public TrainingConfig Snapshot;
        public Phase State;
        public double StartMs, OpenMs, EndMs, ActiveMs, RecoveryMs, PhaseEndMs;
        public double PendingUntilMs = -1, BufferUntilMs = -1;
        public Keys Pending;
        public int Buffered, Level, Hits;
        public float From, To, Angle, Spirit, Aim, Facing=1;
        public bool Infinite,Success,Drinking;
        public long Total;
        public double FirstHitMs, LevelEndMs, BuffEndMs;
        public readonly Queue<string> History=new();
        public readonly List<Vector2> Marks=new();
        public Vector2 Cursor,Origin;
        public bool Grounded;
        public int Direction;
        public Defense Body;
        public CombatRules Rules;
        public int Id=>Attack==null?0:Attack.Id-100100;
        public int Armor=>Free?0:cast.Skill.Armor;
        public bool Free=>State==Phase.Idle || State==Phase.Link;
        public float Face=>Id is 11 or 14 or 15 && !Free ? sheathFace : Mathf.Sign(Dir(Free?Aim:Angle).x);
        double nextMarkMs,regenMs;
        float sheathFace;
        bool waiting;
        readonly System.Random random;
        public Katana(int seed,CombatRules rules=null)
        {
            random=new System.Random(seed);
            Rules=rules??CombatRules.Load(Resources.Load<TextAsset>("Combat").text);
        }
        public void Log(double now,string message)
        {
            if(History.Count>=8)History.Dequeue();
            History.Enqueue($"{now,6:0}  {message}");
        }
        public void SetLevel(int value,double now)
        {
            Level=Mathf.Clamp(value,0,3);
            LevelEndMs=Level==0?0:now+(Level==1?Rules.Level1Ms:Level==2?Rules.Level2Ms:Rules.Level3Ms);
            if(Id!=13)while(Marks.Count>Level)Marks.RemoveAt(0);
        }
        int reservedLevels;
        void PayHelm(double now)
        {
            if(reservedLevels==0)return;
            SetLevel(Level-reservedLevels,now);
            reservedLevels=0;
            Marks.Clear();
        }
        public void Interrupt(double now,bool dead=false)
        {
            PayHelm(now);
            Attack=null;State=Phase.Idle;OpenMs=EndMs=RecoveryMs=PhaseEndMs=now;
            Marks.Clear();ClearIntent();Success=false;From=To=0;
            if(dead){SetLevel(0,now);Spirit=0;BuffEndMs=0;}
        }
        public bool Invulnerable(double t)=>Id==15 && t<RecoveryMs || Id==10 && Success && t<ActiveMs;
        public void Counter(double t)
        {
            if(Success || !(Id==10 && t<StartMs+cast.Rules.ForesightWindowMs || Id==15 && t<StartMs+cast.Rules.IaiWindowMs))return;
            Success=cast.Success=true;
            if(Id==15)
            {
                OpenMs=RecoveryMs+150000d/Snapshot.AttackSpeed;
                EndMs=OpenMs+Attack.ReturnDelayMs;
                if(cast.Recorded.Count>0) Upgrade(cast,t);
            }
            Log(t,"Counter!");
        }
        public void Tick(double now,TrainingConfig c,Keys pressed,Keys held,float aim,double? realMs=null)
        {
            Aim=aim;freshKeys=pressed;
            Body??=new Defense(c);
            if(Body.HP<=0){ClearIntent();return;}
            Body.Advance(now);
            while(Level>reservedLevels && now>=LevelEndMs) SetLevel(Level-1,LevelEndMs);
            while(regenMs>0 && regenMs<=now && regenMs<=BuffEndMs){Spirit=Math.Min(Rules.MaxSpirit,Spirit+2);regenMs+=500;}
            if(Infinite)Spirit=Rules.MaxSpirit;
            if(Drinking)ClearIntent();else Recognize(pressed,held,now,c,realMs??now);
            if(Attack!=null && now>=EndMs && !(Id==13 && Marks.Count>0))
            {
                Attack=null;Marks.Clear();Success=false;
                if(Pending!=0)crossed=true;
                if(!crossed && Buffered!=DodgeIntent)Buffered=0;
            }
            if(Id==11 && now>=RecoveryMs)ClearIntent();
            if(Id!=13 || Marks.Count==0 || now<ActiveMs)Execute(now,c,held);
            if(Attack==null){State=Phase.Idle;PhaseEndMs=now;Angle=aim;From=To=0;return;}
            if(Id==11 && now>=RecoveryMs){Marks.Clear();Pending=0;Buffered=0;}
            if(now<ActiveMs){State=Phase.Startup;PhaseEndMs=ActiveMs;}
            else if(now<RecoveryMs){State=Phase.Active;PhaseEndMs=RecoveryMs;}
            else if(now<OpenMs){State=Phase.Recovery;PhaseEndMs=OpenMs;}
            else {State=Phase.Link;PhaseEndMs=EndMs;}
            double duration=RecoveryMs-ActiveMs;
            From=duration<=0?0:Mathf.Clamp01((float)((now-ActiveMs)/duration));
            To=duration<=0?0:Mathf.Clamp01((float)((now+BattleClock.StepMs-ActiveMs)/duration));
            if(To>0 && From==0){State=Phase.Active;PhaseEndMs=RecoveryMs;}
            if(Id==16)
            {
                UpdateCut(now);
                return;
            }
            if(Id==11)
            {
                if(now<=ActiveMs)sheathFace=Mathf.Sign(Dir(aim).x);
                Angle=ClampAim(aim);
            }
            else if(Id==10 && From==0)
                Angle=cast.Aim+Mathf.Clamp(Mathf.DeltaAngle(cast.Aim,aim),-cast.Rules.CorrectAngle,cast.Rules.CorrectAngle);
            else if(From==0 && Id!=10 && Id!=13 && Id!=15)
                Angle=Id==14?ClampAim(aim):aim;
        }
        // Each cut owns its critical rolls and rewards, including waves still in flight.
        void UpdateCut(double now)
        {
            double elapsed=(now-StartMs)*Snapshot.AttackSpeed/1000;
            From=To=0;
            foreach(var stage in cast.Rules.Stages)
            {
                double offset=elapsed-stage.OffsetMs;
                if(offset < -1e-6 || offset>=200)continue;
                if(cast.Stage!=stage)
                {
                    cast=Fork(cast);
                    cast.Stage=stage;
                    cast.Aim=Angle=Aim;
                }
                From=cast.CutProgress;
                double step=BattleClock.StepMs*Snapshot.AttackSpeed/1000;
                To=offset+step>=200-1e-6?1:Mathf.Clamp01((float)((offset+step)/200));
                cast.CutProgress=To;
                break;
            }
        }
        float ClampAim(float a)=>Dir(a).x*sheathFace>=0?a:(a<0?-90:90);
        void Start(int id,double t,TrainingConfig c)
        {
            var m=Rules.Get(id);
            Attack=id<=2?c.Find(100100+id):m;
            Snapshot=c;
            Angle=id is 14 or 15?ClampAim(Aim):Aim;
            if(id==13)Angle=Dir(Aim).x<0?180:0;
            cast=new Cast(random.Next(),c,Rules,Attack,Level,Origin,Angle);
            StartMs=t;
            double scale=1000d/c.AttackSpeed;
            ActiveMs=t+(id==10?250:Attack.StartupMs*scale);
            if(id==13){reservedLevels=Marks.Count;PlanHelm();}
            RecoveryMs=ActiveMs+(id==11?3000:id==15?200:Attack.ActiveMs*scale);
            if(id==9)
            {
                cast.Count=Mathf.CeilToInt(Spirit/Rules.BlueCost);
                RecoveryMs=ActiveMs+cast.Count*Rules.BlueIntervalMs*scale;
                SetLevel(2,t);
            }
            if(id is 8 or 9 or 10)Spirit=0;else Spirit-=Attack.Cost;
            OpenMs=RecoveryMs+Attack.RecoveryMs*scale;
            EndMs=OpenMs+(id==11?0:Attack.ReturnDelayMs);
            Success=false;
            if(id==11)nextMarkMs=t;
            if(id==11)sheathFace=Mathf.Sign(Dir(Aim).x);
            if(id!=13)Marks.Clear();
            if(id==10)cast.Vector=Grounded?Vector2.left*Mathf.Sign(Dir(Aim).x):-Dir(Aim);
            if(id==15){cast.Path=new List<Vector2>(16){Origin};cast.DueMs=RecoveryMs+500;delayed.Add(cast);}
            ClearIntent();
            Log(t,$"cast {Attack.Id:D7}");
        }

        public static Vector2 Dir(float angle)=>new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
        public float Blade(float t)
        {
            float sign=Mathf.Sign(Dir(Angle).x);
            if(Id==16)
            {
                if(cast.Stage?.Index==1)sign=-sign;
                if(cast.Stage?.Index==3)return Angle+sign*Attack.Arc*(.65f-t);
            }
            if(Id==3)return Angle+Mathf.Clamp(Mathf.DeltaAngle(Angle,90),-30,30)*Mathf.Clamp01(2*t-1);
            if(Id==4)return 90+sign*(t-.5f)*270;
            return Angle+(Attack.PhysicalType=="Slash"?sign*Attack.Arc*(.5f-t):0);
        }
        static float Distance(Vector2 offset, float angle, float length)
        {
            var dir = Dir(angle);
            return (offset - dir * Mathf.Clamp(Vector2.Dot(offset, dir), 0, length)).magnitude;
        }

        public bool Contact(Vector2 offset, float radius)
        {
            float length = Attack.Length * .001f;
            if(Id==3 && To<=.5f)return Distance(offset,Angle,length*2*To)<=radius+Attack.Radius*.001f;
            if(Id==8)
            {
                var d=Dir(Angle);
                offset+=Vector2.Perpendicular(d)*(.5f*Vector2.Dot(offset,Vector2.Perpendicular(d)));
            }
            if (Attack.PhysicalType == "Pierce")
                return Distance(offset, Angle, length*To) <= radius + Attack.Radius * .001f;
            float delta = Mathf.Abs(Mathf.DeltaAngle(Blade((From+To)*.5f), Mathf.Atan2(offset.y, offset.x)*Mathf.Rad2Deg));
            return delta <= Mathf.Abs(Blade(To)-Blade(From))*.5f ? offset.magnitude <= length + radius :
                Mathf.Min(Distance(offset,Blade(From),length),Distance(offset,Blade(To),length)) <= radius;
        }

        public static int Damage(TrainingConfig source, Move move, TrainingConfig target, bool crit,double multiplier=1,int? value=null)
        {
            int flesh = move.PhysicalType == "Slash" ? target.Slash : target.Pierce;
            if (flesh <= 0) return 0; // immortal target, healing pending
            double result = multiplier * source.ATK * ((value??move.MotionValue) / 1000d) * Math.Max(0,1 + source.DamageBonus / 1000d)
                * (crit ? 1 + Math.Max(0, source.CritDamage) / 1000d : 1) * (flesh / 1000d)
                * Math.Max(0,1 + target.Taken / 1000d) * (1 - Math.Min(target.Reduction,target.DamageReductionCap) / 1000d);
            return result <= 0 ? 0 : (int)Math.Max(1,Math.Round(result,MidpointRounding.AwayFromZero));
        }

    }
}
