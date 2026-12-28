using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jimi
{
    public struct Strike
    {
        public Projectile Projectile;
        public int Damage, Strength, StunMs, ProtectionMs;
        public Vector2 Source;
        public bool Launch,IgnoreProtection,NoGuard,NoPreciseGuard,NoRoll,NoPrecision,Contact,Virtual;
        public Strike(int damage,Vector2 source,int strength=2) : this()
        {
            Damage=damage;Source=source;Strength=strength;StunMs=250;ProtectionMs=250;
        }
    }

    public sealed class Defense
    {
        public bool Challenge;
        public double SafeUntilMs;
        public int HP,MaxHP,LastDamage,BonusArmor;
        public float Stamina,MaxStamina,RollDir,Push;
        public double GuardMs,RollMs=-10000,StunEnd,ProtectionEnd,PerfectEnd,ReleaseEnd,RegenMs,PushEnd;
        public bool Recovered,Guarding,Precise,Launched;
        public Vector2 LastSource;
        public string Result="Ready";
        public Defense(TrainingConfig c)
        {
            HP=MaxHP=c.MaxHP;
            Stamina=MaxStamina=c.MaxStamina;
        }
        public bool Rolling(double t)=>t<RollMs+250;
        public bool Locked(double t)=>HP<=0 || t<StunEnd || t<RollMs+400 || t<ReleaseEnd;
        public void Advance(double t)
        {
            if(t>=StunEnd) Launched=false;
            if(Guarding)
            {
                Stamina=Mathf.Max(0,Stamina-5f/60);
                RegenMs=t+600;
                if(Stamina<=0){Guarding=false;ReleaseEnd=t+200;}
            }
            else if(t>=RegenMs && t>=RollMs+400) Stamina=Mathf.Min(MaxStamina,Stamina+20f/60);
        }
        public bool Dodge(double t,float direction)
        {
            if(Launched && Stamina>=20)
            {
                Stamina-=20;RegenMs=t+600;StunEnd=PushEnd=t;Launched=false;Recovered=true;Result="Air recovery";return true;
            }
            if(Locked(t)||t<RollMs+500 || Stamina<25)return false;
            Guarding=false;Stamina-=25;RegenMs=t+600;RollMs=t;RollDir=direction;Result="Roll";return true;
        }
        public void Block(double t,bool hold)
        {
            if(hold && !Guarding && !Locked(t) && Stamina>0)
            {
                Guarding=true;Precise=false;GuardMs=t;Result="Guard";
            }
            if(!hold && Guarding)
            {
                Guarding=false;ReleaseEnd=t+(Precise?0:200);
            }
        }

        // Collect eligible contacts first. A partial payment must never depend on hit order.
        public void Receive(double t,Vector2 origin,float aim,Katana sword,List<Strike> hits)
        {
            if(HP<=0||hits.Count==0 || t<SafeUntilMs)return;
            bool perfect=false,roll=false,blocked=false,behind=false;
            float bill=0;
            Strike guarded=default,open=default;
            int armor=Math.Max(BonusArmor,sword.Armor);
            foreach(var h in hits)
            {
                bool eligible=!h.Contact && !h.NoPrecision;
                if(eligible && !h.NoRoll && (sword.Id==10 || sword.Id==15) && (!h.Virtual || sword.Id==10))
                    sword.Counter(t);
                if(h.Virtual) continue;
                bool front=Vector2.Dot(Katana.Dir(aim),h.Source-origin)>=-1e-5f;
                if(Guarding && front && !Precise && t<GuardMs+100 && !h.NoPreciseGuard && !h.Contact)
                { perfect=true;continue; }
                if(!h.NoRoll && Rolling(t) && t<RollMs+150 && t>=PerfectEnd && eligible) roll=true;
            }
            if(roll){PerfectEnd=t+5000;Result="Perfect roll";}
            if(perfect){Precise=true;Stamina=Mathf.Min(MaxStamina,Stamina+20);Result="Perfect guard";}
            foreach(var h in hits)
            {
                if(h.Virtual || sword.Invulnerable(t) || (!h.NoRoll && (Rolling(t)||t<PerfectEnd)) ||
                    (t<ProtectionEnd && !h.IgnoreProtection))continue;
                bool front=Vector2.Dot(Katana.Dir(aim),h.Source-origin)>=-1e-5f;
                if(h.Projectile!=null)h.Projectile.Consumed=true;
                if(perfect && front && !h.NoPreciseGuard && !h.Contact)continue;
                if(Guarding && front && !h.NoGuard)
                {
                    blocked=true;bill+=100f*h.Damage/MaxHP;
                    if(Better(h,guarded))guarded=h;
                }
                else {behind=true;if(Better(h,open))open=h;}
            }
            bool broken=blocked && bill>Stamina;
            if(blocked)
            {
                Stamina=Mathf.Max(0,Stamina-bill);RegenMs=t+(broken?500:600);
            }
            if(broken || behind) Guarding=false;
            if(!blocked&&!behind)return;
            sword.CancelAssist();
            int raw=Scale(open.Damage,armor);
            int chip=Scale(guarded.Damage,broken?armor:2);
            bool blockWins=blocked && (!behind || chip>raw);
            Strike hit=blockWins?guarded:open;
            LastSource=hit.Source;
            LastDamage=Math.Max(raw,chip);
            HP=Math.Max(0,HP-LastDamage);
            Result=broken?"Guard break":blockWins?"Blocked":armor>0?"Armor":"Hurt";
            if(LastDamage>0 && armor==0 && (!blockWins || broken))ProtectionEnd=t+hit.ProtectionMs;
            if(broken || ((!blockWins || hit.Strength>2) && hit.Strength>armor) || HP==0)
            {
                StunEnd=t+(broken?600:hit.StunMs);
                Launched=hit.Launch;
                Push=Mathf.Sign(origin.x-hit.Source.x);
                PushEnd=t+Math.Min(160,hit.StunMs);
                sword.Interrupt(t,HP==0 && !Challenge);
                if(HP==0) Result="Dead / F6";
            }
        }
        static int Scale(int damage,int armor)=>damage<=0?0:Math.Max(1,(int)Math.Round(damage*(armor==2?.5:armor==1?.8:1),MidpointRounding.AwayFromZero));
        static bool Better(Strike a,Strike b)=>a.Damage>b.Damage || a.Damage==b.Damage &&
            (a.Strength>b.Strength || a.Strength==b.Strength && a.StunMs>b.StunMs);
    }
}
