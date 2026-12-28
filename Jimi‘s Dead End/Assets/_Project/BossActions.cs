using System;
using System.Collections.Generic;
using UnityEngine;
using static Jimi.Challenge.Act;

namespace Jimi
{
    public sealed partial class Challenge
    {
        static Act[] ReadChain(CombatRules rules,MonsterCombo combo)
        {
            var chain=new List<Act>();
            foreach(int id in combo.Steps())
            {
                if(id==0)break;
                chain.Add((Act)Enum.Parse(typeof(Act),rules.MoveFor(id).Kind));
            }
            return chain.ToArray();
        }

        static readonly string[] BirdNames={"A / PHONE","B / DIVE","C / BOMBS","D / PUSH","E / CROSS","DING DONG","SWEEP","CALL","ALL LINES"};
        static readonly string[] DogNames={"A / RUSH","B / CHASE","C / BARK","D / ROAR","RABID HUNT"};

        void Coordinate(Vector2 hero)
        {
            if(Actors.Count!=2 || Now<NextLink)return;
            var a=Actors[0];var d=Actors[1];
            if(a.Dead || d.Dead || a.Linked || d.Linked)return;
            bool ready(Boss b)=>b.Action==Wait && b.HP>0 && Now>=b.ReadyMs;
            if(!ready(a) || !ready(d))
            {
                if(ready(a))a.Until=Now+100;
                if(ready(d))d.Until=Now+100;
                return;
            }
            bool hot=a.Hot||d.Hot;
            Link=hot && !Advanced?3:Links<2?Links+1:rng.Next(1,hot?4:3);
            if(Link==3)Advanced=true;
            Links++;NextLink=Now+Paced(Rules.LinkCooldownMs);
            foreach(var b in Actors)
            {
                b.ComboStartMs=Now;b.Linked=true;b.Rules=Rules;b.Name="LINK "+(char)('A'+Link-1);
                b.Chain=ReadChain(Opening,Opening.Combo(b.OwnerId,90+Link));
                b.Index=0;b.Sequence=-1;
                Set(b,Fly,Rules.LinkMoveMs);
                b.Goal=Clamp(b,hero+new Vector2((b.Dog?-1:1)*Rules.LinkOffset*.001f,b.Dog?.2f:4));
            }
        }

        void Choose(Boss b,Vector2 hero)
        {
            b.Rules=Rules;
            int ultimate=b.Dog?4:8;
            int id=b.Count==0?0:-1;
            bool busy=Actors.Exists(other=>other!=b && other.Action is Laser or Finale or Cross or Wall);
            if(b.Hot && Now>=b.NextUltimate && !Actors.Exists(other=>other!=b && other.Action!=Wait && other.Sequence==(other.Dog?4:8)))
            {
                id=ultimate;b.NextUltimate=Now+Paced(Rules.UltimateCooldownMs);
            }
            else if(b.Count>0)
            {
                var diff=hero-b.Pos;
                float total=0;
                for(int i=0;i<(b.Dog?4:b.Hot?8:7);i++)
                {
                    if(b.Cool[i]>Now || i==b.Last && i==b.Prior)continue;
                    var option=Opening.Combo(b.OwnerId,i+1);
                    float weight=diff.magnitude<Opening.NearDistance*.001f?option.Near:
                        diff.magnitude>Opening.FarDistance*.001f?option.Far:option.Mid;
                    if(weight==0)continue;
                    if(Mathf.Abs(diff.x)<2 && diff.y<0 && !b.Dog && i==2)weight+=4;
                    if(i==b.Last)weight*=Opening.RecentWeight*.001f;
                    if(i==b.Prior)weight*=Opening.PriorWeight*.001f;
                    if(option.Pressure!=0 && (busy || Shots.Count>Opening.PressureLimit || b.Cool[10]>Now))continue;
                    if(b.Dog && i==2 && Shots.Count>Opening.PressureLimit)continue;
                    if(Mathf.Abs(b.Pos.x)>Player.HalfWidth-2 && i==1)weight*=1.8f;
                    if(hero.y-Player.Map.Ground(hero.x)>1 && i==2)weight*=1.5f;
                    if(b.Face*diff.x<0 && i==3)weight*=2;
                    if(b.HP*4<b.Max && i==1)weight*=1.25f;
                    if(weight<=0)continue;
                    total+=weight;
                    if(rng.NextDouble()*total<weight)id=i;
                }
            }
            if(id<0){Set(b,Wait,100);return;}
            var choice=Opening.Combo(b.OwnerId,id+1);
            b.ComboStartMs=Now;b.Sequence=id;b.Count++;b.Prior=b.Last;b.Last=id;
            b.Cool[id]=Now+Paced(choice.CooldownMs);
            if(choice.Pressure!=0)b.Cool[10]=Now+Paced(Opening.PressureCooldownMs);
            b.Name=(b.Dog?DogNames:BirdNames)[id];
            b.Chain=ReadChain(Opening,choice);b.Index=0;
            BeginNext(b,hero);
        }

