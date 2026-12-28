using System;
using System.Collections.Generic;
using UnityEngine;
using static Jimi.Challenge.Act;

namespace Jimi
{
    public sealed partial class Challenge
    {
        static readonly Act[][] BirdChains={
            new[]{Phones,Horn},new[]{Swabs,Dive},new[]{Bomb,Horn},new[]{Recoil,Phones},new[]{Cross,Swabs},
            new[]{Rings,Wind,Laser},new[]{Sweep,Wheel,Volley},new[]{Act.Towers,Rings,Finale},
            new[]{Rise,Act.Towers,Cross,Wall,Finale,Exhaust}
        };
        static readonly Act[][] DogChains={
            new[]{Pounce,Bite,Tail},new[]{Pounce,Pounce,Slam},new[]{Bark,Pounce,Bite},
            new[]{Roar,Slam},new[]{Roar,Pounce,Pounce,Pounce,Slam,Exhaust}
        };
        static readonly string[] BirdNames={"A / PHONE","B / DIVE","C / BOMBS","D / PUSH","E / CROSS","DING DONG","SWEEP","CALL","ALL LINES"};
        static readonly string[] DogNames={"A / RUSH","B / CHASE","C / BARK","D / ROAR","RABID HUNT"};

        void Coordinate(Vector2 hero)
        {
            if(Actors.Count!=2 || Now<NextLink)return;
            var a=Actors[0];var d=Actors[1];
            if(a.Dead || d.Dead || a.Linked || d.Linked)return;
            bool ready(Boss b)=>b.Action==Wait && b.HP>0;
            if(!ready(a) || !ready(d))
            {
                if(ready(a))a.Until=Now+100;
                if(ready(d))d.Until=Now+100;
                return;
            }
            bool hot=a.Hot||d.Hot;
            Link=hot && !Advanced?3:Links<2?Links+1:rng.Next(1,hot?4:3);
            if(Link==3)Advanced=true;
            Links++;NextLink=Now+Rules.LinkCooldownMs;
            foreach(var b in Actors)
            {
                b.Linked=true;b.Rules=Rules;b.Name="LINK "+(char)('A'+Link-1);
                b.Chain=Link switch
                {
                    1=>b.Dog?new[]{Pounce}:new[]{Dive},
                    2=>b.Dog?new[]{Pounce,Pounce,Slam}:new[]{Bomb},
                    _=>b.Dog?new[]{Rings,Rings}:new[]{Cross}
                };
                b.Index=0;b.Sequence=-1;
                Set(b,Fly,800);
                b.Goal=Clamp(b,hero+new Vector2(b.Dog?-5:5,b.Dog?.2f:4));
            }
        }

        void Choose(Boss b,Vector2 hero)
        {
            b.Rules=Rules;
            int ultimate=b.Dog?4:8;
            int id=0;
            bool busy=Actors.Exists(other=>other!=b && other.Action is Laser or Finale or Cross or Wall);
            if(b.Hot && Now>=b.NextUltimate && !Actors.Exists(other=>other!=b && other.Action!=Wait && other.Sequence==(other.Dog?4:8)))
            {
                id=ultimate;b.NextUltimate=Now+Rules.UltimateCooldownMs;
            }
            else if(b.Count>0)
            {
                var diff=hero-b.Pos;
                float total=0;
                for(int i=0;i<(b.Dog?4:b.Hot?8:7);i++)
                {
                    if(b.Cool[i]>Now || i==b.Last && i==b.Prior)continue;
                    float weight=1;
                    if(diff.magnitude<3)weight=i==3?5:i==0?2:1;
                    else if(diff.magnitude>6)weight=i==2?4:2;
                    if(Mathf.Abs(diff.x)<2 && diff.y<0 && !b.Dog && i==2)weight+=4;
                    if(i==b.Last)weight*=.18f;
                    if(i==b.Prior)weight*=.5f;
                    if(!b.Dog && (i==4 || i==5 || i==7) && (busy || Shots.Count>24 || b.Cool[10]>Now))continue;
                    if(b.Dog && i==2 && Shots.Count>24)continue;
                    if(Mathf.Abs(b.Pos.x)>Player.HalfWidth-2 && i==1)weight*=1.8f;
                    if(hero.y-Player.Map.Ground(hero.x)>1 && i==2)weight*=1.5f;
                    if(b.Face*diff.x<0 && i==3)weight*=2;
                    if(b.HP*4<b.Max && i==1)weight*=1.25f;
                    total+=weight;
                    if(rng.NextDouble()*total<weight)id=i;
                }
            }
            b.Sequence=id;b.Count++;b.Prior=b.Last;b.Last=id;
            b.Cool[id]=Now+(id==3?6500:2400);
            if(!b.Dog && id is 4 or 5 or 7)b.Cool[10]=Now+8500;
            b.Name=(b.Dog?DogNames:BirdNames)[id];
            b.Chain=(b.Dog?DogChains:BirdChains)[id];b.Index=0;
            BeginNext(b,hero);
        }

