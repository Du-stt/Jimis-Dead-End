using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public sealed partial class Challenge
    {
        public enum Result { Active, Down, Lost, Victory, Complete }
        public enum Act { Wait, Fly, Pounce, Bite, Tail, Bark, Slam, Roar, Phones, Horn, Swabs, Dive, Bomb, Recoil,
            Cross, Rings, Laser, Wind, Towers, Sweep, Wheel, Wall, Volley, Rise, Finale, Exhaust, Fall, Break, Up, Phase }
        public sealed class Boss
        {
            public TrainingTarget Body;
            public bool Dog, Dead, Hot, Solo, Linked, Stuck;
            public int Max, Breaks, Last=-1, Prior=-1, Count;
            public long HP=>Math.Max(0,Max-Body.Total);
            public float Gauge, Limit, Face;
            public long Previous;
            public Act Action;
            public string Name="READY";
            public Vector2 Aim, Start, Goal;
            public double ComboStartMs,ReadyMs,Since, Until, NextUltimate, DeathMs;
            public int Pulse, Sequence, Index;
            public Act[] Chain=Array.Empty<Act>();
            public double[] Cool=new double[14];
            public int OwnerId=>Dog?2002:2001;
            public MonsterSpec Base;
            public MonsterPhase PhaseData;
            public MonsterAction Move;
            public MonsterHit Hit(int segment=1)=>Rules.HitFor(Move.ActionId,segment);
            public CombatRules Rules;
            public Vector2 Pos {get=>Body.Center;set=>Body.Center=value;}
            public bool Disabled=>Action is Act.Fall or Act.Break or Act.Up;
            public int Damage(int value)=>Mathf.RoundToInt(Base.Attack*.001f*value*(Solo?Rules.SoloAttack*.001f:1));
        }
        public readonly List<Boss> Actors=new();
        public readonly List<Zone> Zones=new();
        public readonly List<TrainingTarget> Towers=new();
        public readonly List<Projectile> Shots;
        public readonly Runner Player;
        public readonly Katana Sword;
        readonly CombatRules Opening;
        public CombatRules Rules;
        public Result Status;
        public double Now, WonMs, NextLink, Revival;
        public int Natural, Items, Full, Links;
        public bool Drinking, Chime, Advanced;
        public int Link;
        public float ReviveProgress=>Natural<=0?0:(float)(Revival/LifeTime);
        int LifeTime=>(Rules.NaturalCount-Natural) switch {0=>Rules.FirstLifeMs,1=>Rules.SecondLifeMs,_=>Rules.ThirdLifeMs};
        float heal;
        readonly System.Random rng;
        public Challenge(int mode,Runner player,Katana sword,List<Projectile> shots,int seed)
        {
            Player=player;Sword=sword;Shots=shots;Opening=Rules=sword.Rules;rng=new System.Random(seed);
            sword.Body.Challenge=true;
            Natural=Rules.NaturalCount;Items=Rules.ReviveItems;Full=Rules.FullItems;
            if(mode!=2)Add(false,mode);
            if(mode!=1)Add(true,mode);
            NextLink=Paced(Rules.FirstLinkMs);
        }
        double Paced(double ms)=>ms*1000d/Opening.BossAttackRate;
        void Add(bool dog,int mode)
        {
            var m=Rules.Monster(dog?2002:2001);
            var b=new Boss{Dog=dog,Base=m,PhaseData=Rules.PhaseFor(m.MonsterId),Max=m.MaxHP,Rules=Rules,
                Face=dog?1:-1,Until=Paced(mode==3?m.DuoWaitMs:m.SoloWaitMs),
                Body=new TrainingTarget(dog?2:1,0){Radius=m.Radius*.001f}};
            b.Pos=Clamp(b,Player.Foot+new Vector2(-b.Face*5,dog?1.5f:4.5f));
            b.Limit=Threshold(b);
            Actors.Add(b);
        }
        float Threshold(Boss b)
        {
            int growth=b.Breaks==0?1000:b.Breaks==1?Rules.BreakSecond:b.Breaks==2?Rules.BreakThird:Rules.BreakLater;
            return (float)Math.Ceiling((double)b.Max*b.PhaseData.BreakRatio*growth/1000000d);
        }
        Vector2 Clamp(Boss b,Vector2 pos)
        {
            float r=b.Body.Radius;
            pos.x=Mathf.Clamp(pos.x,r-Player.HalfWidth,Player.HalfWidth-r);
            pos.y=Mathf.Clamp(pos.y,Player.Map.Ground(pos.x)+r,Player.Ceiling-r);
            return pos;
        }
        public void Heal(bool hold,bool instant,bool accelerate,bool use)
        {
            var body=Sword.Body;
            Drinking=false;
            if(Status==Result.Down)
            {
                if(Natural>0)Revival+=BattleClock.StepMs*(accelerate?Rules.ReviveSpeed*.001:1);
                if(use && Items>0)Items--;
                else if(Natural>0 && Revival>=LifeTime)Natural--;
                else return;
                body.HP=Math.Max(1,Mathf.RoundToInt(body.MaxHP*Rules.LifeHP*.001f));
                body.Stamina=body.MaxStamina*Rules.LifeStamina*.001f;
                body.StunEnd=body.PushEnd=body.ReleaseEnd=body.ProtectionEnd=0;
                body.SafeUntilMs=Now+Rules.LifeSafeMs;
                body.Launched=body.Guarding=false;Player.Constrain();Player.Velocity=Vector2.zero;
                Status=Result.Active;Revival=0;body.Result="REVIVED";
                return;
            }
            if(Status!=Result.Active)return;
            if(instant && Full>0 && body.HP<body.MaxHP){Full--;body.HP=body.MaxHP;}
            if(!hold || !Sword.Free || body.Locked(Now) || body.Guarding)return;
            Drinking=true;Sword.ClearIntent();
            if(body.HP>=body.MaxHP)return;
            heal+=body.MaxHP*.001f*Rules.DrinkRate*Runner.Dt;
            body.HP=Math.Min(body.MaxHP,body.HP+(int)heal);heal-=(int)heal;
        }
        public void Step(double now,Vector2 hero,Vector2 previous,List<Strike> hits)
        {
            Now=now;Chime=false;
            if(Status==Result.Victory && now>=WonMs+Rules.VictorySlowMs*Rules.VictoryRate*.001+Rules.ResultDelayMs)Status=Result.Complete;
            if(Status is not (Result.Active or Result.Down))return;
            Coordinate(hero);
            foreach(var b in Actors)if(!b.Dead){caster=b;ActStep(b,hero,previous,hits);}
            caster=null;
            foreach(var shot in Shots)
            {
                shot.Advance(now,Sword,hero,hits);
                if(shot.Explode && shot.OnGround && !shot.Reflected)
                    Area(shot.Position,shot.Snapshot.BombRadius*.001f,shot.Damage,shot.DelayMs);
            }
            ZonesStep(hero,hits);
            Sword.Body.Receive(now,hero,Sword.Aim,Sword,hits);
            for(int i=Shots.Count-1;i>=0;i--)Shots[i].Split(now,Shots);
            Shots.RemoveAll(p=>p.Consumed);
            Finish();
        }
        public void Finish()
        {
            int living=0;
            foreach(var b in Actors)
            {
                if(b.Dead)continue;
                long change=b.Body.Total-b.Previous;b.Previous=b.Body.Total;
                if(b.HP==0)
                {
                    b.Dead=true;b.DeathMs=Now;b.Body.Mode=TargetMode.Invincible;
                    Cancel(b,true);continue;
                }
                living++;
                if(!b.Disabled)b.Gauge+=change;
                if(b.Action==Act.Phase)continue;
                if(!b.Disabled && b.Gauge>=b.Limit)
                {
                    b.Gauge=0;b.Breaks++;
                    b.Limit=Threshold(b);
                    Cancel(b,false);b.Name="BREAK";Set(b,Act.Fall,0);
                }
                else if(!b.Hot && !b.Disabled && b.HP*1000L<=b.Max*(long)b.PhaseData.EnrageHP)
                {
                    Cancel(b,false);b.Hot=true;b.Name="RAGE";Set(b,Act.Phase,Rules.TransitionMs);Chime=true;
                }
            }
            if(living==0)
            {
                Status=Result.Victory;WonMs=Now;Shots.Clear();Zones.Clear();Towers.Clear();
                if(Sword.Body.HP<=0)Sword.Body.HP=1;
                return;
            }
            if(living==1 && Actors.Count==2)foreach(var b in Actors)if(!b.Dead && b.Action==Act.Wait)b.Solo=true;
            if(Status==Result.Active && Sword.Body.HP<=0)
            {
                Status=Natural+Items>0?Result.Down:Result.Lost;
                Sword.Body.Guarding=false;Sword.Body.Result="DOWN";
            }
        }
        void Cancel(Boss b,bool death)
        {
            b.Chain=Array.Empty<Act>();b.Index=0;
            Zones.RemoveAll(z=>z.Owner==b && (z.Attached || !death && z.Generator==null && Now<z.StartMs));
            if(!death)Shots.RemoveAll(p=>p.Owner==b.Body.Id && p.SpawnMs>Now);
            if(!b.Linked)return;
            b.Linked=false;
            foreach(var a in Actors)if(a.Linked && !a.Dead && a.HP>0)
            {
                a.Linked=false;Cancel(a,false);Set(a,Act.Wait,700);
            }
        }
        void Set(Boss b,Act act,double ms)
        {
            b.Action=act;b.Since=Now;b.Until=Now+ms;b.Pulse=0;b.Start=b.Pos;b.Stuck=false;
        }
    }
}
