using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Jimi
{
    // Input timestamps follow real time. A logical edge occurs only on the
    // first press or last release among bindings of the same action.
    public sealed class InputTimeline
    {
        public readonly struct Edge
        {
            public readonly double TimeMs;
            public readonly Keys Key, Held;
            public Edge(double timeMs, Keys key, Keys held)
            {
                TimeMs=timeMs;
                Key=key;
                Held=held;
            }
        }
        readonly Queue<Edge> events=new();
        readonly HashSet<(int,int)> down=new();
        readonly int[] counts=new int[14];
        Keys held;

        public void Record(int index,int binding,bool active,double timeMs)
        {
            var id=(index,binding);
            var key=(Keys)(1<<index);
            if(active)
            {
                if(!down.Add(id) || ++counts[index]!=1) return;
                held|=key;
            }
            else
            {
                if(!down.Remove(id) || --counts[index]!=0) return;
                held&=~key;
            }
            events.Enqueue(new Edge(timeMs,key,held));
        }

        public void SyncJump(ButtonControl[] buttons,double timeMs,bool? physicalSpace=null)
        {
            for(int j=0;j<buttons.Length;j++)
                if(buttons[j].device is Keyboard keyboard)
                {
                    bool held=buttons[j]==keyboard.spaceKey ? physicalSpace??buttons[j].isPressed : buttons[j].isPressed;
                    Record(2,j,held,timeMs);
                }
        }

        public bool Take(double untilMs,out Edge edge)
        {
            edge=default;
            if(events.Count==0 || events.Peek().TimeMs>untilMs) return false;
            edge=events.Dequeue();
            return true;
        }

        public Keys Flush()
        {
            events.Clear();
            return held;
        }
    }

    public sealed partial class Training
    {
        InputTimeline timeline=new();
        double inputEpochMs;
        static double RealMs => Time.realtimeSinceStartupAsDouble*1000;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);
#endif
        bool? SpaceState()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Only poll the jump binding in the focused player, never outside gameplay.
            if(Application.isFocused && System.Array.IndexOf(bindings[2],Keyboard.current.spaceKey)>=0)
                return (GetAsyncKeyState(0x20)&0x8000)!=0;
#endif
            return null;
        }

        void OnEnable() => InputSystem.onEvent+=Capture;
        void OnDisable() => InputSystem.onEvent-=Capture;

        void Capture(InputEventPtr evt,InputDevice device)
        {
            if(draft!=null || bindings==null || (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>())) return;
            for(int i=0;i<bindings.Length;i++)
            for(int j=0;j<bindings[i].Length;j++)
            {
                ButtonControl button=bindings[i][j];
                if(button.device!=device || !button.ReadValueFromEvent(evt,out float value)) continue;
                bool active=value>=button.pressPointOrDefault;
                if(button.isPressed==active) continue;
                if(active && device is Mouse mouse)
                {
                    if(!mouse.position.ReadValueFromEvent(evt,out Vector2 pos)) pos=mouse.position.ReadValue();
                    float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
                    if(menu || (pos.x>Screen.width-335*scale && (pos.y<100*scale ||
                        (help && pos.y>Screen.height-604*scale && pos.y<Screen.height-285*scale)))) continue;
                }
                timeline.Record(i,j,active,evt.time*1000-inputEpochMs);
            }
        }

        void ResetControls()
        {
            timeline=new InputTimeline();
            for(int i=0;i<bindings.Length;i++)
            for(int j=0;j<bindings[i].Length;j++)
                if(bindings[i][j].isPressed && bindings[i][j].device is Keyboard)
                    timeline.Record(i,j,true,0);
            held=timeline.Flush();
            pressed=0;
        }

        void ReadControls(double cutoffMs)
        {
            pressed=0;
            double stamp=-1;
            Keys group=0;
            while(timeline.Take(cutoffMs,out var edge))
            {
                if(edge.TimeMs!=stamp && group!=0)
                {
                    sword.Recognize(group,held,Now,config,stamp);
                    group=0;
                }
                stamp=edge.TimeMs;
                held=edge.Held;
                bool down=(held&edge.Key)!=0;
                sword.Log(Now,$"R{edge.TimeMs:0} {(down?"+":"-")}{edge.Key}");
                if(!down) continue;
                pressed|=edge.Key;
                if(edge.Key==Keys.Left) lastDir=-1;
                if(edge.Key==Keys.Right) lastDir=1;
                group|=edge.Key;
            }
            if(group!=0)sword.Recognize(group,held,Now,config,stamp);
        }
    }
}