        void BeginNext(Boss b,Vector2 hero)
        {
            if(b.Index>=b.Chain.Length)
            {
                b.Linked=false;
                var p=b.PhaseData;
                int wait=b.Hot?rng.Next(p.HotMinMs,p.HotMaxMs+1):rng.Next(p.MinIdleMs,p.MaxIdleMs+1);
                // Pace the full start-to-start cycle without slowing active hits or projectiles.
                double idle=Math.Max(Opening.IdleFloorMs,wait*(b.Solo?Rules.SoloIdle*.001:1));
                double cycle=Now-b.ComboStartMs+idle;
                b.ReadyMs=b.ComboStartMs+Paced(cycle);
                Set(b,Wait,b.ReadyMs-Now);
                return;
            }
            Act action=b.Chain[b.Index++];
            var r=b.Rules=Rules;
            b.Aim=hero;b.Face=Mathf.Sign(hero.x-b.Pos.x);
            var m=b.Move=r.MoveFor(b.OwnerId,action.ToString());
            int duration=m.DurationMs;
            if(action==Phones)duration=m.StartupMs+(m.Count-1)*m.IntervalMs;
            if(action==Horn)duration=m.StartupMs+(m.Count-1+(b.Hot?1:0))*m.IntervalMs+m.RecoveryMs;
            if(action is Dive or Pounce)duration+=m.StartupMs;
            Set(b,action,duration);
            if(action is Dive or Pounce or Finale or Rings or Roar or Slam or Act.Towers)Chime=true;
            switch(action)
            {
                case Pounce:
                    b.Goal=Clamp(b,b.Linked?new Vector2(hero.x+3*b.Face,b.Pos.y):
                        hero+(hero-b.Pos).normalized*1.45f);
                    break;
                case Dive:b.Goal=hero;break;
                case Rise:b.Goal=Clamp(b,new Vector2(0,Player.Ceiling*.62f));break;
                case Bomb:b.Goal=Clamp(b,new Vector2(hero.x+5*b.Face,Mathf.Max(hero.y+4,b.Pos.y)));break;
                case Recoil:
                    b.Cool[11]=Now+Paced(r.PushCooldownMs);
                    b.Goal=Clamp(b,b.Pos+Vector2.left*b.Face*4);
                    StrikeArea(b,b.Hit(),r.PushDelayMs);Pressure(b,hero,b.Hit(2));break;
                case Swabs:
                    if(m.Count>r.MaxProjectilesPerSpawn || (long)m.Count*r.Shot(m.ProjectileId).Count>r.MaxActiveProjectiles-Shots.Count)
                    { Debug.LogWarning("Swab limit");break; }
                    for(int i=0;i<m.Count;i++)
                    {
                        var from=Clamp(b,b.Pos+new Vector2((i-(m.Count-1)*.5f)*.8f,1.2f));
                        Fire(b,m.ProjectileId,from,hero-from,m.StartupMs+i*m.IntervalMs,true);
                    }
                    break;
                case Roar:StrikeArea(b,b.Hit(),m.StartupMs);break;
                case Tail:
                    b.Face*=-1;
                    StrikeArea(b,b.Hit(),m.StartupMs);break;
                case Bite:
                    for(int i=0;i<m.Count;i++)StrikeArea(b,b.Hit(),m.StartupMs+i*m.IntervalMs);
                    break;
                case Rings:
                    Ring(b,m.StartupMs,b.Hit());Ring(b,m.StartupMs+m.IntervalMs,b.Hit(2));break;
                case Wind:
                    Pressure(b,hero,b.Hit());
                    Fire(b,m.ProjectileId,b.Pos,hero-b.Pos,m.StartupMs);
                    break;
                case Sweep:case Wheel:case Laser:case Finale:
                    Beam(b,action,hero);
                    if(action==Laser && b.Hot)
                    {
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var edge=new Vector2((Player.HalfWidth-.5f)*sign,hero.y+2);
                            Fire(b,m.ProjectileId,edge,hero-edge,650);
                        }
                    }
                    break;
                case Act.Towers:
                    for(int i=0;i<m.Count;i++)
                    {
                        var at=Clamp(b,new Vector2((i%2==0?-1:1)*(Player.HalfWidth-1.6f),2+i/2*4));
                        if(!b.Hot || b.Sequence!=8)at=Clamp(b,hero+Katana.Dir(25+i*26)*5);
                        Tower(b,at,m.StartupMs+i*m.IntervalMs);
                    }
                    break;
                case Wall:
                    for(int sign=-1;sign<=1;sign+=2)
                    for(int i=0;i<m.Count;i++)
                    {
                        if(i==(sign<0?1:3))continue;
                        var at=new Vector2(sign*(Player.HalfWidth-.7f),.8f+i*1.65f);
                        Fire(b,m.ProjectileId,at,Vector2.left*sign,m.StartupMs);
                    }
                    break;
            }
        }

