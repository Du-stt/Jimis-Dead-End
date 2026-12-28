using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    // Fixed A/B training sequence. Each combo keeps its own table snapshot.
    public sealed class BirdTrial
    {
        public enum Phase { Approach, Phones, Horn, Rest, Swabs, Dive, Recover }
        public readonly TrainingTarget Target=new(1,0);
        public Phase State {get;private set;}
        public bool Defeated;
        public readonly int MaxHP;
        public long HP=>System.Math.Max(0,MaxHP-Target.Total);
        public Vector2 Aim;
        public double DueMs;
        public bool Stuck;
        bool second;
        int sent;
        float side;
        Vector2 velocity;
        readonly MonsterSpec basis;
        CombatRules combo;
        MonsterAction Phones=>combo.MoveFor(2001,"Phones");
        MonsterAction Horn=>combo.MoveFor(2001,"Horn");
        MonsterAction Dive=>combo.MoveFor(2001,"Dive");
        MonsterAction Swabs=>combo.MoveFor(2001,"Swabs");

        public BirdTrial(Runner player,CombatRules rules)
        {
            basis=rules.Monster(2001);
            MaxHP=basis.MaxHP;
            Target.Radius=basis.Radius*.001f;
            side=player.Foot.x>0?-1:1;
            Target.Center=Hover(player,player.Foot);
            DueMs=700;
        }

        Vector2 Hover(Runner p,Vector2 hero)
        {
            float limit=p.HalfWidth-1;
            float x=Mathf.Clamp(hero.x+side*basis.Distance*.001f,-limit,limit);
            return new Vector2(x,Mathf.Min(p.Ceiling-1,p.Map.Ground(x)+Mathf.Max(1,basis.Height*.001f)));
        }

        void Enter(Phase state,double due)
        {
            State=state;DueMs=due;sent=0;
        }

        void Emit(List<Projectile> shots,int id,int owner,Vector2 origin,Vector2 aim,double now,int holdMs=0,int depth=0,bool retarget=false)
        {
            int first=shots.Count;
            Projectile.Emit(shots,combo,id,owner,origin,aim,now,holdMs,depth,retarget);
            for(int i=first;i<shots.Count;i++)
                shots[i].Damage=Projectile.EnemyDamage(basis.Attack,shots[i].MotionValue);
        }

        public void Step(double now,Runner p,Vector2 hero,Vector2 previous,CombatRules rules,
            List<Projectile> shots,List<Strike> strikes)
        {
            if(Defeated)return;
            var origin=Target.Center;
            if(State==Phase.Approach)
            {
                if(Mathf.Abs(hero.x+side*basis.Distance*.001f)>p.HalfWidth-1)side=hero.x>0?-1:1;
                var goal=Hover(p,hero);
                float speed=basis.Speed*.001f;
                velocity=Vector2.MoveTowards(velocity,Vector2.ClampMagnitude((goal-origin)*5,speed),speed*6*Runner.Dt);
                Target.Center+=velocity*Runner.Dt;
                Target.Center.x=Mathf.Clamp(Target.Center.x,1-p.HalfWidth,p.HalfWidth-1);
                Target.Center.y=Mathf.Max(Target.Center.y,p.Map.Ground(Target.Center.x)+1);
                if(now<DueMs)return;
                velocity=Vector2.zero;
                combo=rules;
                if(!second)Enter(Phase.Phones,now+Phones.StartupMs);
                else
                {
                    Aim=hero;
                    Enter(Phase.Swabs,now+Dive.StartupMs);
                    if(Swabs.Count>combo.MaxProjectilesPerSpawn ||
                        (long)Swabs.Count*combo.Shot(Swabs.ProjectileId).Count>combo.MaxActiveProjectiles-shots.Count)
                    { Debug.LogWarning("Swab limit");return; }
                    for(int i=0;i<Swabs.Count;i++)
                    {
                        float x=Mathf.Clamp(origin.x+(i-(Swabs.Count-1)*.5f)*.75f,1-p.HalfWidth,p.HalfWidth-1);
                        var pos=new Vector2(x,Mathf.Min(origin.y+1.3f,p.Ceiling-.4f));
                        Emit(shots,Swabs.ProjectileId,1,pos,hero-pos,now,Swabs.StartupMs+i*Swabs.IntervalMs,0,true);
                    }
                }
                return;
            }
            if(State==Phase.Dive)
            {
                var travel=Vector2.ClampMagnitude(Aim-origin,combo.HitFor(Dive.ActionId).Speed*.001f*Runner.Dt);
                float body=Projectile.Entry(origin-previous,travel-(hero-previous),Target.Radius+.45f);
                float ground=Projectile.GroundTime(p.Map,origin,travel,Target.Radius);
                float t=Mathf.Min(1,Mathf.Min(body,ground));
                Target.Center+=travel*t;
                if(body<=1 && body<=ground)
                    strikes.Add(new Strike(Projectile.EnemyDamage(basis.Attack,combo.HitFor(Dive.ActionId).MotionValue),origin,3));
                else if(ground<=1)Stuck=true;
                else if((Aim-Target.Center).sqrMagnitude>.0001f)return;
                Enter(Phase.Recover,now+Dive.RecoveryMs);
                return;
            }
            if(now+1e-6<DueMs)return;
            switch(State)
            {
                case Phase.Phones:
                    Emit(shots,Phones.ProjectileId,1,origin,hero-origin,now);
                    if(++sent<Phones.Count)DueMs+=Phones.IntervalMs;
                    else
                    {
                        Aim=hero;
                        Enter(Phase.Horn,now+Horn.StartupMs);
                        if(Horn.StartupMs==0)goto case Phase.Horn;
                    }
                    break;
                case Phase.Horn:
                    Emit(shots,sent%2==0?Horn.ProjectileId:Horn.AltId,1,origin,Aim-origin,now);
                    if(++sent<Horn.Count)DueMs+=Horn.IntervalMs;
                    else Enter(Phase.Rest,now+Horn.RecoveryMs);
                    break;
                case Phase.Swabs:
                    Enter(Phase.Dive,now);
                    break;
                default:
                    Stuck=false;second=!second;
                    Enter(Phase.Approach,now+1500);
                    break;
            }
        }
    }
}
