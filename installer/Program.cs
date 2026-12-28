using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Globalization;
using System.Reflection;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Path = System.IO.Path;

[assembly: AssemblyTitle("SeaLink Setup")]
[assembly: AssemblyProduct("SeaLink")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1-beta")]

namespace SeaLinkSetup {
    internal static class Program {
        [STAThread] public static void Main(){
            try {
                var app=new Application();
                app.Run(new SetupWindow(false));
            } catch (Exception e) {
                MessageBox.Show(e.GetBaseException().Message,"SeaLink Setup",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }
    internal sealed class Row {
        internal Instance Instance;
        internal bool Compatible;
        public string Title {get;set;}
        public string Folder {get;set;}
        public string Info {get;set;}
        public string State {get;set;}
        public string Color {get;set;}
        public string Ink {get;set;}
    }

    internal sealed partial class SetupWindow:Window {
        internal readonly Grid PanelRoot;
        readonly Catalog catalog=Catalog.Open();
        readonly ListBox list; readonly TextBox search;
        readonly CheckBox runtime;
        readonly ComboBox channel;
        readonly string system=Catalog.SystemNode();
        readonly bool test;
        bool en=!CultureInfo.CurrentUICulture.Name.StartsWith("zh"),working,scanning,setting;
        int ticket;
        List<Instance> data=new List<Instance>();
        string installed="",folder=null,last="",result="",fault="";
        bool inspected,hasNode,canUndo,toolsCurrent;
        string ToolsLabel { get { return L("工具 ","Tools ")+catalog.ToolsVersion+L("  ·  批量施工  ·  区域检查  ·  MCP","  ·  Batch builds  ·  Inspection  ·  MCP"); } }
        internal T Get<T>(string name) where T:FrameworkElement {return (T) PanelRoot.FindName(name);}
        Button Btn(string name){return Get<Button>(name);}
        TextBlock Text(string name){return Get<TextBlock>(name);}
        string L(string zh,string english){return en?english:zh;}
        string VersionName {get{return channel.SelectedIndex==0?"1.2.1":"1.2.0";}}
        Row Chosen {get{return list.SelectedItem as Row;}}
        static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
        public SetupWindow(bool preview) {
            test=preview; Title="SeaLink Setup 1.1 Beta"; WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=Paint("#F2F6F7");
            var work=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((work.Width-25)/1040,(work.Height-55)/690));
            Width=1040*scale+16; Height=690*scale+39;
            MinWidth=Math.Min(800,Width); MinHeight=Math.Min(545,Height);
            using(var s=Catalog.Resource("Window")) PanelRoot=(Grid)XamlReader.Load(s);
            Content=new Viewbox{Child=PanelRoot,Stretch=Stretch.Uniform};
            list=Get<ListBox>("List");search=Get<TextBox>("Search");
            runtime=Get<CheckBox>("Runtime"); channel=Get<ComboBox>("Channel");
            DrawIslands();
            PackEvents();TargetEvents();
            Btn("Language").Click+=delegate { en=!en; LanguageLabels(); RefreshList(); };
            Btn("Browse").Click+=delegate { if(InPack)PickGame();else ChooseFolder(); };
            Btn("Rescan").Click+=delegate { LoadInstances(null); };
            Btn("Config").Click+=delegate { CopyConfig(); };
            Btn("Install").Click+=delegate { Apply(false); };
            Btn("Undo").Click+=delegate { Apply(true); };
            list.SelectionChanged+=delegate {if(!setting) Selection();};
            search.TextChanged+=delegate {if(!setting) RefreshList();};
            channel.SelectionChanged+=delegate {result=""; Update();};
            foreach(var tab in new[]{"All","Pcl","Hmcl"})
                Get<RadioButton>(tab).Checked+=delegate { if(!setting) RefreshList(); };
            runtime.Click+=delegate {Update();};
            Closing+=(s,e)=>{ if(working) e.Cancel=true; };
            LanguageLabels();
            if(!test) Loaded+=delegate {
                var args=Environment.GetCommandLineArgs();
                if(args.Length==2 && (args[1].EndsWith(".zip",StringComparison.OrdinalIgnoreCase) ||
                    args[1].EndsWith(".mrpack",StringComparison.OrdinalIgnoreCase))) ShowPack(args[1]);
                else LoadInstances(null);
            };
        }
        void DrawIslands() {
            var canvas=Get<Canvas>("Islands");
            Action<string,string,double> face=(d,color,opacity)=>{
                var p=new System.Windows.Shapes.Path{Data=Geometry.Parse(d),Fill=Paint(color),Opacity=opacity};
                canvas.Children.Add(p);
            };
            int[,] h={{1,1,2,2,1,0,0,0},{1,2,3,2,1,1,0,0},{1,2,3,3,2,1,1,0},{0,1,2,2,2,1,0,0},{0,1,1,2,1,1,1,0},{0,0,1,1,1,1,0,0}};
            for(int k=0;k<=12;k++)for(int i=0;i<6;i++){
                int j=k-i;
                if(j<0||j>=8)continue;
                int n=h[i,j]; if(n<1) continue;
                int x=612+(j-i)*23, y=47+(i+j)*11-18*n;
                string pos="M"+x+","+y+" ";
                face(pos+"l23,11 0,40 -23,-11Z","#0DA489",.95);
                face(pos+"l-23,11 0,40 23,-11Z","#208F83",1);
                face(pos+"l-23,11 23,11 23,-11Z",n==3?"#8EF2C6":n==2?"#44C6A7":"#2EAB9A",1);
                face("M"+x+","+(y+22)+" l23,-11 0,36 -23,11Z","#0B675F",1);
                face("M"+x+","+(y+22)+" l-23,-11 0,36 23,11Z","#16877C",1);
            }
            for(int i=0;i<7;i++){
                int x=new[]{413,440,479,525,711,695,735}[i], y=new[]{87,36,58,15,31,67,91}[i];
                face("M"+x+","+y+" l10,5 -10,5 -10,-5Z","#75DFC4",.36);
            }
        }
        void LanguageLabels(){
            PackLabels();
            Text("Header").Text=L("安装器","Setup");
            Text("Instances").Text=L("已安装的游戏","Installed games");
            Btn("Rescan").ToolTip=L("重新扫描常用目录","Scan common locations");
            Btn("Browse").Content=L("＋  选择目录","+  Folder");
            Btn("Language").Content=L("English","简体中文");
            Text("Hint").Text=L("搜索整合包名称、MC 版本或加载器","Search modpack, game version or loader");
            Text("Version").Text=L("匹配的模组与工具","Mod and tools");
            Get<ComboBoxItem>("Latest").Content=L("SeaLink 1.2.1  ·  推荐","SeaLink 1.2.1  ·  Recommended");
            Get<RadioButton>("All").Content=L("全部","All");
            runtime.Content=L("安装便携 Node.js 24.19.0  ·  约 89 MB","Include portable Node.js 24.19.0  ·  89 MB");
            Btn("Undo").Content=L("撤销安装","Undo");
            Btn("Config").Content=L("复制 MCP 配置","Copy MCP");
            Btn("Config").ToolTip=L("仅复制此实例的只读配置，不修改任何 AI 客户端","Copy read-only settings without changing other apps");
            Text("Footer").Text=L("离线安装   ·   仅客户端   ·   首次连接默认只读   ·   安装和撤销前请退出所选实例","Offline  /  Client only  /  Read-only by default  /  Close the target game before changes");
        }
        void ChooseFolder(){
            using(var dialog=new Forms.FolderBrowserDialog()){
                dialog.ShowNewFolderButton=false;
                dialog.Description=L("选择启动器目录、.minecraft、versions 或单个游戏实例文件夹。","Choose a launcher, .minecraft, versions or instance folder.");
                if(dialog.ShowDialog()==Forms.DialogResult.OK) LoadInstances(dialog.SelectedPath);
            }
        }
        async void LoadInstances(string path){
            if(working || scanning || test)return;
            packFile=null;manualPack=null;folder=path;scanning=true;LanguageLabels();
            setting=true;Get<RadioButton>("All").IsChecked=true;setting=false; data.Clear(); search.Text="";fault=""; RefreshList();
            try {data=await Task.Run(()=>Discovery.Scan(path));}
            catch(Exception ex){fault=ex.Message;}
            scanning=false; RefreshList();
        }
        string Reason(Instance x){
            if(x.Ambiguous)return L(x.Note,"Ambiguous metadata or game directory");
            var b=catalog.Match(x,VersionName);
            if(b==null)return L("当前没有对应的安装包","No build for this combination");
            if(String.IsNullOrEmpty(x.LoaderVersion))return L("未检测到加载器小版本","Loader version missing");
            if(!b.Accepts(x.LoaderVersion))return L("需要 ","Requires ")+x.Loader+" "+b.Required;
            return "";
        }
        void RefreshList(){
            setting=true;
            string q=search.Text.Trim();Text("Hint").Visibility=q.Length==0?Visibility.Visible:Visibility.Collapsed;
            List<Row> rows=new List<Row>();
            foreach(var x in data){
                if(!InPack&&Get<RadioButton>("Pcl").IsChecked==true&&!x.Pcl)continue;
                if(!InPack&&Get<RadioButton>("Hmcl").IsChecked==true&&!x.Hmcl)continue;
                string detail=(x.Minecraft==""?"?":x.Minecraft)+"   /   "+(x.Loader==""?L("未识别加载器","Unknown loader"):x.Loader+" "+x.LoaderVersion);
                if(q.Length>0 && (x.Name+" "+detail+" "+x.Root).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
                bool ok=Reason(x)=="";
                rows.Add(new Row{Instance=x,Title=x.Name,Folder=InPack?x.Note:x.Root,Info=detail,Compatible=ok,
                    Color=!ok?"#92A3AC":x.Loader=="Forge"?"#476AA9":x.Loader=="NeoForge"?"#C27442":"#318376",
                    State=!ok?L("不匹配","Unavailable"):InPack?L("已匹配","Matched"):x.Shared?L("共享","Shared"):x.Pcl&&x.Hmcl?"PCL + HMCL":x.Pcl?"PCL":x.Hmcl?"HMCL":L("可安装","Ready"),
                    Ink=ok?(x.Shared?"#A46A18":"#007960"):"#768793"});
            }
            rows=rows.OrderByDescending(r=>r.Compatible).ToList();
            list.ItemsSource=rows;
            int index=rows.FindIndex(r=>r.Instance.Root+"|"+r.Title==last);
            if(rows.Count>0){list.SelectedIndex=Math.Max(0,index);list.ScrollIntoView(list.SelectedItem);}
            Text("Count").Text=rows.Count.ToString();
            Text("Empty").Text=scanning?L("正在查找游戏实例…","Looking for instances…"):fault!=""?fault:
                q!=""?L("没有匹配项，请更换搜索词。","No matches. Try another search."):
                L("没有找到实例。请选择启动器所在文件夹、.minecraft 或游戏实例目录。","No instances found. Choose your launcher, .minecraft or instance folder.");
            Text("Empty").Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
            Text("Summary").Text=scanning?L("仅读取本机启动器的版本及目录信息","Checking local launcher metadata…"):
                String.Format(L("{0} 个可安装   ·   {1}","{0} available   /   {1}"),rows.Count(r=>r.Compatible),
                folder==null?L("找不到实例时可选择启动器目录","Missing a game? Add its launcher folder."):L("已限定目录，点刷新恢复自动扫描","Folder view. Refresh for auto scan."));
            PackLayout(rows.Count);
            setting=false;Selection();
        }
        sealed class Installation {
            internal string Version;
            internal bool Undo,Node,Tools;
        }
        Installation InspectInstallation(string root) {
            var version=Installer.Inspect(root);
            return new Installation {Version=version,Undo=Installer.CanUndo(root),
                Node=catalog.IsOurNode(root),Tools=catalog.ToolsMatch(root,version)};
        }
        void ShowInstallation(Installation state){
            installed=state.Version;hasNode=state.Node;canUndo=state.Undo;toolsCurrent=state.Tools;
            runtime.IsChecked=system==""&&!hasNode;inspected=true;
        }
        async void Selection(){
            int id=++ticket;
            var row=Chosen;
            result="";installed="";hasNode=canUndo=inspected=toolsCurrent=false;
            if(InPack)ShowCandidates(row==null?null:row.Instance);
            if(row==null){Update();return;}
            var x=row.Instance;
            last=x.Root+"|"+row.Title;
            runtime.IsChecked=system.Length==0;
            Update();
            if(x.Ambiguous)return;
            if(test || InPack){inspected=true;Update();return;}
            try {
                var r=await Task.Run(()=>InspectInstallation(x.Root));
                if(id!=ticket)return;
                ShowInstallation(r);
            }catch(Exception e){ if(id!=ticket)return; result=e.Message; }
            Update();
        }
        void Update(){
            Row row=Chosen;
            var x=row==null?null:row.Instance;
            bool ready=x!=null && inspected && row.Compatible && !working;
            list.IsEnabled=search.IsEnabled=Btn("Language").IsEnabled=!working;
            Btn("Analyze").IsEnabled=Btn("Back").IsEnabled=Btn("Rescan").IsEnabled=Btn("Browse").IsEnabled=!working&&!scanning;
            foreach(var name in new[]{"All","Pcl","Hmcl"})Get<RadioButton>(name).IsEnabled=!working&&!scanning;
            channel.IsEnabled=ready;
            bool matched=x!=null&&row.Compatible;
            Text("Jar").Text=matched?Path.GetFileName(catalog.Match(x,VersionName).File):L("无匹配文件","No matching files");
            Text("Tools").Text=matched?ToolsLabel:"—";
            bool required=!InPack&&system==""&&!hasNode;
            runtime.IsEnabled=ready&&!required&&!hasNode;
            if(required) runtime.IsChecked=true;
            Btn("Config").IsEnabled=inspected&&!working&&!x.Ambiguous&&toolsCurrent&&!required;
            Btn("Undo").IsEnabled=canUndo&&!working;
            Btn("Install").IsEnabled=ready;
            string ver=VersionName;
            bool upgrade=installed.Length!=0;
            Btn("Install").Content=working?L("正在处理…","Working…"):
                installed==ver&&!toolsCurrent?L("更新模组与工具","Update mod and tools"):
                L(upgrade?(installed==ver?"重新安装 ":"切换到 "):"安装 SeaLink ",upgrade?(installed==ver?"Reinstall ":"Switch to "):"Install SeaLink ")+ver;
            Text("Title").Text=x==null?L("选择已安装的游戏","Select a game version"):x.Name;
            Text("Title").ToolTip=Text("Title").Text;
            Text("Mode").Text=x==null?"—":x.Ambiguous?L("待确认","Check"):x.Shared?L("共享目录","Shared"):L("独立目录","Isolated");
            Text("Details").Text=x==null?"Minecraft Java Edition":"Minecraft "+row.Info;
            var loc=Get<TextBox>("Location");
            loc.Text=x==null?"":x.Root;loc.ToolTip=loc.Text;
            Text("RuntimeHint").Text=hasNode?L("此实例已有匹配的便携运行时，将继续使用。","A matching private runtime is already available."):
                required?L("未检测到系统运行时，将仅安装到所选实例，不修改 PATH。","No system runtime found. Installed locally without changing PATH."):
                runtime.IsChecked==true?L("仅写入实例的 SeaLink 目录，不修改系统 PATH。","Local to this instance. System PATH stays unchanged."):
                L("已检测到系统 Node.js，将直接使用。","Using Node.js detected on this computer.");
            string headline="",explain="";
            bool warn=x!=null&&(!row.Compatible||x.Shared);
            if(working){headline=L("正在校验和处理文件","Checking and applying files");explain=L("请保持所选实例关闭。","Keep the selected instance closed.");}
            else if(x==null){headline=L("等待选择","Waiting for selection");explain=L("选择后将自动匹配客户端模组和配套脚本。","Select a game to match the mod and scripts.");}
            else if(!row.Compatible){headline=Reason(x);explain=L("请在启动器核对游戏与加载器版本及游戏目录，或选择其他实例。","Check your game, loader version and instance path or choose another instance.");}
            else if(!inspected){headline=L("正在检查现有安装…","Checking installed files…");explain=result;}
            else if(result!=""){headline=result;explain=installed==""?L("已恢复安装前的文件。","Previous files restored."):L("进入世界按 Ctrl+F8 绑定，再复制 MCP 配置。Ctrl+F9 可切换控制权限。","Press Ctrl+F8 in a world to bind. Copy the MCP settings. Ctrl+F9 toggles control.");}
            else {
                headline=!upgrade?L("可安装到所选游戏版本","Ready to install in this game"):L("当前安装   ","Current   ")+installed+
                    (toolsCurrent?L("  ·  工具 ","  ·  Tools ")+catalog.ToolsVersion:L("  ·  工具未匹配","  ·  Tools differ"));
                explain=x.Shared?L("此目录由多个配置共用。更改可能影响其他游戏版本，建议在启动器开启版本隔离。","Shared folder. Changes may affect other versions. Prefer an isolated instance."):
                    L("旧文件会先备份，保留角色绑定和其他模组。测试版尚未逐版进入游戏验证。","Existing files are backed up. Bindings and other mods stay in place. Gameplay verification pending.");
            }
            Text("Status").Text=headline;Text("Explain").Text=explain;
            Text("Status").ToolTip=headline;Text("Explain").ToolTip=explain;
            Text("Status").Foreground=Paint(warn?"#9A590E":"#006855");
            Get<Border>("StatusBg").Background=Paint(warn?"#FFF5E3":"#EFF8F5");
            if(InPack) UpdatePack(row);
        }
        void Error(Exception e){MessageBox.Show(this,(en?"Could not complete this action.\n\n":"")+e.GetBaseException().Message,"SeaLink",MessageBoxButton.OK,MessageBoxImage.Warning);}
        void CopyConfig(){
            try{
                if(InPack){Clipboard.SetText(Text("Jar").Text);result=L("已复制模组文件名","Filename copied");Update();return;}
                string cfg=catalog.Config(Chosen.Instance.Root,installed);
                if(cfg=="")throw new IOException(L("未找到匹配的运行时或脚本。请重新安装后再复制。","Check the installed scripts and runtime before copying."));
                Clipboard.SetText(cfg);result=L("已复制只读 MCP 配置","Read-only MCP configuration copied");Update();
            }catch(Exception e){Error(e);}
        }
        async void Apply(bool undo){
            if(working||test||Chosen==null||!Btn(undo?"Undo":"Install").IsEnabled)return;
            if(InPack&&undo){ExportSelection();return;}
            if(InPack&&Target==null){
                if(TargetList.Items.Count>0){TargetList.Focus();TargetList.IsDropDownOpen=true;}
                else PickGame();
                return;
            }
            var requested=InPack?Chosen.Instance:manualPack;
            bool manual=InPack?Target.Manual:manualPack!=null;
            var x=InPack?Target.Game:Chosen.Instance;
            string version=VersionName;
            bool withNode=runtime.IsChecked==true;
            string plan=x.Name+"\nMinecraft "+x.Minecraft+"  /  "+x.Loader+" "+x.LoaderVersion+"\n"+x.Root+"\n\n";
            if(undo)plan+=L("撤销最近一次安装，恢复之前的文件。","Undo the latest installation and restore saved files.");
            else {
                plan+=Path.GetFileName(catalog.Match(x,version).File)+"\n"+ToolsLabel+
                    (withNode?"\nNode.js 24.19.0  (89 MB)":"");
                plan+=L("\n\n将备份并替换此实例的旧版 SeaLink。保留已有绑定。","\n\nBack up and replace existing SeaLink files. Keep bindings.");
            }
            if(x.Shared) plan+=L("\n\n注意：共享目录中的其他配置也会受到影响。","\n\nOther profiles also use this shared folder.");
            if(manual)plan+=L("\n\n此目录缺少独立版本清单，版本信息来自压缩包。请核对实际游戏版本和目录。","\n\nThe folder has no independent version information. Verify it matches the archive.");
            plan+=L("\n请先退出该实例。确认继续吗？","\nExit this game first. Continue?");
            if(MessageBox.Show(this,plan,undo?L("撤销安装","Undo installation"):L("确认安装","Confirm installation"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            working=true;Update();
            try {
                string currentFolder=InPack?targetFolder:folder;
                await Task.Run(()=>{
                    var games=Discovery.Scan(currentFolder);
                    if(manual)games=Targets.Match(catalog,requested,version,games,currentFolder).Where(t=>t.Manual).Select(t=>t.Game).ToList();
                    var now=games.FirstOrDefault(y=>y.Root==x.Root&&y.Name==x.Name&&
                        y.Minecraft==x.Minecraft&&y.Loader==x.Loader&&y.LoaderVersion==x.LoaderVersion&&!y.Ambiguous&&y.Shared==x.Shared);
                    if(now==null) throw new IOException(L("实例已变化。请刷新后重新选择。","Instance changed. Refresh and select again."));
                    if(undo)Installer.Undo(x.Root);
                    else Installer.Install(x.Root,catalog.Prepare(now,version,withNode));
                });
                ShowInstallation(await Task.Run(()=>InspectInstallation(x.Root)));
                result=undo?L("已撤销最近安装","Installation undone"):L("已安装模组 ","Installed mod ")+version+L("  ·  工具 ","  ·  Tools ")+catalog.ToolsVersion;
                if(!undo && (installed!=version||!toolsCurrent))throw new IOException(L("安装后核对未通过，请刷新并检查目录。","Post-installation check failed. Please refresh."));
                if(InPack) LocalAfterInstall(x,requested,currentFolder,manual);
            } catch(Exception e){Error(e);Selection();}
            finally{working=false;Update();}
        }
        internal void Preview(List<Instance> rows,bool english){
            if(!test)throw new InvalidOperationException();
            en=english;data=rows;LanguageLabels();RefreshList();
        }
    }
}
