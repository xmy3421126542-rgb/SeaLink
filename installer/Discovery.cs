using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace SeaLinkSetup
{
    internal sealed class Instance
    {
        public string Name = "", Root = "", Minecraft = "", Loader = "", LoaderVersion = "", Note = "";
        public bool Shared, Ambiguous;
        public bool Pcl, Hmcl;
        public string Source = "";
    }

    // Read only launcher metadata. Never resolve a profile to a network path or walk the filesystem tree.
    internal static class Discovery
    {
        const int MaxJson = 4 * 1024 * 1024;
        static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
        static readonly Regex Game = new Regex(@"^(?:1\.\d{1,3}|[2-9]\d\.\d{1,3})(?:\.\d{1,3})?$");
        static readonly Regex LoaderNumber = new Regex(@"^\d+(?:\.\d+){1,5}(?:[+-][a-zA-Z0-9.\-]+)?$");
        static readonly Regex Likely = new Regex(@"minecraft|pcl|hmcl|multimc|prismlauncher|curseforge|modrinth|(^|[^a-z])mc([^a-z]|$)|我的世界|游戏|启动器|整合包", RegexOptions.IgnoreCase);
        static string Join(string dir, string name) { return Path.Combine(dir, name); }
        static string Str(Map o, string key)
        {
            object val;
            return o != null && o.TryGetValue(key, out val) ? val as string ?? "" : "";
        }
        static Map Obj(Map o, string key)
        {
            object val;
            return o != null && o.TryGetValue(key, out val) ? val as Map : null;
        }
        static object[] Items(Map o, string key)
        {
            object val;
            return o != null && o.TryGetValue(key, out val) ? val as object[] ?? new object[0] : new object[0];
        }
        static bool Leaf(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name.Length < 180 && !name.EndsWith(".") &&
                !name.EndsWith(" ") && name.IndexOfAny(Path.GetInvalidFileNameChars()) == -1;
        }
        static bool Local(string dir)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(dir) || !Regex.IsMatch(dir, @"^[A-Za-z]:[\\/]")) return false;
                var d = new DirectoryInfo(Path.GetFullPath(dir));
                var kind = new DriveInfo(d.Root.FullName).DriveType;
                if (kind != DriveType.Fixed && kind != DriveType.Removable && kind != DriveType.Ram) return false;
                var parts = new Stack<DirectoryInfo>();
                for (; d != null; d = d.Parent) parts.Push(d);
                foreach (var entry in parts)
                    if (!entry.Exists || (entry.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                return true;
            }
            catch (Exception) { return false; }
        }
        static string Read(string path, int max)
        {
            try
            {
                var f = new FileInfo(path);
                if (!f.Exists || f.Length > max || (f.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                using (var file = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(file, true)) return reader.ReadToEnd();
            }
            catch (Exception) { return null; }
        }
        static Map Json(string path)
        {
            var s = Read(path, MaxJson);
            if (s == null) return null;
            try { return new JavaScriptSerializer { MaxJsonLength = MaxJson, RecursionLimit = 48 }.DeserializeObject(s) as Map; }
            catch (Exception) { return null; }
        }
        static string[] Children(string parent, int limit)
        {
            try { return Directory.EnumerateDirectories(parent).Take(limit).ToArray(); }
            catch (Exception) { return new string[0]; }
        }

        sealed class Facts
        {
            public string GameVersion = "", Loader = "", LoaderVersion = "", Fault = "";
            void AddGame(string v)
            {
                if (!Game.IsMatch(v)) return;
                if (GameVersion != "" && GameVersion != v) Fault = "游戏版本信息冲突";
                else GameVersion = v;
            }
            void AddLoader(string name, string v)
            {
                if (Loader != "" && Loader != name) { Fault = "加载器信息冲突"; return; }
                Loader = name;
                if (!LoaderNumber.IsMatch(v)) return;
                if (LoaderVersion != "" && LoaderVersion != v) Fault = "加载器版本冲突";
                else LoaderVersion = v;
            }
            public void Inspect(Map m)
            {
                if (m == null) return;
                foreach (var key in new [] { "inheritsFrom", "clientVersion", "minecraftVersion", "mcVersion", "jar" })
                    AddGame(Str(m, key));
                string main = Str(m, "mainClass");
                if (main.StartsWith("net.fabricmc.loader.", StringComparison.Ordinal)) AddLoader("Fabric", "");
                if (main.StartsWith("org.quiltmc.loader.", StringComparison.Ordinal)) AddLoader("Quilt", "");
                var args = Items(Obj(m, "arguments"), "game").Select(x => x as string ?? "")
                    .Concat(Regex.Split(Str(m, "minecraftArguments"), @"\s+")).ToArray();
                for (int i = 0; i < args.Length; i++)
                {
                    var pair = args[i].Split(new [] { '=' }, 2);
                    var v = pair.Length == 2 ? pair[1] : i + 1 < args.Length ? args[i + 1] : "";
                    switch (pair[0])
                    {
                        case "--fml.mcVersion": AddGame(v); break;
                        case "--fml.forgeVersion": AddLoader("Forge", v); break;
                        case "--fml.neoForgeVersion": AddLoader("NeoForge", v); break;
                        case "--fml.forgeGroup":
                            if (v == "net.neoforged") AddLoader("NeoForge", "");
                            if (v == "net.minecraftforge") AddLoader("Forge", "");
                            break;
                    }
                }
                foreach (var item in Items(m, "libraries"))
                {
                    var l = (item as string ?? Str(item as Map, "name")).Split(':');
                    if (l.Length < 3) continue;
                    switch (l[0] + ":" + l[1])
                    {
                        case "net.fabricmc:fabric-loader": AddLoader("Fabric", l[2]); break;
                        case "net.fabricmc:intermediary": AddGame(l[2]); break;
                        case "org.quiltmc:quilt-loader": AddLoader("Quilt", l[2]); break;
                        case "net.neoforged:neoforge": AddLoader("NeoForge", l[2]); break;
                        case "net.neoforged:neoform": AddGame(l[2].Split('-')[0]); break;
                        case "net.minecraftforge:forge":
                        case "net.minecraftforge:fmlloader":
                            var split = l[2].Split(new [] { '-' }, 2);
                            if (split.Length == 2 && Game.IsMatch(split[0]))
                            {
                                AddGame(split[0]);
                                AddLoader("Forge", split[1]);
                            }
                            else if (l[1] == "forge") AddLoader("Forge", l[2]);
                            break;
                    }
                }
                foreach (var part in Items(m, "components").OfType<Map>())
                {
                    string v = Str(part, "version");
                    switch (Str(part, "uid"))
                    {
                        case "net.minecraft": AddGame(v); break;
                        case "net.fabricmc.fabric-loader": AddLoader("Fabric", v); break;
                        case "net.minecraftforge": AddLoader("Forge", v); break;
                        case "net.neoforged": case "net.neoforged.neoforge": AddLoader("NeoForge", v); break;
                        case "org.quiltmc.quilt-loader": AddLoader("Quilt", v); break;
                    }
                }
                if (GameVersion == "" && (main != "" || m.ContainsKey("libraries"))) AddGame(Str(m, "id"));
            }
            public void Version(string dir, Map m)
            {
                var seen = new HashSet<string>(Paths);
                var parent = Path.GetDirectoryName(dir);
                for (int i = 0; i < 8; i++)
                {
                    if (m == null) { Fault = "版本元数据损坏或无法读取"; return; }
                    Inspect(m);
                    foreach (var patch in Items(m, "patches").OfType<Map>()) Inspect(patch);
                    var id = Str(m, "inheritsFrom");
                    if (id == "") return;
                    if (!Leaf(id) || !seen.Add(id) || String.IsNullOrEmpty(parent))
                    { Fault = "版本继承信息异常"; return; }
                    var inherited = Join(parent, id);
                    if (!Local(inherited) || !File.Exists(Join(inherited, id + ".json")))
                    {
                        if (!Game.IsMatch(id)) Fault = "缺少所继承的版本信息";
                        return;
                    }
                    m = Json(Join(inherited, id + ".json"));
                }
                Fault = "版本继承层级过多";
            }
        }

        // Read the per-version isolation switch, preferring the current PCL setting.
        static bool? Isolated(string dir)
        {
            var pcl = Join(dir, "PCL");
            if (!Local(pcl)) return null;
            var ini = Read(Join(pcl, "Setup.ini"), 1024 * 1024);
            if (ini == null) return null;
            var m = Regex.Match(ini, @"(?im)^[ \t]*VersionArgumentIndieV2[ \t]*[:=][ \t]*(true|false|0|1)\s*$");
            if (m.Success) return m.Groups[1].Value == "1" || m.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            m = Regex.Match(ini, @"(?im)^[ \t]*VersionArgumentIndie[ \t]*[:=][ \t]*([12])\s*$");
            return m.Success ? (bool?)(m.Groups[1].Value == "1") : null;
        }
        static bool Used(string root)
        {
            return Directory.Exists(Join(root, "mods")) || File.Exists(Join(root, "options.txt")) ||
                Directory.Exists(Join(root, "saves")) || Directory.Exists(Join(root, "SeaLink"));
        }
        sealed class Search
        {
            readonly HashSet<string> visited = new HashSet<string>(Paths);
            readonly HashSet<string> keys = new HashSet<string>(Paths);
            public readonly List<Instance> Results = new List<Instance>();
            readonly Dictionary<string,int> sources = new Dictionary<string,int>(Paths);
            readonly Dictionary<string,int> markers = new Dictionary<string,int>(Paths);
            const int Pcl = 1, Hmcl = 2;
            string source = "";

            int Launcher(string dir)
            {
                if (String.IsNullOrWhiteSpace(dir)) return 0;
                int mask;
                if (markers.TryGetValue(dir, out mask)) return mask;
                if (!Local(dir)) return 0;
                if (Local(Join(dir,"PCL"))) mask |= Pcl;
                if (File.Exists(Join(dir,"hmcl.json"))) mask |= Hmcl;
                try
                {
                    foreach (string file in Directory.EnumerateFiles(dir).Take(200))
                    {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext != ".exe" && ext != ".jar") continue;
                        var name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                        if (name.Contains("pcl") || name.Contains("plain craft launcher")) mask |= Pcl;
                        if (name.Contains("hmcl") || name.Contains("hello minecraft")) mask |= Hmcl;
                    }
                }
                catch (Exception) { }
                markers[dir] = mask;
                return mask;
            }
            void Mark(string library, int launcher)
            {
                int old;
                sources.TryGetValue(library, out old);
                sources[library] = old | launcher;
            }
            // Apply markers only after all launcher configurations have been visited. A second
            // launcher can share a library that was already scanned from the first one.
            public void Associate()
            {
                foreach (var instance in Results)
                {
                    int mask;
                    if (!sources.TryGetValue(instance.Source, out mask)) continue;
                    instance.Pcl = (mask & Pcl) != 0;
                    instance.Hmcl = (mask & Hmcl) != 0;
                }
            }
            void Reference(string launcher, string raw, int mask)
            {
                if (String.IsNullOrWhiteSpace(raw) || raw.Length > 250) return;
                try
                {
                    string value = raw.Trim().Trim('"');
                    if (value.StartsWith("$", StringComparison.Ordinal) && mask == Pcl)
                        value = value.Substring(1).TrimStart('\\','/');
                    if (value.Length == 0 || value.StartsWith("\\") || value.StartsWith("/") ||
                        value.IndexOfAny(Path.GetInvalidPathChars()) != -1) return;
                    if (!Path.IsPathRooted(value))
                    {
                        if (launcher == null) return;
                        value = Join(launcher, value);
                    }
                    if (!Local(value)) return;
                    var info = new DirectoryInfo(value);
                    if (Paths.Equals(info.Name,"versions")) info = info.Parent;
                    if (info == null) return;
                    var dir = info.FullName.TrimEnd('\\');
                    foreach (string root in new [] {dir, Join(dir,".minecraft")})
                    {
                        if (root.Length < 4 || !Local(Join(root,"versions"))) continue;
                        Mark(root,mask);
                        Versions(Join(root,"versions"));
                    }
                }
                catch (Exception) { }
            }
            void PclPaths(string launcher, string value)
            {
                if (String.IsNullOrEmpty(value)) return;
                foreach (string item in value.Split('|',';','\n','\r').Take(64))
                    Reference(launcher, item.Substring(item.LastIndexOf('>') + 1), Pcl);
            }
            public void PclFolders()
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\PCL",false))
                        if (key != null) PclPaths(null, key.GetValue("LaunchFolders",null,
                            Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
                }
                catch (Exception) { }
            }
            void ConfiguredLibraries(string launcher)
            {
                var pcl = Join(launcher,"PCL");
                if (Local(pcl))
                {
                    string ini = Read(Join(pcl,"Setup.ini"),1024 * 1024);
                    if (!String.IsNullOrEmpty(ini))
                        foreach (Match m in Regex.Matches(ini,@"(?im)^[ \t]*LaunchFolder(?:Select|s)[ \t]*[:=]([^\r\n]+)"))
                            PclPaths(launcher,m.Groups[1].Value);
                }
                // Only configuration directory fields are used. Never consult account files.
                var hmcl = Json(Join(launcher,"hmcl.json"));
                if (hmcl == null) return;
                foreach (var key in new [] {"commonpath","commonPath","commonDirectory","gameDir"})
                    Reference(launcher,Str(hmcl,key),Hmcl);
                var configs = Obj(hmcl,"configurations");
                var values = configs == null ? Items(hmcl,"configurations").OfType<Map>() : configs.Values.OfType<Map>();
                foreach (var config in values.Take(64))
                    foreach (string key in new [] {"gameDir","gameDirectory","commonDirectory"})
                        Reference(launcher,Str(config,key),Hmcl);
            }

            void Emit(string name, string dir, Facts facts, bool shared, string error)
            {
                if (!Local(dir) || !keys.Add(dir + "\n" + name + "\n" + facts.GameVersion + "\n" + facts.Loader + "\n" + facts.LoaderVersion)) return;
                if (facts.Fault != "") error = facts.Fault;
                if (error == "" && facts.GameVersion == "") error = "未识别正式游戏版本";
                if (error == "" && facts.Loader == "") error = "原版或未识别加载器";
                if (error == "" && facts.Loader == "Quilt") error = "不支持 Quilt";
                Results.Add(new Instance {
                    Name = name, Root = dir, Minecraft = facts.GameVersion, Loader = facts.Loader, Source = source,
                    LoaderVersion = facts.LoaderVersion, Shared = shared, Ambiguous = error != "",
                    Note = error != "" ? error : shared ? "共享游戏目录" : "独立游戏目录"
                });
            }
            void Prism(string dir)
            {
                if (!Local(dir) || !visited.Add("pack|" + dir)) return;
                var file = Join(dir, "mmc-pack.json");
                if (!File.Exists(file)) return;
                source = dir;
                var f = new Facts();
                f.Inspect(Json(file));
                var targets = new [] { Join(dir, "minecraft"), Join(dir, ".minecraft") }.Where(Local).ToArray();
                var error = targets.Length == 1 ? "" : "无法确认实例的游戏目录";
                Emit(Path.GetFileName(dir), targets.FirstOrDefault() ?? dir, f, false, error);
            }
            // Use only official profile paths for this version. Never use the launcher account store.
            static IEnumerable<Map> Profiles(string root)
            {
                foreach (var file in new [] { "launcher_profiles.json", "launcher_profiles_microsoft_store.json" })
                {
                    var m = Obj(Json(Join(root, file)), "profiles");
                    if (m != null)
                        foreach (var item in m.Values.OfType<Map>()) yield return item;
                }
            }
            void EmitCustom(string name, string dir, string root, Facts f, string custom)
            {
                if (Local(custom))
                {
                    string path = new DirectoryInfo(custom).FullName.TrimEnd('\\');
                    if (path.Length > 3) { Emit(name, path, f, Paths.Equals(path, root), ""); return; }
                }
                Emit(name, dir, f, false, "配置中的游戏目录不可用");
            }
            void Version(string dir, string root, List<Map> profiles, bool direct)
            {
                if (!Local(dir)) return;
                var id = Path.GetFileName(dir);
                var file = Join(dir, id + ".json");
                if (!File.Exists(file) || !visited.Add("version|" + dir)) return;
                source = root ?? dir;
                int mask = Launcher(source) | Launcher(Path.GetDirectoryName(source));
                if (Local(Join(dir, "PCL"))) mask |= Pcl;
                if (File.Exists(Join(dir,"hmclversion.cfg"))) mask |= Hmcl;
                Mark(source,mask);
                var m = Json(file);
                var f = new Facts();
                f.Version(dir, m);
                var isolated = Isolated(dir);
                var hmcl = Json(Join(dir, "hmclversion.cfg"));
                object global, type;
                if (hmcl != null && hmcl.TryGetValue("usesGlobal", out global) && Object.Equals(global, false)
                    && hmcl.TryGetValue("gameDirType", out type))
                {
                    // HMCL serializes ROOT_FOLDER, VERSION_FOLDER and CUSTOM by ordinal.
                    if (Object.Equals(type, 2))
                    {
                        string custom = Str(hmcl, "gameDir");
                        if (isolated.HasValue && !Paths.Equals(custom, isolated.Value ? dir : root))
                            Emit(id, dir, f, false, "PCL 与 HMCL 目录设置冲突");
                        else EmitCustom(id, dir, root, f, custom);
                        return;
                    }
                    if (!Object.Equals(type, 0) && !Object.Equals(type, 1))
                    { Emit(id, dir, f, false, "无法识别 HMCL 的目录设置"); return; }
                    bool hmclIsolated = Object.Equals(type, 1);
                    if (isolated.HasValue && isolated.Value != hmclIsolated)
                    { Emit(id, dir, f, false, "PCL 与 HMCL 目录设置冲突"); return; }
                    isolated = hmclIsolated;
                }
                if (isolated == true) { Emit(id, dir, f, false, ""); return; }

                bool matched = false;
                if (profiles != null)
                {
                    foreach (var profile in profiles)
                    {
                        var version = Str(profile, "lastVersionId");
                        if (version == "" || (!Paths.Equals(version, id) && !Paths.Equals(version, Str(m, "id")))) continue;
                        string custom = Str(profile, "gameDir");
                        string label = Str(profile, "name").Trim();
                        if (label == "" || label.Any(Char.IsControl) || label.Length > 140) label = id;
                        if (custom == "") Emit(id, root, f, true, "");
                        else EmitCustom(label, dir, root, f, custom);
                        matched = true;
                    }
                }
                if (matched) return;
                if (isolated == false)
                {
                    Emit(id, root ?? dir, f, true, root == null ? "请改选启动器根目录" : "");
                    return;
                }
                // PCL, HMCL and third-party launchers can use custom isolation rules.
                // Without per-version settings, require a positive local instance marker.
                if (Used(dir) || direct) { Emit(id, dir, f, false, ""); return; }
                if (root != null && (Used(root) || profiles != null && profiles.Count > 0) &&
                    !File.Exists(Join(dir, "hmclversion.cfg")) && !Directory.Exists(Join(dir,"PCL")))
                {
                    Emit(id, root, f, true, ""); return;
                }
                Emit(id, dir, f, false, "目录隔离不明确，请手动选中独立实例目录");
            }
            void Versions(string versions)
            {
                if (!Local(versions) || !visited.Add("versions|" + versions)) return;
                var root = Path.GetDirectoryName(versions);
                if (root == null) return;
                var profiles = Profiles(root).ToList();
                foreach (var dir in Children(versions, 512)) Version(dir, root, profiles, false);
            }
            void Instances(string instances)
            {
                if (!Local(instances) || !visited.Add("instances|" + instances)) return;
                foreach (var dir in Children(instances, 512))
                {
                    if (!Local(dir)) continue;
                    Prism(dir);
                    Versions(Join(dir, "versions"));
                    Versions(Join(dir, @".minecraft\versions"));
                }
            }
            public void Check(string raw, bool direct)
            {
                try
                {
                    if (!Local(raw)) return;
                    var info = new DirectoryInfo(raw);
                    var dir = info.FullName.TrimEnd('\\');
                    if (dir.Length < 3) dir = info.FullName;
                    if (!visited.Add("check|" + dir)) return;
                    if (dir.Length >= 4) ConfiguredLibraries(dir);
                    if (Paths.Equals(info.Name, "versions")) Versions(dir);
                    if (Paths.Equals(info.Name, "instances")) Instances(dir);
                    Versions(Join(dir, "versions"));
                    Versions(Join(dir, @".minecraft\versions"));
                    Instances(Join(dir, "instances"));
                    Prism(dir);
                    if (info.Parent != null && (Paths.Equals(info.Name, ".minecraft") || Paths.Equals(info.Name, "minecraft")))
                        Prism(info.Parent.FullName);
                    if (direct)
                    {
                        bool inVersions = info.Parent != null && Paths.Equals(info.Parent.Name, "versions")
                            && info.Parent.Parent != null;
                        var parent = inVersions ? info.Parent.Parent.FullName : null;
                        Version(dir, parent, inVersions ? Profiles(parent).ToList() : null, true);
                    }
                }
                catch (Exception) { /* An inaccessible launcher directory must not suppress other launchers. */ }
            }
            public void Common(string dir)
            {
                Check(dir, false);
                if (!Local(dir)) return;
                foreach (var sub in Children(dir, 300))
                    if (Likely.IsMatch(Path.GetFileName(sub))) Check(sub, false);
            }
        }

        public static List<Instance> Scan(string folder)
        {
            var finder = new Search();
            if (!String.IsNullOrWhiteSpace(folder)) finder.Check(folder, true);
            else
            {
                var app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                foreach (var root in new [] { app, home, AppDomain.CurrentDomain.BaseDirectory,
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) })
                    finder.Common(root);
                if (Local(home)) finder.Check(Join(home, @"curseforge\minecraft"), false);
                finder.PclFolders();
                foreach (var drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                        string path = drive.RootDirectory.FullName;
                        finder.Common(path);
                        foreach (var sub in new [] { "Games", "游戏", "PCL", "HMCL", "PrismLauncher", "MultiMC" })
                            finder.Common(Join(path, sub));
                    }
                    catch (Exception) { }
                }
            }
            finder.Associate();
            foreach (var row in finder.Results.GroupBy(x => x.Root, Paths).Where(g => g.Count() > 1).SelectMany(g => g))
            {
                row.Shared = true;
                if (!row.Ambiguous) row.Note = "多个配置共用此游戏目录";
            }
            return finder.Results.OrderBy(x => x.Ambiguous).ThenBy(x => x.Shared).ThenBy(x => x.Name, Paths).ToList();
        }
    }
}

