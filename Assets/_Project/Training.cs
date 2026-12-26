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

        TrainingTarget[] targets;
        bool dual;
        TargetMode firstMode;
        public const float Radius = .46f;
        TrainingConfig config;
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
        float lift;
        double Now => ticks * BattleClock.StepMs;
        Vector2 Origin => player.Foot + Vector2.up * .5f;
        float Unit => Mathf.Min(Screen.width/18f,Screen.height/10.2f);
        Vector2 ScreenPoint(Vector2 p) => new Vector2(Screen.width*.5f,Screen.height*.83f) + new Vector2(p.x,lift-p.y)*Unit;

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
            if (key == "MouseLeft") return Mouse.current.leftButton;
            if (key == "MouseRight") return Mouse.current.rightButton;
            if (key == "MouseBack") return Mouse.current.backButton;
            if (key == "MouseForward") return Mouse.current.forwardButton;
            return Keyboard.current[key] as ButtonControl ?? throw new Exception("Bad binding "+key);
        }

        public static string ConfigPath => Path.Combine(Application.dataPath,"_Project/Resources/Training.json");

        void LoadConfig(bool reload)
        {
            try
            {
                string path = ConfigPath;
                if (!Application.isEditor && reload)
                {
                    string root = Path.GetFullPath(Path.Combine(Application.dataPath,"../../.."));
                    path = Directory.GetDirectories(root).Select(d=>Path.Combine(d,"Assets/_Project/Resources/Training.json")).Single(File.Exists);
                }
                var next = Parse(reload ? File.ReadAllText(path) : Resources.Load<TextAsset>("Training").text);
                var map = new[]{next.Left,next.Right,next.Jump,next.Drop,next.Primary,next.Secondary,next.Special}
                    .Select(keys=>keys.Split('|').Select(Bind).ToArray()).ToArray();
                bindings = map;
                config = next;
                pressed = held = Keys.None;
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
            LoadConfig(false);
            ResetFight();
            CreateArt();
        }
        void ResetFight()
        {
            player = new Runner();
            clock = new BattleClock();
            sword = new Katana(config.Seed);
            ticks = 0;
            targets = dual
                ? new[]{new TrainingTarget(1,.90f,firstMode), new TrainingTarget(2,2f)}
                : new[]{new TrainingTarget(1,1.45f,firstMode)};
            stepRequested = false;
            previous = view = Vector2.zero;
            held = pressed = Keys.None;
            aim = lift = 0;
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
                case 9: paused = !paused; pressed = 0; break;
                case 10: stepRequested = paused; break;
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || Mouse.current == null) return;
            noticeTime -= Time.unscaledDeltaTime;
            if (k.escapeKey.wasPressedThisFrame) { menu = !menu; pressed = 0; return; }
            if (menu) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            for (int i=0;i<10;i++)
                if (k[(Key)((int)Key.F1+i)].wasPressedThisFrame) Tool(i+1);
#endif
            float scale = Mathf.Min(Screen.width/1280f,Screen.height/720f);
            Vector2 mouse = Mouse.current.position.ReadValue();
            bool overTools = mouse.x > Screen.width-335*scale &&
                (mouse.y<100*scale || (help && mouse.y>Screen.height-567*scale && mouse.y<Screen.height-285*scale));
            Keys next = 0;
            for (int i=0;i<bindings.Length;i++)
            {
                Keys bit = (Keys)(1<<i);
                foreach (var button in bindings[i])
                {
                    if (overTools && button.device is Mouse) continue;
                    if (button.isPressed) next |= bit;
                    if (button.wasPressedThisFrame && (held & bit)==0)
                    {
                        pressed |= bit;
                        if (i < 2) lastDir = i==0 ? -1 : 1;
                    }
                }
            }
            held = next;
            int count = clock.Advance(Math.Min(Time.unscaledDeltaTime,.25f)*1000,speed,paused,stepRequested);
            stepRequested = false;
            for (int i=0;i<count;i++) Simulate();
            view = paused || shapes ? player.Foot : Vector2.Lerp(previous,player.Foot,(float)(clock.RemainderMs/BattleClock.StepMs));
        }

        void Simulate()
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector2 delta = new Vector2(mouse.x,Screen.height-mouse.y)-ScreenPoint(Origin);
            if (delta.magnitude > config.DeadZone*.001f*Unit) aim = Mathf.Atan2(-delta.y,delta.x)*Mathf.Rad2Deg;
            sword.Tick(Now,config,pressed,held,aim);
            int dir = (held & (Keys.Left|Keys.Right)) switch
            {
                Keys.Left => -1, Keys.Right => 1, Keys.None => 0, _ => lastDir
            };
            previous = player.Foot;
            player.Tick(config,Now,dir,(pressed&Keys.Jump)!=0,(held&Keys.Jump)!=0,(pressed&Keys.Drop)!=0,
                (held&Keys.Drop)!=0,sword.Free,sword.Free ? 1 : sword.Attack.MoveRatio*.001f);
            foreach (var target in targets) sword.Resolve(Now,Origin,Radius,config,target);
            lift = Mathf.Max(0,player.Foot.y-5.5f);
            ticks++;
            pressed = 0;
        }
    }
}
