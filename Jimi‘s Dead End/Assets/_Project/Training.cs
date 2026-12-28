using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Jimi
{
    public sealed partial class Training : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "SampleScene")
                new GameObject("Training").AddComponent<Training>();
        }

        readonly TrainingArt art=new();
        TrainingTarget[] targets;
        bool birdMode,splitDrill;
        BirdTrial bird;
        Challenge fight;
        int challengeMode;
        bool introPlayed,instantHeal,useLife;
        float intro;
        TrainingTarget[] battleTargets;
        void StartChallenge(int mode)
        {
            challengeMode=challengeMode==mode?0:mode;
            if(challengeMode!=0)wide=true;
            birdMode=splitDrill=practice=false;
            paused=false;ResetFight();
            if(!introPlayed && challengeMode!=0)
            {
                introPlayed=true;intro=1.6f;PlayCounter();
            }
        }
        void SelectTrial(bool chicken,bool split)
        {
            challengeMode=0;birdMode=chicken;splitDrill=split;practice=false;
            ResetFight();
        }
        bool dual;
        TargetMode firstMode;
        public const float Radius = .46f;
        TrainingConfig config;
        CombatRules rules;
        Runner player;
        Katana sword;
        BattleClock clock;
        ButtonControl[][] bindings;
        Keys held, pressed;
        int lastDir, ticks;
        bool help, stats, inputs, shapes, paused, menu;
        float speed = 1, aim, noticeTime;
        string notice;
        Vector2 previous, view;
        bool stepRequested;
        bool wide;
        int zoom;
        ArenaCamera cameraState;
        TrainingScenery scenery;
        void LateUpdate()=>scenery.Follow(cameraState);
        void SetBounds()
        {
            player.HalfWidth=wide?rules.ArenaWidth*.0005f:9;
            player.Ceiling=wide?rules.ArenaHeight*.001f:10.2f;
            player.Constrain();
            sword.Bounds=player;
        }
        double Now => ticks * BattleClock.StepMs;
        Vector2 Origin => player.Foot + Vector2.up * .5f;
        float Unit => cameraState.Unit;
        Vector2 ScreenPoint(Vector2 p) => cameraState.ScreenPoint(p);

        public static TrainingConfig Parse(string json)
        {
            var c = JsonUtility.FromJson<TrainingConfig>(json);
            c.Validate();
            foreach (var field in typeof(TrainingConfig).GetFields())
                if (!json.Contains("\"" + field.Name + "\"")) throw new Exception(field.Name);
            foreach (var field in typeof(Move).GetFields())
            {
                string tag = "\\\"" + field.Name + "\\\"\\s*:";
                int expected = field.Name == "Id" ? 3 : 2;
                if (System.Text.RegularExpressions.Regex.Matches(json,tag).Count != expected)
                    throw new Exception("Missing or duplicate action field "+field.Name);
            }
            return c;
        }

        static ButtonControl Bind(string key)
        {
            if (string.Equals(key,"space",StringComparison.OrdinalIgnoreCase)) return Keyboard.current.spaceKey;
            if (string.Equals(key,"leftCtrl",StringComparison.OrdinalIgnoreCase)) return Keyboard.current.leftCtrlKey;
            if (key == "MouseLeft") return Mouse.current.leftButton;
            if (key == "MouseRight") return Mouse.current.rightButton;
            if (key == "MouseBack") return Mouse.current.backButton;
            if (key == "MouseForward") return Mouse.current.forwardButton;
            return Keyboard.current[key] as ButtonControl ?? throw new Exception("Bad binding "+key);
        }

        public static string ConfigPath => Path.Combine(Application.dataPath,"_Project/Resources/Training.json");

        static string WorkspaceConfig()
        {
            if(Application.isEditor) return ConfigPath;
            string local=Path.Combine(Application.dataPath,"../Config/Training.json");
            if(File.Exists(local))return local;
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
            return Directory.GetDirectories(root).Select(d=>Path.Combine(d,"Assets/_Project/Resources/Training.json")).Single(File.Exists);
        }

        static ButtonControl[][] BindControls(TrainingConfig next,CombatRules combat)
        {
            if(Keyboard.current==null || Mouse.current==null)return Array.Empty<ButtonControl[]>();
            return new[]{next.Left,next.Right,next.Jump,next.Drop,next.Primary,next.Secondary,next.Special,
                combat.Guard,combat.Dodge,combat.SheatheA,combat.SheatheB,combat.ForesightKey,combat.SheatheKey,combat.AssistKey}
                .Select(keys=>keys.Split('|').Select(Bind).ToArray()).ToArray();
        }

        void LoadConfig(bool reload)
        {
            try
            {
                var next = Parse(reload ? File.ReadAllText(WorkspaceConfig()) : Resources.Load<TextAsset>("Training").text);
                var combat=CombatRules.Load(reload?File.ReadAllText(Path.Combine(Path.GetDirectoryName(WorkspaceConfig()),"Combat.json")):Resources.Load<TextAsset>("Combat").text);
                if(next.Jump=="w|leftCtrl|rightCtrl")next.Jump="w|space";
                var map=BindControls(next,combat);
                foreach(var action in next.Actions)
                {
                    var scaled=combat.Get(action.Id-100100);
                    action.Length=scaled.Length;
                    action.Radius=scaled.Radius;
                }
                if(wide && player!=null && player.Map.Error(combat.ArenaWidth*.0005f,combat.ArenaHeight*.001f)!=null)
                    throw new Exception("Map exceeds new bounds");
                rules=combat;
                zoom=rules.CameraViewRatio;
                if(player!=null)SetBounds();
                if(sword!=null)
                {
                    sword.Rules=rules;sword.ClearIntent();
                    sword.Spirit=Math.Min(sword.Spirit,rules.MaxSpirit);
                    var body=sword.Body;
                    body.MaxHP=next.MaxHP;body.MaxStamina=next.MaxStamina;
                    body.HP=Math.Min(body.HP,body.MaxHP);
                    body.Stamina=Math.Min(body.Stamina,body.MaxStamina);
                }
                bindings = map;
                config = next;
                ResetControls();
                Notify("CONFIG  /  OK");
            }
            catch (Exception e)
            {
                if (config == null) throw;
                Notify("RELOAD FAILED  /  "+e.Message);
                Debug.LogWarning(e);
            }
        }

        void Notify(string text) { notice = text; noticeTime = 3; }
        void Awake()
        {
            scenery=FindFirstObjectByType<TrainingScenery>(FindObjectsInactive.Include);
            LoadConfig(false);
            ResetFight();
            CreateArt();
            art.Load();
            scenery.Preview(art);
            if(Environment.GetCommandLineArgs().Contains("-jimiMap"))OpenMap();
            else if(Environment.GetCommandLineArgs().Contains("-duo"))StartChallenge(3);
        }
        void ResetFight()
        {
            player = new Runner();
            clock = new BattleClock();
            sword = new Katana(config.Seed,rules){Body=new Defense(config)};
            ClearShots();pattern=0;nextStrike=rules.AttackPeriodMs;
            ticks = 0;
            SetBounds();
            var map=player.Map=ReadMap();
            player.Foot=new Vector2(map.Spawn,map.Ground(map.Spawn));
            TrainingTarget Target(int id,float x)=>new(id,x,id==1?firstMode:TargetMode.Normal,map.Ground(x));
            targets=dual?new[]{Target(1,map.First),Target(2,map.Second)}:new[]{Target(1,map.Single)};
            bird=birdMode?new BirdTrial(player,rules):null;
            if(bird!=null)targets=new[]{bird.Target};
            intro=0;instantHeal=useLife=false;
            fight=challengeMode==0?null:new Challenge(challengeMode,player,sword,shots,config.Seed);
            if(fight!=null)targets=fight.Actors.Select(b=>b.Body).ToArray();
            stepRequested = false;
            previous = view = player.Foot;
            inputEpochMs=RealMs;
            ResetControls();
            aim=0;
            cameraState.Center=player.Foot;
            cameraState.Follow(player,rules,new Vector2(Screen.width,Screen.height),Vector2.zero,zoom,0);
        }

        void Tool(int id)
        {
            switch (id)
            {
                case 1: help = !help; break;
                case 2: stats = !stats; break;
                case 3: inputs = !inputs; break;
                case 4: shapes = !shapes; break;
                case 5: LoadConfig(true); break;
                case 6: ResetFight(); break;
                case 7: speed = speed == .5f ? 1 : .5f; break;
                case 8: speed = speed == .25f ? 1 : .25f; break;
                case 9: paused = !paused; held=timeline.Flush(); break;
                case 10: stepRequested = paused; break;
                case 12: if(fight!=null || birdMode || splitDrill)SelectTrial(false,false);practice=!practice;ClearShots();nextStrike=Now+rules.AttackPeriodMs;break;
                case 11:
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    try
                    {
                        string folder=Path.Combine(Path.GetDirectoryName(WorkspaceConfig()),"TrainingArt");
                        Notify("ART OK / "+art.Reload(folder)+" PNG");
                        scenery.Preview(art);
                    }
                    catch(Exception e) { Notify("ART FAILED / "+e.Message); Debug.LogWarning(e); }
#else
                    Notify("F11 / Editor or development build only");
#endif
                    break;
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || Mouse.current == null) return;
            if(bindings.Length==0)
            {
                bindings=BindControls(config,rules);
                ResetControls();
            }
            if(draft!=null)
            {
                if(k.escapeKey.wasPressedThisFrame)CloseMap(false);
                else if(k.ctrlKey.isPressed && k.zKey.wasPressedThisFrame)UndoMap();
                return;
            }
            if(!menu && k.mKey.wasPressedThisFrame){OpenMap();return;}
            noticeTime -= Time.unscaledDeltaTime;
            if (k.escapeKey.wasPressedThisFrame) { menu = !menu; held=timeline.Flush(); return; }
            if (menu) { held=timeline.Flush(); return; }
            for (int i=0;i<12;i++)
                if (k[(Key)((int)Key.F1+i)].wasPressedThisFrame) Tool(i+1);
            if(k.jKey.wasPressedThisFrame)StartChallenge(3);
            if(k.kKey.wasPressedThisFrame)StartChallenge(2);
            if(k.lKey.wasPressedThisFrame)StartChallenge(1);
            if(intro>0)
            {
                intro=k.spaceKey.wasPressedThisFrame?0:intro-Time.unscaledDeltaTime;
                held=timeline.Flush();
                if(intro<=0)intro=0;
                return;
            }
            if(fight!=null)
            {
                instantHeal|=k.digit2Key.wasPressedThisFrame;
                useLife|=k.digit3Key.wasPressedThisFrame;
            }
            if(k.bKey.wasPressedThisFrame)SelectTrial(!birdMode,false);
            if(k.pKey.wasPressedThisFrame)SelectTrial(false,!splitDrill);
            if(k.tabKey.wasPressedThisFrame)
            {
                wide=!wide;
                ResetFight();
                Notify(wide?"Arena / 36 x 15.3":"Training / 18 x 10.2");
            }
            var mouse=Mouse.current;
            int wheel=Math.Sign(mouse.scroll.y.ReadValue());
            zoom=Mathf.Clamp(zoom-wheel*50,rules.CameraMin,rules.CameraMax);
            cameraState.Follow(player,rules,new Vector2(Screen.width,Screen.height),mouse.position.ReadValue(),zoom,Time.unscaledDeltaTime);
            double frameMs=RealMs-inputEpochMs;
            // Reconcile missed key transitions without replaying timestamped edges.
            timeline.SyncJump(bindings[2],frameMs,SpaceState());
            float rate=speed;
            if(fight?.Status==Challenge.Result.Victory && Now-fight.WonMs<rules.VictorySlowMs*rules.VictoryRate*.001)
                rate*=rules.VictoryRate*.001f;
            int count = clock.Advance(Math.Min(Time.unscaledDeltaTime,.25f)*1000,rate,paused,stepRequested);
            stepRequested = false;
            for (int i=0;i<count;i++)
            {
                double behindMs=(count-1-i)*BattleClock.StepMs+clock.RemainderMs;
                Simulate(paused ? frameMs : frameMs-behindMs/rate);
            }
            view = paused || shapes || sword.Id==13 ? player.Foot : Vector2.Lerp(previous,player.Foot,(float)(clock.RemainderMs/BattleClock.StepMs));
        }

        void Simulate(double cutoffMs)
        {
            ReadControls(cutoffMs);
            if(fight!=null)
            {
                fight.Now=Now;fight.Rules=rules;
                fight.Heal(Keyboard.current.digit1Key.isPressed,instantHeal,Keyboard.current.eKey.isPressed,useLife);
                sword.Drinking=fight.Drinking;instantHeal=useLife=false;
                if(fight.Status is Challenge.Result.Lost or Challenge.Result.Complete)return;
            }
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector2 delta = new Vector2(mouse.x,Screen.height-mouse.y)-ScreenPoint(Origin);
            if (delta.magnitude > config.DeadZone*.001f*Unit) aim = Mathf.Atan2(-delta.y,delta.x)*Mathf.Rad2Deg;
            sword.Cursor=cameraState.WorldPoint(new Vector2(mouse.x,Screen.height-mouse.y));
            int dir = (held & (Keys.Left|Keys.Right)) switch
            {
                Keys.Left => -1, Keys.Right => 1, Keys.None => 0, _ => lastDir
            };
            previous = player.Foot;
            sword.Origin=Origin;sword.Grounded=player.Grounded;sword.Direction=dir;
            sword.Tick(Now,config,pressed&Keys.Jump,held,aim,cutoffMs);
            if(sword.Body.HP>0)sword.MovePlayer(player,config,Now,pressed,held);
            else player.Tick(config,Now,0,false,false,false,false,false,0);
            bladePath.Record(sword,sword.Origin,Origin);
            if(fight!=null && fight.Towers.Count>0)
            {
                int n=targets.Length+fight.Towers.Count;
                if(battleTargets==null || battleTargets.Length!=n)battleTargets=new TrainingTarget[n];
                targets.CopyTo(battleTargets,0);fight.Towers.CopyTo(battleTargets,targets.Length);
                sword.ResolveAll(Now,Origin,config,battleTargets);
            }
            else sword.ResolveAll(Now,Origin,config,targets);
            bool success=sword.Success;
            PracticeStep();
            if(!success && sword.Success)PlayCounter();
            ticks++;
            pressed = 0;
        }
    }
}
