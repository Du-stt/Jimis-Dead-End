using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Jimi
{
    public sealed class TrainingArt
    {
        public const string Folder = "Assets/_Project/Resources/TrainingArt";
        public static readonly Dictionary<string,Vector2Int> Sizes = new()
        {
            {"Jimi",new(128,128)}, {"Katana",new(256,32)}, {"Thrust",new(256,106)},
            {"Backdrop",new(1280,720)}, {"Dummy",new(108,125)}, {"Gate",new(528,480)}, {"Platform",new(512,24)}
        };

        readonly Dictionary<string,Texture2D> bundled = new();
        Dictionary<string,Texture2D> preview;
        public Texture2D this[string name] => (preview ?? bundled).TryGetValue(name,out var t) ? t : null;

        public void Load()
        {
            foreach (var slot in Sizes)
            {
                var t=Resources.Load<Texture2D>("TrainingArt/"+slot.Key);
                if (!t) continue;
                if (t.width==slot.Value.x && t.height==slot.Value.y) bundled.Add(slot.Key,t);
                else Debug.LogWarning("Wrong training art size: "+slot.Key);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static void CheckPng(string name,byte[] bytes)
        {
            var size=Sizes[name];
            if (bytes.Length<33 || bytes[0]!=137 || bytes[1]!=80 || bytes[2]!=78 || bytes[3]!=71 ||
                bytes[4]!=13 || bytes[5]!=10 || bytes[6]!=26 || bytes[7]!=10 ||
                bytes[16]!=0 || bytes[17]!=0 || bytes[20]!=0 || bytes[21]!=0 ||
                bytes[18]*256+bytes[19]!=size.x || bytes[22]*256+bytes[23]!=size.y ||
                bytes[24]!=8 || !(bytes[25]==6 || (name=="Backdrop" && bytes[25]==2)))
                throw new InvalidDataException($"{name}.png expected {size.x}x{size.y} RGBA8");
        }

        public int Reload(string folder)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("TrainingArt folder missing");
            var next=new Dictionary<string,Texture2D>();
            try
            {
                foreach(var name in Sizes.Keys)
                {
                    string path=Path.Combine(folder,name+".png");
                    if(!File.Exists(path)) continue;
                    if(new FileInfo(path).Length>8*1024*1024) throw new InvalidDataException(name+" exceeds 8 MiB");
                    byte[] bytes=File.ReadAllBytes(path);
                    CheckPng(name,bytes);
                    var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    next.Add(name,t);
                    if(!t.LoadImage(bytes,true)) throw new InvalidDataException(name+" decode failed");
                    t.filterMode=FilterMode.Point;
                    t.wrapMode=TextureWrapMode.Clamp;
                }
            }
            catch { Release(next); throw; }
            Clear();
            preview=next;
            return next.Count;
        }
#endif
        static void Release(Dictionary<string,Texture2D> textures)
        {
            if(textures==null) return;
            foreach(var t in textures.Values)
            {
                if(Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }
        public void Clear() { Release(preview); preview=null; }
    }
}
