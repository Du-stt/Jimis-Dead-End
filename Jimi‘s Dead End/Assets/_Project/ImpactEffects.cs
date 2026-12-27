using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    // World-space feedback shared by all enemy parts. Never consume combat RNG.
    public sealed class ImpactEffects
    {
        public enum Kind { Slash, Pierce, Blunt, Cross }
        public struct Effect
        {
            public Kind Type;
            public Vector2 Position;
            public double StartMs;
            public float DurationMs,Angle,Size,Opacity;
        }
        readonly List<Effect> active=new(64);
        readonly System.Random random=new(7301);
        public IReadOnlyList<Effect> Active=>active;
        float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());

        public void Advance(double now)
        {
            for(int i=active.Count-1;i>=0;i--)
                if(now>=active[i].StartMs+active[i].DurationMs)active.RemoveAt(i);
        }

        public void Contact(double now,Vector2 position,string physical,float direction,bool damaged)
        {
            Kind kind;
            switch(physical)
            {
                case "Slash":kind=Kind.Slash;break;
                case "Pierce":kind=Kind.Pierce;break;
                case "Blunt":kind=Kind.Blunt;break;
                default:return;
            }
            active.Add(new Effect{
                Type=kind,Position=position,StartMs=now,DurationMs=kind==Kind.Blunt?180:128,
                Angle=kind==Kind.Pierce?direction:Range(0,360),Size=Range(.85f,1.16f),
                Opacity=damaged?1:.36f
            });
        }

        public void CounterPath(double now,IReadOnlyList<Vector2> path)
        {
            float length=0;
            for(int i=1;i<path.Count;i++)length+=Vector2.Distance(path[i-1],path[i]);
            if(length<.001f)return;
            int count=Mathf.Max(2,Mathf.CeilToInt(length*4));
            float cursor=0;
            int segment=1;
            for(int i=0;i<count;i++)
            {
                float distance=(i+Range(.2f,.8f))*length/count;
                float span=Vector2.Distance(path[segment-1],path[segment]);
                while(segment<path.Count-1 && cursor+span<distance)
                {
                    cursor+=span;segment++;
                    span=Vector2.Distance(path[segment-1],path[segment]);
                }
                var tangent=(path[segment]-path[segment-1]).normalized;
                var center=path[segment-1]+tangent*(distance-cursor);
                active.Add(new Effect{
                    Type=Kind.Cross,Position=center+Vector2.Perpendicular(tangent)*Range(-.32f,.32f),
                    StartMs=now,DurationMs=Range(140,245),Angle=Range(30,60),
                    Size=Range(.58f,1.36f),Opacity=1
                });
            }
        }
    }
}
