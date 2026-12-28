using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Jimi;

class Export
{
    static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static readonly TrainingConfig Config = new TrainingConfig();
    static readonly CombatRules Combat = new CombatRules();
    static readonly List<ShotSpec> Shots=new List<ShotSpec>();
    static readonly List<SpiritStage> Stages = new List<SpiritStage>();
    static readonly List<Skill> Moves = new List<Skill>();
    static readonly HashSet<string> Seen = new HashSet<string>();
    static readonly Dictionary<object,Dictionary<string,string>> Locations=new Dictionary<object,Dictionary<string,string>>();
    static readonly Dictionary<string,Type> Tables=new Dictionary<string,Type>{
        {"Monster",typeof(MonsterSpec)},{"BossAction",typeof(MonsterAction)},{"Hit",typeof(MonsterHit)},
        {"Phase",typeof(MonsterPhase)},{"AI",typeof(MonsterCombo)}
    };
    static int Errors;
    static string Sheet;
    static void Error(string cell,string message)
    {
        Console.WriteLine(Sheet+"!"+cell+" "+message);
        Errors++;
    }

    static void Set(object row,string key,string value,string cell)
    {
        var f=row.GetType().GetField(key);
        if(row==Config && f==null){row=Combat;f=typeof(CombatRules).GetField(key);}
        if(f==null || f.FieldType.IsArray){Error(cell,"Unknown field "+key);return;}
        if((row==Config || row==Combat) && !Seen.Add(key)){Error(cell,"Duplicate "+key);return;}
        if(value=="" && (key=="ReturnDelayMs" || key=="MoveRatio")){
            f.SetValue(row,-1); // Resolve inherited values after all workbooks have been read.
            return;
        }
        int n;
        if(f.FieldType==typeof(int)){
            if(!int.TryParse(value,out n)){Error(cell,key+" requires integer");return;}
            if(key.EndsWith("Ms") && n<0)Error(cell,"Negative "+key);
            if((key=="MoveRatio" || key.StartsWith("Wave")) && n<0)Error(cell,"Negative "+key);
            if(key=="WeaponId" && n!=1001)Error(cell,"Unknown weapon");
            if(key=="Id" && row is Move && Moves.Any(m=>m.Id==n))Error(cell,"Duplicate "+n.ToString("D7"));
            f.SetValue(row,n);
        }else{
            if(key=="PhysicalType" && value!="Slash" && value!="Pierce")Error(cell,"Invalid "+key);
            if(value=="")Error(cell,"Missing "+key);
            f.SetValue(row,value);
        }
    }

    static void Read(string file)
    {
        using(var zip=ZipFile.OpenRead(file)){
            Func<string,XDocument> doc=path=>XDocument.Load(zip.GetEntry(path).Open());
            string[] strings=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:
                doc("xl/sharedStrings.xml").Descendants(X+"si").Select(e=>e.Value).ToArray();
            var rel=doc("xl/_rels/workbook.xml.rels").Root.Elements().ToDictionary(e=>(string)e.Attribute("Id"),e=>(string)e.Attribute("Target"));
            foreach(var sheet in doc("xl/workbook.xml").Descendants(X+"sheet")){
                string name=(string)sheet.Attribute("name");
                if(name.StartsWith("#"))continue;
                Sheet=Path.GetFileName(file)+"/"+name;
                int owner=0;
                bool monster=Path.GetFileName(Path.GetDirectoryName(file))=="Monster";
                if(monster && !int.TryParse(Path.GetFileName(file).Split('_')[0],out owner))Error("A1","Missing monster ID");
                if(monster && name=="Action")name="BossAction";
                Type tableType;
                bool typed=Tables.TryGetValue(name,out tableType);
                bool single=name=="Common" || name.StartsWith("@");
                if(!typed && name!="Projectile" && name!="SpiritStage" && name!="Action" && name!="Weapon" && !single){Error("A1","Unknown sheet");continue;}
                var target=rel[sheet.Attributes().First(a=>a.Name.LocalName=="id").Value];
                var cells=doc(target.StartsWith("/")?target.Substring(1):"xl/"+target).Descendants(X+"row");
                var header=new Dictionary<string,string>();
                foreach(var row in cells){
                    int i=(int)row.Attribute("r");
                    if(single?i<2:i!=2 && i<6)continue;
                    var data=new Dictionary<string,string>();
                    foreach(var c in row.Elements(X+"c")){
                        string address=(string)c.Attribute("r"),col=new string(address.TakeWhile(char.IsLetter).ToArray());
                        string type=(string)c.Attribute("t"),v=(string)c.Element(X+"v")??"";
                        if(type=="s")v=strings[int.Parse(v)];
                        if(type=="inlineStr")v=c.Element(X+"is").Value;
                        if(type=="e" || (c.Element(X+"f")!=null && v==""))v="!InvalidCache";
                        data[col]=v.Trim();
                    }
                    Func<string,string> get=k=>data.ContainsKey(k)?data[k]:"";
                    if(get("A").StartsWith("#") || data.Values.All(string.IsNullOrEmpty))continue;
                    if(single){
                        if(!get("B").StartsWith("#"))Set(Config,get("B"),get("D"),"D"+i);
                    }else if(i==2)header=data;
                    else{
                        object record=typed?Activator.CreateInstance(tableType):name=="Projectile"?(object)new ShotSpec():name=="SpiritStage"?(object)new SpiritStage():name=="Action"?(object)new Skill():Config;
                        var cellsByKey=new Dictionary<string,string>();
                        string rowId=get("A");
                        int parsedId;
                        if(typed && int.TryParse(rowId,out parsedId))
                            rowId=parsedId.ToString(tableType.GetField("ActionId")==null?"D5":"D7");
                        var keys=new HashSet<string>();
                        foreach(var pair in header){
                            if(pair.Value.StartsWith("#") || pair.Value=="")continue;
                            if(!keys.Add(pair.Value))Error(pair.Key+"2","Duplicate field");
                            cellsByKey[pair.Value]=Sheet+"!"+pair.Key+i+" ["+rowId+"]";
                            Set(record,pair.Value,get(pair.Key),pair.Key+i+" ["+rowId+"]");
                        }
                        if(typed){
                            Locations.Add(record,cellsByKey);
                            foreach(var f in tableType.GetFields())if(!keys.Contains(f.Name))Error("A2","Missing "+f.Name);
                            var id=tableType.GetField("MonsterId")??tableType.GetField("ActionId");
                            int numeric=(int)id.GetValue(record);
                            if(monster && (id.Name=="MonsterId"?numeric:numeric/100)!=owner)
                                Error("A"+i,"Wrong owner "+numeric.ToString(id.Name=="MonsterId"?"D5":"D7"));
                        }
                        if(record is ShotSpec){
                            foreach(var f in typeof(ShotSpec).GetFields())if(!keys.Contains(f.Name))Error("A2","Missing "+f.Name);
                            Shots.Add((ShotSpec)record);
                        }
                        if(record is SpiritStage){
                            foreach(var f in typeof(SpiritStage).GetFields())if(!keys.Contains(f.Name))Error("A2","Missing "+f.Name);
                            Stages.Add((SpiritStage)record);
                        }
                        if(record is Move){
                            var move=(Skill)record;
                            foreach(var f in typeof(Skill).GetFields())if(!keys.Contains(f.Name))Error("A2","Missing "+f.Name);
                            Moves.Add(move);
                        }
                    }
                }
            }
        }
    }

