using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using SeaLinkSetup;

// Compile together with Discovery.cs and PackReader.cs using .NET Framework csc.
// References: System.IO.Compression.dll, System.Web.Extensions.dll. Optional args are read-only real packs.
internal class PackTests
{
    static int n;
    static string dir;
    static void Assert(bool b,string name) { if(!b)throw new Exception(name); n++; }
    static string Pack(params string[] items){
        var path=Path.Combine(dir,Guid.NewGuid().ToString("N")+(items[0].EndsWith("index.json")?".mrpack":".zip"));
        using(var stream=File.Create(path))
        using(var z=new ZipArchive(stream,ZipArchiveMode.Create)){
            for(int i=0;i<items.Length;i+=2)
                using(var w=new StreamWriter(z.CreateEntry(items[i]).Open()))w.Write(items[i+1].Replace('\'','"'));
        }
        return path;
    }
    static Instance Read(params string[] items){
        var path=Pack(items);
        var x=PackReader.Read(path).Single();
        if(x.Source!=path||x.Root!=""||x.Note=="")throw new Exception("path or note");
        return x;
    }
    static void Main(string[] args){
        dir=Path.Combine(Path.GetTempPath(),"SeaLink-pack-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        const string curse="{'name':'测试包','minecraft':{'version':'1.21.1','modLoaders':[{'id':'neoforge-21.1.256','primary':true}]}}";
        const string modrinth="{'dependencies':{'minecraft':'1.19.2','fabric-loader':'0.16.10'}}";
        const string forge="{'clientVersion':'1.20.1','libraries':[{'name':'net.minecraftforge:forge:1.20.1-47.2.0'}]}";
        var c=Read("nested/manifest.json",curse);
        Assert(!c.Ambiguous&&c.Minecraft=="1.21.1"&&c.Loader=="NeoForge"&&c.LoaderVersion=="21.1.256"&&c.Name=="测试包","curse");
        var m=Read("modrinth.index.json",modrinth);
        Assert(!m.Ambiguous&&m.Minecraft=="1.19.2"&&m.Loader=="Fabric"&&m.LoaderVersion=="0.16.10","mrpack");
        var mc=Read("mcbbs.packmeta","{'addons':[{'id':'game','version':'1.20.1'},{'id':'forge','version':'47.2.0'}]}");
        Assert(!mc.Ambiguous&&mc.Loader=="Forge"&&mc.Minecraft=="1.20.1"&&mc.LoaderVersion=="47.2.0","mcbbs");
        var mm=Read("示例/mmc-pack.json","{'components':[{'uid':'net.minecraft','version':'1.21.1'},{'uid':'net.neoforged','version':'21.1.256'}]}");
        Assert(!mm.Ambiguous&&mm.LoaderVersion=="21.1.256"&&mm.Loader=="NeoForge","mmc");
        var hm=Read("HMCL/modpack.json","{'name':'包名','gameVersion':'1.20.1'}","HMCL/minecraft/pack.json",forge);
        Assert(!hm.Ambiguous&&hm.Loader=="Forge"&&hm.Note.Contains("pack.json")&&hm.Name=="包名","hmcl");
        var two=PackReader.Read(Pack(".minecraft/versions/游戏/游戏.json",forge,
            ".minecraft/versions/fab/fab.json","{'inheritsFrom':'1.21.9','libraries':['net.fabricmc:fabric-loader:0.18.0']}"));
        Assert(two.Count==2&&two.All(x=>!x.Ambiguous)&&two.Any(x=>x.Minecraft=="1.21.9"&&x.Loader=="Fabric"),"raw");
        Assert(Read("manifest.json",curse,"modrinth.index.json",modrinth).Ambiguous,"contradiction");
        Assert(Read("manifest.json",curse,"MANIFEST.JSON",curse).Ambiguous,"duplicate");
        Assert(Read("manifest.json","[]").Ambiguous,"broken");
        Assert(Read("../manifest.json",curse).Ambiguous,"traversal");
        Assert(Read("mods/neoforge-21.1.256.jar","1.21.1").Ambiguous,"no guessing");
        Assert(Read("manifest.json","{'minecraft':{'version':'1.21.1','modLoaders':[{'id':'forge-52.1.22'},{'id':'fabric-0.17.1'}]}}").Ambiguous,"loaders");
        Assert(Read("modrinth.index.json","{'dependencies':{'minecraft':'1.20.1','quilt-loader':'0.2.3'}}").Ambiguous,"quilt");
        Assert(Read("manifest.json",new string(' ',8388610)).Ambiguous,"large metadata");
        var partial=Read("modpack.json","{'gameVersion':'1.21.1','loader':'neoforge'}");
        Assert(!partial.Ambiguous&&partial.LoaderVersion==""&&partial.Loader=="NeoForge","partial");
        var a=Read("versions/x/x.json","{'arguments':{'game':['--fml.mcVersion','1.21.1','--fml.neoForgeVersion=21.1.256']}}");
        Assert(!a.Ambiguous&&a.Loader=="NeoForge"&&a.Minecraft=="1.21.1"&&a.LoaderVersion=="21.1.256","args");
        Console.WriteLine("PASS "+n+" isolated checks");
        foreach(var file in args)foreach(var game in PackReader.Read(file))
            Console.WriteLine("{0} {1} {2} {3} {4}",game.Minecraft,game.Loader,game.LoaderVersion,game.Note,game.Ambiguous);
    }
}
