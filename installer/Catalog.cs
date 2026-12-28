using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Security.Cryptography;

namespace SeaLinkSetup {
    internal sealed class Build {
        public string Version { get; set; }
        public string Mc { get; set; }
        public string Loader { get; set; }
        public string Need { get; set; }
        public string File { get; set; }
        public string Required {
            get {
                if (Loader=="Forge" && int.Parse(Need.Split('.')[0])<50) return Need.Split('.')[0]+".x";
                return Need.Replace("≥","").Trim()+"+";
            }
        }
        public bool Accepts(string v) {
            if (String.IsNullOrEmpty(v)) return false;
            string[] a=v.Split('-','+')[0].Split('.'), b=Need.Replace("≥","").Trim().Split('.');
            if (a.Length<2 || !a.All(x=>Regex.IsMatch(x,@"^\d{1,8}$"))) return false;
            if (Loader=="NeoForge" && (a[0]!=b[0] || a[1]!=b[1])) return false;
            if (Loader=="Forge" && a[0]!=b[0]) return false;
            if (Loader=="Forge" && int.Parse(b[0])<50) return true;
            for(int i=0;i<Math.Max(a.Length,b.Length);i++){
                int left=i<a.Length?int.Parse(a[i]):0, right=i<b.Length?int.Parse(b[i]):0;
                if (left!=right) return left>right;
            }
            return !v.Contains("-");
        }
    }
    internal sealed class Catalog {
        public Build[] Builds {get;set;}
        public Dictionary<string,string> Hashes {get;set;}
        public string ToolsVersion {get;set;}
        static readonly string[] Modules={"main.cjs","config.cjs","mcp.cjs","detect.cjs","batch.cjs","structure.cjs"};
        internal static readonly string[] Scripts=Modules.Concat(new[]{"examples/local-tool.cjs","examples/deepseek-tools.json","README.txt"}).ToArray();
        internal static Stream Resource(string name){ return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        internal static Catalog Open(){
            using(var z=new ZipArchive(Resource("Bundle"),ZipArchiveMode.Read))
            using(var text=new StreamReader(z.GetEntry("manifest.json").Open())) {
                return new JavaScriptSerializer().Deserialize<Catalog>(text.ReadToEnd());
            }
        }
        internal Build Match(Instance x,string version) {
            return Builds.FirstOrDefault(b=>b.Mc==x.Minecraft && b.Loader==x.Loader && b.Version==version);
        }
        internal static string SystemNode() {
            // Never execute a file discovered from PATH during scanning.
            foreach(string dir in new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","nodejs")}) {
                string node=Path.Combine(dir,"node.exe");
                try {
                    if (!File.Exists(node)) continue;
                    var v=FileVersionInfo.GetVersionInfo(node);
                    if (v.FileMajorPart>=18 && v.ProductName=="Node.js") return node;
                } catch(Exception) {}
            }
            return "";
        }
        internal static string Hash(byte[] b) {
            using(var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(b)).Replace("-","").ToLowerInvariant();
        }
        internal bool IsOurNode(string root){
            string p=Path.Combine(root,@"SeaLink\runtime\node.exe");
            try {
                if (!File.Exists(p) || new FileInfo(p).Length!=92825416) return false;
                using(var hash=SHA256.Create()) using(var f=File.OpenRead(p))
                    return BitConverter.ToString(hash.ComputeHash(f)).Replace("-","").ToLowerInvariant()==Hashes["runtime/node.exe"];
            } catch(Exception) {return false;}
        }
        byte[] Bytes(ZipArchive z,string file) {
            var e=z.GetEntry(file);
            if(e==null || e.Length<=0 || e.Length>110000000) throw new InvalidDataException("资源不完整 / Missing resource");
            var data=new byte[(int)e.Length];
            using(var f=e.Open()){
                int pos=0;
                while(pos<data.Length) {
                    int n=f.Read(data,pos,data.Length-pos);
                    if(n<=0) throw new EndOfStreamException();
                    pos+=n;
                }
            }
            if(Hash(data)!=Hashes[file]) throw new InvalidDataException("文件校验失败 / Checksum failed: "+file);
            return data;
        }
        internal Dictionary<string,byte[]> Prepare(Instance x,string version,bool runtime){
            var b=Match(x,version);
            if(b==null || x.Ambiguous || !b.Accepts(x.LoaderVersion)) throw new InvalidDataException("版本不匹配 / Incompatible build");
            var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            using(var z=new ZipArchive(Resource("Bundle"),ZipArchiveMode.Read)){
                files.Add("mods/"+Path.GetFileName(b.File),Bytes(z,b.File));
                foreach(string file in Scripts) files.Add("SeaLink/"+file,Bytes(z,version+"/"+file));
                if(runtime) foreach(string file in new[]{"runtime/node.exe","runtime/LICENSE.txt"}) files.Add("SeaLink/"+file,Bytes(z,file));
            }
            return files;
        }
        internal bool ToolsMatch(string root,string version) {
            var dir=Path.Combine(root,"SeaLink");
            foreach(string s in Modules){
                string expected;
                if(!Hashes.TryGetValue(version+"/"+s,out expected)) return false;
                var p=Path.Combine(dir,s);
                if(!File.Exists(p)||new FileInfo(p).Length>1048576||Hash(File.ReadAllBytes(p))!=expected) return false;
            }
            return true;
        }
        internal string Config(string root,string version) {
            if(!ToolsMatch(root,version))return "";
            var dir=Path.Combine(root,"SeaLink");
            var script=Path.Combine(dir,"mcp.cjs");
            var node=IsOurNode(root)?Path.Combine(dir,@"runtime\node.exe"):SystemNode();
            if(node=="")return "";
            return new JavaScriptSerializer().Serialize(new {mcpServers=new {sealink=new {command=node,args=new[]{script,"--home",dir}}}});
        }
    }
}
