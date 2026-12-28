using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public enum TargetMode { Normal, Invincible, Immune, Guard }

    public sealed class TrainingTarget
    {
        public readonly int Id;
        public Vector2 Center;
        public float Radius=Training.Radius;
        public TargetMode Mode;
        public long Total;
        public int Hits, LastDamage;
        public float Stagger;
        public bool Critical;
        public double LastHitMs = double.NegativeInfinity;

        public TrainingTarget(int id, float x, TargetMode mode = TargetMode.Normal,float ground=0)
        {
            Id = id;
            Center = new Vector2(x,ground+.55f);
            Mode = mode;
        }
    }

    // One instance per concurrent cast.
    public sealed class HitLedger
    {
        readonly HashSet<(int Segment,int Group,int Entity,int Part)> contacts = new();
        readonly Dictionary<(int Entity,int Part),bool> criticals = new();
        readonly HashSet<int> rewarded = new();
        readonly System.Random random;
        public HitLedger(int seed) { random = new System.Random(seed); }

        public void BeginCast()
        {
            contacts.Clear();
            criticals.Clear();
            rewarded.Clear();
        }

        public bool TryHit(int entity, int part, int segment, int group, int critRate, bool invincible,
            out bool critical, out bool gain)
        {
            critical = gain = false;
            if (invincible || !contacts.Add((segment,group,entity,part))) return false;
            if (!criticals.TryGetValue((entity,part),out critical))
            {
                critical = random.Next(1000) < critRate;
                criticals.Add((entity,part),critical);
            }
            gain = rewarded.Add(segment);
            return true;
        }
    }
}
