using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using IOPath=System.IO.Path;
namespace SeaLinkSetup {
    internal static class Smoke {
        static void Check(bool b,string msg){ if(!b)throw new Exception(msg); }
        static void Picture(SetupWindow w,string file){
            var g=w.PanelRoot;
            g.Measure(new Size(1040,690));g.Arrange(new Rect(0,0,1040,690));g.UpdateLayout();
            w.Dispatcher.Invoke(DispatcherPriority.ContextIdle,new Action(()=>{}));
            var bmp=new RenderTargetBitmap(1040,690,96,96,PixelFormats.Pbgra32);
            bmp.Render(g);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(file))png.Save(f);
        }
        static Instance Demo(string name,string mc,string loader,string lv) {
            return new Instance{Name=name,Minecraft=mc,Loader=loader,LoaderVersion=lv,Root=@"D:\Games\PCL\.minecraft\versions\"+name};
        }
        [STAThread] static int Main(string[] args) {
            try{
                var app=new Application();
                var ui=new SetupWindow(true);
                var rows=new List<Instance>{Demo("机械动力 · 海岸小镇","1.21.1","NeoForge","21.1.256"),Demo("生存存档","1.20.1","Forge","47.4.22"),
                    Demo("远景建筑计划","1.21.8","Fabric","0.18.4"),Demo("星空工坊","1.19.2","Forge","43.5.0"),Demo("Create Workshop","1.20.4","NeoForge","20.4.253"),
                    Demo("旧版整合包","1.16.5","Forge","36.2.1")};
                rows[0].Pcl=rows[0].Hmcl=rows[1].Pcl=rows[2].Hmcl=rows[3].Pcl=rows[4].Hmcl=rows[5].Pcl=true;
                ui.Preview(rows,false);
                Picture(ui,"preview.png");
                ui.Get<RadioButton>("Pcl").IsChecked=true;
                Check(ui.Get<ListBox>("List").Items.Count==4,"pcl filter");
                ui.Get<RadioButton>("Hmcl").IsChecked=true;
                Check(ui.Get<ListBox>("List").Items.Count==3,"hmcl filter");
                ui.Get<RadioButton>("All").IsChecked=true;
                ui.Get<ComboBox>("Channel").SelectedIndex=1;
                Check(ui.Get<Button>("Install").Content.ToString().Contains("1.2.0"),"selected release");
                ui.Get<TextBox>("Search").Text="1.16.5";
                Check(!ui.Get<Button>("Install").IsEnabled,"unsupported blocked");
                ui.Get<TextBox>("Search").Text="xxxxxxxxxxxx";
                Check(!ui.Get<Button>("Install").IsEnabled,"empty blocked");
                ui.Get<TextBox>("Search").Text="";
                ui.Preview(rows,true);
                Picture(ui,"preview-en.png");
                ui.Get<ComboBox>("Channel").SelectedIndex=0;
                var pack=Demo("海岸小镇","1.21.1","NeoForge","21.1.256");
                pack.Root="";pack.Note="manifest.json";
                ui.PreviewPack(new List<Instance>{pack},"Coastal-Workshop.zip",rows);
                Check(ui.Get<Button>("Install").IsEnabled&&ui.Get<Button>("Undo").IsEnabled,"archive export");
                Check(ui.Get<ComboBox>("Targets").Items.Count==1&&ui.Get<Button>("Install").Content.ToString()=="安装到游戏","target matched");
                Picture(ui,"preview-pack.png");
                ui.PreviewPack(new List<Instance>{pack},"Coastal-Workshop.zip",new List<Instance>{rows[0],Demo("另一间工厂","1.21.1","NeoForge","21.1.260")});
                Check(ui.Get<ComboBox>("Targets").SelectedIndex==-1,"require choice on multiple matches");
                ui.Get<ComboBox>("Targets").SelectedIndex=1;
                Check(ui.Get<Button>("Install").Content.ToString()=="安装到游戏","destination selection");
                var cat=Catalog.Open();
                Check(cat.Builds.Length==94 && cat.ToolsVersion=="1.3.0-beta","manifest");
                Check(ui.Get<TextBlock>("Tools").Text.Contains(cat.ToolsVersion),"tools version in pack view");
                var tmp=Path.Combine(Environment.CurrentDirectory,"test-"+Guid.NewGuid().ToString("N").Substring(0,7));
                var root=Path.Combine(tmp,@"安装 测试\.minecraft\versions\海边工厂");
                Directory.CreateDirectory(root);
                Directory.CreateDirectory(Path.Combine(root,"mods"));
                File.WriteAllText(Path.Combine(root,"海边工厂.json"),"{\"clientVersion\":\"1.21.1\",\"arguments\":{\"game\":[\"--fml.neoForgeVersion\",\"21.1.256\",\"--fml.mcVersion\",\"1.21.1\"]}}");
                var inst=Discovery.Scan(root).Single();
                Check(!inst.Ambiguous && !inst.Shared && inst.Root==root,"detect");
                string input=Path.Combine(tmp,"manifest-source.zip");
                SetupWindow.WriteZip(input,new Dictionary<string,byte[]> { {"manifest.json", System.Text.Encoding.UTF8.GetBytes(
                    "{\"manifestType\":\"minecraftModpack\",\"manifestVersion\":1,\"name\":\"Sea\",\"minecraft\":{\"version\":\"1.21.1\",\"modLoaders\":[{\"id\":\"neoforge-21.1.256\",\"primary\":true}]}}")} });
                var found=PackReader.Read(input).Single();
                Check(found.Minecraft=="1.21.1" && found.Loader=="NeoForge" && found.LoaderVersion=="21.1.256" && !found.Ambiguous, "analyze ZIP");
                var single=Targets.Match(cat,found,"1.2.1",Discovery.Scan(root),root).Single();
                Check(!single.Manual&&single.Root==root,"archive to detected game");
                var manual=Path.Combine(tmp,"第三方启动器","山谷");
                Directory.CreateDirectory(Path.Combine(manual,"mods"));
                Check(Targets.Match(cat,found,"1.2.1",Discovery.Scan(manual),manual).Count==0,"single mods folder is insufficient");
                Directory.CreateDirectory(Path.Combine(manual,"config"));
                var d=Targets.Match(cat,found,"1.2.1",Discovery.Scan(manual),manual).Single();
                Check(d.Manual&&d.Root==manual,"archive to unknown launcher");
                Installer.Install(d.Root,cat.Prepare(d.Game,"1.2.1",false));
                Check(Installer.Inspect(manual)=="1.2.1","manual target install");
                Installer.Undo(manual);
                Check(Installer.Inspect(manual)=="","manual target undo");
                Check(Targets.Match(cat,found,"1.2.1",new List<Instance>{rows[1]},manual).Count==0,"mismatch rejects");
                string exported=Path.Combine(tmp,"export.zip");
                var bundle=cat.Prepare(found,"1.2.1",false);
                SetupWindow.WriteZip(exported,bundle);
                using(var zip=System.IO.Compression.ZipFile.OpenRead(exported)){
                    Check(zip.Entries.Count==10,"zip file count");
                    foreach(var pair in bundle)using(var reader=zip.GetEntry(pair.Key).Open())
                    using(var actual=new MemoryStream()){
                        reader.CopyTo(actual);
                        Check(actual.ToArray().SequenceEqual(pair.Value),"export hash");
                    }
                }
                bool collision=false;
                try{SetupWindow.WriteZip(input,bundle);}catch(IOException){collision=true;}
                Check(collision,"refuse to overwrite original");
                var sample=args.FirstOrDefault(p=>p.EndsWith(".zip",StringComparison.OrdinalIgnoreCase));
                if(sample!=null){
                    var realPack=PackReader.Read(sample).Single();
                    Check(!realPack.Ambiguous, "real pack conflict");
                    Console.WriteLine("Detected real archive build: "+cat.Prepare(realPack,"1.2.1",false).Keys.Single(k=>k.StartsWith("mods/")));
                }
                foreach(var build in cat.Builds){
                    var game=Demo("Example",build.Mc,build.Loader,build.Need.Replace("≥","").Trim());
                    var f=cat.Prepare(game,build.Version,false);
                    Check(f.Count==10&&f.Keys.Single(k=>k.StartsWith("mods/")).EndsWith("-"+build.Version+".jar"),"payload");
                    foreach(var module in Catalog.Scripts.Where(name=>name!="README.txt"))
                        Check(f["SeaLink/"+module].SequenceEqual(bundle["SeaLink/"+module]),"same tools across JARs");
                    Check(System.Text.Encoding.UTF8.GetString(f["SeaLink/README.txt"]).Contains(cat.ToolsVersion),"tools instructions");
                }
                // Updating the tools on the same JAR is a separate reversible transaction.
                var old=new Dictionary<string,byte[]>(bundle);
                old.Remove("SeaLink/batch.cjs");
                old.Remove("SeaLink/structure.cjs");
                old["SeaLink/main.cjs"]=System.Text.Encoding.UTF8.GetBytes("// SeaLink 1.2.1 test fixture");
                Installer.Install(manual,old);
                Check(!cat.ToolsMatch(manual,"1.2.1"),"outdated tools");
                Installer.Install(manual,bundle);
                Check(cat.ToolsMatch(manual,"1.2.1"),"updated tools");
                Installer.Install(manual,bundle);
                Installer.Undo(manual);
                Check(Installer.Inspect(manual)=="1.2.1" &&
                    File.ReadAllBytes(Path.Combine(manual,"SeaLink/main.cjs")).SequenceEqual(old["SeaLink/main.cjs"]) &&
                    !File.Exists(Path.Combine(manual,"SeaLink/batch.cjs")) &&
                    !File.Exists(Path.Combine(manual,"SeaLink/structure.cjs")),"same JAR rollback");
                Installer.Undo(manual);
                Check(Installer.Inspect(manual)=="","undo legacy fixture");
                foreach(var ver in new[]{"1.2.0","1.2.1"}){
                    Installer.Install(root,cat.Prepare(inst,ver,ver=="1.2.0"));
                    Check(Installer.Inspect(root)==ver,"installer version");
                    Check(cat.Config(root,ver).Contains("mcp.cjs")&&cat.IsOurNode(root),"portable Node");
                    foreach(var name in new[]{"batch.cjs","structure.cjs"}){
                        var script=Path.Combine(root,"SeaLink",name);
                        var original=File.ReadAllBytes(script);
                        File.AppendAllText(script,"// locally modified");
                        Check(cat.Config(root,ver)=="","reject changed MCP dependency");
                        File.WriteAllBytes(script,original);
                    }
                    Check(Directory.GetFiles(Path.Combine(root,"mods"),"*.jar").Length==1,"one mod");
                }
                Installer.Undo(root);
                Check(Installer.Inspect(root)=="1.2.0","undo upgrade");
                Installer.Install(root,cat.Prepare(inst,"1.2.1",false));
                Console.WriteLine("PASS WPF, filters, 94 payloads, portable Node, script integrity, 1.3.0-beta tools upgrade, mod upgrade and undo.");
                File.WriteAllText("fixture.txt",root);
                if(args.Contains("--scan")){
                    var real=Discovery.Scan(null);
                    Console.WriteLine("Read only: {0} local instances, {1} loader matches. PCL {2}, HMCL {3}, shared between launchers {4}.",real.Count,real.Count(x=>!x.Ambiguous&&cat.Match(x,"1.2.1")!=null&&cat.Match(x,"1.2.1").Accepts(x.LoaderVersion)),real.Count(x=>x.Pcl),real.Count(x=>x.Hmcl),real.Count(x=>x.Pcl&&x.Hmcl));
                    foreach(var x in real)Console.WriteLine(x.Minecraft+" "+x.Loader+" "+x.LoaderVersion);
                }
                return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
