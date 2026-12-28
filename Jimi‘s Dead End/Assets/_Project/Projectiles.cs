using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public enum ShotOrigin { Owner, Anchor, ArenaEdge, ScreenEdge }

    // One independent linear shot. Pending attacks retain their release data across F5.
    public sealed class Projectile
    {
        public Vector2 Position, Velocity;
        public int Owner, Damage, MotionValue, LifetimeMs;
        public float Radius, Margin;
        public double SpawnMs, MoveMs, HitMs;
        public bool Inside, Consumed, Explode, OnGround, Reflected;
        public int DelayMs;
        public ShotSpec Spec;
        public CombatRules Snapshot;
        public int Depth;
        bool aimOnMove;

        public static bool Emit(List<Projectile> list,CombatRules rules,int id,int owner,Vector2 from,
            Vector2 direction,double now,int holdMs=0,int depth=0,bool aimAtLaunch=false)
        {
            var spec=rules.Shot(id);
            if(depth>rules.MaxSplitDepth || spec.Count>rules.MaxProjectilesPerSpawn ||
                list.Count>rules.MaxActiveProjectiles-spec.Count)
            {
                Debug.LogWarning("Projectile limit "+id.ToString("D5"));
                return false;
            }
            float angle=Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
            for(int i=0;i<spec.Count;i++)
            {
                float turn=spec.Count==1?0:spec.Spread*((float)i/(spec.Count-1)-.5f);
                var shot=Plan(owner,from,from+direction,rules,now,0,holdMs,holdMs,spec.LifetimeMs);
                shot.Spec=spec;shot.Snapshot=rules;shot.Depth=depth;
                shot.Radius=spec.Diameter*.0005f*rules.ProjectileSizeRatio*.001f;
                shot.Velocity=Katana.Dir(angle+turn)*(spec.Speed*.001f*rules.ProjectileSpeedRatio*.001f);
                shot.MotionValue=spec.MotionValue;
                shot.Damage=EnemyDamage(rules,spec.MotionValue);
                shot.aimOnMove=aimAtLaunch;
                list.Add(shot);
            }
            return true;
        }

        public static int EnemyDamage(CombatRules rules,int value)
        {
            return EnemyDamage(rules.Monster(2001).Attack,value);
        }
        public static int EnemyDamage(int attack,int value)
        {
            double amount=attack*(value*.001);
            return amount<=0?0:System.Math.Max(1,(int)System.Math.Round(amount,System.MidpointRounding.AwayFromZero));
        }

        public void Split(double now,List<Projectile> shots)
        {
            if(Consumed || Spec==null || Spec.ChildId==0 || now<MoveMs+Spec.SplitMs)return;
            Consumed=true;
            Emit(shots,Snapshot,Spec.ChildId,Owner,Position,Velocity,now,0,Depth+1);
        }

        public static Vector2 Source(ShotOrigin kind,Vector2 owner,Vector2 anchor,Vector2 offset,
            Runner arena,ArenaCamera camera)
        {
            Vector2 origin=kind switch
            {
                ShotOrigin.Anchor=>anchor,
                ShotOrigin.ArenaEdge=>new Vector2(0,arena.Ceiling),
                ShotOrigin.ScreenEdge=>camera.WorldPoint(new Vector2(camera.Pixels.x*.5f,0)),
                _=>owner
            };
            return origin+offset;
        }

        public static Projectile Plan(int owner,Vector2 source,Vector2 target,CombatRules rules,
            double now,int spawnDelayMs,int moveDelayMs=0,int hitDelayMs=0,int lifetimeMs=3000)
        {
            double spawn=now+spawnDelayMs;
            return new Projectile{Owner=owner,Position=source,Velocity=(target-source).normalized*rules.EnemySpeed*.001f,
                Damage=rules.TestDamage,MotionValue=rules.TestMotionValue,Radius=.00015f*rules.ProjectileSizeRatio,
                Margin=rules.CleanupMargin*.001f,SpawnMs=spawn,MoveMs=spawn+moveDelayMs,
                HitMs=spawn+hitDelayMs,LifetimeMs=lifetimeMs};
        }

        // Earliest normalized time of contact in the moving player's frame.
        public static float Entry(Vector2 p,Vector2 delta,float radius)
        {
            float c=p.sqrMagnitude-radius*radius;
            if(c<=0)return 0;
            float b=Vector2.Dot(p,delta),a=delta.sqrMagnitude;
            float disc=b*b-a*c;
            if(b>=0 || disc<0)return float.PositiveInfinity;
            float t=c/(-b+Mathf.Sqrt(disc));
            return t<=1?t:float.PositiveInfinity;
        }

        // Check the endpoints of every crossed terrain segment. Decks are one-way.
        public static float GroundTime(ArenaMap map,Vector2 p,Vector2 delta,float radius)
        {
            float gap=p.y-radius-map.Ground(p.x),last=0;
            if(gap<=0)return 0;
            int count=map.Terrain.Count;
            for(int i=0;i<=count;i++)
            {
                float t=1;
                if(i<count)
                {
                    if(delta.x==0)continue;
                    var vertex=map.Terrain[delta.x>0?i:count-1-i];
                    t=(vertex.x-p.x)/delta.x;
                    if(t<=0 || t>=1)continue;
                }
                var q=p+delta*t;
                float next=q.y-radius-map.Ground(q.x);
                if(next<=0)return Mathf.Lerp(last,t,gap/(gap-next));
                last=t;gap=next;
            }
            return float.PositiveInfinity;
        }

        bool Outside(Runner arena)=>Mathf.Abs(Position.x)>arena.HalfWidth+Margin ||
            Position.y>arena.Ceiling+Margin || Position.y< -Margin;

        public void Advance(double now,Katana sword,Vector2 end,List<Strike> hits)
        {
            if(now<SpawnMs)return;
            var arena=sword.Bounds;
            if(now>=MoveMs+LifetimeMs || Outside(arena)){Consumed=true;return;}
            if(Spec!=null && now>=MoveMs)
            {
                var aim=end-Position;
                if(aim.sqrMagnitude>1e-8f)
                {
                    float desired=Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg;
                    if(aimOnMove)Velocity=aim.normalized*Velocity.magnitude;
                    else if(now<MoveMs+Spec.TrackMs)
                    {
                        float angle=Mathf.Atan2(Velocity.y,Velocity.x)*Mathf.Rad2Deg;
                        Velocity=Katana.Dir(Mathf.MoveTowardsAngle(angle,desired,Spec.TurnRate*Runner.Dt))*Velocity.magnitude;
                    }
                }
                aimOnMove=false;
            }
            var travel=now>=MoveMs?Velocity*Runner.Dt:Vector2.zero;
            float ground=GroundTime(arena.Map,Position,travel,Radius);
            var relative=Position-sword.Origin;
            var delta=travel-(end-sword.Origin);
            float reach=.45f+Radius;
            if(relative.sqrMagnitude>reach*reach)Inside=false;
            if(now>=HitMs)
            {
                float body=Inside?float.PositiveInfinity:Entry(relative,delta,reach);
                float blade=Owner!=0?sword.ReflectTime(relative,delta,Radius):float.PositiveInfinity;
                if(blade<=1 && blade<=body+1e-5f && blade<ground)
                {
                    Reflected=true;
                    sword.Reflect(Position+travel*blade,Velocity,MotionValue,LifetimeMs,Radius,Margin);
                    Consumed=true;return;
                }
                if(body<ground)
                {
                    hits.Add(new Strike(Damage,end-Velocity.normalized){Projectile=this});
                    Inside=true;
                }
                else if(sword.Id==10 && Entry(Position-sword.StartPoint,travel,reach)<ground)
                    hits.Add(new Strike(Damage,end-Velocity.normalized){Virtual=true});
            }
            OnGround=ground<=1;
            Position+=travel*Mathf.Min(1,ground);
            if(ground<=1 || Outside(arena))Consumed=true;
        }
    }

    public sealed partial class Katana
    {
        public float ReflectTime(Vector2 p,Vector2 travel,float radius)
        {
            if(Id!=5 || To<=From)return float.PositiveInfinity;
            float length=Attack.Length*.001f;
            if(Projectile.Entry(p,travel,length+radius)>1)return float.PositiveInfinity;
            // Conservative advancement bounds both the projectile and the rotating tip.
            float speed=travel.magnitude+Mathf.Abs(Blade(To)-Blade(From))*Mathf.Deg2Rad*length;
            float t=0;
            for(int i=0;i<96 && t<=1;i++)
            {
                float gap=Distance(p+travel*t,Blade(Mathf.Lerp(From,To,t)),length)-radius;
                if(gap<=.00001f)return t;
                if(speed<=0)break;
                t+=gap/speed;
            }
            return float.PositiveInfinity;
        }
    }
}
