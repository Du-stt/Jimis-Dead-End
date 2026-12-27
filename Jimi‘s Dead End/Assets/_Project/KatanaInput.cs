using System.Collections.Generic;
namespace Jimi
{
    public sealed partial class Katana
    {
        const Keys L=Keys.Primary,R=Keys.Secondary,C=Keys.Special,S=Keys.SheathA|Keys.SheathB;
        const int AssistIntent=-2, DodgeIntent=-1;
        public bool AssistQueued=>Buffered==AssistIntent;
        int pendingFrom;
        double queuedMs;
        public double ResourceFlashMs;
        Keys freshKeys;
        bool crossed;
        int priority;
        public IEnumerable<(Keys key,int action)> Routes(int from)
        {
            if(from==11)
            {
                yield return (Keys.Guard,15);
                yield return (C|L|R,13);
                yield return (C|L,13);
                yield return (C|R,12);
                yield return (R,15);
                yield return (L,14);
                yield return (C,15);
                yield break;
            }
            if(from is 1 or 2 or 3 or 4 or 6 or 7 or 16 or 13 or 14)
            {
                yield return (C|R,10);
                yield return (Keys.Foresight,10);
            }
            if(from!=0 && from!=14 && (from!=15 || Success))
            {
                yield return (S,11);
                yield return (Keys.Sheathe,11);
            }
            if(from==1 || from==16)yield return (L|R,from==1?4:9);
            int left=from switch {0=>1,1=>4,2=>3,4=>5,16=>9,_=>0};
            if(left!=0)yield return (L,left);
            if(from==2)yield return (R,3);
            if(from is 0 or 1 or 3 or 14)yield return (R,2);
            int special=from switch
            {
                0 or 1 or 2 or 3 or 14=>6,4=>5,6=>7,7=>16,16=>8,10 when Success=>8,_=>0
            };
            if(special!=0)yield return (C,special);
        }
        public bool Enough(int id,TrainingConfig c)=>id switch
        {
            DodgeIntent=>Body.Stamina>=(Body.Launched?20:25),
            13=>Marks.Count>0,12=>Level>0,9=>Level==3 && Spirit>0,
            _=>Spirit>=(id<=2?c.Find(100100+id):Rules.Get(id)).Cost
        };
        public double Ready(int id)=>Id==0?0:Id==11?ActiveMs:
            id is 10 or 11 || Id==10 && Success && id==8 ? RecoveryMs:
            id==DodgeIntent ? OpenMs:RecoveryMs+(OpenMs-RecoveryMs)*cast.Skill.LinkRatio/1000;

        public bool CanLink(int id,double now)=>now>=Ready(id) || BetweenCuts(id,now);
        bool BetweenCuts(int id,double now)
        {
            if(Id!=16 || id is not (10 or 11))return false;
            double elapsed=(now-StartMs)*Snapshot.AttackSpeed/1000;
            var cuts=cast.Rules.Stages;
            for(int i=0;i<2;i++)
                if(elapsed>=cuts[i].OffsetMs+200 && elapsed<cuts[i+1].OffsetMs)
                    return (id==10?cuts[i].Counter:cuts[i].Sheathe)==1;
            return false;
        }
        public void ClearIntent()
        {
            Pending=0;Buffered=0;crossed=waiting=false;priority=0;
        }
        public void CancelAssist()
        {
            if(AssistQueued)ClearIntent();
        }

        // Resolve only when the link opens. Hits, level decay or F5 may change the choice.
        public int AssistAction(TrainingConfig c)
        {
            if(Body.Guarding || Body.HP<=0)return 0;
            bool canOpen=Level<3 && Spirit>=Rules.AssistStart && Enough(6,c);
            int action=Id switch
            {
                0=>canOpen?6:1,
                1=>Level==3?4:canOpen?6:2,
                2=>canOpen?6:3,
                3 or 14=>canOpen?6:2,
                4=>5,
                6=>7,
                7=>16,
                16=>8,
                10 when Success=>8,
                _=>0
            };
            if(action==0 || !Enough(action,c))return 0;
            foreach(var route in Routes(Id))
                if(route.action==action)return action;
            return 0;
        }

