using System;

namespace Jimi
{
    [Serializable]
    public class Move
    {
        public int Id, WeaponId;
        public string PhysicalType;
        public int StartupMs, ActiveMs, RecoveryMs, ReturnDelayMs, MoveRatio, MotionValue, Gain, Cost, Length, Arc, Radius;
        public void Validate()
        {
            if (WeaponId != 1001 || Id / 100 != WeaponId || (Id != 100101 && Id != 100102))
                throw new Exception("Invalid action / weapon reference");
            if (PhysicalType != "Slash" && PhysicalType != "Pierce") throw new Exception("Invalid PhysicalType");
            if (StartupMs < 0 || ActiveMs <= 0 || RecoveryMs < 0 || ReturnDelayMs < 0 ||
                MoveRatio < 0 || MotionValue < 0 || Gain < 0 || Cost < 0 || Length <= 0 ||
                Arc < 0 || Arc > 360 || Radius < 0) throw new Exception("Invalid timing, range or resource");
        }
    }

    [Serializable]
    public sealed class TrainingConfig
    {
        public int LowMoveRatio, DefaultReturnDelayMs, ComboWindowMs, NormalBufferMs, ComboBufferMs;
        public int AccelMs, BrakeMs, ReverseMs, AirAccelRatio, AirBrakeRatio, JumpCount, JumpHeight,
            AirJumpHeight, RiseMs, FallMs, MaxFallSpeed, ShortRatio, CoyoteMs, JumpBufferMs, DropRepeatMs, DeadZone;
        public int DamageReductionCap, Slash, Pierce, Taken, Reduction, Seed;
        public string Left, Right, Jump, Drop, Primary, Secondary, Special;
        public int Id, MaxHP, ATK, MaxStamina, CritRate, CritDamage, AttackSpeed, MoveSpeed, DamageBonus, HelmDelayMs;
        public Move[] Actions;

        public Move Find(int id) { return Array.Find(Actions, a => a.Id == id); }

        public void Validate()
        {
            if (Id != 1001 || MaxHP <= 0 || ATK < 0 || MaxStamina < 0 || AttackSpeed <= 0 || MoveSpeed < 0 ||
                DamageReductionCap < 0 || DamageReductionCap > 1000 || LowMoveRatio < 0 ||
                JumpCount < 1 || JumpHeight <= 0 || AirJumpHeight <= 0 || RiseMs <= 0 || FallMs <= 0 ||
                MaxFallSpeed <= 0 || ShortRatio < 0 || ShortRatio > 1000 || AirAccelRatio < 0 || AirBrakeRatio < 0 ||
                DeadZone < 0 || Actions == null || Actions.Length != 2) throw new Exception("Invalid training parameters");
            foreach (var field in typeof(TrainingConfig).GetFields())
            {
                if (field.Name.EndsWith("Ms") && (int)field.GetValue(this) < 0) throw new Exception(field.Name);
                if (field.FieldType == typeof(string) && string.IsNullOrWhiteSpace((string)field.GetValue(this)))
                    throw new Exception(field.Name);
            }
            foreach (var action in Actions) action.Validate();
            if (Actions[0].Id == Actions[1].Id) throw new Exception("Duplicate action");
        }
    }
}
