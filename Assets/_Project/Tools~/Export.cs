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
    static readonly List<Move> Moves = new List<Move>();
    static readonly HashSet<string> Seen = new HashSet<string>();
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
        if(f==null || key=="Actions"){Error(cell,"Unknown field "+key);return;}
        if(row==Config && !Seen.Add(key)){Error(cell,"Duplicate "+key);return;}
        if(value=="" && key=="ReturnDelayMs")value=Config.DefaultReturnDelayMs.ToString();
        if(value=="" && key=="MoveRatio")value=Config.LowMoveRatio.ToString();
        int n;
        if(f.FieldType==typeof(int)){
            if(!int.TryParse(value,out n)){Error(cell,key+" requires integer");return;}
            if(key.EndsWith("Ms") && n<0)Error(cell,"Negative "+key);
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
                if(name!="Action" && name!="Weapon" && name!="Common"){Error("A1","Unknown sheet");continue;}
                var target=rel[sheet.Attributes().First(a=>a.Name.LocalName=="id").Value];
                var cells=doc(target.StartsWith("/")?target.Substring(1):"xl/"+target).Descendants(X+"row");
                var header=new Dictionary<string,string>();
                foreach(var row in cells){
                    int i=(int)row.Attribute("r");
                    if(name=="Common"?i<2:i!=2 && i<6)continue;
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
                    if(name=="Common"){
                        if(!get("B").StartsWith("#"))Set(Config,get("B"),get("D"),"D"+i);
                    }else if(i==2)header=data;
                    else{
                        object record=name=="Action"?(object)new Move():Config;
                        var keys=new HashSet<string>();
                        foreach(var pair in header){
                            if(pair.Value.StartsWith("#") || pair.Value=="")continue;
                            if(!keys.Add(pair.Value))Error(pair.Key+"2","Duplicate field");
                            Set(record,pair.Value,get(pair.Key),pair.Key+i+" ["+get("A")+"]");
                        }
                        if(record is Move){
                            var move=(Move)record;
                            foreach(var f in typeof(Move).GetFields())if(!keys.Contains(f.Name))Error("A2","Missing "+f.Name);
                            try{move.Validate();}catch(Exception e){Error("A"+i,e.Message);}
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
        foreach(var f in typeof(TrainingConfig).GetFields())
            if(f.Name!="Actions" && !Seen.Contains(f.Name))Error("A1","Missing "+f.Name);
        Config.Actions=Moves.ToArray();
        try{Config.Validate();}catch(Exception e){Error("A1",e.Message);}
        if(Errors>0)return 1;
        string output=args[1],tmp=output+".tmp";
        File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(Config));
        if(File.Exists(output))File.Replace(tmp,output,null);else File.Move(tmp,output);
        Console.WriteLine("OK "+output);
        return 0;
    }
}