        void QueueAction(int id,double t,TrainingConfig c,bool chord)
        {
            Pending=0;
            int rank=chord?4:id==DodgeIntent?3:id is 5 or 6 or 7 or 16 or 8 or 15?2:1;
            if(Buffered!=0 && t<=BufferUntilMs && (priority>rank || priority==4 && t==queuedMs))return;
            if(id==DodgeIntent && Body.Rolling(t))return;
            queuedMs=t;priority=rank;Buffered=id;
            waiting=Id==10 && Success && id==8 && !cast.Reward;
            BufferUntilMs=waiting?EndMs:t+(id==DodgeIntent?150:chord?c.ComboBufferMs:c.NormalBufferMs);
        }
        void CommitSingle(double now,TrainingConfig c)
        {
            var keys=Pending;
            Pending=0;
            foreach(var (key,id) in Routes(pendingFrom))
                if((keys&key)==key){QueueAction(id,now,c,false);break;}
        }
        public void Recognize(Keys pressed,Keys held,double now,TrainingConfig c,double realMs)
        {
            if(Pending!=0 && realMs>PendingUntilMs)CommitSingle(now,c);
            const Keys manual=L|R|C|S|Keys.Guard|Keys.Dodge|Keys.Foresight|Keys.Sheathe;
            if((pressed&(manual|Keys.Jump|Keys.Drop))!=0 || (held&Keys.Guard)!=0)CancelAssist();
            else if((pressed&Keys.Assist)!=0 && Body.HP>0 && !Body.Guarding && Pending==0 &&
                (Buffered==0 || AssistQueued || now>BufferUntilMs) &&
                (Id is 0 or 1 or 2 or 3 or 4 or 6 or 7 or 16 or 14 || Id==10 && Success))
            {
                ClearIntent();
                Buffered=AssistIntent;
                BufferUntilMs=now+c.NormalBufferMs;
            }
            pressed&=manual;
            if(pressed==0 || Body.HP<=0 || Id==11 && now>=RecoveryMs)return;
            int from=Pending==0?Id:pendingFrom;
            var all=Pending|pressed|held;
            if(from==11 && (pressed&Keys.Guard)!=0)
            {
                ClearIntent();QueueAction(15,now,c,false);return;
            }
            bool wait=false;
            foreach(var (key,id) in Routes(from))
            {
                if((key&pressed)==0 || id==15 && key==Keys.Guard)continue;
                bool chord=key is Keys.Foresight or Keys.Sheathe || ((int)key&((int)key-1))!=0;
                if((all&key)!=key){wait=true;continue;}
                // Left alone and both buttons give the same steel/blue action.
                if(!chord && wait && id is not (4 or 9))break;
                if(!chord && (pressed&Keys.Dodge)!=0 && from!=11){QueueAction(DodgeIntent,now,c,false);return;}
                if(id==13 && Marks.Count==0){ClearIntent();return;}
                QueueAction(id,now,c,chord);return;
            }
            if(from!=11 && (pressed&Keys.Dodge)!=0)
            {
                QueueAction(DodgeIntent,now,c,false);
                if(now>=Ready(DodgeIntent))return;
            }
            if(wait)
            {
                if(Pending==0){pendingFrom=from;PendingUntilMs=realMs+c.ComboWindowMs;}
                Pending|=pressed;
            }
        }
        void Execute(double now,TrainingConfig c,Keys held)
        {
            if(Buffered!=0 && now>BufferUntilMs){Log(now,"Expired "+Buffered);Buffered=0;}
            if(Buffered!=0 && !AssistQueued && !Enough(Buffered,c))ResourceFlashMs=now+160;
            if(Buffered==DodgeIntent && (Body.Launched || now>=Ready(DodgeIntent)) &&
                Body.Dodge(now,Direction!=0?Direction:UnityEngine.Mathf.Sign(Dir(Aim).x)))
            {
                Interrupt(now);return;
            }
            if(!Body.Guarding && Id!=11 && (held&Keys.Guard)!=0 && now>=RecoveryMs && (Buffered==0 || priority<3))
            {
                Body.Block(now,true);
                if(Body.Guarding){Interrupt(now);return;}
            }
            if(Body.Guarding && ((held&Keys.Guard)==0 || Buffered>0))
            {
                Body.Block(now,false);
                if(Buffered!=0)BufferUntilMs=System.Math.Max(BufferUntilMs,Body.ReleaseEnd+BattleClock.StepMs);
            }
            if(Body.Locked(now))return;
            if((freshKeys&Keys.Jump)!=0 && Free && priority<3)return;
            if(AssistQueued)
            {
                int next=AssistAction(c);
                if(next!=0 && now>=Ready(next))Start(next,now,c);
                return;
            }
            if(Buffered>0 && CanLink(Buffered,now) && Enough(Buffered,c))
            {
                Body.Guarding=false;
                if(Buffered==12)
                {
                    if(now>=nextMarkMs)
                    {
                        if(Marks.Count>=Level)Marks.RemoveAt(0);
                        Marks.Add(Cursor);nextMarkMs=now+100;
                        RecoveryMs=now+3000;EndMs=OpenMs=RecoveryMs+Attack.RecoveryMs*1000d/Snapshot.AttackSpeed;
                        Log(now,"Mark "+Marks.Count);
                    }
                    ClearIntent();
                }
                else Start(Buffered,now,c);
                return;
            }
            bool guarding=Body.Guarding;
            Body.Block(now,Id!=11 && now>=RecoveryMs && (held&Keys.Guard)!=0);
            if(!guarding && Body.Guarding)Interrupt(now);
        }
    }
}
