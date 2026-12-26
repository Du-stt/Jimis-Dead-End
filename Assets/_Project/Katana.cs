using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public enum Phase { Idle, Startup, Active, Recovery, Link }
    [Flags] public enum Keys { None=0, Left=1, Right=2, Jump=4, Drop=8, Primary=16, Secondary=32, Special=64 }

    public sealed class Katana
    {
        public Move Attack;
        public TrainingConfig Snapshot;
        public Phase State;
        public double StartMs, OpenMs, EndMs, ActiveMs, RecoveryMs, PhaseEndMs;
        public double PendingUntilMs = -1, BufferUntilMs = -1;
        public Keys Pending, Buffered;
        public float From, To, Angle;
        public bool Infinite;
        public int Spirit, Hits;
        public long Total;
        public double FirstHitMs;
        public readonly Queue<string> History = new Queue<string>();
        readonly HitLedger ledger;
        bool waiting;
        public Katana(int seed) { ledger = new HitLedger(seed); }
        public bool Free => State == Phase.Idle || State == Phase.Link;
        const Keys Combo = Keys.Special | Keys.Secondary;

        public void Log(double now, string message)
        {
            if (History.Count >= 8) History.Dequeue();
            History.Enqueue($"{now,6:0}  {message}");
        }

        void Queue(Keys key, double now, TrainingConfig c)
        {
            if (Buffered == Combo && key != Combo) return;
            Buffered = key;
            BufferUntilMs = now + (key == Combo ? c.ComboBufferMs : c.NormalBufferMs);
            waiting = false;
            Log(now, "queue " + key);
        }

        // Only the training branch competes for RMB. C+RMB reuses thrust until module 08.
        public void Recognize(Keys pressed, Keys held, double now, TrainingConfig c, double realMs)
        {
            if (Pending != 0 && realMs > PendingUntilMs + 1e-6)
            {
                if (Pending == Keys.Secondary && now < EndMs) Queue(Pending, now, c);
                else Log(now, "chord expired");
                Pending = 0;
            }
            if ((pressed & Combo) != 0 && (Pending != 0 || (Attack?.Id == 100101 && now < EndMs)))
            {
                if (((held | pressed | Pending) & Combo) == Combo)
                {
                    Pending = 0;
                    Queue(Combo, now, c);
                    return;
                }
                if (Pending == 0)
                {
                    Pending = pressed & Combo;
                    PendingUntilMs = realMs + c.ComboWindowMs;
                    Log(now, "wait " + Pending);
                }
            }
            if ((pressed & Keys.Primary) != 0 && now >= EndMs) Queue(Keys.Primary, now, c);
        }

        public void Tick(double now, TrainingConfig c, Keys pressed, Keys held, float aim, double? realMs=null)
        {
            if (pressed != 0) Log(now, "+" + pressed);
            if (Buffered != 0 && (now > BufferUntilMs || (Buffered != Keys.Primary && now >= EndMs)))
            {
                Log(now,"expired " + Buffered);
                Buffered = 0;
            }
            Recognize(pressed, held, now, c, realMs ?? now);
            if (now >= EndMs) Attack = null;
            if (Buffered != 0 && Pending == 0 && now >= OpenMs)
            {
                var move = c.Find(Buffered == Keys.Primary ? 100101 : 100102);
                if (Spirit >= move.Cost || Infinite)
                {
                    Attack = move;
                    Snapshot = c;
                    Spirit = Infinite ? 100 : Spirit - move.Cost;
                    StartMs = now;
                    double scale = 1000d / c.AttackSpeed;
                    ActiveMs = now + move.StartupMs * scale;
                    RecoveryMs = ActiveMs + move.ActiveMs * scale;
                    OpenMs = RecoveryMs + move.RecoveryMs * scale;
                    EndMs = OpenMs + move.ReturnDelayMs;
                    ledger.BeginCast();
                    Angle = aim;
                    Log(now, $"cast {move.Id:D7}");
                    Buffered = 0;
                }
                else if (!waiting) { Log(now,"low spirit"); waiting = true; }
            }
            if (Attack == null) { State = Phase.Idle; PhaseEndMs = now; return; }
            if (now < ActiveMs) { State = Phase.Startup; PhaseEndMs = ActiveMs; Angle = aim; }
            else if (now < RecoveryMs) { State = Phase.Active; PhaseEndMs = RecoveryMs; }
            else if (now < OpenMs) { State = Phase.Recovery; PhaseEndMs = OpenMs; }
            else { State = Phase.Link; PhaseEndMs = EndMs; }
            From = Mathf.Clamp01((float)((now - ActiveMs) / (RecoveryMs - ActiveMs)));
            To = Mathf.Clamp01((float)((now + BattleClock.StepMs - ActiveMs) / (RecoveryMs - ActiveMs)));
            if (To > 0 && From == 0)
            {
                Angle = aim;
                // This step already swept the first part of the active interval.
                State = Phase.Active;
                PhaseEndMs = RecoveryMs;
            }
        }

        public static Vector2 Dir(float angle) => new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad), Mathf.Sin(angle*Mathf.Deg2Rad));
        public float Blade(float t) => Angle + (Attack.PhysicalType == "Slash" ?
            Mathf.Sign(Dir(Angle).x) * Attack.Arc * (.5f - t) : 0);

        static float Distance(Vector2 offset, float angle, float length)
        {
            var dir = Dir(angle);
            return (offset - dir * Mathf.Clamp(Vector2.Dot(offset, dir), 0, length)).magnitude;
        }

        public bool Contact(Vector2 offset, float radius)
        {
            float length = Attack.Length * .001f;
            if (Attack.PhysicalType == "Pierce")
                return Distance(offset, Angle, length) <= radius + Attack.Radius * .001f;
            float delta = Mathf.Abs(Mathf.DeltaAngle(Blade((From+To)*.5f), Mathf.Atan2(offset.y, offset.x)*Mathf.Rad2Deg));
            return delta <= Attack.Arc*(To-From)*.5f ? offset.magnitude <= length + radius :
                Mathf.Min(Distance(offset,Blade(From),length),Distance(offset,Blade(To),length)) <= radius;
        }

        public static int Damage(TrainingConfig source, Move move, TrainingConfig target, bool crit)
        {
            int flesh = move.PhysicalType == "Slash" ? target.Slash : target.Pierce;
            if (flesh <= 0) return 0; // immortal target, healing pending
            double result = source.ATK * (move.MotionValue / 1000d) * Math.Max(0,1 + source.DamageBonus / 1000d)
                * (crit ? 1 + Math.Max(0, source.CritDamage) / 1000d : 1) * (flesh / 1000d)
                * Math.Max(0,1 + target.Taken / 1000d) * (1 - Math.Min(target.Reduction,target.DamageReductionCap) / 1000d);
            return result <= 0 ? 0 : (int)Math.Max(1,Math.Round(result,MidpointRounding.AwayFromZero));
        }

        public void Resolve(double now, Vector2 origin, float radius, TrainingConfig config, TrainingTarget target)
        {
            if (Attack == null || To <= From || !Contact(target.Center-origin,radius)) return;
            if (!ledger.TryHit(target.Id,1,1,1,Snapshot.CritRate,target.Mode==TargetMode.Invincible,
                out bool critical,out bool gain)) return;
            target.Critical = critical;
            target.LastHitMs = now;
            target.LastDamage = target.Mode == TargetMode.Normal ? Damage(Snapshot,Attack,config,critical) : 0;
            target.Total += target.LastDamage;
            target.Hits++;
            if (Hits++ == 0) FirstHitMs = now;
            Total += target.LastDamage;
            if (gain) Spirit = Mathf.Min(100,Spirit + Attack.Gain);
            Log(now, $"hit {target.Id}   {target.LastDamage}" + (critical ? " !" : ""));
        }
    }
}
