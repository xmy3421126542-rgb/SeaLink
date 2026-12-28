using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace SeaLinkSetup {
    internal sealed class Destination {
        public Instance Game;
        public bool Manual;
        public string Label { get {return Game.Name+"   /   "+Game.Loader+" "+Game.LoaderVersion;} }
        public string Root { get {return Game.Root;} }
    }
    internal static class Targets {
        internal static bool Marker(string root){
            if(String.IsNullOrWhiteSpace(root)||!Directory.Exists(root)) return false;
            var r=new DirectoryInfo(root);
            if(r.Parent==null || r.FullName.StartsWith(@"\\") ||
                new DriveInfo(r.Root.FullName).DriveType==DriveType.Network)return false;
            for(var p=r;p!=null;p=p.Parent)if((p.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            // Reject game libraries, assets and other common but incorrect install targets.
            if(new[]{"versions","mods","saves","config","libraries","assets","SeaLink","resourcepacks","logs","overrides"}.Contains(r.Name,StringComparer.OrdinalIgnoreCase))return false;
            if(Directory.Exists(Path.Combine(root,"versions"))||File.Exists(Path.Combine(root,r.Name+".json")) ||
                File.Exists(Path.Combine(root,"mmc-pack.json")) || File.Exists(Path.Combine(root,"hmclversion.cfg")))return false;
            return (Directory.Exists(Path.Combine(root,"mods")) &&
                   (Directory.Exists(Path.Combine(root,"config"))||Directory.Exists(Path.Combine(root,"logs"))||
                    File.Exists(Path.Combine(root,"options.txt"))||Directory.Exists(Path.Combine(root,"saves"))))
                   ||(File.Exists(Path.Combine(root,"options.txt")) && Directory.Exists(Path.Combine(root,"saves")));
        }
        internal static List<Destination> Match(Catalog catalog,Instance pack,string version,List<Instance> games,string folder){
            var list=new List<Destination>();
            if(pack==null||pack.Ambiguous)return list;
            var b=catalog.Match(pack,version);
            if(b==null)return list;
            foreach(var x in games){
                if(x.Ambiguous||x.Loader!=pack.Loader||x.Minecraft!=pack.Minecraft||!b.Accepts(x.LoaderVersion))continue;
                if(!list.Any(y=>String.Equals(x.Root,y.Root,StringComparison.OrdinalIgnoreCase)))list.Add(new Destination{Game=x});
            }
            // For unknown launchers the archive may be the only available version metadata.
            // Never derive a target path from the contents of the archive.
            if(folder!=null&&games.Count==0&&Marker(folder)&&b.Accepts(pack.LoaderVersion)){
                var dir=new DirectoryInfo(folder);
                list.Add(new Destination{Game=new Instance{Name=dir.Name,Root=dir.FullName,Source=dir.FullName,Minecraft=pack.Minecraft,
                    Loader=pack.Loader,LoaderVersion=pack.LoaderVersion,Note="Archive metadata"},Manual=true});
            }
            return list.OrderByDescending(d=>d.Game.LoaderVersion==pack.LoaderVersion)
                .ThenByDescending(d=>String.Equals(d.Game.Name,pack.Name,StringComparison.OrdinalIgnoreCase)).ThenBy(d=>d.Game.Shared).ToList();
        }
    }

    internal sealed partial class SetupWindow {
        List<Instance> candidates=new List<Instance>();
        string targetFolder=null;
        Instance manualPack;
        bool choosing;
        ComboBox TargetList {get{return Get<ComboBox>("Targets");}}
        Destination Target {get{return TargetList.SelectedItem as Destination;}}
        void TargetEvents(){
            TargetList.SelectionChanged+=delegate {if(InPack&&!choosing&&!setting){result="";Update();}};
            Btn("PickGame").Click+=delegate{PickGame();};
        }
        void TargetLabels(){
            Text("GuideTitle").Text=L("安装到哪个游戏？","Choose the installed game");
            Btn("PickGame").Content=L("指定游戏目录","Browse…");
        }
        void ShowCandidates(Instance x){
            choosing=true;
            var matches=Targets.Match(catalog,x,VersionName,candidates,targetFolder);
            TargetList.ItemsSource=matches;
            TargetList.SelectedIndex=matches.Count==1?0:-1;
            choosing=false;
        }
        void UpdateDestination(Instance x){
            var d=Target;
            int count=TargetList.Items.Count;
            TargetList.IsEnabled=!working&&count>0;
            bool blocked=x==null||x.Ambiguous||catalog.Match(x,VersionName)==null;
            Btn("PickGame").IsEnabled=!working&&!scanning&&!blocked;
            Text("TargetHint").Visibility=d==null?Visibility.Visible:Visibility.Collapsed;
            Text("TargetHint").Text=count==0?L("尚未找到匹配的游戏","No matching instance found"):L("有多个匹配项，请选择","Multiple matches. Select one.");
            Text("GuideBody").Text=d==null?
                (count==0?L("先在启动器装好整合包，再选择含 mods 和 config 的游戏目录。","Install the game first. Choose its folder containing mods and config."):
                    L("请按名称和路径确认要安装的实例。","Check both the profile and the path.")):
                (d.Manual?L("手选目录 · 版本来自整合包  ","Manual folder · Archive version   "):"")+d.Root;
            Text("GuideBody").ToolTip=Text("GuideBody").Text;
        }
        async void PickGame(){
            if(working||scanning||test||Chosen==null||!InPack)return;
            string path;
            using(var dlg=new Forms.FolderBrowserDialog()){
                dlg.ShowNewFolderButton=false;
                dlg.Description=L("选择已安装的游戏目录。请选择 mods 的上一级目录。","Select the installed instance folder containing mods.");
                if(dlg.ShowDialog()!=Forms.DialogResult.OK)return;
                path=dlg.SelectedPath;
            }
            bool withNode=runtime.IsChecked==true;
            working=true;Update();
            try{
                var games=await Task.Run(()=>Discovery.Scan(path));
                var known=candidates.Where(g=>String.Equals(g.Root,path,StringComparison.OrdinalIgnoreCase)).ToList();
                bool fromLibrary=games.Count==0 && known.Count>0;
                if(fromLibrary)games=known;
                var matches=Targets.Match(catalog,Chosen.Instance,VersionName,games,path);
                if(matches.Count==0){
                    MessageBox.Show(this,L("该目录没有兼容的实例，或无法确认是游戏目录。请先安装整合包，确认版本和加载器一致，并选择 mods 和 config 所在的目录。","No compatible instance. Select an installed game folder with matching metadata, or one containing mods and config."),"SeaLink");
                    return;
                }
                candidates=games;targetFolder=fromLibrary?targetFolder:path;
                ShowCandidates(Chosen.Instance);
                runtime.IsChecked=withNode;
                result="";
            }catch(Exception ex){Error(ex);}
            finally{working=false;Update();}
        }
        void LocalAfterInstall(Instance target,Instance original,string path,bool manual){
            packFile=null;folder=path;manualPack=manual?original:null;
            data=new List<Instance>{target};
            last=target.Root+"|"+target.Name;
            setting=true;search.Text="";Get<RadioButton>("All").IsChecked=true;setting=false;
            LanguageLabels();RefreshList();
            result=L("已安装到所选游戏 · Ctrl+F8 绑定","Installed · Press Ctrl+F8 to bind");
            Text("Summary").Text=L("已安装到指定实例，刷新可查看全部游戏。","Installed. Refresh to show all games.");
        }
    }
}
