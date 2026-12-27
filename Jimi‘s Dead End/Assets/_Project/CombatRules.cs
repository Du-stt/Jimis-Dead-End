using System;
#if !CONFIG_EXPORT
using UnityEngine;
#endif
namespace Jimi
{
    [Serializable] public class Skill : Move
    {
        public int Travel, Armor, WaveValue, WaveRange, WaveSpeed, WaveHeight, WaveWidth;
    }
    [Serializable] public class CombatRules
    {
        public string Guard,Dodge,SheatheA,SheatheB,ForesightKey,SheatheKey,AssistKey;
        public int ColumnWidth,ColumnHeight,DashWidth,ForesightRecoverRatio,TestMotionValue,StaggerThreshold,StaggerRatio;
        public int BlueCost,BlueIntervalMs,ReflectRatio,ReflectSpeed,CorrectAngle,GainRatio,AttackPeriodMs,TestDamage;
        public Skill[] Skills;
        public Skill Get(int id){return Array.Find(Skills,x=>x.Id==100100+id);}
        public static CombatRules Load(string json)
        {
#if CONFIG_EXPORT
            var rules=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<CombatRules>(json);
#else
            var rules=JsonUtility.FromJson<CombatRules>(json);
#endif
            if(rules==null || rules.Skills==null || rules.Skills.Length!=15 || rules.BlueCost<=0 || rules.BlueIntervalMs<=0 || rules.AttackPeriodMs<800 ||
                rules.StaggerRatio<0 || rules.TestMotionValue<0 || rules.ForesightRecoverRatio<0 || rules.CorrectAngle<0 || rules.CorrectAngle>180 ||
                rules.ColumnWidth<=0 || rules.ColumnHeight<=0 || rules.DashWidth<=0 || rules.StaggerThreshold<=0 || rules.TestDamage<0 || rules.GainRatio<0 || rules.ReflectSpeed<=0 || rules.ReflectRatio<0) throw new Exception("Combat settings");
            for(int i=1;i<=15;i++)
            {
                var m=rules.Get(i);
                if(m==null || m.WaveValue<0 || m.MoveRatio<0 || m.Length<=0 || m.Radius<0 || m.Arc<0 || m.Arc>360 ||
                    m.PhysicalType!=(i==2?"Pierce":"Slash") || m.WeaponId!=1001 || m.StartupMs<0 || m.ActiveMs<0 || m.RecoveryMs<0 ||
                    m.ReturnDelayMs<0 || m.Cost<0 || m.Gain<0 || m.MotionValue<0 || m.Armor<0 || m.Armor>2 ||
                    (m.ActiveMs==0 && i!=12 && i!=13) || m.Travel<0 ||
                    ((i==6 || i==7 || i==9 || i==10) && (m.WaveSpeed<=0 || m.WaveRange<=0 || m.WaveWidth<=0 || m.WaveHeight<=0)))
                    throw new Exception("Invalid katana action "+i);
            }
            return rules;
        }
    }
}
