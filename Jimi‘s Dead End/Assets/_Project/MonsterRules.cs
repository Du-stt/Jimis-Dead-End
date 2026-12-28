using System;
using System.Collections.Generic;

namespace Jimi
{
    [Serializable] public class MonsterSpec
    {
        public int MonsterId,MaxHP,Attack,Speed,Height,Distance,Radius,SoloWaitMs,DuoWaitMs;
    }
    [Serializable] public class MonsterAction
    {
        public int ActionId,DurationMs,StartupMs,Count,IntervalMs,ProjectileId,AltId,RecoveryMs;
        public string Kind;
    }
    [Serializable] public class MonsterHit
    {
        public int ActionId,Segment,MotionValue,Radius,Reach,Speed,LifeMs;
    }
    [Serializable] public class MonsterPhase
    {
        public int MonsterId,EnrageHP,BreakRatio,MinIdleMs,MaxIdleMs,HotMinMs,HotMaxMs;
    }
    [Serializable] public class MonsterCombo
    {
        public int MonsterId,Slot,Near,Mid,Far,CooldownMs,Pressure,First,Second,Third,Fourth,Fifth,Sixth;
        public int[] Steps(){return new[]{First,Second,Third,Fourth,Fifth,Sixth};}
    }

    public partial class CombatRules
    {
        public MonsterSpec[] Monsters;
        public MonsterAction[] BossActions;
        public MonsterHit[] BossHits;
        public MonsterPhase[] Phases;
        public MonsterCombo[] Combos;
        public int BossAttackRate,FirstLinkMs,LinkMoveMs,LinkOffset,IdleFloorMs,FallSpeed,TransitionMs,BreakSecond,BreakThird,BreakLater;
        public int NearDistance,FarDistance,RecentWeight,PriorWeight,PressureCooldownMs,PressureLimit;
        public int WallStunMs,SlamRiseSpeed,TowerHP,TowerLifeMs,TowerShots,TowerIntervalMs,BombRadius,BombDelayMs;
        public int WheelRate,SweepRate,CrossStep,PushDelayMs,PushCooldownMs;
        public MonsterSpec Monster(int id){return Array.Find(Monsters,x=>x.MonsterId==id);}
        public MonsterPhase PhaseFor(int id){return Array.Find(Phases,x=>x.MonsterId==id);}
        public MonsterAction MoveFor(int id){return Array.Find(BossActions,x=>x.ActionId==id);}
        public MonsterAction MoveFor(int owner,string kind){return Array.Find(BossActions,x=>x.ActionId/100==owner && x.Kind==kind);}
        public MonsterHit HitFor(int id,int segment=1){return Array.Find(BossHits,x=>x.ActionId==id && x.Segment==segment);}
        public MonsterCombo Combo(int id,int slot){return Array.Find(Combos,x=>x.MonsterId==id && x.Slot==slot);}

