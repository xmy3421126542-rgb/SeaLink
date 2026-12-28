using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.IO.Compression;
using SeaLinkSetup;
// Compile from the extracted source root on Windows, targeting .NET Framework 4.8.
//   & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /codepage:65001 /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /out:InstallTests.exe installer\Installer.cs installer\tests\InstallTests.cs
//   .\InstallTests.exe "path\to\SeaLink-1.2.0" [optional scratch folder]
// Tests only write under their newly generated scratch directory.
class InstallTests
{
    static int n;
    static string tmp;
    static byte[] B(string text){return Encoding.UTF8.GetBytes(text);}
    static void OK(bool pass, string label){ if(!pass) throw new Exception("FAIL "+label);n++; }
    static void Fail(Action action, string label)
    {
        try { action(); } catch(IOException e){ Console.WriteLine("Rejected: "+label+" "+e.Message); n++;return; }
        throw new Exception("FAIL accepted "+label);
    }
    static byte[] Jar(string name, string version){
        using(var s=new MemoryStream()) {
            using(var zip=new ZipArchive(s,ZipArchiveMode.Create,true))
            using(var stream=new StreamWriter(zip.CreateEntry("META-INF/mods.toml").Open())) {
                stream.WriteLine("[[mods]]\nmodId=\""+name+"\"\nversion=\""+version+"\"\n[[dependencies.other]]\nmodId=\"sealinkmain\"\n");
            }
            return s.ToArray();
        }
    }
    static string Make(string name){
        var root=Path.Combine(tmp,name);
        Directory.CreateDirectory(Path.Combine(root,"mods"));
        Directory.CreateDirectory(Path.Combine(root,"SeaLink","link"));
        return root;
    }
    static byte[] Tool(string folder,string name){
        using(var stream=File.OpenRead(Path.Combine(folder,"SeaLink-Tools-1.2.0.zip")))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
        using(var src=zip.GetEntry(name).Open())
        using(var memory=new MemoryStream()){
            src.CopyTo(memory);
            return memory.ToArray();
        }
    }
    static void Main(string[] args){
        if(args.Length < 1 || args.Length > 2) throw new ArgumentException("InstallTests.exe <SeaLink-1.2.0 directory> [scratch directory]");
        string folder=Path.GetFullPath(args[0]);
        tmp=Path.GetFullPath(Path.Combine(args.Length==2?args[1]:Path.GetTempPath(),"SeaLink 游戏 测试 "+Guid.NewGuid().ToString("N")));
        if(Directory.Exists(tmp)) throw new IOException("Scratch collision");
        string root=Make("样本");
        string scripts=root+"/SeaLink/";
        string jar="mods/sealink-fabric-1.21.1-1.2.0.jar";
        string release=Path.Combine(folder,"mods")+"/";
        var data=new Dictionary<string,byte[]>{
            {jar,File.ReadAllBytes(release+"Fabric/"+Path.GetFileName(jar))},
            {"SeaLink/main.cjs",Tool(folder,"SeaLink/main.cjs")},
            {"SeaLink/runtime/node.exe",B("fake node")},
            {"SeaLink/runtime/LICENSE.txt",B("license")},
            {"SeaLink/examples/local-tool.cjs",Tool(folder,"examples/local-tool.cjs")}
        };
        OK(!Installer.CanUndo(root) && Installer.Inspect(root)=="","empty");
        File.WriteAllText(scripts+"owner.uuid","keep_me");
        File.WriteAllText(scripts+"link/config.json","keep_me");
        var other=Jar("different","2.2.2");
        File.WriteAllBytes(root+"/"+jar,other);
        Fail(()=>Installer.Install(root,data),"same name unrelated mod");
        File.Move(root+"/"+jar,root+"/mods/another.jar");
        var unsafeData=new Dictionary<string,byte[]>(data){{"SeaLink/../owner.txt",B("bad")}};
        Fail(()=>Installer.Install(root,unsafeData),"traversal");
        File.WriteAllText(scripts+"main.cjs","user script");
        Fail(()=>Installer.Install(root,data),"same name unrelated script");
        File.Move(scripts+"main.cjs",scripts+"extra.txt");
        File.WriteAllText(scripts+"link/status.json","{}");
        Fail(()=>Installer.Install(root,data),"recent heartbeat");
        File.SetLastWriteTimeUtc(scripts+"link/status.json",DateTime.UtcNow.AddMinutes(-3));
        Directory.CreateDirectory(root+"/logs");
        using (File.Create(root+"/logs/latest.log")) Fail(()=>Installer.Install(root,data),"log in use");
        Installer.Install(root,data);
        OK(Installer.CanUndo(root) && Installer.Inspect(root)=="1.2.0","fresh");
        Installer.Install(root,data);
        Installer.Undo(root);
        OK(!Installer.CanUndo(root) && !File.Exists(scripts+"main.cjs")&&!File.Exists(root+"/"+jar)&&!File.Exists(scripts+"runtime/node.exe"),"fresh undo with idempotence");
        string first="mods/旧版.jar";
        File.WriteAllBytes(root+"/"+first,Jar("sealinkmain","1.1.0"));
        File.WriteAllText(scripts+"main.cjs","user script");
        OK(Installer.Inspect(root)=="1.1.0","renamed old");
        Installer.Install(root,data);
        OK(!File.Exists(root+"/"+first)&&Installer.Inspect(root)=="1.2.0","upgrade");
        File.WriteAllText(scripts+"main.cjs","manually edited");
        Fail(()=>Installer.Undo(root),"modified script");
        File.WriteAllBytes(scripts+"main.cjs",data["SeaLink/main.cjs"]);
        var second=new Dictionary<string,byte[]>(data);
        second.Remove(jar);
        second.Remove("SeaLink/runtime/node.exe");
        second.Remove("SeaLink/runtime/LICENSE.txt");
        second["mods/sealink-forge-1.20.1-1.2.0.jar"]=File.ReadAllBytes(release+"Forge/sealink-forge-1.20.1-1.2.0.jar");
        Installer.Install(root,second);
        OK(File.ReadAllText(scripts+"runtime/node.exe")=="fake node","preserve existing runtime");
        Installer.Undo(root);
        OK(Installer.CanUndo(root)&&File.Exists(root+"/"+jar),"stack");
        Installer.Undo(root);
        OK(File.ReadAllText(scripts+"main.cjs")=="user script"&&File.Exists(root+"/"+first)&&!File.Exists(root+"/"+jar),"stack undo");
        OK(File.ReadAllBytes(root+"/mods/another.jar").SequenceEqual(other),"other mod");
        OK(File.ReadAllText(scripts+"owner.uuid")=="keep_me"&&File.ReadAllText(scripts+"link/config.json")=="keep_me","binding and data");
        OK(File.ReadAllText(scripts+"extra.txt")=="user script","other script");
        string tools=Make("same JAR tool upgrade");
        string toolsHome=tools+"/SeaLink/";
        var updated=new Dictionary<string,byte[]>(data);
        updated["SeaLink/main.cjs"]=B("// SeaLink Tools 1.3.0-beta");
        updated["SeaLink/batch.cjs"]=B("// SeaLink batch");
        updated["SeaLink/structure.cjs"]=B("// SeaLink structure");
        Installer.Install(tools,data);
        Directory.CreateDirectory(toolsHome+"blueprints");
        File.WriteAllText(toolsHome+"blueprints/build.json","keep");
        foreach(var name in new[]{"batch.cjs","structure.cjs"}){
            File.WriteAllText(toolsHome+name,"local script for SeaLink");
            Fail(()=>Installer.Install(tools,updated),"unrelated "+name);
            OK(File.ReadAllText(toolsHome+name)=="local script for SeaLink","preserve collision");
            File.Move(toolsHome+name,toolsHome+name+".user");
        }
        Installer.Install(tools,updated);
        OK(Installer.Inspect(tools)=="1.2.0"&&File.Exists(toolsHome+"batch.cjs")&&File.Exists(toolsHome+"structure.cjs"),"updated tools");
        File.AppendAllText(toolsHome+"structure.cjs"," // changed");
        Fail(()=>Installer.Undo(tools),"retain changed batch dependency");
        File.WriteAllBytes(toolsHome+"structure.cjs",updated["SeaLink/structure.cjs"]);
        Installer.Undo(tools);
        OK(!File.Exists(toolsHome+"batch.cjs")&&!File.Exists(toolsHome+"structure.cjs")&&
            File.ReadAllBytes(toolsHome+"main.cjs").SequenceEqual(data["SeaLink/main.cjs"])&&
            File.ReadAllBytes(tools+"/"+jar).SequenceEqual(data[jar]),"same JAR and original tools restored");
        Installer.Undo(tools);
        OK(!Installer.CanUndo(tools)&&File.ReadAllText(toolsHome+"blueprints/build.json")=="keep","user blueprints survive removal");
        string interrupted=Make("power loss");
        Installer.Install(interrupted,data);
        var receipt=Directory.GetDirectories(interrupted+"/.sealink-backups").Single();
        File.Move(receipt+"/complete",receipt+"/simulate.txt");
        Fail(()=>Installer.Install(interrupted,data),"incomplete journal");
        Installer.Undo(interrupted);
        OK(!Installer.CanUndo(interrupted)&&!File.Exists(interrupted+"/"+jar),"recover after interruption");
        string midway=Make("partial commit");
        File.WriteAllBytes(midway+"/"+first,Jar("sealinkmain","1.1.0"));
        File.WriteAllText(midway+"/SeaLink/main.cjs","custom old");
        Installer.Install(midway,data);
        receipt=Directory.GetDirectories(midway+"/.sealink-backups").Single();
        File.Move(receipt+"/complete",receipt+"/simulate.txt");
        var changes=File.ReadAllLines(receipt+"/receipt.txt").Skip(1).ToList();
        int mainIndex=changes.FindIndex(line=>line.EndsWith("\tSeaLink/main.cjs"));
        File.Move(midway+"/SeaLink/main.cjs",receipt+"/"+mainIndex+".new");
        Installer.Undo(midway);
        OK(File.ReadAllText(midway+"/SeaLink/main.cjs")=="custom old"&&File.Exists(midway+"/"+first)&&!File.Exists(midway+"/"+jar),"recover moved original");
        string tamper=Make("untrusted receipt");
        Installer.Install(tamper,data);
        receipt=Directory.GetDirectories(tamper+"/.sealink-backups").Single();
        File.AppendAllText(receipt+"/receipt.txt",new string('0',64)+"\t-\tSeaLink/owner.txt\n");
        Fail(()=>Installer.Undo(tamper),"receipt tampering");
        var paths=Directory.GetFiles(release,"*.jar",SearchOption.AllDirectories);
        OK(paths.Length==47,"expected complete 1.2.0 release");
        foreach (var path in paths) {
            var all=Make("all");
            var payload=new Dictionary<string,byte[]>{{"mods/"+Path.GetFileName(path),File.ReadAllBytes(path)},{"SeaLink/main.cjs",data["SeaLink/main.cjs"]}};
            Installer.Install(all,payload);
            OK(Installer.Inspect(all)=="1.2.0","inspect "+path);
            OK(Directory.GetFiles(all+"/mods","*.jar").Length==1,"one jar "+path);
        }
        Console.WriteLine("Passed {0} checks on isolated installations",n);
    }
}
