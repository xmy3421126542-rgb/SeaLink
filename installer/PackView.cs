using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Path=System.IO.Path;

namespace SeaLinkSetup {
    internal sealed partial class SetupWindow {
        string packFile;
        bool InPack {get{return packFile!=null;}}
        static string DropPath(IDataObject data){
            var files=data.GetData(DataFormats.FileDrop) as string[];
            return files!=null && files.Length==1 && (files[0].EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||
                files[0].EndsWith(".mrpack",StringComparison.OrdinalIgnoreCase)) ? files[0]:null;
        }
        void PackEvents(){
            AllowDrop=true;
            PreviewDragOver+=(s,e)=>{
                e.Effects=!scanning&&!working&&DropPath(e.Data)!=null?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            PreviewDrop+=(s,e)=>{
                e.Handled=true;
                if(scanning||working)return;
                var path=DropPath(e.Data);
                if(path!=null)ShowPack(path);
                else MessageBox.Show(this,L("请拖入一个 ZIP 或 MRPACK 整合包。","Drop a single ZIP or MRPACK archive."),"SeaLink");
            };
            Btn("Back").Click+=delegate {LoadInstances(folder);};
            Btn("Analyze").Click+=delegate {
                var open=new OpenFileDialog{Title=L("选择 PCL 或 HMCL 整合包","Choose a modpack archive"),Multiselect=false,
                    Filter="Minecraft (*.zip, *.mrpack)|*.zip;*.mrpack",CheckFileExists=true};
                if(open.ShowDialog(this)==true)ShowPack(open.FileName);
            };
        }
        void PackLabels(){
            Text("AnalyzeTitle").Text=L("分析整合包","Analyze modpack");
            Text("AnalyzeNote").Text=L("点击或拖入 ZIP / MRPACK","Open or drop ZIP / MRPACK");
            Btn("Back").Content=L("←   返回本机游戏列表","←   Back to installed games");
            TargetLabels();
        }
        void PackLayout(int count){
            Get<Border>("Tabs").Visibility=InPack?Visibility.Collapsed:Visibility.Visible;
            Btn("Back").Visibility=InPack?Visibility.Visible:Visibility.Collapsed;
            Btn("Undo").Content=InPack?L("导出 ZIP","Export ZIP"):L("撤销安装","Undo");
            Btn("Browse").Content=InPack?L("选择目录","Folder"):L("＋  选择目录","+  Folder");
            Get<Border>("Guide").Visibility=InPack&&count>0?Visibility.Visible:Visibility.Collapsed;
            Btn("Config").Content=InPack?L("复制文件名","Copy filename"):L("复制 MCP 配置","Copy MCP");
            Btn("Config").ToolTip=InPack?L("复制匹配的 JAR 文件名","Copy matching JAR filename"):L("仅复制只读配置，不更改其他应用","Copy read-only MCP settings");
            Text("Instances").Text=InPack?L("整合包分析","Modpack"):L("已安装的游戏","Installed games");
            if(!InPack)return;
            if(scanning)Text("Empty").Text=L("正在读取整合包清单…","Reading modpack metadata…");
            else if(count==0&&search.Text=="")Text("Empty").Text=fault!=""?fault:L("包内没有可识别的版本清单。","No supported version metadata found.");
            Text("Summary").Text=L("仅安装 SeaLink   ·   不改动原整合包","Local inspection only. No changes to the original archive.");
        }
        async void ShowPack(string file){
            if(scanning||working||test)return;
            packFile=file;targetFolder=null;manualPack=null;candidates.Clear();scanning=true;fault="";data.Clear();
            setting=true;search.Text="";Get<RadioButton>("All").IsChecked=true;setting=false;RefreshList();
            try {
                var scan=await Task.Run(()=>new {Packs=PackReader.Read(file),Games=Discovery.Scan(null)});
                candidates=scan.Games;data=scan.Packs;
            }
            catch(Exception ex){fault=L("无法识别压缩包。请检查文件是否损坏或加密。","Unable to read this archive. Check for damage or encryption.")+"\n"+ex.GetBaseException().Message;}
            scanning=false;RefreshList();
        }
        void UpdatePack(Row row){
            var x=row==null?null:row.Instance;
            var b=x==null||x.Ambiguous?null:catalog.Match(x,VersionName);
            bool ok=row!=null&&row.Compatible;
            Btn("Config").IsEnabled=b!=null&&!working;
            UpdateDestination(x);
            Btn("Undo").IsEnabled=ok&&!working;
            bool selected=Target!=null;
            Btn("Install").IsEnabled=!working&&b!=null&&(TargetList.Items.Count>0||ok||x.LoaderVersion=="");
            Btn("Install").Content=working?L("处理中…","Working…"):selected?L("安装到游戏","Install in game"):TargetList.Items.Count>0?L("选择目标游戏","Choose instance"):L("选择游戏目录","Choose game folder");
            Text("Mode").Text=L("整合包","Archive");
            var loc=Get<TextBox>("Location");
            loc.Text=Path.GetFileName(packFile)+(x==null?"":"\n"+L("识别依据  ","Evidence  ")+x.Note);
            loc.ToolTip=packFile+(x==null?"":"\n"+x.Note);
            Text("RuntimeHint").Text=system==""?L("未检测到系统 Node.js，安装时会自动配套提供。","No system Node.js found. A portable runtime will be included."):
                L("已检测到系统 Node.js，无需重复安装。","System Node.js is available.");
            runtime.Content=L("包含便携 Node.js 24.19.0  ·  约 89 MB","Include portable Node.js 24.19.0  ·  89 MB");
            if(system==""){runtime.IsChecked=true;runtime.IsEnabled=false;}
            if(b!=null){
                Text("Jar").Text=Path.GetFileName(b.File);
                Text("Tools").Text=ok||selected?L("对应脚本  ·  只读 MCP 服务  ·  DeepSeek 适配器","Scripts  ·  MCP  ·  DeepSeek adapter"):
                    L("候选文件，需要 ","Candidate only. Requires ")+x.Loader+" "+b.Required;
            }
            string status="",hint="";
            if(working){status=L("正在处理…","Working…");hint=L("请稍候。","Please wait.");}
            else if(x==null){status=L("未选择整合包版本","No pack selected");hint=L("支持 PCL、HMCL 使用的 ZIP 或 MRPACK。","Choose a ZIP or MRPACK archive.");}
            else if(selected){
                status=result!=""?result:L("将安装到 ","Target   ")+Target.Game.Name;
                hint=Target.Manual?L("版本信息来自压缩包，请确认该文件夹对应这个整合包。","Version from archive only. Confirm this folder matches."):
                    L("请核对左侧游戏名称和路径。安装器会备份旧版并写入模组和脚本。","Check the selected game and path. Setup will back up and install the mod and scripts.");
            }
            else if(!ok){
                status=Reason(x);
                hint=b==null?L("无法可靠匹配时不会安装。可改选其他压缩包或已安装的游戏。","No reliable match. Choose another archive or an installed game."):
                    L("仅供参考。请选择已安装的游戏以核对加载器版本。","Candidate only. Verify the loader in the installed game.");
            }else {
                status=result!=""?result:L("建议使用 SeaLink ","Recommended SeaLink ")+VersionName+"  /  "+x.Loader;
                hint=TargetList.Items.Count>0?L("请选择左侧目标实例。安装器会自动放入模组和脚本。","Choose the target on the left. Setup installs the mod and scripts."):
                    L("请指定已安装的游戏目录。无需手动复制文件。","Choose the installed game directory. No manual copying required.");
            }
            Text("Status").Text=status;Text("Explain").Text=hint;
            Text("Status").ToolTip=status;Text("Explain").ToolTip=hint;
        }
        internal static void WriteZip(string dest,Dictionary<string,byte[]> files){
            string staged=dest+"."+Guid.NewGuid().ToString("N")+".partial";
            if(File.Exists(dest)||Directory.Exists(dest))throw new IOException("请使用新文件名。 Choose a new file name.");
            bool created=false;
            try{
                using(var output=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    using(var z=new ZipArchive(output,ZipArchiveMode.Create)){
                        foreach(var pair in files){
                            var entry=z.CreateEntry(pair.Key,CompressionLevel.Optimal);
                            using(var target=entry.Open())target.Write(pair.Value,0,pair.Value.Length);
                        }
                    }
                }
                File.Move(staged,dest); created=false;
            } finally{if(created&&File.Exists(staged))File.Delete(staged);}
        }
        async void ExportSelection(){
            if(!InPack||working||test||Chosen==null||!Chosen.Compatible)return;
            var x=Chosen.Instance; string ver=VersionName;
            var save=new SaveFileDialog{Title=L("导出 SeaLink 补充包","Export SeaLink add-on"),Filter="ZIP (*.zip)|*.zip",DefaultExt=".zip",
                FileName="SeaLink-"+ver+"-"+x.Loader+"-"+x.Minecraft+".zip",OverwritePrompt=false};
            if(save.ShowDialog(this)!=true)return;
            string path=save.FileName;
            if(!path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||File.Exists(path)||Directory.Exists(path)){
                MessageBox.Show(this,L("请改用尚不存在的 ZIP 文件名。不会覆盖原有文件。","Choose a new ZIP filename. Existing files will not be overwritten."),"SeaLink");
                return;
            }
            bool run=runtime.IsChecked==true;
            working=true;Update();
            try{
                await Task.Run(()=>WriteZip(path,catalog.Prepare(x,ver,run)));
                result=L("已导出模组与脚本","Mod and scripts exported");
            }catch(Exception ex){Error(ex);}
            finally{working=false;Update();}
        }
        internal void PreviewPack(List<Instance> rows,string name,List<Instance> targets){
            if(!test)throw new InvalidOperationException();
            candidates=targets;packFile=name;Preview(rows,false);
        }
    }
}
