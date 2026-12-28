using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace SeaLinkSetup
{
    // Only look at small, recognized metadata entries. Never extract or run anything from a pack.
    internal static class PackReader
    {
        const int One = 8 * 1024 * 1024, All = 24 * 1024 * 1024;
        static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
        static readonly Regex Game = new Regex(@"\A(?:1\.\d{1,3}|[2-9]\d\.\d{1,3})(?:\.\d{1,3})?\z");
        static readonly Regex Number = new Regex(@"\A\d{1,8}(?:\.\d{1,8}){1,5}(?:[+-][a-zA-Z0-9._+-]{1,48})?\z");
        static readonly HashSet<string> Manifests = new HashSet<string>(new [] {
            "manifest.json","modrinth.index.json","mcbbs.packmeta","modpack.json","modpack.cfg","mmc-pack.json"
        }, CI);
        static object Value(Map m,string name) {
            object val; return m!=null && m.TryGetValue(name,out val)?val:null;
        }
        static string Str(Map m,string name) { return Value(m,name) as string ?? ""; }
        static object[] Items(Map m,string name) { return Value(m,name) as object[] ?? new object[0]; }
        static string Label(string text) {
            if (String.IsNullOrWhiteSpace(text)) return "";
            return new string(text.Take(100).Where(c=>!Char.IsControl(c)&&Char.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        }
        sealed class Facts
        {
            public string Mc="",Kind="",Ver="",Name="",Issue="";
            public List<string> Source=new List<string>();
            public void AddGame(string game) {
                if(!Game.IsMatch(game))return;
                if(Mc!="" && Mc!=game) Issue="游戏版本冲突";
                else Mc=game;
            }
            public void Loader(string id,string version) {
                id=id.ToLowerInvariant();
                switch(id) {
                    case "game": case "minecraft": case "net.minecraft": AddGame(version); return;
                    case "neoforge": case "neo-forge": case "net.neoforged": case "net.neoforged.neoforge": id="NeoForge";break;
                    case "forge": case "net.minecraftforge": id="Forge"; break;
                    case "fabric": case "fabric-loader": case "fabricloader": case "net.fabricmc.fabric-loader": id="Fabric"; break;
                    case "quilt": case "quilt-loader": case "org.quiltmc.quilt-loader": Issue="不支持 Quilt";return;
                    default: return;
                }
                if(Kind!="" && Kind!=id) { Issue="加载器冲突"; return; }
                Kind=id;
                if(id=="Forge") {
                    var v=version.Split(new[]{'-'},2);
                    if(v.Length==2 && v[0].StartsWith("1.") && Game.IsMatch(v[0])) {AddGame(v[0]); version=v[1];}
                }
                if(!Number.IsMatch(version))return;
                if(Ver!="" && Ver!=version) Issue="加载器版本冲突";
                else Ver=version;
            }
            void Component(object item) {
                var m=item as Map;
                var id=item as string ?? Str(m,"uid");
                if(id=="") id=Str(m,"id");
                if(id=="") id=Str(m,"name");
                var v=Str(m,"version");
                var token=Regex.Match(id,@"\A(neoforge|neo-forge|forge|fabric-loader|fabric|quilt-loader|quilt)-(.+)\z",RegexOptions.IgnoreCase);
                if(token.Success) {
                    Loader(token.Groups[1].Value,token.Groups[2].Value);
                    if(v!="")Loader(token.Groups[1].Value,v);
                } else Loader(id,v);
            }
            public void Inspect(Map m,bool patch) {
                if(m==null)return;
                foreach(string key in new[]{"gameVersion","minecraftVersion","mcVersion","clientVersion","inheritsFrom","jar","minecraft"}) AddGame(Str(m,key));
                var minecraft=Value(m,"minecraft") as Map;
                AddGame(Str(minecraft,"version"));
                foreach(var item in Items(minecraft,"modLoaders"))Component(item);
                foreach(var key in new[]{"addons","components","modLoaders","dependencies"})
                    foreach(var item in Items(m,key))Component(item);
                var dep=Value(m,"dependencies") as Map;
                if(dep!=null)foreach(var pair in dep) Loader(pair.Key,pair.Value as string ?? "");
                foreach(string key in new[]{"forge","neoforge","neoForge","fabric","fabric-loader","quilt-loader"}) {
                    string ver=Str(m,key);
                    if(ver!="")Loader(key,ver);
                }
                string loader=Str(m,"loader");
                if(loader=="")loader=Str(m,"modLoader");
                if(loader!=""){ Component(loader); Loader(loader,Str(m,"loaderVersion")); }
                Component(Value(m,"modLoader") as Map);
                if(patch)Component(m);
                var main=Str(m,"mainClass");
                if(main.StartsWith("net.fabricmc.loader.",StringComparison.Ordinal))Loader("fabric","");
                if(main.StartsWith("org.quiltmc.",StringComparison.Ordinal))Loader("quilt","");
                var args=Items(Value(m,"arguments") as Map,"game").OfType<string>().Concat(
                    Regex.Split(Str(m,"minecraftArguments"),@"\s+")).ToArray();
                for(int i=0;i<args.Length;i++){
                    var p=args[i].Split(new[]{'='},2);
                    var v=p.Length==2?p[1]:i+1<args.Length?args[i+1]:"";
                    switch(p[0]){
                        case "--fml.mcVersion": AddGame(v);break;
                        case "--fml.forgeVersion": Loader("forge",v);break;
                        case "--fml.neoForgeVersion": Loader("neoforge",v);break;
                        case "--fml.forgeGroup": Loader(v,"");break;
                    }
                }
                foreach(var lib in Items(m,"libraries")){
                    var p=(lib as string ?? Str(lib as Map,"name")).Split(':');
                    if(p.Length<3)continue;
                    switch(p[0]+":"+p[1]){
                        case "net.minecraftforge:forge": case "net.minecraftforge:fmlloader": Loader("forge",p[2]);break;
                        case "net.neoforged:neoforge": Loader("neoforge",p[2]);break;
                        case "net.fabricmc:fabric-loader": Loader("fabric",p[2]);break;
                        case "net.fabricmc:intermediary": AddGame(p[2]);break;
                        case "org.quiltmc:quilt-loader": Loader("quilt",p[2]);break;
                    }
                }
                if(Mc==""&&(main!=""||m.ContainsKey("libraries")))AddGame(Str(m,"id"));
                if(!patch){
                    foreach(var part in Items(m,"patches").OfType<Map>())Inspect(part,true);
                    Inspect(Value(m,"versionInfo") as Map,true);
                    Inspect(Value(m,"version") as Map,true);
                }
            }
            public Instance Row(string path) {
                var evidence=String.Join(" + ",Source.Distinct(CI).Take(4));
                var error=Issue!=""?Issue:Mc==""?"缺少游戏版本":Kind==""?"未识别加载器":"";
                string note=error!=""?error:Ver==""?"缺少加载器小版本":"";
                return new Instance { Name=Name==""?Label(Path.GetFileNameWithoutExtension(path)):Name, Source=path,
                    Minecraft=Mc,Loader=Kind,LoaderVersion=Ver,Ambiguous=error!="",
                    Note=(note==""?"":note+" · ")+evidence };
            }
        }
        static Map ReadJson(ZipArchiveEntry entry,ref int budget){
            if(entry.Length<=0 || entry.Length>One || entry.Length>budget || entry.CompressedLength>One+65536)throw new InvalidDataException();
            budget-=(int)entry.Length;
            var data=new byte[(int)entry.Length];
            using(var stream=entry.Open()){
                int offset=0;
                while(offset<data.Length){
                    int n=stream.Read(data,offset,data.Length-offset);
                    if(n==0)throw new InvalidDataException();
                    offset+=n;
                }
                if(stream.ReadByte()!=-1)throw new InvalidDataException();
            }
            var text=new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF');
            var doc=new JavaScriptSerializer{ MaxJsonLength=One,RecursionLimit=48 }.DeserializeObject(text) as Map;
            if(doc==null)throw new InvalidDataException();
            return doc;
        }
        static List<Instance> Bad(string path,string message) {
            return new List<Instance>{new Instance{ Name=Label(Path.GetFileName(path)),Source=path,Note=message,Ambiguous=true }};
        }
        public static List<Instance> Read(string path){
            path=Path.GetFullPath(path);
            var ext=Path.GetExtension(path);
            if(!CI.Equals(ext,".zip")&&!CI.Equals(ext,".mrpack"))return Bad(path,"请选择 ZIP 或 MRPACK 文件");
            if(!Regex.IsMatch(path,@"^[a-zA-Z]:\\") || new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Network)
                return Bad(path,"请选择本机文件");
            var packs=new Dictionary<string,Facts>(CI);
            var seen=new HashSet<string>(CI);
            int budget=All;
            try{
                using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var zip=new ZipArchive(f,ZipArchiveMode.Read)){
                    if(zip.Entries.Count>100000)return Bad(path,"压缩包文件数过多");
                    foreach(var e in zip.Entries){
                        var name=e.FullName.Replace('\\','/');
                        if(name.Length>1024 || name.EndsWith("/"))continue;
                        while(name.StartsWith("./",StringComparison.Ordinal))name=name.Substring(2);
                        var a=name.Split('/');
                        if(a.Length>24 || a.Any(v=>v.Length==0 || v=="." || v==".." || v.Contains(":") || v.Any(Char.IsControl)))continue;
                        var file=a.Last(); int k=a.Length;
                        bool raw=k>=3 && CI.Equals(a[k-3],"versions") && CI.Equals(file,a[k-2]+".json");
                        bool hm=k>=2 && CI.Equals(a[k-2],"minecraft") && CI.Equals(file,"pack.json");
                        if(!raw && !hm && !Manifests.Contains(file))continue;
                        if(!raw && a.Take(k-1).Any(x=>new[]{"overrides","resourcepacks","config","assets","saves","mods","libraries","__MACOSX"}.Contains(x,CI)))continue;
                        if(!seen.Add(name))return Bad(path,"存在同名清单，无法确认版本");
                        if(seen.Count>128)return Bad(path,"候选清单过多");
                        var key=raw?"version/"+name:"pack/"+String.Join("/",a.Take(k-(hm?2:1)));
                        Facts facts;
                        if(!packs.TryGetValue(key,out facts))packs[key]=facts=new Facts();
                        facts.Source.Add(raw?"versions/"+Label(a[k-2])+"/"+Label(file):hm?"minecraft/pack.json":Label(file));
                        try{
                            var m=ReadJson(e,ref budget);
                            if(raw)facts.Name=Label(a[k-2]);
                            else if(facts.Name=="")facts.Name=Label(Str(m,"name"));
                            facts.Inspect(m,false);
                        }catch(Exception){facts.Issue="清单过大、损坏或格式无效";}
                    }
                }
            } catch(Exception) { return Bad(path,"无法读取压缩包，请检查格式和文件完整性"); }
            if(packs.Count==0)return Bad(path,"未找到支持的整合包版本清单");
            return packs.Values.Select(v=>v.Row(path)).OrderBy(r=>r.Ambiguous).ThenBy(r=>r.Name,CI).ToList();
        }
    }
}
