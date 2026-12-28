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
        public double HelmLandMs {get;private set;}
        public double HelmPeakMs {get;private set;}
        public float HelmPeakY {get;private set;}
        float landingY;
        int landingFloor;
        bool helmLanded;

        void PlanHelm()
        {
            helmLanded=false;
            float foot=Origin.y-.5f;
            landingY=Map.Support(Origin.x,foot+.0001f,out landingFloor);
            float height=cast.Skill.Travel*.001f;
            HelmPeakY=foot+height;
            double duration=ActiveMs-StartMs;
            HelmPeakMs=StartMs+duration*.45;
            // Keep the downward acceleration when the move starts above the floor.
            float fallScale=height>0?Mathf.Sqrt(1+Mathf.Max(0,foot-landingY)/height):1;
            HelmLandMs=HelmPeakMs+duration*.55*fallScale;
            ActiveMs=HelmLandMs+Snapshot.HelmDelayMs;
        }

        void MoveHelm(Runner p,double t)
        {
            p.Velocity=Vector2.zero;
            if(t>=HelmLandMs)
            {
                p.Foot.y=landingY;p.Floor=landingFloor;p.Grounded=true;p.Used=0;
                // Measure the pause from the actual landing tick, independent of attack speed.
                double shift=t-HelmLandMs;
                HelmLandMs=t;
                ActiveMs+=shift;RecoveryMs+=shift;OpenMs+=shift;EndMs+=shift;
                helmLanded=true;
                return;
            }
            bool rising=t<HelmPeakMs;
            double duration=rising?HelmPeakMs-StartMs:HelmLandMs-HelmPeakMs;
            float u=(float)((t-HelmPeakMs)/duration);
            p.Foot.y=Mathf.Lerp(HelmPeakY,rising?StartPoint.y-.5f:landingY,u*u);
            p.Grounded=false;p.Floor=0;
        }

        public void MovePlayer(Runner p,TrainingConfig c,double t,Keys pressed,Keys held)
        {
            if(Id==13 && Marks.Count>0)
            {
                if(!helmLanded)MoveHelm(p,t);
                p.Constrain();
                return;
            }
            bool roll=Body.Rolling(t),retreat=Id==10 && t<ActiveMs;
            bool dash=To>From && Id is 2 or 8 or 14 or 15 or 16;
            bool freeze=roll || retreat || Id==11 && t<RecoveryMs ||
                To>From && Id is 8 or 9 or 15;
            bool control=!Body.Locked(t) && (Free || Id==5);
            bool drop=(pressed&Keys.Drop)!=0;
            if(Body.Recovered){Body.Recovered=false;p.Velocity=Vector2.zero;}
            if(Body.Launched && p.Grounded && t<Body.PushEnd)p.Launch();
            if(Body.Guarding || roll)control=true;
            bool locked=Body.Locked(t) || freeze && Id!=9 || Id==10 && t<RecoveryMs;
            if(locked)p.Velocity.x=0;
            float ratio=Body.Guarding?.3f:Free?1:Attack.MoveRatio*.001f;
            if(Drinking)ratio*=Rules.DrinkMove*.001f;
            if(freeze)p.Velocity.y=0;
            if(!freeze || roll || Id==9)
                p.Tick(c,t,locked?0:Direction,control && !roll && !Body.Guarding && (pressed&Keys.Jump)!=0,
                    (held&Keys.Jump)!=0,drop,(held&Keys.Drop)!=0,control,locked?0:ratio,freeze);
            Vector2 delta=Vector2.zero;
            if(roll || retreat)
            {
                double dt=t-(roll?Body.RollMs:StartMs);
                delta=(roll?Vector2.right*Rules.RollTravel*.001f*Body.RollDir:cast.Vector*cast.Skill.Travel*.001f)*(Ease(dt)-Ease(dt+BattleClock.StepMs));
            }
            else if(dash)delta=Dir(Angle)*(cast.Stage?.Travel??cast.Skill.Travel)*.001f*(To-From);
            else if(t<Body.PushEnd)delta=Vector2.right*Body.Push*.055f;
            if(delta==Vector2.zero)return;
            var dest=p.Foot+delta;
            dest.x=Mathf.Clamp(dest.x,-p.Limit,p.Limit);
            float ground=p.Map.Ground(dest.x);
            // Remove only motion into the surface. Re-evaluate each step at corners.
            if((dash || retreat) && dest.y<ground)
            {
                p.Map.Slide(ref dest);
                dest.x=Mathf.Clamp(dest.x,-p.Limit,p.Limit);
                ground=p.Map.Ground(dest.x);
                dest.y=ground;
            }
            if(p.Grounded && p.Floor==0 && delta.y==0)dest.y=ground;
            p.Foot=dest;
            p.Constrain();
            if(dest.y<=ground){p.Foot.y=ground;p.Grounded=true;p.Floor=0;}
            else if(delta.y!=0 || p.Floor==0 || !p.Map.OnDeck(p.Floor,dest.x)){p.Grounded=false;p.Floor=0;}
        }
    }

    public sealed partial class Training
    {
        readonly List<Projectile> shots=new();
        bool scheduled;
        void ClearShots()
        {
            shots.Clear();
            scheduled=false;
        }
        readonly List<Strike> incoming=new();
        bool practice,hints=true;
        double nextStrike;
        int pattern;
        void PracticeStep()
        {
            if(fight!=null)
            {
                incoming.Clear();
                fight.Step(Now,Origin,sword.Origin,incoming);
                if(fight.Chime)PlayCounter();
                return;
            }
            if(!practice && bird==null && !splitDrill)return;
            if(bird!=null && bird.Defeated)return;
            incoming.Clear();
            var center=targets[0].Center;
            if(bird!=null)bird.Step(Now,player,Origin,sword.Origin,rules,shots,incoming);
            if(splitDrill && Now>=nextStrike)
            {
                var source=center+Vector2.up*5.5f;
                Projectile.Emit(shots,rules,3005,1,source,Origin-source,Now);
                nextStrike=Now+rules.AttackPeriodMs;
            }
            if(practice && pattern%3==1 && !scheduled && Now>=nextStrike-300)
            {
                // Cycle through the four spawn references using the training dummy's centre as its anchor.
                var kind=(ShotOrigin)(pattern/3%4);
                var offset=kind switch
                {
                    ShotOrigin.Owner=>Vector2.up*.12f,
                    ShotOrigin.Anchor=>Vector2.up*.4f,
                    _=>new Vector2(Origin.x-(kind==ShotOrigin.ScreenEdge?cameraState.Center.x:0),-.25f)
                };
                var source=Projectile.Source(kind,center,center,offset,player,cameraState);
                shots.Add(Projectile.Plan(targets[0].Id,source,Origin,rules,nextStrike-300,300));
                scheduled=true;
            }
            if(practice && Now>=nextStrike)
            {
                nextStrike=Now+rules.AttackPeriodMs;
                scheduled=false;
                if(pattern%3!=1)
                {
                    bool actual=Vector2.Distance(center,Origin)<=2.35f;
                    if(actual || sword.Id==10 && Vector2.Distance(center,sword.StartPoint)<=2.35f)
                        incoming.Add(new Strike(rules.TestDamage,center){Virtual=!actual,Launch=pattern%3==2,StunMs=pattern%3==2?650:250});
                }
                pattern++;
            }
            foreach(var shot in shots)shot.Advance(Now,sword,Origin,incoming);
            sword.Body.Receive(Now,Origin,aim,sword,incoming);
            for(int i=shots.Count-1;i>=0;i--)shots[i].Split(Now,shots);
            if(bird!=null && bird.HP<=0)
            {
                bird.Defeated=true;bird.Target.Mode=TargetMode.Invincible;
                ClearShots();return;
            }
            shots.RemoveAll(shot=>shot.Consumed);
        }
    }
}