        void BeginNext(Boss b,Vector2 hero)
        {
            if(b.Index>=b.Chain.Length)
            {
                b.Linked=false;
                int wait=b.Hot?rng.Next(100,401):rng.Next(300,801);
                Set(b,Wait,Math.Max(100,wait*(b.Solo?Rules.SoloIdle*.001:1)));
                return;
            }
            Act action=b.Chain[b.Index++];
            var r=b.Rules;
            b.Aim=hero;b.Face=Mathf.Sign(hero.x-b.Pos.x);
            int duration=action switch
            {
                Phones=>r.PhoneWindupMs+(r.PhoneCount-1)*r.PhoneIntervalMs,
                Horn=>r.HornIntervalMs*(b.Hot?2:1)+r.HornRecoveryMs,
                Swabs=>0, Dive=>r.DiveWindupMs+1800, Pounce=>r.DogChargeMs+1400,
                Bark=>1450, Bite=>980, Tail=>900, Roar=>1050, Slam=>1550,
                Bomb=>1700, Cross=>3000, Rings=>1700, Rise=>900, Wind=>1600, Laser=>2000,
                Wheel=>2100, Sweep=>1400, Wall=>2600, Volley=>1000, Act.Towers=>2200,
                Recoil=>1050, Finale=>2000, Exhaust=>3000,_=>700
            };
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
                    b.Cool[11]=Now+2800;
                    b.Goal=Clamp(b,b.Pos+Vector2.left*b.Face*4);
                    Area(b.Pos,3,b.Damage(520),250);Pressure(b,hero,700);break;
                case Swabs:
                    if(r.SwabCount>r.MaxProjectilesPerSpawn || (long)r.SwabCount*r.Shot(3004).Count>r.MaxActiveProjectiles-Shots.Count)
                    { Debug.LogWarning("Swab limit");break; }
                    for(int i=0;i<r.SwabCount;i++)
                    {
                        var from=Clamp(b,b.Pos+new Vector2((i-(r.SwabCount-1)*.5f)*.8f,1.2f));
                        Fire(b,3004,from,hero-from,r.SwabHoldMs+i*r.SwabIntervalMs,true);
                    }
                    break;
                case Roar:Area(b.Pos,3.6f,b.Damage(r.RoarValue),550);break;
                case Tail:
                    b.Face*=-1;
                    Area(b.Pos+Vector2.right*b.Face,2.25f,b.Damage(r.TailValue),400);break;
                case Bite:
                    for(int i=0;i<2;i++)Area(b.Pos+Vector2.right*b.Face*1.45f,1.45f,b.Damage(r.BiteValue),280+i*390);
                    break;
                case Rings:
                    Ring(b,320,6);Ring(b,460,3.6f);break;
                case Wind:
                    Pressure(b,hero,1450);
                    Fire(b,3002,b.Pos,hero-b.Pos,350);
                    break;
                case Sweep:case Wheel:case Laser:case Finale:
                    Beam(b,action,hero);
                    if(action==Laser && b.Hot)
                    {
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            var edge=new Vector2((Player.HalfWidth-.5f)*sign,hero.y+2);
                            Fire(b,3002,edge,hero-edge,650);
                        }
                    }
                    break;
                case Act.Towers:
                    for(int i=0;i<6;i++)
                    {
                        var at=Clamp(b,new Vector2((i%2==0?-1:1)*(Player.HalfWidth-1.6f),2+i/2*4));
                        if(!b.Hot || b.Sequence!=8)at=Clamp(b,hero+Katana.Dir(25+i*26)*5);
                        Tower(b,at,650+i*240);
                    }
                    break;
                case Wall:
                    for(int sign=-1;sign<=1;sign+=2)
                    for(int i=0;i<8;i++)
                    {
                        if(i==(sign<0?1:3))continue;
                        var at=new Vector2(sign*(Player.HalfWidth-.7f),.8f+i*1.65f);
                        Fire(b,3004,at,Vector2.left*sign,500);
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
                if(b.Dog)p.MotionValue=b.Rules.BarkValue;
                p.Damage=b.Damage(p.MotionValue);
                p.Explode=bomb;p.DelayMs=b.Hot && i%2==0?400:0;
            }
        }
        void ActStep(Boss b,Vector2 hero,Vector2 previous,List<Strike> hits)
        {
            var r=b.Rules;
            double elapsed=Now-b.Since;
            float u=Mathf.Clamp01((float)(elapsed/Math.Max(1,b.Until-b.Since)));
            switch(b.Action)
            {
                case Fall:
                    b.Pos=Clamp(b,b.Pos-Vector2.up*12*Runner.Dt);
                    if(b.Pos.y<=Player.Map.Ground(b.Pos.x)+b.Body.Radius+.001f)
                        Set(b,Break,Rules.FallDownMs+Rules.BreakMs);
                    return;
                case Break:if(Now>=b.Until)Set(b,Up,Rules.GetUpMs);return;
                case Up:case Act.Phase:if(Now>=b.Until)Set(b,Wait,200);return;
                case Wait:
                    float side=Mathf.Sign(b.Pos.x-hero.x);
                    float x=hero.x+side*(b.Dog?4:r.BirdDistance*.001f);
                    if(Mathf.Abs(x)>Player.HalfWidth-1)x=hero.x-side*4;
                    var hover=Clamp(b,new Vector2(x,Player.Map.Ground(x)+(b.Dog?r.DogHeight:r.BirdHeight)*.001f));
                    float speed=(b.Dog?r.DogSpeed:r.BirdSpeed)*.001f*(b.Solo?r.SoloMove*.001f:1);
                    b.Pos=Clamp(b,Vector2.MoveTowards(b.Pos,hover,speed*Runner.Dt));
                    b.Face=Mathf.Sign(hero.x-b.Pos.x);
                    if(Now>=b.Until)Choose(b,hero);
                    return;
                case Fly:case Rise:case Bomb:case Recoil:
                    b.Pos=Clamp(b,Vector2.Lerp(b.Start,b.Goal,Mathf.SmoothStep(0,1,u)));
                    if(b.Action==Bomb && b.Pulse<6 && elapsed>=b.Pulse*260)
                    {Fire(b,3001,b.Pos,Vector2.down,0,false,true);b.Pulse++;}
                    if(b.Action==Recoil && b.Pulse==0 && elapsed>500)
                    {Fire(b,3001,b.Pos,hero-b.Pos);b.Pulse++;}
                    break;
                case Phones:
                    while(b.Pulse<r.PhoneCount && elapsed>=r.PhoneWindupMs+b.Pulse*r.PhoneIntervalMs)
                    {Fire(b,3001,b.Pos,hero-b.Pos);b.Pulse++;}
                    if(Now>=b.Until && b.Index<b.Chain.Length && b.Chain[b.Index]==Horn)
                    {
                        var d=hero-b.Pos;
                        if((d.magnitude<2.6f || d.x*b.Face<0) && b.Cool[3]<=Now && b.Cool[11]<=Now){b.Chain=new[]{Recoil};b.Index=0;b.Cool[3]=Now+6500;}
                        else if(Mathf.Abs(d.x)<1 && d.y< -3){b.Chain=new[]{Bomb};b.Index=0;}
                        else if(d.magnitude>8){b.Chain=new[]{Dive};b.Index=0;}
                    }
                    break;
                case Horn:case Bark:
                    bool bark=b.Action==Bark;
                    if(b.Pulse<(bark?3:b.Hot?3:2) && elapsed>=(bark?300+b.Pulse*340:b.Pulse*r.HornIntervalMs))
                    {Fire(b,bark?(b.Hot?3003:3002):3002+b.Pulse%2,b.Pos,(bark?hero:b.Aim)-b.Pos);b.Pulse++;}
                    break;
                case Cross:
                    if(elapsed>=b.Pulse*260)
                    {
                        for(int i=0;i<4;i++)Fire(b,3001,b.Pos,Katana.Dir(i*90+b.Pulse*13*(b.Hot && b.Pulse>=6?-1:1)));
                        b.Pulse++;
                    }
                    break;
                case Volley:
                    if(b.Pulse<6 && elapsed>=b.Pulse*120)
                    {Fire(b,3004,b.Pos+Vector2.up*(b.Pulse*.28f-.7f),hero-b.Pos);b.Pulse++;}
                    break;
                case Slam:
                    if(elapsed<380)b.Pos=Clamp(b,b.Pos+Vector2.up*6*Runner.Dt);
                    else if(b.Pulse==0)
                    {
                        b.Pos=Clamp(b,b.Pos-Vector2.up*23*Runner.Dt);
                        if(b.Pos.y<=Player.Map.Ground(b.Pos.x)+b.Body.Radius+.001f)
                        {
                            bool giant=b.Sequence==4;
                            Area(b.Pos,giant?4:2.3f,b.Damage(giant?1550:r.SlamValue),0);
                            Shock(b,0);if(b.Hot)Shock(b,430);
                            b.Pulse=1;b.Until=Now+950;
                        }
                    }
                    break;
                case Pounce:case Dive:
                    bool dive=b.Action==Dive;
                    if(!dive && !b.Linked && elapsed<r.DogChargeMs*.6f)
                        b.Goal=Clamp(b,hero+(hero-b.Pos).normalized*1.45f);
                    if(b.Pulse==0 && elapsed>=(dive?r.DiveWindupMs:r.DogChargeMs))
                    {
                        var delta=Vector2.ClampMagnitude(b.Goal-b.Pos,(dive?r.DiveSpeed:r.DogPounceSpeed)*.001f*Runner.Dt*(b.Solo?r.SoloMove*.001f:1));
                        float touch=Projectile.Entry(b.Pos-previous,delta-(hero-previous),b.Body.Radius+.45f);
                        float floor=Projectile.GroundTime(Player.Map,b.Pos,delta,b.Body.Radius);
                        if(delta.y>=0 && floor==0)floor=float.PositiveInfinity;
                        var from=b.Pos;
                        b.Pos=Clamp(b,b.Pos+delta*Mathf.Min(1,Mathf.Min(touch,floor)));
                        if(touch<=1 && touch<=floor)hits.Add(new Strike(b.Damage(dive?r.DiveValue:r.PounceValue),from,3));
                        else if(floor<=1)b.Stuck=dive;
                        else if((b.Pos-b.Goal).sqrMagnitude>.0001f)return;
                        bool wall=!dive && b.Sequence==4 && Mathf.Abs(b.Pos.x)>=Player.HalfWidth-b.Body.Radius-.01f;
                        b.Pulse=1;b.Until=Now+(wall?850:0)+(dive?r.DiveRecoveryMs:120);
                        if(!dive && b.Hot && b.Index==1 && !b.Linked && b.Sequence!=4)
                        {var chain=new List<Act>(b.Chain);chain.Insert(b.Index,Pounce);b.Chain=chain.ToArray();}
                    }
                    break;
            }
            if(Now>=b.Until)BeginNext(b,hero);
        }
    }
}
