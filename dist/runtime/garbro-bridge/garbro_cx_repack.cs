using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameRes;
using GameRes.Formats.KiriKiri;

namespace TempRepack
{
    internal static class Program
    {
        static string EngineDir = "";

        static Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                var an = new AssemblyName(args.Name);
                string p = Path.Combine(EngineDir, an.Name + ".dll");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
                p = Path.Combine(EngineDir, an.Name + ".exe");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            catch { }
            return null;
        }

        static int Main(string[] args)
        {
            if (args.Length < 4) { Console.WriteLine("args: engine dir out scheme"); return 2; }
            EngineDir = Path.GetFullPath(args[0]);
            AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
            try { return Run(args); }
            catch (Exception ex) { Console.WriteLine("ERROR: " + ex.GetType().FullName + ": " + ex.Message); return 2; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            string src = Path.GetFullPath(args[1]);
            string outFile = Path.GetFullPath(args[2]);
            string schemeName = args[3];
            Environment.CurrentDirectory = EngineDir;
            using (var fs = File.OpenRead(Path.Combine(EngineDir, "GameData", "Formats.dat")))
                FormatCatalog.Instance.DeserializeScheme(fs);
            var opener = (Xp3Opener)FormatCatalog.Instance.ArcFormats.First(a => a.Tag == "XP3");
            var options = (Xp3Options)opener.GetDefaultOptions();
            Console.WriteLine("defaults: version={0} compressIndex={1} compressContents={2} retainDirs={3}", options.Version, options.CompressIndex, options.CompressContents, options.RetainDirs);
            if (!Xp3Opener.KnownSchemes.ContainsKey(schemeName)) { Console.WriteLine("no scheme: " + schemeName); return 2; }
            var scheme = Xp3Opener.KnownSchemes[schemeName];
            Console.WriteLine("scheme type: " + (scheme == null ? "null" : scheme.GetType().FullName));
            options.Scheme = scheme;
            options.RetainDirs = true;
            Environment.CurrentDirectory = src;
            var files = Directory.GetFiles(src, "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            var entries = new List<Entry>();
            foreach (var f in files)
            {
                string rel = f.Substring(src.Length).TrimStart('\\', '/').Replace('\\', '/');
                entries.Add(new Xp3Entry { Name = rel });
            }
            Console.WriteLine("entries: " + entries.Count);
            if (File.Exists(outFile)) File.Delete(outFile);
            using (var outFs = File.Create(outFile))
            {
                opener.Create(outFs, entries, options, null);
            }
            Console.WriteLine("done: " + new FileInfo(outFile).Length + " " + outFile);
            return 0;
        }
    }
}
