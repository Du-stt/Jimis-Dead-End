using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    // Fixed A/B training sequence. Each combo keeps its own table snapshot.
    public sealed class BirdTrial
    {
        public enum Phase { Approach, Phones, Horn, Rest, Swabs, Dive, Recover }
        public readonly TrainingTarget Target=new(1,0){Radius=.88f};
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
        CombatRules combo;

        public BirdTrial(Runner player,CombatRules rules)
        {
            MaxHP=rules.BirdHP;
            side=player.Foot.x>0?-1:1;
            Target.Center=Hover(player,player.Foot,rules);
            DueMs=700;
        }

        Vector2 Hover(Runner p,Vector2 hero,CombatRules rules)
        {
            float limit=p.HalfWidth-1;
            float x=Mathf.Clamp(hero.x+side*rules.BirdDistance*.001f,-limit,limit);
            return new Vector2(x,Mathf.Min(p.Ceiling-1,p.Map.Ground(x)+Mathf.Max(1,rules.BirdHeight*.001f)));
        }

        void Enter(Phase state,double due)
        {
            State=state;DueMs=due;sent=0;
        }

        public void Step(double now,Runner p,Vector2 hero,Vector2 previous,CombatRules rules,
            List<Projectile> shots,List<Strike> strikes)
        {
            if(Defeated)return;
            var origin=Target.Center;
            if(State==Phase.Approach)
            {
                if(Mathf.Abs(hero.x+side*rules.BirdDistance*.001f)>p.HalfWidth-1)side=hero.x>0?-1:1;
                var goal=Hover(p,hero,rules);
                float speed=rules.BirdSpeed*.001f;
                velocity=Vector2.MoveTowards(velocity,Vector2.ClampMagnitude((goal-origin)*5,speed),speed*6*Runner.Dt);
                Target.Center+=velocity*Runner.Dt;
                Target.Center.x=Mathf.Clamp(Target.Center.x,1-p.HalfWidth,p.HalfWidth-1);
                Target.Center.y=Mathf.Max(Target.Center.y,p.Map.Ground(Target.Center.x)+1);
                if(now<DueMs)return;
                velocity=Vector2.zero;
                combo=rules;
                if(!second)Enter(Phase.Phones,now+combo.PhoneWindupMs);
                else
                {
                    Aim=hero;
                    Enter(Phase.Swabs,now+combo.DiveWindupMs);
                    if(combo.SwabCount>combo.MaxProjectilesPerSpawn ||
                        (long)combo.SwabCount*combo.Shot(3004).Count>combo.MaxActiveProjectiles-shots.Count)
                    { Debug.LogWarning("Swab limit");return; }
                    for(int i=0;i<combo.SwabCount;i++)
                    {
                        float x=Mathf.Clamp(origin.x+(i-(combo.SwabCount-1)*.5f)*.75f,1-p.HalfWidth,p.HalfWidth-1);
                        var pos=new Vector2(x,Mathf.Min(origin.y+1.3f,p.Ceiling-.4f));
                        Projectile.Emit(shots,combo,3004,1,pos,hero-pos,now,combo.SwabHoldMs+i*combo.SwabIntervalMs,0,true);
                    }
                }
                return;
            }
            if(State==Phase.Dive)
            {
                var travel=Vector2.ClampMagnitude(Aim-origin,combo.DiveSpeed*.001f*Runner.Dt);
                float body=Projectile.Entry(origin-previous,travel-(hero-previous),Target.Radius+.45f);
                float ground=Projectile.GroundTime(p.Map,origin,travel,Target.Radius);
                float t=Mathf.Min(1,Mathf.Min(body,ground));
                Target.Center+=travel*t;
                if(body<=1 && body<=ground)
                    strikes.Add(new Strike(Projectile.EnemyDamage(combo,combo.DiveValue),origin,3));
                else if(ground<=1)Stuck=true;
                else if((Aim-Target.Center).sqrMagnitude>.0001f)return;
                Enter(Phase.Recover,now+combo.DiveRecoveryMs);
                return;
            }
            if(now+1e-6<DueMs)return;
            switch(State)
            {
                case Phase.Phones:
                    Projectile.Emit(shots,combo,3001,1,origin,hero-origin,now);
                    if(++sent<combo.PhoneCount)DueMs+=combo.PhoneIntervalMs;
                    else
                    {
                        Aim=hero;
                        Projectile.Emit(shots,combo,3002,1,origin,Aim-origin,now);
                        Enter(Phase.Horn,now+combo.HornIntervalMs);
                    }
                    break;
                case Phase.Horn:
                    Projectile.Emit(shots,combo,3003,1,origin,Aim-origin,now);
                    Enter(Phase.Rest,now+combo.HornRecoveryMs);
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
