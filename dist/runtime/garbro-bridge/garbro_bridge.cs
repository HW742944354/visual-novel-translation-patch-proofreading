// GARbro <-> KrkrXP3 文件管理器的小型桥接程序。
//
// 只调用 GARbro 的 GameRes / ArcFormats 引擎，不启动它的 WPF 界面。
// 输出为 UTF-8 的制表符分隔文本，路径用 Base64 编码，方便 Python 侧无歧义解析。
//
// 用法：
//   garbro_bridge.exe schemes
//   garbro_bridge.exe writable-formats
//   garbro_bridge.exe suggest <archive.xp3>
//   garbro_bridge.exe list <archive.xp3> <scheme>
//   garbro_bridge.exe extract <archive.xp3> <outdir> <scheme> [entries-file]
//   garbro_bridge.exe attempt <archive.xp3> <candidates-file>
//   garbro_bridge.exe repack-xp3 <srcdir> <out.xp3> <scheme> [--flatten] [--no-compress-index] [--compress-contents] [--stage-dir <dir>] [--tmp-out <file>]
//   garbro_bridge.exe repack-arc <tag> <srcdir> <out.arc> [--flatten] [--stage-dir <dir>] [--tmp-out <file>]
//
// <scheme> 是 GARbro 的“游戏标题”（如 Koi ga Saku Koro Sakura Doki）。
// 找不到 GARbro 时，用 --engine <GARbro 目录> 或环境变量 GARBRO_DIR 指定。

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Xp3Entry = GameRes.Formats.KiriKiri.Xp3Entry;
using ArcFile = GameRes.ArcFile;

