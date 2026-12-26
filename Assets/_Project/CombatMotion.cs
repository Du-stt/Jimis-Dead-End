using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public sealed partial class Katana
    {
        static float Ease(double time)
        {
            float u=1-Mathf.Clamp01((float)(time/250));
            return u*u;
        }
        public void MovePlayer(Runner p,TrainingConfig c,double t,Keys pressed,Keys held)
        {
            bool roll=Body.Rolling(t),retreat=Id==10 && t<ActiveMs;
            bool dash=To>From && Id is 2 or 8 or 14 or 15;
            bool freeze=roll || retreat || Id==11 && t<RecoveryMs || Id==13 && t<ActiveMs ||
                To>From && Id is 8 or 9 or 15;
            bool control=!Body.Locked(t) && (Free || Id==5);
            bool drop=(pressed&Keys.Drop)!=0;
            if(Body.Recovered){Body.Recovered=false;p.Velocity=Vector2.zero;}
            if(Body.Launched && p.Grounded && t<Body.PushEnd)p.Launch();
            if(Body.Guarding || roll)control=true;
            bool locked=Body.Locked(t) || freeze && Id!=9 || Id==10 && t<RecoveryMs;
            if(locked)p.Velocity.x=0;
            float ratio=Body.Guarding?.3f:Free?1:Attack.MoveRatio*.001f;
            if(freeze)p.Velocity.y=0;
            if(!freeze || roll || Id==9)
                p.Tick(c,t,locked?0:Direction,control && !roll && !Body.Guarding && (pressed&Keys.Jump)!=0,
                    (held&Keys.Jump)!=0,drop,(held&Keys.Drop)!=0,control,locked?0:ratio,freeze);
            Vector2 delta=Vector2.zero;
            if(roll || retreat)
            {
                double dt=t-(roll?Body.RollMs:StartMs);
                delta=(roll?Vector2.right*2*Body.RollDir:cast.Vector*cast.Skill.Travel*.001f)*(Ease(dt)-Ease(dt+BattleClock.StepMs));
            }
            else if(dash)delta=Dir(Angle)*cast.Skill.Travel*.001f*(To-From);
            else if(t<Body.PushEnd)delta=Vector2.right*Body.Push*.055f;
            if(delta==Vector2.zero)return;
            var dest=p.Foot+delta;
            dest.x=Mathf.Clamp(dest.x,-8.7f,8.7f);
            float ground=Runner.Ground(dest.x);
            // Remove only motion into the surface. Re-evaluate each step at corners.
            if((dash || retreat) && dest.y<ground && dest.x>-6 && dest.x<-4)
            {
                // The ramp is x + y = -4 with unit normal (1,1)/sqrt(2).
                float correction=(ground-dest.y)*.5f;
                dest.x=Mathf.Min(-4,dest.x+correction);
                ground=Runner.Ground(dest.x);
                dest.y=ground;
            }
            if(p.Grounded && p.Floor==0 && delta.y==0)dest.y=ground;
            p.Foot=dest;
            if(dest.y<=ground){p.Foot.y=ground;p.Grounded=true;p.Floor=0;}
            else if(delta.y!=0 || p.Floor==0 || !Runner.OnDeck(dest.x)){p.Grounded=false;p.Floor=0;}
        }
    }

    public sealed partial class Training
    {
        sealed class Shot { public Vector2 Position,Velocity;public double End; }
        readonly List<Shot> shots=new();
        readonly List<Strike> incoming=new();
        bool practice,hints=true;
        double nextStrike;
        int pattern;
        void PracticeStep()
        {
            if(!practice)return;
            incoming.Clear();
            var center=targets[0].Center;
            if(Now>=nextStrike)
            {
                nextStrike=Now+rules.AttackPeriodMs;
                if(pattern%3==1)shots.Add(new Shot{Position=center,Velocity=(Origin-center).normalized*6,End=Now+3000});
                else
                {
                    bool actual=Vector2.Distance(center,Origin)<=2.35f;
                    if(actual || sword.Id==10 && Vector2.Distance(center,sword.StartPoint)<=2.35f)
                        incoming.Add(new Strike(rules.TestDamage,center){Virtual=!actual,Launch=pattern%3==2,StunMs=pattern%3==2?650:250});
                }
                pattern++;
            }
            for(int i=shots.Count-1;i>=0;i--)
            {
                var shot=shots[i];
                shot.Position+=shot.Velocity*Runner.Dt;
                if(Now>=shot.End || shot.Position.y<Runner.Ground(shot.Position.x)){shots.RemoveAt(i);continue;}
                if(sword.Id==5 && sword.To>sword.From && sword.Contact(shot.Position-Origin,.15f))
                {
                    sword.Reflect(shot.Position,shot.Velocity);shots.RemoveAt(i);continue;
                }
                bool actual=Vector2.Distance(shot.Position,Origin)<.6f;
                if(actual || sword.Id==10 && Vector2.Distance(shot.Position,sword.StartPoint)<.6f)
                    incoming.Add(new Strike(rules.TestDamage,shot.Position-shot.Velocity){Virtual=!actual});
                if(actual)shots.RemoveAt(i);
            }
            sword.Body.Receive(Now,Origin,aim,sword,incoming);
        }
    }
}