        void Fire(Boss b,int id,Vector2 pos,Vector2 dir,int hold=0,bool retarget=false,bool bomb=false)
        {
            int first=Shots.Count;
            if(!Projectile.Emit(Shots,b.Rules,id,b.Body.Id,pos,dir,Now,hold,0,retarget))return;
            for(int i=first;i<Shots.Count;i++)
            {
                var p=Shots[i];
                if(b.Dog)p.MotionValue=b.Hit().MotionValue;
                p.Damage=b.Damage(p.MotionValue);
                p.Explode=bomb;p.DelayMs=b.Hot && i%2==0?b.Rules.BombDelayMs:0;
            }
        }
        void ActStep(Boss b,Vector2 hero,Vector2 previous,List<Strike> hits)
        {
            var r=b.Rules;
            var m=b.Move;
            double elapsed=Now-b.Since;
            float u=Mathf.Clamp01((float)(elapsed/Math.Max(1,b.Until-b.Since)));
            switch(b.Action)
            {
                case Fall:
                    b.Pos=Clamp(b,b.Pos-Vector2.up*Rules.FallSpeed*.001f*Runner.Dt);
                    if(b.Pos.y<=Player.Map.Ground(b.Pos.x)+b.Body.Radius+.001f)
                        Set(b,Break,Rules.FallDownMs+Rules.BreakMs);
                    return;
                case Break:if(Now>=b.Until)Set(b,Up,Rules.GetUpMs);return;
                case Up:case Act.Phase:if(Now>=b.Until)Set(b,Wait,200);return;
                case Wait:
                    float side=Mathf.Sign(b.Pos.x-hero.x);
                    float x=hero.x+side*(b.Base.Distance*.001f);
                    if(Mathf.Abs(x)>Player.HalfWidth-1)x=hero.x-side*b.Base.Distance*.001f;
                    var hover=Clamp(b,new Vector2(x,Player.Map.Ground(x)+b.Base.Height*.001f));
                    float speed=b.Base.Speed*.001f*(b.Solo?r.SoloMove*.001f:1);
                    b.Pos=Clamp(b,Vector2.MoveTowards(b.Pos,hover,speed*Runner.Dt));
                    b.Face=Mathf.Sign(hero.x-b.Pos.x);
                    if(Now>=b.Until && Now>=b.ReadyMs)Choose(b,hero);
                    return;
                case Fly:case Rise:case Bomb:case Recoil:
                    b.Pos=Clamp(b,Vector2.Lerp(b.Start,b.Goal,Mathf.SmoothStep(0,1,u)));
                    while(b.Action==Bomb && b.Pulse<m.Count && elapsed>=m.StartupMs+b.Pulse*m.IntervalMs)
                    {Fire(b,m.ProjectileId,b.Pos,Vector2.down,0,false,true);b.Pulse++;}
                    if(b.Action==Recoil && b.Pulse==0 && elapsed>=m.StartupMs)
                    {Fire(b,m.ProjectileId,b.Pos,hero-b.Pos);b.Pulse++;}
                    break;
                case Phones:
                    while(b.Pulse<m.Count && elapsed>=m.StartupMs+b.Pulse*m.IntervalMs)
                    {Fire(b,m.ProjectileId,b.Pos,hero-b.Pos);b.Pulse++;}
                    if(Now>=b.Until && b.Index<b.Chain.Length && b.Chain[b.Index]==Horn)
                    {
                        var d=hero-b.Pos;
                        if((d.magnitude<2.6f || d.x*b.Face<0) && b.Cool[3]<=Now && b.Cool[11]<=Now){b.Chain=new[]{Recoil};b.Index=0;b.Cool[3]=Now+Paced(Opening.Combo(b.OwnerId,4).CooldownMs);}
                        else if(Mathf.Abs(d.x)<1 && d.y< -3){b.Chain=new[]{Bomb};b.Index=0;}
                        else if(d.magnitude>8){b.Chain=new[]{Dive};b.Index=0;}
                    }
                    break;
                case Horn:case Bark:
                    bool bark=b.Action==Bark;
                    while(b.Pulse<m.Count+(!bark && b.Hot?1:0) && elapsed>=m.StartupMs+b.Pulse*m.IntervalMs)
                    {Fire(b,(bark?b.Hot:b.Pulse%2==1)?m.AltId:m.ProjectileId,b.Pos,(bark?hero:b.Aim)-b.Pos);b.Pulse++;}
                    break;
                case Cross:
                    if(elapsed>=m.StartupMs+b.Pulse*m.IntervalMs)
                    {
                        for(int i=0;i<m.Count;i++)Fire(b,m.ProjectileId,b.Pos,Katana.Dir(i*360f/m.Count+b.Pulse*r.CrossStep*(b.Hot && b.Pulse>=6?-1:1)));
                        b.Pulse++;
                    }
                    break;
                case Volley:
                    while(b.Pulse<m.Count && elapsed>=m.StartupMs+b.Pulse*m.IntervalMs)
                    {Fire(b,m.ProjectileId,b.Pos+Vector2.up*(b.Pulse*.28f-.7f),hero-b.Pos);b.Pulse++;}
                    break;
                case Slam:
                    if(elapsed<m.StartupMs)b.Pos=Clamp(b,b.Pos+Vector2.up*r.SlamRiseSpeed*.001f*Runner.Dt);
                    else if(b.Pulse==0)
                    {
                        b.Pos=Clamp(b,b.Pos-Vector2.up*b.Hit().Speed*.001f*Runner.Dt);
                        if(b.Pos.y<=Player.Map.Ground(b.Pos.x)+b.Body.Radius+.001f)
                        {
                            bool giant=b.Sequence==4;
                            StrikeArea(b,b.Hit(giant?2:1),0);
                            Shock(b,0);if(b.Hot)Shock(b,m.IntervalMs);
                            b.Pulse=1;b.Until=Now+m.RecoveryMs;
                        }
                    }
                    break;
                case Pounce:case Dive:
                    bool dive=b.Action==Dive;
                    if(!dive && !b.Linked && elapsed<m.StartupMs*.6f)
                        b.Goal=Clamp(b,hero+(hero-b.Pos).normalized*1.45f);
                    if(b.Pulse==0 && elapsed>=m.StartupMs)
                    {
                        var delta=Vector2.ClampMagnitude(b.Goal-b.Pos,b.Hit().Speed*.001f*Runner.Dt*(b.Solo?r.SoloMove*.001f:1));
                        float touch=Projectile.Entry(b.Pos-previous,delta-(hero-previous),b.Body.Radius+.45f);
                        float floor=Projectile.GroundTime(Player.Map,b.Pos,delta,b.Body.Radius);
                        if(delta.y>=0 && floor==0)floor=float.PositiveInfinity;
                        var from=b.Pos;
                        b.Pos=Clamp(b,b.Pos+delta*Mathf.Min(1,Mathf.Min(touch,floor)));
                        if(touch<=1 && touch<=floor)hits.Add(new Strike(b.Damage(b.Hit().MotionValue),from,3));
                        else if(floor<=1)b.Stuck=dive;
                        else if((b.Pos-b.Goal).sqrMagnitude>.0001f && Now<b.Until)return;
                        bool wall=!dive && b.Sequence==4 && Mathf.Abs(b.Pos.x)>=Player.HalfWidth-b.Body.Radius-.01f;
                        b.Pulse=1;b.Until=Now+(wall?r.WallStunMs:0)+m.RecoveryMs;
                        if(!dive && b.Hot && b.Index==1 && !b.Linked && b.Sequence!=4)
                        {var chain=new List<Act>(b.Chain);chain.Insert(b.Index,Pounce);b.Chain=chain.ToArray();}
                    }
                    break;
            }
            if(Now>=b.Until)BeginNext(b,hero);
        }
    }
}
