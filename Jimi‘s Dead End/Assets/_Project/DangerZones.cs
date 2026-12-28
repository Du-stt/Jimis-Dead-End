using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public sealed partial class Challenge
    {
        public enum Shape { Circle, Ring, Beam, Force, Shock, Phone }
        public sealed class Zone
        {
            public Boss Owner;
            public Shape Kind;
            public bool Attached, Hit;
            public Vector2 Pos, Origin, Direction;
            public float Radius, Speed, Angle, Rotate, Length;
            public double StartMs, EndMs, NextMs;
            public int Damage, Sent, IntervalMs, ProjectileId;
            public TrainingTarget Generator;
            public CombatRules Snapshot;
        }
        Boss caster;
        void StrikeArea(Boss b,MonsterHit hit,int delay)
        {
            Area(b.Pos+Vector2.right*b.Face*hit.Reach*.001f,hit.Radius*.001f,b.Damage(hit.MotionValue),delay,hit.LifeMs);
        }
        void Area(Vector2 p,float radius,int damage,int delay,int lifeMs=135)
        {
            Zones.Add(new Zone{Owner=caster,Pos=p,Radius=radius,Damage=damage,StartMs=Now+delay,EndMs=Now+delay+lifeMs});
        }
        void Ring(Boss b,int delay,MonsterHit hit)
        {
            Zones.Add(new Zone{Owner=b,Kind=Shape.Ring,Pos=b.Pos,Speed=hit.Speed*.001f,Length=hit.Radius*.001f,StartMs=Now+delay,
                EndMs=Now+delay+hit.LifeMs,Damage=b.Damage(hit.MotionValue)});
        }
        void Shock(Boss b,int delay)
        {
            var hit=b.Hit(3);
            for(int sign=-1;sign<=1;sign+=2)
                Zones.Add(new Zone{Owner=b,Kind=Shape.Shock,Origin=b.Pos,Pos=b.Pos,Speed=sign*hit.Speed*.001f,Radius=hit.Radius*.001f,
                    StartMs=Now+delay,EndMs=Now+delay+hit.LifeMs,Damage=b.Damage(hit.MotionValue)});
        }
        void Pressure(Boss b,Vector2 hero,MonsterHit hit)
        {
            Zones.Add(new Zone{Owner=b,Kind=Shape.Force,Attached=true,Pos=b.Pos,Radius=hit.Radius*.001f,Speed=hit.Speed*.001f,
                Direction=(hero-b.Pos).normalized,StartMs=Now+200,EndMs=Now+hit.LifeMs});
        }
        void Beam(Boss b,Act act,Vector2 hero)
        {
            var offset=hero-b.Pos;
            float aim=Mathf.Atan2(offset.y,offset.x)*Mathf.Rad2Deg;
            var hit=b.Hit();
            int count=b.Move.Count;
            for(int i=0;i<count;i++)
            {
                bool sweep=act==Act.Sweep || act==Act.Laser && b.Hot;

                Zones.Add(new Zone{Kind=Shape.Beam,Owner=b,Pos=b.Pos,Attached=true,Radius=hit.Radius*.001f,IntervalMs=b.Move.IntervalMs,
                    Angle=aim+i*360f/count-(sweep?55:0),Rotate=act==Act.Wheel?b.Rules.WheelRate:sweep?b.Rules.SweepRate:0,
                    Length=hit.Reach*.001f,StartMs=Now+b.Move.StartupMs,EndMs=b.Until,
                    Damage=b.Damage(hit.MotionValue)});
            }
        }
        void Tower(Boss b,Vector2 p,int delay)
        {
            var t=new TrainingTarget(10+nextPhone++,0){Center=p,Radius=.55f};
            Towers.Add(t);
            Zones.Add(new Zone{Owner=b,Generator=t,Snapshot=b.Rules,ProjectileId=b.Move.ProjectileId,Damage=b.Damage(b.Rules.Shot(b.Move.ProjectileId).MotionValue),Kind=Shape.Phone,Pos=p,Radius=.55f,StartMs=Now+delay,EndMs=Now+delay+b.Rules.TowerLifeMs});
        }
        int nextPhone;
        void ZonesStep(Vector2 hero,List<Strike> hits)
        {
            Vector2 force=Vector2.zero;
            foreach(var z in Zones)
            {
                if(z.Generator!=null && z.Generator.Total>=z.Snapshot.TowerHP){z.EndMs=Now;continue;}
                float age=Mathf.Max(0,(float)(Now-z.StartMs)*.001f);
                if(z.Attached)z.Pos=z.Owner.Pos;
                if(z.Kind==Shape.Beam)z.Direction=Katana.Dir(z.Angle+age*z.Rotate);
                if(Now<z.StartMs || Now>=z.EndMs)continue;
                if(z.Kind==Shape.Phone)
                {
                    if(z.Sent<z.Snapshot.TowerShots && age>=z.Sent*z.Snapshot.TowerIntervalMs*.001f)
                    {
                        int first=Shots.Count;
                        if(Projectile.Emit(Shots,z.Snapshot,z.ProjectileId,z.Owner.Body.Id,z.Pos,hero-z.Pos,Now))
                            for(int j=first;j<Shots.Count;j++)Shots[j].Damage=z.Damage;
                        z.Sent++;Chime=true;
                    }
                    continue;
                }
                if(z.Kind==Shape.Shock)
                {
                    z.Pos.x=z.Origin.x+age*z.Speed;
                    z.Pos.y=Player.Map.Ground(z.Pos.x)+.45f;
                }
                if(z.Kind==Shape.Ring)z.Radius=age*z.Speed;
                bool Touch(Vector2 p)
                {
                    var d=p-z.Pos;
                    if(z.Kind==Shape.Ring)return Mathf.Abs(d.magnitude-z.Radius)<.45f+z.Length;
                    if(z.Kind==Shape.Beam)d-=z.Direction*Mathf.Clamp(Vector2.Dot(d,z.Direction),0,z.Length);
                    return d.magnitude<=z.Radius+.45f;
                }
                bool actual=Touch(hero);
                if(z.Kind==Shape.Force)
                {
                    if(actual)force+=z.Speed*z.Direction;
                    continue;
                }
                if(z.Hit || Now<z.NextMs || !actual && !(Sword.Id==10 && Touch(Sword.StartPoint)))continue;
                hits.Add(new Strike(z.Damage,z.Pos){Virtual=!actual});
                if(z.Kind==Shape.Beam)z.NextMs=Now+z.IntervalMs;else z.Hit=true;
            }
            for(int i=Zones.Count-1;i>=0;i--)
            {
                var z=Zones[i];
                if(Now<z.EndMs)continue;
                if(z.Generator!=null){z.Generator.Mode=TargetMode.Invincible;Towers.Remove(z.Generator);}
                Zones.RemoveAt(i);
            }
            if(force!=Vector2.zero && !Sword.Invulnerable(Now) && !Sword.Body.Rolling(Now) && Sword.Body.HP>0)
            {
                Player.Foot+=force*Runner.Dt;
                Player.Constrain();
                float y=Player.Map.Ground(Player.Foot.x);
                if(Player.Foot.y<=y){Player.Foot.y=y;Player.Grounded=true;Player.Floor=0;}
                else if(force.y!=0 || !Player.Map.OnDeck(Player.Floor,Player.Foot.x))Player.Grounded=false;
            }
        }
    }
}
