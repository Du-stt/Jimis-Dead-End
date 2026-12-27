using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public sealed partial class Katana
    {
        public const int SweepMs=50,ColumnFadeMs=110;
        public readonly ImpactEffects Impacts=new();
        public sealed class Cast
        {
            public readonly HitLedger Ledger;
            public readonly TrainingConfig Source;
            public readonly CombatRules Rules;
            public readonly Move Move;
            public readonly Skill Skill;
            public readonly int Level;
            public readonly List<TrainingTarget> Recorded=new();
            public List<Vector2> Path;
            public double LastPulseMs=>ColumnStartMs+SweepMs+(Count-1)*Rules.HelmIntervalMs;
            public Vector2 Origin,Vector;
            public float Aim;
            public bool Success,Reward,Enhanced;
            public SpiritStage Stage;
            public float CutProgress;
            public int Count,Sent;
            public double DueMs,ColumnStartMs;
            public Cast(int seed,TrainingConfig config,CombatRules rules,Move attack,int level,Vector2 origin,float aim)
            {
                Ledger=new HitLedger(seed);Source=config;Rules=rules;Move=attack;
                Skill=rules.Get(attack.Id-100100);Level=level;Origin=origin;Aim=aim;
            }
        }
        public sealed class Wave
        {
            public Cast Owner;
            public Vector2 Center,Forward;
            public int Segment;
            public float Distance, ReflectedSpeed, Radius, Margin;
            public int MotionValue, LifetimeMs;
            public float Height=>Owner.Skill.WaveHeight*(Owner.Stage?.Index==3?1.1f:1);
            public float Width=>Owner.Skill.WaveWidth*(Owner.Stage?.Index==3?1.1f:1);
            public bool Reflected;
            public Vector2 Point(float y)
            {
                return Center+Vector2.Perpendicular(Forward)*(y*Height*.0005f)-Forward*(y*y*Height*.00025f);
            }
        }
        public Runner Bounds;
        static readonly ArenaMap DefaultMap=new();
        ArenaMap Map=>Bounds?.Map??DefaultMap;
        public bool Outside(Vector2 p)
        {
            float margin=Rules.CleanupMargin*.001f;
            return Bounds!=null && (Mathf.Abs(p.x)>Bounds.HalfWidth+margin || p.y>Bounds.Ceiling+margin);
        }
        Cast cast;
        readonly List<Cast> delayed=new();
        public readonly List<Wave> Waves=new();
        public readonly List<Cast> Columns=new();
        public Vector2 StartPoint=>cast?.Origin??Origin;
        Cast Fork(Cast a)=>new(random.Next(),a.Source,a.Rules,a.Move,a.Level,a.Origin,a.Aim);
        void Upgrade(Cast a,double t)
        {
            if(a.Reward || Body.HP<=0)return;
            a.Reward=true;SetLevel(Level+1,t);
        }
        void Hit(Cast a,double t,TrainingConfig c,TrainingTarget target,int segment,double ratio=1,int? value=null,bool wave=false,Vector2? contact=null,float? direction=null)
        {
            if(!a.Ledger.TryHit(target.Id,1,segment,1,a.Source.CritRate,target.Mode==TargetMode.Invincible,out var crit,out var gain))return;
            int id=a.Move.Id-100100;
            int amount=target.Mode==TargetMode.Normal?Damage(a.Source,a.Move,c,crit,ratio*(1+.001*a.Rules.LevelBonus*a.Level),value):0;
            Impacts.Contact(t,contact??target.Center,a.Move.PhysicalType,direction??a.Aim,amount>0);
            target.Stagger=Math.Min(a.Rules.StaggerThreshold,target.Stagger+amount*a.Rules.StaggerRatio*.001f);
            target.LastDamage=amount;target.LastHitMs=t;target.Critical=crit;
            target.Total+=amount;target.Hits++;Total+=amount;
            if(Hits++==0)FirstHitMs=t;
            if(Body.HP==0)return;
            if(id is 6 or 7 or 16)
            {
                if(!wave && !a.Reward)
                {
                    a.Reward=true;
                    Spirit=Math.Min(Rules.MaxSpirit,Spirit+(a.Stage?.Gain??a.Move.Gain)*a.Rules.GainRatio/1000f);
                }
            }
            else if(gain && id!=9 && !(id==5 && wave))
                Spirit=Math.Min(Rules.MaxSpirit,Spirit+a.Move.Gain*a.Rules.GainRatio/1000f);
            if(id==8)Upgrade(a,t);
            if(id==10 && wave && a.Success && !a.Reward)
            {
                a.Reward=true;
                Spirit=Math.Min(Rules.MaxSpirit,Spirit+a.Rules.ForesightRecoverRatio*.001f*Rules.MaxSpirit);
                if(a==cast && waiting){waiting=false;BufferUntilMs=Math.Max(RecoveryMs,t)+BattleClock.StepMs;}
            }
            if(id==14 && !a.Reward)
            {
                if(t>BuffEndMs || regenMs==0)regenMs=t+500;
                BuffEndMs=t+15000;a.Reward=true;
            }
        }
        public void Resolve(double now,Vector2 origin,float radius,TrainingConfig config,TrainingTarget target)
        {
            if(To<=From || Id is 0 or 9 or 11 or 13)return;
            if(Id==15)
            {
                Vector2 path=origin-Origin,offset=target.Center-Origin;
                Vector2 axis=path.sqrMagnitude>1e-8f?path.normalized:Dir(Angle);
                float x=Vector2.Dot(offset,axis);
                float y=Mathf.Abs(Vector2.Dot(offset,Vector2.Perpendicular(axis)));
                var gap=new Vector2(x-Mathf.Clamp(x,0,path.magnitude),Mathf.Max(0,y-cast.Rules.DashWidth*.0005f));
                if(!cast.Recorded.Contains(target) && gap.sqrMagnitude<=radius*radius)
                {
                    cast.Recorded.Add(target);
                    if(Success && target.Mode!=TargetMode.Invincible)Upgrade(cast,now);
                }
                return;
            }
            if(!Contact(target.Center-origin,radius))return;
            var blade=Dir(Attack.PhysicalType=="Pierce"?Angle:Blade((From+To)*.5f));
            float reach=Attack.Length*.001f*(Attack.PhysicalType=="Pierce"?To:1);
            var nearest=origin+blade*Mathf.Clamp(Vector2.Dot(target.Center-origin,blade),0,reach);
            var contact=target.Center+Vector2.ClampMagnitude(nearest-target.Center,radius);
            Hit(cast,now,config,target,0,value:cast.Stage?.BladeValue,contact:contact,direction:Angle);
            if(Id is 7 or 14)Hit(cast,now,config,target,1,contact:contact);
        }
        static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b)
        {
            var d=b-a;
            return (p-a-d*Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(1e-8f,d.sqrMagnitude))).magnitude;
        }
        public double HelmFlashMs {get;private set;}=double.NegativeInfinity;
        void Generate(double now)
        {
            int spent=reservedLevels;
            if(spent>0)HelmFlashMs=now;
            for(int i=Marks.Count-spent;i<Marks.Count;i++)
            {
                var a=Fork(cast);
                a.Origin=Marks[i];a.Enhanced=spent==3;
                a.Count=a.Enhanced?a.Rules.HelmTripleHits:a.Rules.HelmHits;
                a.ColumnStartMs=now;a.DueMs=now+SweepMs;
                Columns.Add(a);
            }
            PayHelm(now);
        }
        static void LockColumn(Cast a,TrainingTarget[] targets)
        {
            foreach(var target in targets)
            {
                Vector2 d=target.Center-a.Origin;
                var nearest=new Vector2(Math.Max(0,Math.Abs(d.x)-a.Rules.ColumnWidth*.0005f),
                    Math.Max(0,Math.Abs(d.y)-a.Rules.ColumnHeight*.0005f));
                if(nearest.magnitude<=Training.Radius && target.Mode!=TargetMode.Invincible)a.Recorded.Add(target);
            }
        }

        public void Reflect(Vector2 position,Vector2 velocity,int? value=null,int lifetimeMs=3000,float radius=.15f,float? margin=null)
        {
            Waves.Add(new Wave{Owner=Fork(cast),Center=position,Forward=-velocity.normalized,Reflected=true,ReflectedSpeed=velocity.magnitude,
                MotionValue=value??cast.Rules.TestMotionValue,LifetimeMs=lifetimeMs,Radius=radius,Margin=margin??cast.Rules.CleanupMargin*.001f});
        }
        public void ResolveAll(double now,Vector2 origin,TrainingConfig c,TrainingTarget[] targets)
        {
            Impacts.Advance(now);
            if(Id==15 && To>From && cast.Path[cast.Path.Count-1]!=origin)cast.Path.Add(origin);
            foreach(var target in targets)Resolve(now,origin,Training.Radius,c,target);
            if(Id==13 && helmLanded && now+1e-6>=ActiveMs && Marks.Count>0)Generate(now);
            if(To>From && Id is 6 or 7 or 9 or 10 or 16)
            {
                int due=Id==9?Math.Min(cast.Count,1+(int)(Math.Max(0,now-ActiveMs)*Snapshot.AttackSpeed/(1000d*cast.Rules.BlueIntervalMs))):Id==7?2:1;
                while(cast.Sent<due)
                {
                    var owner=Id==9?Fork(cast):cast;
                    Waves.Add(new Wave{Owner=owner,Center=origin,Forward=Dir(Id==9?Aim:Angle),Segment=2+cast.Sent++});
                }
            }
            for(int i=delayed.Count-1;i>=0;i--)
            {
                var a=delayed[i];
                if(now<a.DueMs)continue;
                if(a.Success)Impacts.CounterPath(now,a.Path);
                foreach(var target in a.Recorded)Hit(a,now,c,target,0,a.Success?2:1);
                delayed.RemoveAt(i);
            }
            for(int i=Columns.Count-1;i>=0;i--)
            {
                var a=Columns[i];
                // Only the stationary beam deals damage. Keep its tail through the last pulse.
                while(a.Sent<a.Count && now+1e-6>=a.DueMs)
                {
                    if(a.Sent==0)LockColumn(a,targets);
                    foreach(var target in a.Recorded)Hit(a,now,c,target,a.Sent,value:a.Enhanced?a.Rules.HelmEnhanced:a.Move.MotionValue);
                    a.Sent++;a.DueMs+=a.Rules.HelmIntervalMs;
                }
                if(now>=a.LastPulseMs+ColumnFadeMs)Columns.RemoveAt(i);
            }
            for(int i=Waves.Count-1;i>=0;i--)
            {
                var w=Waves[i];var a=w.Owner;var m=a.Skill;
                float speed=w.Reflected?w.ReflectedSpeed*a.Rules.ReflectSpeed*.001f:m.WaveSpeed*.001f;
                float range=w.Reflected?speed*w.LifetimeMs*.001f:m.WaveRange*.001f;
                float step=Math.Min(range-w.Distance,speed*Runner.Dt);
                var travel=w.Forward*step;
                float stop=w.Reflected?Projectile.GroundTime(Map,w.Center,travel,w.Radius):float.PositiveInfinity;
                TrainingTarget first=null;
                foreach(var target in targets)
                {
                    if(w.Reflected)
                    {
                        if(target.Mode==TargetMode.Invincible)continue;
                        float entry=Projectile.Entry(w.Center-target.Center,travel,Training.Radius+w.Radius);
                        if(entry<stop){stop=entry;first=target;}
                        continue;
                    }
                    float y=Mathf.Clamp(Vector2.Dot(target.Center-w.Center,Vector2.Perpendicular(w.Forward))*2000/w.Height,-1,1);
                    var point=w.Point(y);
                    if(SegmentDistance(target.Center,point,point+travel)>Training.Radius+w.Width*.0005f)continue;
                    Hit(a,now,c,target,w.Segment,a.Success?1.2:1,
                        a.Stage?.WaveValue??m.WaveValue,true,
                        target.Center+Vector2.ClampMagnitude(point-target.Center,Training.Radius),
                        Mathf.Atan2(w.Forward.y,w.Forward.x)*Mathf.Rad2Deg);
                }
                if(w.Reflected && stop<=1)
                {
                    if(first!=null)Hit(a,now,c,first,0,a.Rules.ReflectRatio*.001,w.MotionValue,true,
                        w.Center+travel*stop,Mathf.Atan2(w.Forward.y,w.Forward.x)*Mathf.Rad2Deg);
                    Waves.RemoveAt(i);continue;
                }
                w.Distance+=step;w.Center+=travel;
                bool outside=w.Reflected && Bounds!=null?
                    Mathf.Abs(w.Center.x)>Bounds.HalfWidth+w.Margin || w.Center.y>Bounds.Ceiling+w.Margin:Outside(w.Center);
                if(outside || w.Distance>=range || w.Center.y<=Map.Ground(w.Center.x))Waves.RemoveAt(i);
            }
        }
    }
}
