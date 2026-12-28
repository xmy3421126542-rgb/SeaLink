using System;
using System.IO;
using System.Linq;
using SeaLinkSetup;
class ScanTests
{
    static int checks;
    static void Check(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        checks++;
    }
    static string root;
    static string V(string id,string text) {
        string d=Path.Combine(root,"versions",id);
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d,id+".json"),text);
        return d;
    }
    static void Main(string[] arguments) {
        root=Path.Combine(Path.GetTempPath(),"SeaLink-Scan-"+Guid.NewGuid().ToString("N"),".minecraft");
        string neo=V("测试 A","{\"clientVersion\":\"1.21.1\",\"arguments\":{\"game\":[\"--fml.neoForgeVersion\",\"21.1.256\",\"--fml.mcVersion=1.21.1\"]}}");
        Directory.CreateDirectory(Path.Combine(neo,"PCL"));
        File.WriteAllText(Path.Combine(neo,"PCL/Setup.ini"),"VersionArgumentIndieV2:True\r\nVersionArgumentIndie:1\r\n");
        string forge=V("Test B","{\"libraries\":[{\"name\":\"net.minecraftforge:forge:1.19.2-43.5.0:universal\"}]}");
        Directory.CreateDirectory(Path.Combine(forge,"PCL"));
        File.WriteAllText(Path.Combine(forge,"PCL/Setup.ini"),"VersionArgumentIndieV2:False\n");
        string parent=V("Vanilla","{\"clientVersion\":\"1.20.6\"}");
        string fabric=V("Fabric","{\"inheritsFrom\":\"Vanilla\",\"libraries\":[{\"name\":\"net.fabricmc:fabric-loader:0.18.4\"}]}");
        var gameDir=Path.Combine(root,"foo");
        Directory.CreateDirectory(gameDir);
        File.WriteAllText(Path.Combine(root,"launcher_profiles.json"),"{\"profiles\":{\"p\":{\"lastVersionId\":\"Fabric\",\"gameDir\":\""+gameDir.Replace("\\","\\\\")+"\"}}}");
        var bad=V("Bad","{\"inheritsFrom\":\"1.20.6\",\"clientVersion\":\"1.21.1\",\"libraries\":[{\"name\":\"net.fabricmc:fabric-loader:0.18.4\"}]}");
        var conflict=V("Bad2","{\"libraries\":[\"net.minecraftforge:forge:1.20.1-47.2.0\",\"net.fabricmc:fabric-loader:0.18.4\"]}");
        var untrusted=V("Bad3","{\"inheritsFrom\":\"../other\",\"libraries\":[\"net.minecraftforge:forge:1.20.1-47.2.0\"]}");
        var multiDir=Path.Combine(root,"instances","Prism");
        Directory.CreateDirectory(Path.Combine(multiDir,"minecraft"));
        File.WriteAllText(Path.Combine(multiDir,"mmc-pack.json"),"{\"components\":[{\"uid\":\"net.minecraft\",\"version\":\"1.20.4\"},{\"uid\":\"net.neoforged\",\"version\":\"20.4.253\"}]}");
        var list=Discovery.Scan(root);
        Check(list.Count==8,"all count "+list.Count);
        Check(list.Any(x=>x.Root==neo&&x.Loader=="NeoForge"&&x.Minecraft=="1.21.1"&&x.LoaderVersion=="21.1.256"&&!x.Ambiguous&&!x.Shared),"Neo");
        Check(list.Any(x=>x.Root==root&&x.Loader=="Forge"&&x.Minecraft=="1.19.2"&&x.LoaderVersion=="43.5.0"&&!x.Ambiguous&&x.Shared),"Forge");
        Check(list.Any(x=>x.Root==gameDir&&x.Loader=="Fabric"&&x.Minecraft=="1.20.6"&&x.LoaderVersion=="0.18.4"&&!x.Ambiguous),"Profile");
        Check(list.Count(x=>x.Ambiguous)==4,"problems");
        Check(list.Any(x=>x.Root==Path.Combine(multiDir,"minecraft")&&x.Loader=="NeoForge"&&x.Minecraft=="1.20.4"),"Prism");
        Check(Discovery.Scan(neo).Single().Root==neo,"direct");
        Check(Discovery.Scan(Path.Combine(root,"versions")).Count==7,"version dir");
        Check(Discovery.Scan(Path.GetDirectoryName(root)).Count==7,"launcher root");
        Check(Discovery.Scan(@"\\unavailable\not-a-share").Count==0,"remote");
        var hm = V("HMCL-instance","{\"libraries\":[\"net.minecraftforge:forge:1.20.1-47.2.0\"]}");
        var settings = Path.Combine(hm,"hmclversion.cfg");
        File.WriteAllText(settings,"{\"usesGlobal\":false,\"gameDirType\":1}");
        Check(Discovery.Scan(root).Any(x=>x.Root==hm&&!x.Shared&&!x.Ambiguous),"HMCL local");
        File.WriteAllText(settings,"{\"usesGlobal\":false,\"gameDirType\":0}");
        Check(Discovery.Scan(hm).Single().Root==root,"HMCL shared");
        File.WriteAllText(settings,"{\"usesGlobal\":false,\"gameDirType\":2,\"gameDir\":\""+gameDir.Replace("\\","\\\\")+"\"}");
        Check(Discovery.Scan(hm).Single().Root==gameDir,"HMCL custom");
        File.WriteAllText(settings,"{\"usesGlobal\":false,\"gameDirType\":2,\"gameDir\":\"\\\\\\\\network\\\\test\"}");
        Check(Discovery.Scan(hm).Single().Ambiguous,"HMCL remote");
        File.WriteAllText(Path.Combine(neo,"hmclversion.cfg"),"{\"usesGlobal\":false,\"gameDirType\":0}");
        Check(Discovery.Scan(neo).Single().Ambiguous,"PCL HMCL conflict");
        var fixture = Path.GetDirectoryName(root);
        var launcher=Path.Combine(fixture,"launcher");
        Directory.CreateDirectory(Path.Combine(launcher,"PCL"));
        string data="{\"clientVersion\":\"1.21.1\",\"libraries\":[\"net.fabricmc:fabric-loader:0.18.4\"]}";
        root=Path.Combine(launcher,".minecraft");
        string sharedLib=root;
        Directory.CreateDirectory(Path.Combine(V("同名版本",data),"mods"));
        root=Path.Combine(fixture,"externalPcl");
        string pclLib=root;
        Directory.CreateDirectory(Path.Combine(V("同名版本",data),"mods"));
        root=Path.Combine(fixture,"externalHMCL");
        string hmclLib=root;
        Directory.CreateDirectory(Path.Combine(V("同名版本",data),"mods"));
        File.WriteAllText(Path.Combine(launcher,"PCL","Setup.ini"),"LaunchFolderSelect:$.minecraft\\\r\nLaunchFolders:额外>$..\\externalPcl\\|共享>$.minecraft\\");
        File.WriteAllText(Path.Combine(launcher,"hmcl.json"),"{\"configurations\":{\"one\":{\"gameDir\":\".minecraft\"},\"two\":{\"gameDir\":\"../externalHMCL\"}},\"commonDirectory\":\"../externalHMCL\"}");
        var launchList=Discovery.Scan(launcher);
        Check(launchList.Count==3,"different libraries must not collapse");
        Check(launchList.Any(i=>i.Source==sharedLib && i.Pcl && i.Hmcl),"dual launcher");
        Check(launchList.Any(i=>i.Source==pclLib && i.Pcl && !i.Hmcl),"PCL custom only");
        Check(launchList.Any(i=>i.Source==hmclLib && !i.Pcl && i.Hmcl),"HMCL custom only");
        Check(launchList.All(i=>i.Root!=i.Source && !i.Ambiguous && !i.Shared),"independent roots");
        Check(Discovery.Scan(sharedLib).Single().Hmcl,"nested shared library");
        File.WriteAllText(Path.Combine(launcher,"hmcl.json"),"{\"configurations\":[{\"gameDir\":\"../externalPcl\"}],\"commonpath\":\"../externalHMCL\"}");
        launchList=Discovery.Scan(launcher);
        Check(launchList.Count==3&&launchList.Any(i=>i.Source==pclLib&&i.Pcl&&i.Hmcl),"deduplicate external launchers");
        Console.WriteLine("PASS "+checks+" isolated checks");
        if(!arguments.Contains("--local"))return;
        var sw=System.Diagnostics.Stopwatch.StartNew();
        var real=Discovery.Scan(null);
        Console.WriteLine("Found "+real.Count+" instances in "+sw.ElapsedMilliseconds+" ms");
        Console.WriteLine("PCL "+real.Count(i=>i.Pcl)+" HMCL "+real.Count(i=>i.Hmcl)+" both "+real.Count(i=>i.Pcl&&i.Hmcl));
        Console.WriteLine("Distinct roots "+real.Select(i=>i.Root).Distinct().Count()+" ambiguous "+real.Count(i=>i.Ambiguous));
    }
}

