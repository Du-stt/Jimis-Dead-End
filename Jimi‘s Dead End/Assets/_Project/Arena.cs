using UnityEngine;

namespace Jimi
{
    public struct ArenaCamera
    {
        public Vector2 Center, Pixels;
        public float Unit;
        public Vector2 ScreenPoint(Vector2 p)=>Pixels*.5f+Vector2.Scale(p-Center,new Vector2(Unit,-Unit));
        public Vector2 WorldPoint(Vector2 p)=>Center+Vector2.Scale(p-Pixels*.5f,new Vector2(1,-1))/Unit;
        static float Bound(float value,float halfView,float min,float max)
            =>2*halfView>=max-min?(min+max)*.5f:Mathf.Clamp(value,min+halfView,max-halfView);

        public void Follow(Runner player,CombatRules rules,Vector2 pixels,Vector2 mouse,int zoom,float dt)
        {
            Pixels=pixels;
            Unit=Mathf.Min(pixels.x/18,pixels.y/10.2f)*1000/zoom;
            var half=pixels/(2*Unit);
            var offset=Vector2.Max(-pixels*.5f,Vector2.Min(pixels*.5f,mouse-pixels*.5f));
            var target=player.Foot+Vector2.up*.5f+offset*(rules.CameraOffset*.002f/Unit);
            float dead=rules.CameraDeadZone*.001f;
            target.y-=Mathf.Clamp(target.y-Center.y,-dead,dead);
            float rate=Mathf.Abs(target.x-Center.x)>half.x*.35f?16:7;
            Center=Vector2.Lerp(Center,target,1-Mathf.Exp(-rate*dt));
            Center.x=Bound(Center.x,half.x,-player.HalfWidth,player.HalfWidth);
            Center.y=Bound(Center.y,half.y,0,player.Ceiling);
        }
    }

    public sealed class BattleClock
    {
        public const double StepMs = 1000d / 60;
        public double RemainderMs;
        public int Advance(double elapsedMs, float rate, bool paused, bool step)
        {
            if (paused) return step ? 1 : 0;
            RemainderMs += elapsedMs * rate;
            int ticks = (int)((RemainderMs + 1e-8) / StepMs);
            RemainderMs -= ticks * StepMs;
            return ticks;
        }
    }

    // Foot coordinates in standard heights. Platform IDs are bottom to top.
    public sealed class Runner
    {
        public const float Dt = 1f / 60;
        public float HalfWidth=9, Ceiling=15.3f;
        public float Limit=>HalfWidth-.3f;
        public void Constrain()
        {
            Foot.x=Mathf.Clamp(Foot.x,-Limit,Limit);
            if(Foot.y>Ceiling-1){Foot.y=Ceiling-1;Velocity.y=Mathf.Min(Velocity.y,0);}
        }
        public Vector2 Foot, Velocity;
        public bool Grounded = true;
        public int Floor, Used;
        double graceUntil = -1, jumpUntil = -1, repeatAt = double.PositiveInfinity;
        float gravity;
        bool cut;
        public static float Ground(float x) => Mathf.Clamp(-4 - x, 0, 2);
        public static bool OnDeck(float x) => x >= 3 && x <= 7;
        public static float Height(int i) => 2f * i;

        public void Launch(){Velocity.y=9;gravity=30;cut=true;Grounded=false;Floor=0;}
        public void Tick(TrainingConfig c, double now, int direction, bool jump, bool held, bool drop,
            bool down, bool free, float ratio,bool freeze=false)
        {
            if (drop) repeatAt = now + c.DropRepeatMs;
            if (!down) repeatAt = double.PositiveInfinity;
            if (free && Floor > 0 && (drop || now >= repeatAt))
            {
                Grounded = false;
                Floor = 0;
                graceUntil = -1;
                Used = 1;
            }
            if(!free)jumpUntil=-1;
            if (jump && free) jumpUntil = now + c.JumpBufferMs;
            if (!Grounded && now > graceUntil && Used == 0) Used = 1;
            float top = c.MoveSpeed * .001f * ratio;
            bool reverse = direction * Velocity.x < 0;
            float time = direction == 0 ? c.BrakeMs : reverse ? c.ReverseMs : c.AccelMs;
            float accel = Grounded ? 1 : (direction == 0 ? c.AirBrakeRatio : c.AirAccelRatio) * .001f;
            float step = time == 0 ? float.PositiveInfinity :
                c.MoveSpeed * Dt * accel * (reverse ? 2 : 1) / time;
            Velocity.x = Mathf.MoveTowards(Velocity.x, direction * top, step);
            if (free && now <= jumpUntil && Used < c.JumpCount)
            {
                float rise = c.RiseMs * .001f;
                float height = (Used == 0 ? c.JumpHeight : c.AirJumpHeight) * .001f;
                if (Used > 0 && reverse) Velocity.x = top * direction;
                gravity = 2 * height / (rise * rise);
                Velocity.y = gravity * rise;
                Used++;
                Grounded = cut = false;
                Floor = 0;
                jumpUntil = -1;
            }
            Foot.x = Mathf.Clamp(Foot.x + Velocity.x * Dt, -Limit, Limit);
            if (Grounded && Floor == 0) { Foot.y = Ground(Foot.x); return; }
            if (Grounded && OnDeck(Foot.x)) return;
            if (Grounded)
            {
                Grounded = false;
                Floor = 0;
                graceUntil = now + c.CoyoteMs;
            }
            if(freeze)return;
            if (!held && !cut && Velocity.y > 0) { Velocity.y *= c.ShortRatio * .001f; cut = true; }
            float previous = Foot.y, vy = Velocity.y;
            float g = vy > 0 ? gravity : 2000f * c.JumpHeight / c.FallMs / c.FallMs;
            Velocity.y = Mathf.Max(vy - g * Dt, -c.MaxFallSpeed * .001f);
            Foot.y += (vy + Velocity.y) * .5f * Dt;
            Constrain();
            if (OnDeck(Foot.x))
                for (int i = 2; i > 0; i--)
                    if (previous > Height(i) && Foot.y <= Height(i)) { Floor = i; break; }
            if (Floor == 0 && Foot.y > Ground(Foot.x)) return;
            Foot.y = Floor == 0 ? Ground(Foot.x) : Height(Floor);
            Grounded = true;
            Velocity.y = 0;
            Used = 0;
        }
    }
}
