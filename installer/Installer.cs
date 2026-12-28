using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SeaLinkSetup
{
    internal static class Installer
    {
        const string Store = ".sealink-backups";
        static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
        static readonly Regex Package = new Regex(@"\Amods/sealink-(?:forge|neoforge|fabric)-1\.\d+(?:\.\d+)?-(\d+\.\d+\.\d+(?:-[A-Za-z0-9.-]+)?)\.jar\z", RegexOptions.IgnoreCase);
        static readonly Regex ReceiptId = new Regex(@"\A\d{21}-[0-9a-f]{12}\z");
        static readonly Regex HashPattern = new Regex(@"\A(?:-|[A-F0-9]{64})\z");
        static readonly string[] Scripts = {
            "SeaLink/main.cjs", "SeaLink/mcp.cjs", "SeaLink/config.cjs", "SeaLink/detect.cjs",
            "SeaLink/batch.cjs", "SeaLink/structure.cjs",
            "SeaLink/examples/local-tool.cjs", "SeaLink/examples/deepseek-tools.json", "SeaLink/README.txt",
            "SeaLink/runtime/node.exe", "SeaLink/runtime/LICENSE.txt"
        };

        static IOException Error(string message) { return new IOException(message); }

        // Avoid traversing links, including a junction above the instance folder.
        static string Safe(string path)
        {
            path = Path.GetFullPath(path);
            string drive = Path.GetPathRoot(path);
            if (drive.Length != 3 || drive[1] != ':' || path.Substring(2).IndexOf(':') >= 0 ||
                new DriveInfo(drive).DriveType == DriveType.Network)
                throw Error("请选择本地游戏实例目录。");
            string p = drive;
            foreach (var name in path.Substring(3).Split('\\')) {
                if (name.Length == 0) continue;
                if (name.EndsWith(".") || name.EndsWith(" ")) throw Error("路径中包含无效目录名。");
                p = Path.Combine(p, name);
                try {
                    if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                        throw Error("目录或文件为链接，已停止操作。请直接选择实际目录。");
                } catch (FileNotFoundException) { break; }
                  catch (DirectoryNotFoundException) { break; }
            }
            return path;
        }

        static string Root(string root)
        {
            if (String.IsNullOrWhiteSpace(root) || !Regex.IsMatch(root, @"\A[A-Za-z]:[\\/]"))
                throw Error("请选择游戏实例的绝对路径。");
            string path = Safe(root).TrimEnd('\\');
            if (path.Length < 4 || !Directory.Exists(path)) throw Error("游戏实例目录不存在。");
            return path;
        }

        static string At(string root, string rel)
        {
            var result = Path.GetFullPath(Path.Combine(root, rel));
            if (!result.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
                throw Error("路径超出了游戏实例目录。");
            return Safe(result);
        }

        static bool IsMod(string rel)
        {
            if (!rel.StartsWith("mods/", StringComparison.OrdinalIgnoreCase)) return false;
            string name = rel.Substring(5);
            return name.Length > 4 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
        }

        static string Toml(string text)
        {
            var parts = Regex.Matches(text, @"(?m)^[ \t]*\[\[[ \t]*mods[ \t]*\]\][^\r\n]*");
            if (parts.Count != 1) return null;
            string mod = Regex.Split(text.Substring(parts[0].Index+parts[0].Length), @"(?m)^[ \t]*\[")[0];
            if (!Regex.IsMatch(mod, @"(?m)^[ \t]*modId[ \t]*=[ \t]*['""]sealinkmain['""][ \t]*(?:#.*)?\r?$")) return null;
            return Regex.Match(mod, @"(?m)^[ \t]*version[ \t]*=[ \t]*['""]([^'""]+)['""]").Groups[1].Value;
        }

        // Only positive mod identity is actionable. A filename or dependency is insufficient.
        static string Version(Stream input)
        {
            try {
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read, true)) {
                    foreach (string key in new[]{"fabric.mod.json","META-INF/neoforge.mods.toml","META-INF/mods.toml"}) {
                        var entry = zip.GetEntry(key);
                        if (entry == null || entry.Length > 262144) continue;
                        string text;
                        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8)) {
                            char[] buf = new char[(int)entry.Length + 1];
                            var count = reader.ReadBlock(buf, 0, buf.Length);
                            if (count == buf.Length) continue;
                            text = new string(buf, 0, count);
                        }
                        string version;
                        if (key == "fabric.mod.json") {
                            var data = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string,object>;
                            if (data == null || !data.ContainsKey("id") || data["id"] as string != "sealinkmain") continue;
                            version = data.ContainsKey("version") ? data["version"] as string : null;
                        } else {
                            version = Toml(text);
                            if (version == null) continue;
                        }
                        return Regex.IsMatch(version ?? "", @"\A[0-9][a-zA-Z0-9.+_-]{0,47}\z") ? version : "已安装";
                    }
                }
            } catch (InvalidDataException) {} catch (ArgumentException) {} catch (InvalidOperationException) {}
            return null;
        }

        static string ReadMod(string file)
        {
            using (var s = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return Version(s);
        }

        static Dictionary<string,string> Mods(string root)
        {
            var result = new Dictionary<string,string>(CI);
            string dir = At(root,"mods");
            if (Directory.Exists(dir)) foreach (string file in Directory.EnumerateFiles(dir, "*.jar")) {
                if (!file.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) continue;
                // The parent directory was validated once above. Do not walk its
                // ancestors for every unrelated mod in a large pack.
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                    throw Error("模组目录包含链接文件，已停止操作。");
                string v = ReadMod(file);
                if (v != null) result.Add("mods/" + Path.GetFileName(file), v);
            }
            return result;
        }

        public static string Inspect(string root)
        {
            try {
                root = Root(root);
                var mods = Mods(root);
                bool script = File.Exists(At(root,"SeaLink/main.cjs"));
                if (mods.Count == 0) return script ? "仅脚本" : "";
                if (mods.Count > 1) return "多个版本";
                return mods.Values.First() + (script ? "" : " · 缺脚本");
            } catch (Exception) { return "无法读取"; }
        }

        static void CheckGame(string root)
        {
            var heartbeat = At(root, "SeaLink/link/status.json");
            if (File.Exists(heartbeat) && File.GetLastWriteTimeUtc(heartbeat) > DateTime.UtcNow.AddSeconds(-10))
                throw Error("检测到近期游戏心跳。请关闭该实例，等候 10 秒再操作。");
            foreach (var name in new[]{"logs/latest.log","logs/debug.log"}) {
                var log = At(root, name);
                if (!File.Exists(log)) continue;
                try { using (File.Open(log, FileMode.Open, FileAccess.Read, FileShare.None)) {} }
                catch (IOException) { throw Error("游戏日志正在使用，请先退出该实例。"); }
            }
        }

        static FileStream Lock(string root)
        {
            CheckGame(root);
            Directory.CreateDirectory(At(root, Store));
            string file = At(root,Store+"/installer.lock");
            try { return File.Open(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None); }
            catch (IOException) { throw Error("该实例的安装目录正被占用。"); }
        }

        static string Hash(Stream stream)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }

        static string Hash(byte[] bytes)
        {
            if (bytes == null) return "-";
            using (var s = new MemoryStream(bytes,false)) return Hash(s);
        }

        static string Digest(string path)
        {
            if (Directory.Exists(path)) throw Error("目标位置已存在同名文件夹，未覆盖。");
            if (!File.Exists(path)) return "-";
            using (var s = File.OpenRead(path)) return Hash(s);
        }

        static void Create(string path, byte[] bytes)
        {
            using (var s = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                s.Write(bytes,0,bytes.Length);
                s.Flush(true);
            }
        }

        static bool KnownScript(string file)
        {
            if (new FileInfo(file).Length > 4194304) return false;
            string text = File.ReadAllText(file);
            return text.IndexOf("sealink", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (CI.Equals(Path.GetFileName(file),"detect.cjs") && text.Contains("function detectInstance("));
        }

        sealed class Change
        {
            public string Rel, Before, After;
        }

        sealed class Receipt
        {
            public string Directory, Id, InverseOf;
            public List<Change> Changes = new List<Change>();
            public string Original(int i) { return At(Directory, i + ".bak"); }
            public string Stage(int i) { return At(Directory, i + ".new"); }
        }

        // Receipts never supply absolute paths, executable commands or arbitrary targets.
        static Receipt ReadReceipt(string directory)
        {
            var rec = new Receipt { Directory = directory, Id = Path.GetFileName(directory) };
            string manifest = At(directory, "receipt.txt");
            if (!File.Exists(manifest)) return null;
            if (new FileInfo(manifest).Length > 131072) throw Error("备份记录过大。");
            var data = File.ReadAllLines(manifest);
            if (data.Length < 2 || !(data[0] == "-" || ReceiptId.IsMatch(data[0]))) throw Error("备份记录格式无效。");
            rec.InverseOf = data[0];
            var names = new HashSet<string>(CI);
            foreach (var line in data.Skip(1)) {
                var fields = line.Split('\t');
                if (fields.Length != 3 || !HashPattern.IsMatch(fields[0]) || !HashPattern.IsMatch(fields[1]) ||
                    fields[0] == fields[1] || !names.Add(fields[2]) ||
                    !(IsMod(fields[2]) || Scripts.Contains(fields[2], CI)))
                    throw Error("备份记录包含无效条目。");
                rec.Changes.Add(new Change { Before=fields[0], After=fields[1], Rel=fields[2] });
            }
            return rec;
        }

        static Receipt Latest(string root, out bool interrupted)
        {
            interrupted = false;
            string store = At(root,Store);
            if (!Directory.Exists(store)) return null;
            var undone = new HashSet<string>(CI);
            foreach (var dir in Directory.GetDirectories(store).OrderByDescending(x=>x,StringComparer.Ordinal)) {
                if (!ReceiptId.IsMatch(Path.GetFileName(dir)) || File.Exists(At(dir,"recovered"))) continue;
                var rec = ReadReceipt(dir);
                if (rec == null) continue;
                if (!File.Exists(At(dir,"complete"))) { interrupted = true; return rec; }
                if (rec.InverseOf != "-") undone.Add(rec.InverseOf);
                else if (!undone.Contains(rec.Id)) return rec;
            }
            return null;
        }

        public static bool CanUndo(string root)
        {
            try { bool interrupted; return Latest(Root(root), out interrupted) != null; }
            catch (Exception) { return false; }
        }

        // Each original is renamed into this transaction's folder. A failed write can
        // restore the original contents without relying on the executable's payload.
        static void Recover(string root, Receipt rec)
        {
            for (int i = rec.Changes.Count - 1; i >= 0; --i) {
                var c = rec.Changes[i];
                string previous = rec.Original(i), next = rec.Stage(i);
                // A still-staged new file with no moved original was never published.
                // Skip it even when another application now holds its target open.
                if (File.Exists(next) && !File.Exists(previous)) continue;
                string path = At(root,c.Rel);
                string current = Digest(path);
                if (current == c.Before) continue;
                if (current != "-" && current != c.After)
                    throw Error("目标文件已被其他程序修改，无法自动恢复 " + c.Rel);
                if (Digest(previous) != c.Before) throw Error("原始备份不完整，未覆盖 " + c.Rel);
                if (IsMod(c.Rel) && ((current != "-" && ReadMod(path) == null) ||
                        (c.Before != "-" && ReadMod(previous) == null)))
                    throw Error("恢复时发现不属于 SeaLink 的模组，已停止操作。");
                if (current != "-") File.Move(path,next);
                if (c.Before != "-") File.Move(previous,path);
            }
            Create(At(rec.Directory,"recovered"), new byte[0]);
        }

        static bool Apply(string root, Dictionary<string,byte[]> plan, string inverse, Dictionary<string,string> expected)
        {
            var rec = new Receipt { Id = DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff", System.Globalization.CultureInfo.InvariantCulture)
                + "-" + Guid.NewGuid().ToString("N").Substring(0,12), InverseOf = inverse };
            rec.Directory = At(root,Store + "/" + rec.Id);
            var text = new StringBuilder(inverse).Append('\n');
            foreach (var item in plan.OrderBy(x=>x.Key,CI)) {
                string path = At(root,item.Key);
                string before = Digest(path), after = Hash(item.Value);
                if (expected != null && before != expected[item.Key])
                    throw Error("撤销期间文件发生变化 " + item.Key);
                if (before == after) continue;
                if (before != "-") {
                    if ((File.GetAttributes(path)&FileAttributes.ReadOnly) != 0)
                        throw Error("文件为只读，未覆盖 " + item.Key);
                    if (IsMod(item.Key) && ReadMod(path) == null)
                        throw Error("同名 JAR 不是 SeaLink，已停止安装。");
                    using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)) {}
                }
                rec.Changes.Add(new Change { Rel=item.Key,Before=before,After=after });
                text.Append(before).Append('\t').Append(after).Append('\t').Append(item.Key).Append('\n');
            }
            if (rec.Changes.Count == 0) return false;
            if (Directory.Exists(rec.Directory)) throw Error("备份目录冲突，请重试。");
            Directory.CreateDirectory(rec.Directory);
            for (int i=0; i<rec.Changes.Count; i++) {
                var c=rec.Changes[i];
                Directory.CreateDirectory(Path.GetDirectoryName(At(root,c.Rel)));
                if (c.After == "-") continue;
                Create(rec.Stage(i),plan[c.Rel]);
                if (Digest(rec.Stage(i)) != c.After) throw Error("写入校验失败，未安装 " + c.Rel);
            }
            CheckGame(root);
            Create(At(rec.Directory,"draft.txt"),Encoding.UTF8.GetBytes(text.ToString()));
            File.Move(At(rec.Directory,"draft.txt"), At(rec.Directory,"receipt.txt"));
            try {
                for (int i=0; i<rec.Changes.Count; i++) {
                    var c=rec.Changes[i];
                    string path=At(root,c.Rel);
                    if (Digest(path) != c.Before) throw Error("安装期间文件发生变化 " + c.Rel);
                    if (c.Before != "-") File.Move(path,rec.Original(i));
                    if (c.After != "-") File.Move(rec.Stage(i),path);
                    if (Digest(path) != c.After) throw Error("写入后校验失败 " + c.Rel);
                }
                Create(At(rec.Directory,"complete"), new byte[0]);
                return true;
            } catch (Exception ex) {
                try { Recover(root,rec); }
                catch (Exception recovery) {
                    throw Error("恢复未完成，请检查备份 " + rec.Directory + "。 " + recovery.Message);
                }
                throw Error("操作失败，已恢复原文件。 " + ex.Message);
            }
        }

        public static string Install(string root, Dictionary<string,byte[]> files)
        {
            root=Root(root);
            var plan = new Dictionary<string,byte[]>(CI);
            string jar = null;
            foreach (var item in files) {
                string rel = item.Key.Replace('\\','/');
                if (item.Value == null || item.Value.Length == 0 || plan.ContainsKey(rel)) throw Error("安装资源为空或重复。");
                if (Package.IsMatch(rel)) {
                    if (jar != null) throw Error("每个实例只能安装一个版本。");
                    jar=rel;
                    using (var stream = new MemoryStream(item.Value,false)) {
                        if (Version(stream) != Package.Match(rel).Groups[1].Value)
                            throw Error("SeaLink 模组标识或版本不匹配。");
                    }
                } else if (!Scripts.Contains(rel,CI)) throw Error("安装包包含不支持的目标路径。");
                plan.Add(rel,item.Value);
            }
            if (jar == null || !plan.ContainsKey("SeaLink/main.cjs")) throw Error("模组或必要脚本缺失。");
            using (Lock(root)) {
                bool interrupted;
                Latest(root,out interrupted);
                if (interrupted) throw Error("上次操作中断，请先撤销以恢复原文件。");
                var old = Mods(root);
                if (File.Exists(At(root,jar)) && !old.ContainsKey(jar))
                    throw Error("与其他模组文件重名，已停止安装。");
                foreach (var name in old.Keys)
                    if (!plan.ContainsKey(name)) plan.Add(name,null);
                foreach (var item in plan) {
                    if (IsMod(item.Key)) continue;
                    string path = At(root,item.Key);
                    if (!File.Exists(path) || Digest(path) == Hash(item.Value)) continue;
                    if (item.Key.StartsWith("SeaLink/runtime/",StringComparison.OrdinalIgnoreCase))
                        throw Error("目标位置存在不同版本的运行时。请先备份并移走 SeaLink/runtime，或取消勾选内置运行时。");
                    // Setup 1.0 never installed these names. Do not claim unrelated local scripts.
                    if (CI.Equals(item.Key,"SeaLink/batch.cjs") || CI.Equals(item.Key,"SeaLink/structure.cjs"))
                        throw Error("发现不同的本地脚本。请先备份并移走 / Back up and move the different local script first: " + item.Key);
                    if (!(old.Count != 0 && CI.Equals(item.Key, "SeaLink/main.cjs")) && !KnownScript(path))
                        throw Error("同名文件无法确认为 SeaLink 文件，未覆盖 " + item.Key);
                }
                return Apply(root,plan,"-",null) ? "安装完成。可撤销本次安装。" : "已安装，文件校验一致。";
            }
        }

        public static string Undo(string root)
        {
            root = Root(root);
            using (Lock(root)) {
                bool interrupted;
                var rec = Latest(root,out interrupted);
                if (rec == null) throw Error("没有可撤销的安装记录。");
                if (interrupted) {
                    Recover(root,rec);
                    return "已恢复中断操作之前的文件。";
                }
                var plan = new Dictionary<string,byte[]>(CI);
                for (int i=0; i<rec.Changes.Count; i++) {
                    var c = rec.Changes[i];
                    if (Digest(At(root,c.Rel)) != c.After)
                        throw Error("安装后文件已被修改或移走，为保留你的改动已停止撤销 " + c.Rel);
                    byte[] data = null;
                    if (c.Before != "-") {
                        string bak = rec.Original(i);
                        if (Digest(bak) != c.Before) throw Error("备份校验失败，已停止撤销 " + c.Rel);
                        if (IsMod(c.Rel) && ReadMod(bak) == null) throw Error("备份不是 SeaLink 模组。");
                        data = File.ReadAllBytes(bak);
                        if (Hash(data) != c.Before) throw Error("备份内容已变化。");
                    }
                    plan.Add(c.Rel,data);
                }
                if (plan.Keys.Any(IsMod) && Mods(root).Keys.Any(k=>!plan.ContainsKey(k)))
                    throw Error("检测到安装后新增的 SeaLink 模组，请先检查 mods 目录。");
                Apply(root,plan,rec.Id,rec.Changes.ToDictionary(c=>c.Rel,c=>c.After,CI));
                return "已撤销最近一次安装，保留了个人配置和备份。";
            }
        }
    }
}