namespace GarbroBridge
{
    internal static class Program
    {
        private static string EngineDir = "";
        private static string RequestedScheme = "";
        private static string HandlerScheme = "";
        private static bool _handlerInstalled;
        private static bool _gameDataLoaded;

        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                List<string> a = args.ToList();
                int ei = a.IndexOf("--engine");
                if (ei >= 0)
                {
                    if (ei + 1 >= a.Count) { Fail("--engine 后缺少目录"); return 2; }
                    EngineDir = a[ei + 1];
                    a.RemoveRange(ei, 2);
                }
                if (a.Count == 0) { Usage(); return 2; }
                EngineDir = ResolveEngineDir(EngineDir);
                if (EngineDir.Length == 0)
                {
                    Console.WriteLine("ERROR\t找不到 GARbro 引擎目录（GameRes.dll / ArcFormats.dll / GameData\\Formats.dat）");
                    return 2;
                }
                Directory.SetCurrentDirectory(EngineDir);
                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
                return Run(a);
            }
            catch (Exception ex)
            {
                Fail(ex);
                return 2;
            }
        }

        private static void Usage()
        {
            Console.WriteLine("garbro_bridge.exe schemes");
            Console.WriteLine("garbro_bridge.exe writable-formats");
            Console.WriteLine("garbro_bridge.exe suggest <archive>");
            Console.WriteLine("garbro_bridge.exe list <archive> <scheme>");
            Console.WriteLine("garbro_bridge.exe extract <archive> <outdir> <scheme> [entries-file]");
            Console.WriteLine("garbro_bridge.exe attempt <archive> <candidates-file>  自动尝试候选方案（每行一个）");
            Console.WriteLine("garbro_bridge.exe repack-xp3 <srcdir> <out.xp3> <scheme> [--flatten] [--no-compress-index] [--compress-contents] [--stage-dir <dir>] [--tmp-out <file>]");
            Console.WriteLine("garbro_bridge.exe repack-arc <tag> <srcdir> <out.arc> [--flatten] [--stage-dir <dir>] [--tmp-out <file>]");
            Console.WriteLine("可选：--engine <GARbro 目录>，或环境变量 GARBRO_DIR");
        }

        private static void Fail(string message)
        {
            Console.WriteLine("ERROR\t" + Clean(message));
        }

        private static void Fail(Exception ex)
        {
            Exception e = ex;
            while (e.InnerException != null) e = e.InnerException;
            Fail(e.GetType().Name + ": " + e.Message);
        }

        private static string ResolveEngineDir(string explicitDir)
        {
            string env = Environment.GetEnvironmentVariable("GARBRO_DIR");
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new[] {
                explicitDir,
                env,
                Path.Combine(baseDir, "GARbro"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "GARbro")),
                Path.Combine(Directory.GetCurrentDirectory(), "GARbro"),
            };
            foreach (string c in candidates)
            {
                if (string.IsNullOrWhiteSpace(c)) continue;
                string d;
                try { d = Path.GetFullPath(c); } catch { continue; }
                if (File.Exists(Path.Combine(d, "GameRes.dll"))
                    && File.Exists(Path.Combine(d, "ArcFormats.dll"))
                    && File.Exists(Path.Combine(d, "GameData", "Formats.dat")))
                    return d;
            }
            return "";
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                AssemblyName an = new AssemblyName(args.Name);
                string p = Path.Combine(EngineDir, an.Name + ".dll");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
                p = Path.Combine(EngineDir, an.Name + ".exe");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            catch { }
            return null;
        }

        private static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        }

        private static string B64(string s)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
        }

        private static string NormPath(string name)
        {
            return (name ?? "").Replace('\\', '/').TrimStart('/');
        }

        // ---- everything below uses GameRes types; keep it in a separate method
        // ---- so the AssemblyResolve hook is installed before the JIT resolves them.
        private static int Run(List<string> a)
        {
            string cmd = a[0].ToLowerInvariant();
            if (cmd == "schemes") return ListSchemes();
            if (cmd == "writable-formats") return ListWritableFormats();
            if (cmd == "suggest")
            {
                if (a.Count < 2) { Usage(); return 2; }
                return Suggest(a[1]);
            }
            if (cmd == "list")
            {
                if (a.Count < 3) { Usage(); return 2; }
                return List(a[1], a[2]);
            }
            if (cmd == "extract")
            {
                if (a.Count < 4) { Usage(); return 2; }
                return Extract(a[1], a[2], a[3], a.Count > 4 ? a[4] : null);
            }
            if (cmd == "attempt")
            {
                if (a.Count < 3) { Usage(); return 2; }
                return Attempt(a[1], a[2]);
            }
            if (cmd == "repack-xp3")
            {
                if (a.Count < 4) { Usage(); return 2; }
                bool flatten = false, compressIndex = true, compressContents = false;
                string stageDirArg = null, tmpOutArg = null;
                for (int i = 4; i < a.Count; i++)
                {
                    if (a[i] == "--flatten") flatten = true;
                    else if (a[i] == "--no-compress-index") compressIndex = false;
                    else if (a[i] == "--compress-contents") compressContents = true;
                    else if (a[i] == "--stage-dir") { if (i + 1 >= a.Count) { Fail("--stage-dir 缺少目录"); return 2; } stageDirArg = a[++i]; }
                    else if (a[i] == "--tmp-out") { if (i + 1 >= a.Count) { Fail("--tmp-out 缺少路径"); return 2; } tmpOutArg = a[++i]; }
                    else { Fail("未知参数: " + a[i]); return 2; }
                }
                return RepackXp3(a[1], a[2], a[3], flatten, compressIndex, compressContents, stageDirArg, tmpOutArg);
            }
            if (cmd == "repack-arc")
            {
                if (a.Count < 4) { Usage(); return 2; }
                bool flatten = false;
                string stageDirArg = null, tmpOutArg = null;
                for (int i = 4; i < a.Count; i++)
                {
                    if (a[i] == "--flatten") flatten = true;
                    else if (a[i] == "--stage-dir") { if (i + 1 >= a.Count) { Fail("--stage-dir 缺少目录"); return 2; } stageDirArg = a[++i]; }
                    else if (a[i] == "--tmp-out") { if (i + 1 >= a.Count) { Fail("--tmp-out 缺少路径"); return 2; } tmpOutArg = a[++i]; }
                    else { Fail("未知参数: " + a[i]); return 2; }
                }
                return RepackArc(a[1], a[2], a[3], flatten, stageDirArg, tmpOutArg);
            }
            Usage();
            return 2;
        }

        private static void LoadGameData()
        {
            if (_gameDataLoaded) return;
            using (var s = File.OpenRead(Path.Combine(EngineDir, "GameData", "Formats.dat")))
            {
                GameRes.FormatCatalog.Instance.DeserializeScheme(s);
            }
            _gameDataLoaded = true;
        }

        private static int ListSchemes()
        {
            LoadGameData();
            var known = GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes;
            var noCrypt = GameRes.Formats.KiriKiri.Xp3Opener.NoCryptTitles;
            var rows = new List<KeyValuePair<string, string>>();
            foreach (var kv in known)
                rows.Add(new KeyValuePair<string, string>(kv.Key, kv.Value == null ? "null" : kv.Value.GetType().Name));
            int nNoCrypt = 0;
            foreach (var t in noCrypt)
            {
                if (!known.ContainsKey(t))
                {
                    rows.Add(new KeyValuePair<string, string>(t, "NoCryptAlgorithm"));
                    nNoCrypt++;
                }
            }
            rows.Sort((x, y) => string.Compare(x.Key, y.Key, StringComparison.OrdinalIgnoreCase));
            var types = new HashSet<string>();
            foreach (var r in rows) types.Add(r.Value);
            foreach (var r in rows)
                Console.WriteLine("SCHEME\t" + Clean(r.Key) + "\t" + Clean(r.Value));
            Console.WriteLine("COUNT\t" + known.Count + "\t" + nNoCrypt + "\t" + types.Count);
            return 0;
        }

        private static int Suggest(string archive)
        {
            LoadGameData();
            string full = Path.GetFullPath(archive);
            string title = GameRes.FormatCatalog.Instance.LookupGame(full);
            if (string.IsNullOrEmpty(title))
                title = GameRes.FormatCatalog.Instance.LookupGame(full, @"..\*.exe");
            if (string.IsNullOrEmpty(title))
            {
                Console.WriteLine("NONE");
                return 0;
            }
            var known = GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes;
            var noCrypt = GameRes.Formats.KiriKiri.Xp3Opener.NoCryptTitles;
            string type = "";
            if (known.ContainsKey(title)) type = known[title] == null ? "null" : known[title].GetType().Name;
            else if (noCrypt.Contains(title)) type = "NoCryptAlgorithm";
            Console.WriteLine("SUGGEST\t" + Clean(title) + "\t" + Clean(type));
            return 0;
        }

        private static void OnParametersRequest(object sender, GameRes.ParametersRequestEventArgs e)
        {
            e.InputResult = true;
            var opt = new GameRes.Formats.KiriKiri.Xp3Options();
            opt.Scheme = GameRes.Formats.KiriKiri.Xp3Opener.GetScheme(RequestedScheme);
            e.Options = opt;
            HandlerScheme = RequestedScheme;
        }

        private static GameRes.ArcFile OpenArchive(string archive, string scheme)
        {
            LoadGameData();
            RequestedScheme = scheme ?? "";
            HandlerScheme = "";
            var known = GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes;
            var noCrypt = GameRes.Formats.KiriKiri.Xp3Opener.NoCryptTitles;
            if (RequestedScheme.Length > 0 && !known.ContainsKey(RequestedScheme) && !noCrypt.Contains(RequestedScheme))
                throw new ArgumentException("未知的 GARbro 加密方案: " + RequestedScheme);
            if (!_handlerInstalled)
            {
                GameRes.FormatCatalog.Instance.ParametersRequest += OnParametersRequest;
                _handlerInstalled = true;
            }
            if (!File.Exists(archive)) throw new FileNotFoundException("找不到归档", archive);
            GameRes.VFS.ChDir(archive);
            var fs = GameRes.VFS.Top as GameRes.ArchiveFileSystem;
            if (fs == null || fs.Source == null) throw new InvalidDataException("GARbro 未能识别这个归档");
            return fs.Source;
        }

        // Close the archive opened by OpenArchive and drop GARbro's last-visited
        // archive cache so the next candidate is parsed with a different cipher.
        private static void ResetVfs()
        {
            try
            {
                for (int i = 0; i < 32 && GameRes.VFS.Count > 1; i++)
                    GameRes.VFS.ChDir("..");
                GameRes.VFS.Flush();
            }
            catch { }
        }

        // ---- auto probe -------------------------------------------------
        // These helpers only read a few small members.  A wrong cipher either
        // throws while reading, produces nonsense, or fails the magic-number /
        // text plausibility check below.  A scheme that reads several known
        // file types cleanly is a very strong candidate.
        private static readonly string[] TextExts = {
            "txt", "ks", "tjs", "json", "csv", "xml", "ini", "cfg", "conf",
            "md", "log", "yaml", "yml", "html", "htm", "asd", "rpy"
        };
        private static readonly HashSet<string> TextExtSet = new HashSet<string>(TextExts, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> ImageExtSet = new HashSet<string>(
            new[] { "png", "jpg", "jpeg", "bmp", "gif", "webp", "tga", "dds", "psd", "ico" }, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> AudioExtSet = new HashSet<string>(
            new[] { "ogg", "wav", "mp3", "flac", "opus", "m4a", "avi", "mp4", "mkv", "webm" }, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> FontExtSet = new HashSet<string>(
            new[] { "ttf", "otf", "ttc" }, StringComparer.OrdinalIgnoreCase);

        private static string ExtOf(string name)
        {
            string p = NormPath(name);
            int slash = p.LastIndexOf('/');
            if (slash >= 0) p = p.Substring(slash + 1);
            int dot = p.LastIndexOf('.');
            if (dot < 0 || dot == p.Length - 1) return "";
            return p.Substring(dot + 1).ToLowerInvariant();
        }

        private static bool StartsWith(byte[] data, params byte[] sig)
        {
            if (data.Length < sig.Length) return false;
            for (int i = 0; i < sig.Length; i++) if (data[i] != sig[i]) return false;
            return true;
        }

        private static bool AsciiAt(byte[] data, int offset, string text)
        {
            if (data.Length < offset + text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (data[offset + i] != (byte)text[i]) return false;
            return true;
        }

        // Returns +1 for passed magic, -1 for bad magic, 0 unknown/not applicable.
        private static int MagicVerdict(byte[] data, string ext)
        {
            switch (ext)
            {
                case "png": return StartsWith(data, 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a) ? 1 : -1;
                case "jpg": case "jpeg": return StartsWith(data, 0xff, 0xd8, 0xff) ? 1 : -1;
                case "bmp": return StartsWith(data, 0x42, 0x4d) ? 1 : -1;
                case "gif": return (AsciiAt(data, 0, "GIF87a") || AsciiAt(data, 0, "GIF89a")) ? 1 : -1;
                case "webp": return (AsciiAt(data, 0, "RIFF") && AsciiAt(data, 8, "WEBP")) ? 1 : -1;
                case "wav": return (AsciiAt(data, 0, "RIFF") && AsciiAt(data, 8, "WAVE")) ? 1 : -1;
                case "avi": return (AsciiAt(data, 0, "RIFF") && AsciiAt(data, 8, "AVI ")) ? 1 : -1;
                case "ogg": case "opus": return AsciiAt(data, 0, "OggS") ? 1 : -1;
                case "flac": return AsciiAt(data, 0, "fLaC") ? 1 : -1;
                case "mp3": return (AsciiAt(data, 0, "ID3") || (data.Length >= 2 && data[0] == 0xff && (data[1] & 0xe0) == 0xe0)) ? 1 : -1;
                case "mp4": case "m4a": case "mkv": case "webm": case "mov":
                    return (data.Length >= 12 && AsciiAt(data, 4, "ftyp")) ? 1 : -1;
                case "zip": return StartsWith(data, 0x50, 0x4b, 0x03, 0x04) ? 1 : -1;
                case "psd": return StartsWith(data, 0x38, 0x42, 0x50, 0x53) ? 1 : -1;
                case "dds": return AsciiAt(data, 0, "DDS ") ? 1 : -1;
                case "ico": return StartsWith(data, 0x00, 0x00, 0x01, 0x00) ? 1 : -1;
                case "ttf": return (StartsWith(data, 0x00, 0x01, 0x00, 0x00) || AsciiAt(data, 0, "OTTO") || AsciiAt(data, 0, "true")) ? 1 : -1;
                case "otf": case "ttc": return (AsciiAt(data, 0, "OTTO") || AsciiAt(data, 0, "ttcf")) ? 1 : -1;
                default: return 0;
            }
        }

        private static int CountControls(string s)
        {
            int n = 0;
            foreach (char c in s)
                if (c < 0x20 && c != '\r' && c != '\n' && c != '\t') n++;
            return n;
        }

        private static bool LooksText(byte[] data, int n)
        {
            if (n < 8) return false;
            if (n >= 3 && data[0] == 0xef && data[1] == 0xbb && data[2] == 0xbf) return true;
            int zeros = 0;
            for (int i = 0; i < n; i++) if (data[i] == 0) zeros++;
            if (zeros > n / 8)
            {
                // UTF-16 (LE/BE): every other byte should be zero for ASCII text.
                int oddZero = 0, evenZero = 0;
                for (int i = 0; i < n; i += 2)
                {
                    if (i + 1 < n) { if (data[i] == 0) evenZero++; if (data[i + 1] == 0) oddZero++; }
                }
                if (Math.Max(oddZero, evenZero) < (n / 2) * 0.6) return false;
                try
                {
                    string text = (oddZero > evenZero)
                        ? Encoding.Unicode.GetString(data, 0, n)
                        : Encoding.BigEndianUnicode.GetString(data, 0, n);
                    return CountControls(text) <= Math.Max(2, text.Length / 20);
                }
                catch { return false; }
            }
            string u;
            try { u = new UTF8Encoding(false, true).GetString(data, 0, n); }
            catch { return false; }
            if (CountControls(u) > Math.Max(2, u.Length / 20)) return false;
            int replacement = 0;
            foreach (char c in u) if (c == '\ufffd') replacement++;
            return replacement <= u.Length / 50;
        }

        // Read at most a few small entries, return an evidence score and detail.
        private static int ScoreScheme(GameRes.ArcFile arc, out string detail, out bool recognized)
        {
            recognized = true;
            detail = "";
            var all = new List<Xp3Entry>();
            foreach (var e in arc.Dir) { var xe = e as Xp3Entry; if (xe != null) all.Add(xe); }
            if (all.Count == 0) { detail = "归档为空"; return 0; }
            // Prefer small entries from different categories to avoid reading assets.
            var chosen = new List<Xp3Entry>();
            string[] cats = { "text", "image", "audio", "font", "other" };
            foreach (string cat in cats)
            {
                foreach (var xe in all.OrderBy(x => x.UnpackedSize))
                {
                    if (chosen.Contains(xe)) continue;
                    if (xe.UnpackedSize < 16 || xe.UnpackedSize > 4 * 1024 * 1024) continue;
                    if (SafeRelative(xe.Name) == null) continue;
                    string ext = ExtOf(xe.Name);
                    string c = TextExtSet.Contains(ext) ? "text"
                        : ImageExtSet.Contains(ext) ? "image"
                        : AudioExtSet.Contains(ext) ? "audio"
                        : FontExtSet.Contains(ext) ? "font" : "other";
                    if (c != cat) continue;
                    chosen.Add(xe);
                    break;
                }
                if (chosen.Count >= 5) break;
            }
            if (chosen.Count == 0) { detail = "无适合探测的小文件"; return 0; }

            int total = 0, strong = 0, hardFail = 0, reads = 0;
            var bits = new List<string>();
            foreach (var xe in chosen)
            {
                string ext = ExtOf(xe.Name);
                byte[] buf = new byte[(int)Math.Min((uint)65536, xe.UnpackedSize)];
                int got = 0;
                try
                {
                    using (Stream s = arc.OpenEntry(xe))
                    {
                        int n;
                        while (got < buf.Length && (n = s.Read(buf, got, buf.Length - got)) > 0) got += n;
                    }
                }
                catch (Exception ex)
                {
                    hardFail++;
                    bits.Add(ext + ":ERR");
                    if (bits.Count >= 6) break;
                    continue;
                }
                if (got <= 0) { hardFail++; bits.Add(ext + ":empty"); continue; }
                reads++;
                int magic = MagicVerdict(buf, ext);
                if (magic > 0) { strong++; total += 10; bits.Add(ext + ":magic"); }
                else if (magic < 0)
                {
                    hardFail++;
                    total -= 8;
                    bits.Add(ext + ":badmagic");
                }
                else if (LooksText(buf, got)) { strong++; total += 7; bits.Add(ext + ":text"); }
                else { total += 1; bits.Add(ext + ":bin"); }
            }
            detail = string.Join(",", bits.ToArray());
            if (hardFail > 0) total -= hardFail * 3;
            if (strong == 0) total = Math.Min(total, 0);
            return total;
        }

        private static int Attempt(string archive, string candidatesFile)
        {
            if (!File.Exists(archive)) { Fail("找不到归档: " + archive); return 2; }
            if (!File.Exists(candidatesFile)) { Fail("找不到候选方案文件: " + candidatesFile); return 2; }
            LoadGameData();
            var candidates = new List<string>();
            foreach (string line in File.ReadAllLines(candidatesFile, Encoding.UTF8))
            {
                string t = line.Trim();
                if (t.Length > 0 && !t.StartsWith("#")) candidates.Add(t);
            }
            if (candidates.Count == 0) { Console.WriteLine("ERROR\t候选方案为空"); return 2; }
            Console.WriteLine("ATTEMPT_START\t" + candidates.Count + "\t" + B64(archive));
            int recognized = 0, readable = 0;
            string best = null;
            int bestScore = -1000000;
            for (int i = 0; i < candidates.Count; i++)
            {
                string scheme = candidates[i];
                int score = -1000000;
                string detail = "";
                bool rec = false;
                bool validName = GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes.ContainsKey(scheme)
                    || GameRes.Formats.KiriKiri.Xp3Opener.NoCryptTitles.Contains(scheme);
                if (!validName) { detail = "未知方案名"; }
                else
                {
                    try { var arc = OpenArchive(archive, scheme); rec = true; recognized++; score = ScoreScheme(arc, out detail, out rec); }
                    catch (Exception ex) { Exception inn = ex; while (inn.InnerException != null) inn = inn.InnerException; detail = inn.GetType().Name + ": " + Clean(inn.Message); }
                    finally { ResetVfs(); }
                }
                if (score > 0) readable++;
                Console.WriteLine("PROBE\t" + i + "\t" + score + "\t" + (rec ? "1" : "0") + "\t" + B64(scheme) + "\t" + Clean(detail));
                if (score > bestScore) { bestScore = score; best = scheme; }
                // Strong evidence: at least 2 independent valid files / a magic match.
                if (score >= 15)
                {
                    Console.WriteLine("STOPPED\t" + (i + 1) + "\t" + candidates.Count);
                    break;
                }
            }
            if (bestScore > 0) Console.WriteLine("BEST\t" + bestScore + "\t" + B64(best));
            else Console.WriteLine("BEST\t0\t");
            Console.WriteLine("DONE\t" + candidates.Count + "\t" + recognized + "\t" + readable);
            return 0;
        }

        private static int List(string archive, string scheme)
        {
            var arc = OpenArchive(archive, scheme);
            var entries = arc.Dir.OrderBy(e => e.Offset).ToList();
            long totalU = 0, totalC = 0;
            int nEnc = 0;
            foreach (var e in entries)
            {
                var pe = e as GameRes.PackedEntry;
                long u = pe != null ? pe.UnpackedSize : e.Size;
                long c = e.Size;
                bool enc = (e is GameRes.Formats.KiriKiri.Xp3Entry) && ((GameRes.Formats.KiriKiri.Xp3Entry)e).IsEncrypted;
                totalU += u; totalC += c; if (enc) nEnc++;
            }
            Console.WriteLine("INFO\t" + Clean(HandlerScheme.Length > 0 ? HandlerScheme : "auto") + "\t" + entries.Count + "\t" + totalU + "\t" + totalC + "\t" + nEnc);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var pe = e as GameRes.PackedEntry;
                long u = pe != null ? pe.UnpackedSize : e.Size;
                long c = e.Size;
                bool enc = (e is GameRes.Formats.KiriKiri.Xp3Entry) && ((GameRes.Formats.KiriKiri.Xp3Entry)e).IsEncrypted;
                Console.WriteLine("ENTRY\t" + i + "\t" + u + "\t" + c + "\t" + (enc ? "1" : "0") + "\t" + B64(NormPath(e.Name)));
            }
            Console.WriteLine("RESULT\t" + entries.Count);
            return 0;
        }

        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private static bool IsReservedDeviceName(string part)
        {
            int dot = part.IndexOf('.');
            string stem = (dot >= 0 ? part.Substring(0, dot) : part).TrimEnd(' ');
            return ReservedDeviceNames.Contains(stem);
        }

        // Returns a safe relative path using '/' separators, or null if the entry name is unsafe.
        private static string SafeRelative(string name)
        {
            string p = NormPath(name);
            if (p.Length == 0) return null;
            if (p.StartsWith("/") || Path.IsPathRooted(p) || p.Contains(":")) return null;
            var parts = p.Split('/');
            foreach (string part in parts)
            {
                if (part.Length == 0 || part == "." || part == "..") return null;
                if (part.Length > 240) return null;
                if (part.TrimEnd(' ', '.') != part) return null;
                if (part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                if (IsReservedDeviceName(part)) return null;
            }
            return string.Join("/", parts);
        }

        private static int Extract(string archive, string outDir, string scheme, string entriesFile)
        {
            var arc = OpenArchive(archive, scheme);
            var entries = arc.Dir.OrderBy(e => e.Offset).ToList();
            HashSet<string> wanted = null;
            if (!string.IsNullOrEmpty(entriesFile))
            {
                wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(entriesFile, Encoding.UTF8))
                {
                    string t = line.TrimEnd('\r', '\n');
                    if (t.Length > 0) wanted.Add(NormPath(t));
                }
            }
            Directory.CreateDirectory(outDir);
            string outRoot = Path.GetFullPath(outDir);
            int ok = 0, failed = 0, skipped = 0;
            long bytes = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                string name = NormPath(e.Name);
                if (wanted != null && !wanted.Contains(name)) continue;
                string rel = SafeRelative(name);
                if (rel == null)
                {
                    skipped++;
                    Console.WriteLine("SKIP\t" + i + "\t" + B64(name) + "\t不安全的归档路径");
                    continue;
                }
                string dest = Path.Combine(outRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                try
                {
                    string parent = Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    using (Stream input = arc.OpenEntry(e))
                    using (var output = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[131072];
                        int n;
                        while ((n = input.Read(buf, 0, buf.Length)) > 0)
                        {
                            output.Write(buf, 0, n);
                            bytes += n;
                        }
                    }
                    ok++;
                    Console.WriteLine("EXTRACT\t" + i + "\t" + B64(rel) + "\t" + new FileInfo(dest).Length);
                }
                catch (Exception ex)
                {
                    failed++;
                    Exception inn = ex;
                    while (inn.InnerException != null) inn = inn.InnerException;
                    Console.WriteLine("ERROR\t" + i + "\t" + B64(name) + "\t" + Clean(inn.GetType().Name + ": " + inn.Message));
                }
            }
            if (wanted != null)
            {
                HashSet<string> got = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in entries) got.Add(NormPath(e.Name));
                foreach (string w in wanted) if (!got.Contains(w)) Console.WriteLine("MISSING\t" + B64(w));
            }
            Console.WriteLine("RESULT\t" + ok + "\t" + failed + "\t" + skipped + "\t" + bytes);
            return failed > 0 ? 1 : 0;
        }

        // ---- repack support (all GARbro writable formats & XP3 schemes) ----
        private const long MaxRepackEntryBytes = 128L * 1024 * 1024;
        private const long MaxRepackTotalBytes = 2L * 1024 * 1024 * 1024;
        private const int MaxRepackFiles = 200000;
        private const int MaxRepackDirs = 50000;
        private static readonly HashSet<string> UnsupportedXp3RepackTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "ChainReactionCrypt", "ChocolatCrypt", "HachukanoCrypt", "SisMikoCrypt", "XanaduCrypt",
            "HxCrypt", "HxCryptLite", "NinkiSeiyuuCrypt"
        };

        private static string FormatParamRequirement(string tag)
        {
            if (string.Equals(tag, "AMI", StringComparison.OrdinalIgnoreCase))
                return "仅支持特定 AMI 图像资源打包，不支持任意目录";
            if (string.Equals(tag, "NPK", StringComparison.OrdinalIgnoreCase))
                return "需要指定游戏专用加密方案";
            if (string.Equals(tag, "YPF", StringComparison.OrdinalIgnoreCase))
                return "需要提供游戏专用密钥";
            return "";
        }

        private static int ListWritableFormats()
        {
            LoadGameData();
            var list = new List<GameRes.ArchiveFormat>();
            foreach (var af in GameRes.FormatCatalog.Instance.ArcFormats)
            {
                if (!af.CanWrite) continue;
                var m = af.GetType().GetMethod("Create", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (m == null) continue;
                list.Add(af);
            }
            list.Sort((x, y) => string.Compare(x.Tag, y.Tag, StringComparison.OrdinalIgnoreCase));
            foreach (var af in list)
            {
                string exts = af.Extensions == null ? "" : string.Join(",", af.Extensions.ToArray());
                string note = FormatParamRequirement(af.Tag);
                string req = note.Length > 0 ? "1" : "0";
                Console.WriteLine("FORMAT\t" + Clean(af.Tag) + "\t" + Clean(exts) + "\t" + req + "\t" + Clean(note));
            }
            Console.WriteLine("COUNT\t" + list.Count);
            return 0;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        private static string CanonicalPath(string path)
        {
            string full = Path.GetFullPath(path);
            try
            {
                var tail = new Stack<string>();
                string cur = full;
                while (!string.IsNullOrEmpty(cur) && !Directory.Exists(cur) && !File.Exists(cur))
                {
                    string leaf = Path.GetFileName(cur);
                    string parent = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase)) break;
                    tail.Push(leaf);
                    cur = parent;
                }
                string expanded = cur;
                if (Directory.Exists(cur) || File.Exists(cur))
                {
                    uint need = GetLongPathNameW(cur, null, 0);
                    if (need > 0 && need < 32768)
                    {
                        var sb = new StringBuilder((int)need + 2);
                        uint got = GetLongPathNameW(cur, sb, (uint)sb.Capacity);
                        if (got > 0 && got < sb.Capacity) expanded = sb.ToString();
                    }
                }
                while (tail.Count > 0) expanded = Path.Combine(expanded, tail.Pop());
                return Path.GetFullPath(expanded);
            }
            catch
            {
                return full;
            }
        }

        private static void RejectReparse(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string[] checks = new[] { Path.GetFullPath(path), CanonicalPath(path) };
            foreach (string start in checks)
            {
                string cur = start;
                while (!string.IsNullOrEmpty(cur))
                {
                    if (Directory.Exists(cur) || File.Exists(cur))
                    {
                        if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0)
                            throw new IOException("拒绝访问重解析点/符号链接: " + cur);
                    }
                    string parent = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase)) break;
                    cur = parent;
                }
            }
        }

        private static bool IsUnderDir(string path, string rootDir)
        {
            string p = CanonicalPath(path);
            string r = CanonicalPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveStageDir(string stageDirArg, string srcRoot)
        {
            string chosen = string.IsNullOrWhiteSpace(stageDirArg)
                ? Path.Combine(Path.GetTempPath(), "vnt-stage-" + Guid.NewGuid().ToString("N"))
                : CanonicalPath(stageDirArg);
            RejectReparse(chosen);
            if (string.Equals(chosen.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    srcRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
                || IsUnderDir(chosen, srcRoot))
                throw new IOException("暂存目录不能位于源打包目录内: " + chosen);
            if (File.Exists(chosen) || Directory.Exists(chosen))
                throw new IOException("暂存目录已存在，拒绝复用: " + chosen);
            return chosen;
        }

        private static string ResolveTmpOut(string tmpOutArg, string outFull)
        {
            string chosen = string.IsNullOrWhiteSpace(tmpOutArg)
                ? outFull + "." + Guid.NewGuid().ToString("N") + ".tmp"
                : CanonicalPath(tmpOutArg);
            RejectReparse(chosen);
            string outParent = CanonicalPath(Path.GetDirectoryName(outFull));
            string tmpParent = CanonicalPath(Path.GetDirectoryName(chosen));
            if (!string.Equals(outParent, tmpParent, StringComparison.OrdinalIgnoreCase))
                throw new IOException("临时输出文件必须与目标归档位于同一目录: " + chosen);
            if (!chosen.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                throw new IOException("临时输出文件必须以 .tmp 结尾: " + chosen);
            if (File.Exists(chosen) || Directory.Exists(chosen))
                throw new IOException("临时输出文件已存在，拒绝覆盖: " + chosen);
            return chosen;
        }

        private static List<KeyValuePair<string, string>> CollectAndValidateRepackInputs(string srcRoot, string outFull, bool flatten)
        {
            RejectReparse(srcRoot);
            if (!Directory.Exists(srcRoot)) throw new DirectoryNotFoundException("源打包目录不存在: " + srcRoot);
            RejectReparse(outFull);
            if (IsUnderDir(outFull, srcRoot)) throw new IOException("输出归档不能位于源打包目录内");
            if (Directory.Exists(outFull)) throw new IOException("输出路径是已存在的目录，请指定新文件名: " + outFull);
            if (File.Exists(outFull)) throw new IOException("输出文件已存在，请指定新文件名: " + outFull);
            var files = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(srcRoot);
            int dirCount = 0;
            long total = 0;
            while (stack.Count > 0)
            {
                string cur = stack.Pop();
                dirCount++;
                if (dirCount > MaxRepackDirs) throw new IOException("子目录数量超过上限 " + MaxRepackDirs);
                if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("拒绝遍历链接目录: " + cur);
                foreach (string d in Directory.EnumerateDirectories(cur))
                {
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("拒绝遍历链接目录: " + d);
                    stack.Push(d);
                    if (dirCount + stack.Count > MaxRepackDirs) throw new IOException("子目录数量超过上限 " + MaxRepackDirs);
                }
                foreach (string fp in Directory.EnumerateFiles(cur))
                {
                    if ((File.GetAttributes(fp) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("拒绝打包链接文件: " + fp);
                    string rel = fp.Substring(srcRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
                    string entryName = flatten ? Path.GetFileName(rel) : rel;
                    string safe = SafeRelative(entryName);
                    if (safe == null) throw new IOException("条目路径不安全，拒绝打包: " + entryName);
                    if (!seen.Add(safe)) throw new IOException("存在重名打包条目: " + safe);
                    long len = new FileInfo(fp).Length;
                    if (len > MaxRepackEntryBytes) throw new IOException("单个文件超过 128 MB: " + rel);
                    total += len;
                    if (total > MaxRepackTotalBytes) throw new IOException("总打包体积超过 2 GB");
                    files.Add(new KeyValuePair<string, string>(fp, safe));
                    if (files.Count > MaxRepackFiles) throw new IOException("打包文件数量超过上限 " + MaxRepackFiles);
                }
            }
            if (files.Count == 0) throw new IOException("源目录为空，没有可打包的文件");
            files.Sort((x, y) => String.Compare(x.Value, y.Value, StringComparison.OrdinalIgnoreCase));
            return files;
        }

        private static string PrepareWorkDir(string srcRoot, List<KeyValuePair<string, string>> items, string stageDirArg, out string tempStageDir)
        {
            tempStageDir = ResolveStageDir(stageDirArg, srcRoot);
            Directory.CreateDirectory(tempStageDir);
            long totalCopied = 0;
            byte[] buf = new byte[131072];
            foreach (var kv in items)
            {
                RejectReparse(kv.Key);
                string dest = Path.Combine(tempStageDir, kv.Value.Replace('/', Path.DirectorySeparatorChar));
                string destParent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(destParent)) Directory.CreateDirectory(destParent);
                long fileCopied = 0;
                using (var inFs = new FileStream(kv.Key, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var outFs = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    int n;
                    while ((n = inFs.Read(buf, 0, buf.Length)) > 0)
                    {
                        fileCopied += n;
                        totalCopied += n;
                        if (fileCopied > MaxRepackEntryBytes)
                            throw new IOException("文件在复制打包前超过 128 MB: " + kv.Value);
                        if (totalCopied > MaxRepackTotalBytes)
                            throw new IOException("总打包体积在复制时超过 2 GB");
                        outFs.Write(buf, 0, n);
                    }
                }
                if ((File.GetAttributes(dest) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("暂存文件异常为链接: " + kv.Value);
            }
            return tempStageDir;
        }

        private static int RepackXp3(string srcDir, string outXp3, string scheme, bool flatten, bool compressIndex, bool compressContents, string stageDirArg, string tmpOutArg)
        {
            LoadGameData();
            string srcRoot = CanonicalPath(srcDir);
            string outFull = CanonicalPath(outXp3);
            var items = CollectAndValidateRepackInputs(srcRoot, outFull, flatten);
            foreach (var kv in items)
            {
                if (Encoding.Unicode.GetBytes(kv.Value).Length / 2 > ushort.MaxValue)
                    throw new IOException("路径长度超过 XP3 限制: " + kv.Value);
            }
            string reqScheme = (scheme ?? "").Trim();
            GameRes.Formats.KiriKiri.Xp3Opener opener = (GameRes.Formats.KiriKiri.Xp3Opener)GameRes.FormatCatalog.Instance.ArcFormats.First(a => a.Tag == "XP3");
            var options = (GameRes.Formats.KiriKiri.Xp3Options)opener.GetDefaultOptions();
            if (reqScheme.Length == 0 || string.Equals(reqScheme, "none", StringComparison.OrdinalIgnoreCase))
            {
                options.Scheme = new GameRes.Formats.KiriKiri.NoCrypt();
            }
            else if (GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes.ContainsKey(reqScheme))
            {
                options.Scheme = GameRes.Formats.KiriKiri.Xp3Opener.KnownSchemes[reqScheme];
                string schemeType = options.Scheme == null ? "null" : options.Scheme.GetType().Name;
                if (UnsupportedXp3RepackTypes.Contains(schemeType))
                    throw new NotSupportedException("加密方式 " + schemeType + " 在 GARbro 上游未实现 Encrypt，暂不支持重打包");
            }
            else if (GameRes.Formats.KiriKiri.Xp3Opener.NoCryptTitles.Contains(reqScheme))
            {
                options.Scheme = new GameRes.Formats.KiriKiri.NoCrypt();
            }
            else
            {
                throw new ArgumentException("未知的 GARbro XP3 加密方案: " + reqScheme);
            }
            options.RetainDirs = !flatten;
            options.CompressIndex = compressIndex;
            options.CompressContents = compressContents;

            string outParent = Path.GetDirectoryName(outFull);
            if (!string.IsNullOrEmpty(outParent)) Directory.CreateDirectory(outParent);
            string tmpOut = ResolveTmpOut(tmpOutArg, outFull);
            string tempStage = null;
            string prevCwd = Environment.CurrentDirectory;
            bool moved = false;
            try
            {
                string workDir = PrepareWorkDir(srcRoot, items, stageDirArg, out tempStage);
                Environment.CurrentDirectory = workDir;
                var entries = new List<GameRes.Entry>(items.Count);
                foreach (var kv in items)
                    entries.Add(new Xp3Entry { Name = kv.Value });
                using (var outFs = new FileStream(tmpOut, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    opener.Create(outFs, entries, options, null);
                long size = new FileInfo(tmpOut).Length;
                File.Move(tmpOut, outFull);
                moved = true;
                Console.WriteLine("DONE\t" + size + "\t" + entries.Count + "\t" + B64(outFull));
                return 0;
            }
            finally
            {
                try { Environment.CurrentDirectory = prevCwd; } catch (Exception ce) { Console.Error.WriteLine("WARN\t恢复工作目录失败: " + Clean(ce.Message)); }
                if (!moved) { try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch (Exception te) { Console.Error.WriteLine("WARN\t清理临时文件失败: " + Clean(te.Message)); } }
                if (tempStage != null) { try { if (Directory.Exists(tempStage)) Directory.Delete(tempStage, true); } catch (Exception se) { Console.Error.WriteLine("WARN\t清理暂存目录失败: " + Clean(se.Message)); } }
            }
        }

        private static int RepackArc(string tag, string srcDir, string outArc, bool flatten, string stageDirArg, string tmpOutArg)
        {
            LoadGameData();
            string reqTag = (tag ?? "").Trim();
            if (reqTag.Length == 0) throw new ArgumentException("归档格式标签不能为空");
            if (string.Equals(reqTag, "XP3", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("XP3 请使用 repack-xp3 命令以支持方案与选项校验");
            string paramNote = FormatParamRequirement(reqTag);
            if (paramNote.Length > 0)
                throw new NotSupportedException(reqTag + " 暂不支持无参数直接打包（" + paramNote + "）");
            GameRes.ArchiveFormat fmt = null;
            foreach (var af in GameRes.FormatCatalog.Instance.ArcFormats)
            {
                if (!af.CanWrite) continue;
                if (!string.Equals(af.Tag, reqTag, StringComparison.OrdinalIgnoreCase)) continue;
                var m = af.GetType().GetMethod("Create", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (m != null) { fmt = af; break; }
            }
            if (fmt == null) throw new NotSupportedException("GARbro 不支持创建该归档格式: " + reqTag);
            string srcRoot = CanonicalPath(srcDir);
            string outFull = CanonicalPath(outArc);
            var items = CollectAndValidateRepackInputs(srcRoot, outFull, flatten);
            string outParent = Path.GetDirectoryName(outFull);
            if (!string.IsNullOrEmpty(outParent)) Directory.CreateDirectory(outParent);
            string tmpOut = ResolveTmpOut(tmpOutArg, outFull);
            string tempStage = null;
            string prevCwd = Environment.CurrentDirectory;
            bool moved = false;
            try
            {
                string workDir = PrepareWorkDir(srcRoot, items, stageDirArg, out tempStage);
                Environment.CurrentDirectory = workDir;
                var options = fmt.GetDefaultOptions();
                var entries = new List<GameRes.Entry>(items.Count);
                foreach (var kv in items)
                    entries.Add(new GameRes.Entry { Name = kv.Value });
                using (var outFs = new FileStream(tmpOut, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    fmt.Create(outFs, entries, options, null);
                long size = new FileInfo(tmpOut).Length;
                File.Move(tmpOut, outFull);
                moved = true;
                Console.WriteLine("DONE\t" + size + "\t" + entries.Count + "\t" + B64(outFull));
                return 0;
            }
            finally
            {
                try { Environment.CurrentDirectory = prevCwd; } catch (Exception ce) { Console.Error.WriteLine("WARN\t恢复工作目录失败: " + Clean(ce.Message)); }
                if (!moved) { try { if (File.Exists(tmpOut)) File.Delete(tmpOut); } catch (Exception te) { Console.Error.WriteLine("WARN\t清理临时文件失败: " + Clean(te.Message)); } }
                if (tempStage != null) { try { if (Directory.Exists(tempStage)) Directory.Delete(tempStage, true); } catch (Exception se) { Console.Error.WriteLine("WARN\t清理暂存目录失败: " + Clean(se.Message)); } }
            }
        }
    }
}