    static int Main(string[] args)
    {
        foreach(var file in Directory.GetFiles(args[0],"*.xlsx",SearchOption.AllDirectories).OrderBy(f=>f)){
            if(Path.GetFileName(file).StartsWith("~$"))continue;
            try{Read(file);}catch(Exception e){Error(file,e.Message);}
        }
        foreach(var f in typeof(TrainingConfig).GetFields().Concat(typeof(CombatRules).GetFields()))
            if(!f.FieldType.IsArray && !Seen.Contains(f.Name))Error("A1","Missing "+f.Name);
        foreach(var m in Moves){
            if(m.ReturnDelayMs==-1)m.ReturnDelayMs=Config.DefaultReturnDelayMs;
            if(m.MoveRatio==-1)m.MoveRatio=Config.LowMoveRatio;
        }
        Combat.Monsters=Locations.Keys.OfType<MonsterSpec>().OrderBy(m=>m.MonsterId).ToArray();
        Combat.BossActions=Locations.Keys.OfType<MonsterAction>().OrderBy(m=>m.ActionId).ToArray();
        Combat.BossHits=Locations.Keys.OfType<MonsterHit>().OrderBy(m=>m.ActionId).ThenBy(m=>m.Segment).ToArray();
        Combat.Phases=Locations.Keys.OfType<MonsterPhase>().OrderBy(m=>m.MonsterId).ToArray();
        Combat.Combos=Locations.Keys.OfType<MonsterCombo>().OrderBy(m=>m.MonsterId).ThenBy(m=>m.Slot).ToArray();
        Combat.Projectiles=Shots.ToArray();
        Combat.CheckMonsters((row,key,message)=>{
            string location;
            if(row==null || !Locations[row].TryGetValue(key,out location))location="Monster "+key;
            Console.WriteLine(location+" "+message);
            Errors++;
        });
        if(Errors>0)return 1;
        Combat.Stages=Stages.OrderBy(stage=>stage.Index).ToArray();
        Combat.Skills=Moves.OrderBy(m=>m.Id).ToArray();
        var serializer=new JavaScriptSerializer();
        string combatJson=serializer.Serialize(Combat);
        try{CombatRules.Load(combatJson);}catch(Exception e){
            Sheet=e.Message.StartsWith("SpiritStage")?"SpiritStage":"Combat";
            Error("A1",e.Message);
        }
        // Keep the existing two-action training payload compatible with older builds.
        Config.Actions=serializer.Deserialize<Move[]>(serializer.Serialize(Combat.Skills.Where(m=>m.Id==100101 || m.Id==100102).ToArray()));
        try{Config.Validate();}catch(Exception e){Error("A1",e.Message);}
        if(Errors>0)return 1;
        string output=args[1],combat=Path.Combine(Path.GetDirectoryName(output),"Combat.json");
        string backup=output+"."+Guid.NewGuid()+".bak";
        File.WriteAllText(output+".tmp",serializer.Serialize(Config));
        File.WriteAllText(combat+".tmp",combatJson);
        if(File.Exists(output))File.Replace(output+".tmp",output,backup);else File.Move(output+".tmp",output);
        try{
            if(File.Exists(combat))File.Replace(combat+".tmp",combat,null);else File.Move(combat+".tmp",combat);
        }catch{
            if(File.Exists(backup))File.Replace(backup,output,null);else File.Delete(output);
            throw;
        }
        File.Delete(backup);
        Console.WriteLine("OK "+output+" + "+combat);
        return 0;
    }
}
