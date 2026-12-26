using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jimi
{
    sealed class TrainingArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith(TrainingArt.Folder+"/") || !assetPath.EndsWith(".png")) return;
            var importer=(TextureImporter)assetImporter;
            importer.textureType=TextureImporterType.Default;
            importer.sRGBTexture=true;
            importer.alphaIsTransparency=true;
            importer.filterMode=FilterMode.Point;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.mipmapEnabled=false;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.maxTextureSize=2048;
        }

        [MenuItem("Jimi/Check training art")]
        public static void Check()
        {
            if(!Directory.Exists(TrainingArt.Folder)) return;
            int count=0;
            foreach(var path in Directory.GetFiles(TrainingArt.Folder,"*.png",SearchOption.AllDirectories))
            {
                string name=Path.GetFileNameWithoutExtension(path);
                if(!TrainingArt.Sizes.ContainsKey(name) || path.Replace('\\','/')!=TrainingArt.Folder+"/"+name+".png")
                    throw new InvalidDataException("Unexpected training art path "+path);
                if(new FileInfo(path).Length>8*1024*1024) throw new InvalidDataException(name+" exceeds 8 MiB");
                TrainingArt.CheckPng(name,File.ReadAllBytes(path));
                var asset=AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\','/'));
                if(!asset || asset.width!=TrainingArt.Sizes[name].x || asset.height!=TrainingArt.Sizes[name].y)
                    throw new InvalidDataException("Check import settings for "+name);
                count++;
            }
            Debug.Log("JIMI ART PASSED "+count+" PNG");
        }
    }
}
