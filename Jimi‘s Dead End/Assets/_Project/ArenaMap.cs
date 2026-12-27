using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    [Serializable]
    public sealed class ArenaMap
    {
        public List<Vector2> Terrain=new(){new(-6,2),new(-4,0)};
        // Left, height, right. Floor IDs are list indices plus one, never height ranks.
        public List<Vector3> Decks=new(){new(3,2,7),new(3,4,7)};
        public float Spawn, Single=1.45f, First=.9f, Second=2;

        public float Ground(float x)
        {
            var a=Terrain[0];
            foreach(var b in Terrain)
            {
                if(x<=b.x)return Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(a.x,b.x,x));
                a=b;
            }
            return a.y;
        }

        public void Slide(ref Vector2 dest)
        {
            for(int i=1;i<Terrain.Count;i++)
            {
                var a=Terrain[i-1];var b=Terrain[i];
                if(dest.x<=a.x || dest.x>=b.x)continue;
                Vector2 tangent=b-a;
                dest=a+tangent*Mathf.Clamp01(Vector2.Dot(dest-a,tangent)/tangent.sqrMagnitude);
                return;
            }
        }

        public bool OnDeck(int id,float x)=>id>0 && id<=Decks.Count && x>=Decks[id-1].x && x<=Decks[id-1].z;
        public float Support(float x,float below,out int floor)
        {
            float best=Ground(x);floor=0;
            for(int i=0;i<Decks.Count;i++)
            {
                var d=Decks[i];
                if(OnDeck(i+1,x) && d.y>best && d.y<=below){best=d.y;floor=i+1;}
            }
            return best;
        }

        public string Error(float half,float top)
        {
            if(Terrain==null || Terrain.Count<2 || Decks==null)return "Missing terrain or platforms";
            float prev=-half-1;
            foreach(var p in Terrain)
            {
                if(!(p.x>=-half && p.x<=half && p.x-prev>=.24f && p.y>=0 && p.y<=top-1.25f))
                    return "Keep terrain points ordered, inside bounds and below ceiling";
                prev=p.x;
            }
            foreach(var d in Decks)
            {
                if(!(d.x>=-half && d.z<=half && d.z-d.x>=.49f && d.y<=top-1 &&
                    d.y>Ground(d.x) && d.y>Ground(d.z)))return "Platform must clear ground and fit inside map";
                foreach(var p in Terrain)
                    if(p.x>d.x && p.x<d.z && p.y>=d.y)return "Platform intersects terrain";
            }
            foreach(float x in new[]{Spawn,Single,First,Second})
                if(!(Mathf.Abs(x)<=half-.3f))return "Spawn outside map";
            return null;
        }
    }
}
