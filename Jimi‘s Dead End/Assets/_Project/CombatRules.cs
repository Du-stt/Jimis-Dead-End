using System;
#if !CONFIG_EXPORT
using UnityEngine;
#endif
namespace Jimi
{
    [Serializable] public class ShotSpec
    {
        public int ProjectileId, Speed, Diameter, LifetimeMs, MotionValue, Count, Spread, TurnRate, TrackMs, SplitMs, ChildId;
    }
    [Serializable] public class Skill : Move
    {
        public int LinkRatio, Travel, Armor, WaveValue, WaveRange, WaveSpeed, WaveHeight, WaveWidth;
    }
    [Serializable] public class SpiritStage
    {
        public int Id, Index, OffsetMs, BladeValue, WaveValue, Travel, Gain, Counter, Sheathe;
    }
    [Serializable] public class CombatRules
    {
        public string Guard,Dodge,SheatheA,SheatheB,ForesightKey,SheatheKey,AssistKey;
        public int ColumnWidth,ColumnHeight,DashWidth,ForesightRecoverRatio,TestMotionValue,StaggerThreshold,StaggerRatio;
        public int BlueCost,BlueIntervalMs,ReflectRatio,ReflectSpeed,CorrectAngle,GainRatio,AttackPeriodMs,TestDamage;
        public int AttackRangeRatio, SkillTravelRatio, ProjectileSpeedRatio, ProjectileSizeRatio;
        public int CameraViewRatio, CameraMin, CameraMax, CameraOffset, CameraDeadZone;
        public int ArenaWidth, ArenaHeight, RollTravel, EnemySpeed, CleanupMargin;
        public ShotSpec[] Projectiles;
        public int DogAttack, DogSpeed, DogHeight, DogPounceSpeed, DogChargeMs;
        public int PounceValue, BiteValue, TailValue, SlamValue, RoarValue;
        public int BarkValue, BirdShare, EnrageHP, SoloAttack, SoloMove;
        public int SoloIdle, BreakRatio, FallDownMs, BreakMs, GetUpMs;
        public int NaturalCount, ReviveItems, FirstLifeMs, SecondLifeMs, ThirdLifeMs;
        public int ReviveSpeed, LifeHP, LifeStamina, LifeSafeMs, DrinkRate;
        public int DrinkMove, FullItems, VictorySlowMs, VictoryRate, ResultDelayMs;
        public int LinkCooldownMs, UltimateCooldownMs;
        void CheckChallenge()
        {
            if(BirdShare<=0 || BirdShare>=1000 || EnrageHP<0 || EnrageHP>1000 || BreakRatio<=0 ||
                NaturalCount<0 || NaturalCount>3 || FirstLifeMs<=0 || SecondLifeMs<=0 || ThirdLifeMs<=0 ||
                LifeHP<=0 || LifeHP>1000 || LifeStamina<0 || LifeStamina>1000 || ReviveSpeed<=0 ||
                VictoryRate<=0 || VictoryRate>1000 || DogSpeed<=0 || DogPounceSpeed<=0 || SoloMove<=0 ||
                DrinkMove>1000 || SoloIdle<0)throw new Exception("Challenge settings");
            foreach(var field in typeof(CombatRules).GetFields())
                if(field.FieldType==typeof(int) && (int)field.GetValue(this)<0)throw new Exception(field.Name);
        }
        public int MaxActiveProjectiles, MaxProjectilesPerSpawn, MaxSplitDepth;
        public int BirdHP, BirdAttack, BirdHeight, BirdDistance, BirdSpeed, PhoneWindupMs, PhoneCount, PhoneIntervalMs;
        public int HornIntervalMs, HornRecoveryMs, SwabCount, SwabHoldMs, SwabIntervalMs;
        public int DiveWindupMs, DiveSpeed, DiveValue, DiveRecoveryMs;
        public ShotSpec Shot(int id){return Array.Find(Projectiles,p=>p.ProjectileId==id);}
        void CheckShots()
        {
            if(Projectiles==null || MaxActiveProjectiles<=0 || MaxProjectilesPerSpawn<=0 || MaxSplitDepth<0 ||
                BirdHP<=0 || BirdAttack<0 || BirdHeight<0 || BirdDistance<0 || BirdSpeed<=0 || PhoneWindupMs<0 ||
                PhoneCount<1 || PhoneIntervalMs<=0 || HornIntervalMs<0 || HornRecoveryMs<0 || SwabCount<=0 ||
                SwabIntervalMs<0 || SwabHoldMs<0 || DiveWindupMs<0 || DiveSpeed<=0 || DiveValue<0 || DiveRecoveryMs<0)
                throw new Exception("Projectile or bird settings");
            for(int i=3001;i<=3005;i++)if(Shot(i)==null)throw new Exception("Missing "+i.ToString("D5"));
            foreach(var p in Projectiles)
            {
                if(p.ProjectileId<3001 || p.ProjectileId>3999 || Shot(p.ProjectileId)!=p || p.Speed<=0 ||
                    p.Diameter<=0 || p.LifetimeMs<=0 || p.MotionValue<0 || p.Count<1 || p.Spread<0 || p.Spread>360 ||
                    p.TurnRate<0 || p.TrackMs<0 || p.SplitMs<0 || (p.ChildId==0)!=(p.SplitMs==0) || p.SplitMs>=p.LifetimeMs)
                    throw new Exception("Invalid projectile "+p.ProjectileId);
                var q=p;
                for(int depth=0;q.ChildId!=0;depth++)
                {
                    q=Shot(q.ChildId);
                    if(q==null || depth>=Projectiles.Length)throw new Exception("Missing or cyclic child "+p.ProjectileId);
                }
            }
        }
        public Skill[] Skills;
        public SpiritStage[] Stages;
        public int MaxSpirit, AssistStart, ForesightWindowMs, IaiWindowMs, HelmEnhanced, HelmHits, HelmTripleHits, HelmIntervalMs;
        public int LevelBonus, Level1Ms, Level2Ms, Level3Ms;
        public Skill Get(int id){return Array.Find(Skills,x=>x.Id==100100+id);}
        static int Scale(int value,int ratio){return checked((int)Math.Round((double)value*ratio/1000d,MidpointRounding.AwayFromZero));}
        void ApplyScale()
        {
            foreach(var m in Skills)
            {
                if(m.Id==100113)continue;
                m.Length=Scale(m.Length,AttackRangeRatio);
                m.Radius=Scale(m.Radius,AttackRangeRatio);
                m.Travel=Scale(m.Travel,SkillTravelRatio);
                m.WaveRange=Scale(m.WaveRange,AttackRangeRatio);
                m.WaveWidth=Scale(m.WaveWidth,ProjectileSizeRatio);
                m.WaveHeight=Scale(m.WaveHeight,ProjectileSizeRatio);
                m.WaveSpeed=Scale(m.WaveSpeed,ProjectileSpeedRatio);
            }
            foreach(var stage in Stages)stage.Travel=Scale(stage.Travel,SkillTravelRatio);
            DashWidth=Scale(DashWidth,AttackRangeRatio);
            RollTravel=Scale(RollTravel,SkillTravelRatio);
            EnemySpeed=Scale(EnemySpeed,ProjectileSpeedRatio);
        }
        public static CombatRules Load(string json)
        {
#if CONFIG_EXPORT
            var rules=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<CombatRules>(json);
#else
            var rules=JsonUtility.FromJson<CombatRules>(json);
#endif
            if(rules==null || rules.Skills==null || rules.Skills.Length!=16 || rules.BlueCost<=0 || rules.BlueIntervalMs<=0 || rules.AttackPeriodMs<800 ||
                rules.StaggerRatio<0 || rules.TestMotionValue<0 || rules.ForesightRecoverRatio<0 || rules.CorrectAngle<0 || rules.CorrectAngle>180 ||
                rules.ColumnWidth<=0 || rules.ColumnHeight<=0 || rules.DashWidth<=0 || rules.StaggerThreshold<=0 || rules.TestDamage<0 || rules.GainRatio<0 || rules.ReflectSpeed<=0 || rules.ReflectRatio<0) throw new Exception("Combat settings");
            for(int i=1;i<=16;i++)
            {
                var m=rules.Get(i);
                if(m==null || m.LinkRatio<0 || m.LinkRatio>1000 || m.WaveValue<0 || m.MoveRatio<0 || m.Length<=0 || m.Radius<0 || m.Arc<0 || m.Arc>360 ||
                    m.PhysicalType!=(i==2?"Pierce":"Slash") || m.WeaponId!=1001 || m.StartupMs<0 || m.ActiveMs<0 || m.RecoveryMs<0 ||
                    m.ReturnDelayMs<0 || m.Cost<0 || m.Gain<0 || m.MotionValue<0 || m.Armor<0 || m.Armor>2 ||
                    (m.ActiveMs==0 && i!=12 && i!=13) || m.Travel<0 ||
                    ((i==16 || i==6 || i==7 || i==9 || i==10) && (m.WaveSpeed<=0 || m.WaveRange<=0 || m.WaveWidth<=0 || m.WaveHeight<=0)))
                    throw new Exception("Invalid katana action "+i);
            }
            if(rules.AssistStart<0 || rules.MaxSpirit<=0 || rules.AssistStart>rules.MaxSpirit || rules.ForesightWindowMs<0 || rules.IaiWindowMs<0 ||
                rules.HelmEnhanced<0 || rules.HelmHits<=0 || rules.HelmTripleHits<=0 || rules.HelmIntervalMs<=0 ||
                rules.LevelBonus<0 || rules.Level1Ms<=0 || rules.Level2Ms<=0 || rules.Level3Ms<=0 ||
                rules.Stages==null || rules.Stages.Length!=3)throw new Exception("Katana parameters");
            var third=rules.Get(16);
            for(int i=0;i<3;i++)
            {
                var stage=rules.Stages[i];
                if(stage==null || stage.Id!=third.Id || stage.Index!=i+1 || stage.BladeValue<0 || stage.WaveValue<0 ||
                    stage.Gain<0 || stage.Travel<0 || stage.Counter<0 || stage.Counter>1 || stage.Sheathe<0 || stage.Sheathe>1 ||
                    (i==0 ? stage.OffsetMs!=third.StartupMs : stage.OffsetMs<rules.Stages[i-1].OffsetMs+200) ||
                    stage.OffsetMs+200>third.StartupMs+third.ActiveMs)throw new Exception("SpiritStage "+(i+1));
            }
            if(rules.AttackRangeRatio<=0 || rules.SkillTravelRatio<0 || rules.ProjectileSpeedRatio<=0 ||
                rules.ProjectileSizeRatio<=0 || rules.CameraMin<=0 || rules.CameraViewRatio<rules.CameraMin ||
                rules.CameraViewRatio>rules.CameraMax || rules.CameraOffset<0 || rules.CameraOffset>100 ||
                rules.CameraDeadZone<0 || rules.ArenaWidth<1000 || rules.ArenaHeight<1000 ||
                rules.RollTravel<0 || rules.EnemySpeed<=0 || rules.CleanupMargin<0)throw new Exception("Arena parameters");
#if !CONFIG_EXPORT
            rules.ApplyScale();
#endif
            rules.CheckShots();
            rules.CheckChallenge();
            return rules;
        }
    }
}