        // The same checks run before writing JSON and before swapping a live configuration.
        public void CheckMonsters(Action<object,string,string> report)
        {
            if(Monsters==null || Phases==null || BossActions==null || BossHits==null || Combos==null)
                throw new Exception("Missing monster tables");
            foreach(var group in new object[][]{Monsters,Phases,BossActions,BossHits,Combos})
                foreach(var row in group)
                    foreach(var field in row.GetType().GetFields())
                        if(field.FieldType==typeof(int) && (int)field.GetValue(row)<0)report(row,field.Name,"Negative value");
            foreach(var m in Monsters)
            {
                if((m.MonsterId!=2001 && m.MonsterId!=2002) || Monster(m.MonsterId)!=m)report(m,"MonsterId","Invalid or duplicate monster");
                if(m.MaxHP<=0)report(m,"MaxHP","Must be positive");
                if(m.Radius<=0 || m.Radius>=ArenaHeight/2 || m.Radius>=ArenaWidth/2)report(m,"Radius","Invalid radius");
                if(m.Speed<=0)report(m,"Speed","Must be positive");
            }
            foreach(var p in Phases)
            {
                if(Monster(p.MonsterId)==null || PhaseFor(p.MonsterId)!=p)report(p,"MonsterId","Invalid or duplicate phase");
                if(p.EnrageHP>1000)report(p,"EnrageHP","Expected 0..1000");
                if(p.BreakRatio<=0)report(p,"BreakRatio","Must be positive");
                if(p.MaxIdleMs<p.MinIdleMs || p.MaxIdleMs==int.MaxValue)report(p,"MaxIdleMs","Invalid interval");
                if(p.HotMaxMs<p.HotMinMs || p.HotMaxMs==int.MaxValue)report(p,"HotMaxMs","Invalid interval");
            }
            string[] birds="Phones Horn Swabs Dive Bomb Recoil Cross Rings Wind Laser Sweep Wheel Volley Towers Rise Wall Finale Exhaust".Split(' ');
            string[] dogs="Pounce Bite Tail Bark Slam Roar Rings Exhaust".Split(' ');
            foreach(var a in BossActions)
            {
                int owner=a.ActionId/100;
                if(Monster(owner)==null || a.ActionId%100==0 || MoveFor(a.ActionId)!=a)report(a,"ActionId","Invalid or duplicate action");
                if(Array.IndexOf(owner==2001?birds:dogs,a.Kind)<0 || MoveFor(owner,a.Kind)!=a)report(a,"Kind","Unknown or duplicate kind");
                bool fires=Array.IndexOf("Phones Horn Swabs Bomb Recoil Cross Wind Laser Volley Towers Wall Bark".Split(' '),a.Kind)>=0;
                bool alt=a.Kind=="Horn" || a.Kind=="Bark";
                if(fires?Shot(a.ProjectileId)==null:a.ProjectileId!=0)report(a,"ProjectileId","Invalid projectile reference");
                if(alt?Shot(a.AltId)==null:a.AltId!=0)report(a,"AltId","Invalid secondary projectile");
                if(a.Count<1 || a.Count>MaxActiveProjectiles)report(a,"Count","Outside active limit");
                if((a.Kind=="Dive" || a.Kind=="Pounce") && (long)a.DurationMs+a.StartupMs>int.MaxValue)
                    report(a,"DurationMs","Movement timing overflow");
                if(a.Kind=="Cross" && a.IntervalMs==0)report(a,"IntervalMs","Cross requires a positive interval");
                long last=a.StartupMs+(a.Count-1L)*a.IntervalMs;
                if(last+a.RecoveryMs>int.MaxValue || a.Kind=="Horn" && last+a.IntervalMs+a.RecoveryMs>int.MaxValue)
                    report(a,"IntervalMs","Sequence duration overflow");
                if(Array.IndexOf("Bite Tail Roar Bark Bomb Volley Towers".Split(' '),a.Kind)>=0 && last>a.DurationMs)
                    report(a,"DurationMs","Last hit exceeds action duration");
            }
            foreach(var h in BossHits)
            {
                var a=MoveFor(h.ActionId);
                if(a==null){report(h,"ActionId","Missing action");continue;}
                if(h.Segment<1 || HitFor(h.ActionId,h.Segment)!=h || h.Segment>Segments(a.Kind))
                    report(h,"Segment","Invalid or duplicate segment");
                if((a.Kind=="Dive" || a.Kind=="Pounce" || a.Kind=="Slam" && h.Segment==1) && h.Speed==0)
                    report(h,"Speed","Movement needs positive speed");
            }
            foreach(var a in BossActions)
                for(int i=1;i<=Segments(a.Kind);i++)
                    if(HitFor(a.ActionId,i)==null)report(a,"ActionId","Missing Hit segment "+i);
            string[] fields="First Second Third Fourth Fifth Sixth".Split(' ');
            foreach(var row in Combos)
            {
                if(Monster(row.MonsterId)==null || Combo(row.MonsterId,row.Slot)!=row || !ValidSlot(row.MonsterId,row.Slot))
                    report(row,"Slot","Invalid or duplicate AI slot");
                if(row.Pressure>1)report(row,"Pressure","Expected 0 or 1");
                var ids=row.Steps();
                for(int i=0;i<ids.Length;i++)
                {
                    if(ids[i]==0 && i>0)continue;
                    if(ids[i]/100!=row.MonsterId || MoveFor(ids[i])==null || i>0 && ids[i-1]==0)
                        report(row,fields[i],"Invalid or non-contiguous action reference");
                }
            }
            for(int id=2001;id<=2002;id++)
            {
                var m=Monster(id);
                if(m==null || PhaseFor(id)==null)report(m,"MonsterId","Missing Monster/Phase "+id.ToString("D5"));
                foreach(string kind in id==2001?birds:dogs)
                    if(MoveFor(id,kind)==null)report(m,"MonsterId","Missing action "+kind);
                for(int slot=1;slot<=93;slot++)
                    if(ValidSlot(id,slot) && Combo(id,slot)==null)report(m,"MonsterId","Missing AI "+slot);
            }
            if(BossAttackRate<1 || BossAttackRate>1000)report(null,"BossAttackRate","Expected 1..1000");
            if(FallSpeed<=0 || FarDistance<NearDistance || TowerHP<=0 || BreakSecond<=0 || BreakThird<=0 || BreakLater<=0 ||
                TowerShots>MaxActiveProjectiles || (long)TowerIntervalMs*(TowerShots-1)>TowerLifeMs)
                report(null,"","Invalid challenge thresholds or tower settings");
        }
        static bool ValidSlot(int id,int slot){return slot>=1 && slot<=(id==2001?9:5) || slot>=91 && slot<=93;}
        static int Segments(string kind)
        {
            switch(kind)
            {
                case "Slam":return 3;
                case "Recoil":case "Rings":return 2;
                case "Dive":case "Wind":case "Laser":case "Sweep":case "Wheel":case "Finale":
                case "Pounce":case "Bite":case "Tail":case "Bark":case "Roar":return 1;
                default:return 0;
            }
        }
    }
}
