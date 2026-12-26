using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace ReeLou.RogueTraderInstaller {
    // Read-only Steam discovery. No installer operations or network access.
    internal static class SteamDiscovery {
        public const string AppId = "2186680";
        public const string ExpectedBuild = "27628873";
        static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
        public sealed class Game {
            public string Root, Library, Build, Version, Depot;
            public bool FullyInstalled;
            public bool Compatible { get { return FullyInstalled && Build == ExpectedBuild && Version == "1.7.2.2549" && Depot == "7295965855754149972"; } }
        }
        sealed class Vdf {
            readonly string text; int i;
            Vdf(string s) { text=s; }
            void Space() {
                while(i<text.Length) {
                    if(Char.IsWhiteSpace(text[i])) {i++; continue;}
                    if(i+1<text.Length && text[i]=='/' && text[i+1]=='/') {
                        i+=2; while(i<text.Length && text[i]!='\n') i++;
                        continue;
                    }
                    break;
                }
            }
            string Token() {
                Space(); if(i>=text.Length) return null;
                char ch=text[i++];
                if(ch=='{' || ch=='}') return ch.ToString();
                if(ch!='"') throw new FormatException("Expected quoted VDF token");
                var buf=new System.Text.StringBuilder();
                while(i<text.Length) {
                    ch=text[i++];
                    if(ch=='"') return buf.ToString();
                    if(ch=='\\' && i<text.Length && (text[i]=='\\' || text[i]=='"')) ch=text[i++];
                    buf.Append(ch);
                }
                throw new FormatException("Unterminated quoted VDF token");
            }
            Dictionary<string,object> Object(bool nested,int depth) {
                if(depth>32) throw new FormatException("VDF nesting limit");
                var d=new Dictionary<string,object>(CI);
                for(;;) {
                    var k=Token();
                    if(k==null) { if(nested) throw new FormatException("Missing closing brace"); return d; }
                    if(k=="}" && nested) return d;
                    if(k=="{"||k=="}") throw new FormatException("Invalid key");
                    var v=Token(); if(v==null||v=="}") throw new FormatException("Missing value");
                    object value=v=="{" ? (object)Object(true,depth+1) : v;
                    if(d.ContainsKey(k)) throw new FormatException("Duplicate VDF key: "+k);
                    d.Add(k,value);
                }
            }
            public static Dictionary<string,object> Read(string path) {
                var info=new FileInfo(path);
                if(info.Length>8*1024*1024) throw new IOException("VDF file too large");
                return new Vdf(File.ReadAllText(path)).Object(false,0);
            }
        }
        static Dictionary<string,object> Obj(Dictionary<string,object> d,string key) {
            object v; return d.TryGetValue(key,out v) ? v as Dictionary<string,object> : null;
        }
        static string Str(Dictionary<string,object> d,string key) {
            object v; return d.TryGetValue(key,out v) ? v as string : null;
        }
        static string LocalFullPath(string p) {
            if(String.IsNullOrWhiteSpace(p)) return null;
            // Accept absolute local drive paths only. Never resolve a relative/UNC/device path.
            if(p.Length<3 || !Char.IsLetter(p[0]) || p[1]!=':' || (p[2]!='\\'&&p[2]!='/')) return null;
            var full=Path.GetFullPath(p); return full.Length==3 ? full : full.TrimEnd('\\','/');
        }
        static bool SimpleFolder(string p) {
            return !String.IsNullOrWhiteSpace(p) && p!="." && p!=".." &&
                p.Trim()==p && !p.EndsWith(".") && p.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
                p.IndexOf('\\')<0 && p.IndexOf('/')<0;
        }
        public static IEnumerable<string> RegistryRoots() {
            var roots=new HashSet<string>(CI);
            foreach(var h in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}) {
                try {
                    using(var baseKey=RegistryKey.OpenBaseKey(h,view))
                    using(var key=baseKey.OpenSubKey(@"Software\Valve\Steam",false)) {
                        if(key==null) continue;
                        foreach(var name in new[]{"SteamPath","InstallPath"}) {
                            var p=LocalFullPath(key.GetValue(name) as string);
                            if(p!=null) roots.Add(p);
                        }
                    }
                } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {} catch(IOException) {} catch(ArgumentException) {}
            }
            var standard=LocalFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
            if(standard!=null && File.Exists(Path.Combine(standard,"steam.exe"))) roots.Add(standard);
            return roots;
        }
        static string ReadVersion(string root) {
            var p=Path.Combine(root,"WH40KRT_Data","StreamingAssets","Version.info");
            if(new FileInfo(p).Length>4096)throw new IOException("Version.info too large");
            var words=File.ReadAllText(p).Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
            return words.Length>=4?words[3]:null;
        }
        static string ReadDepot(Dictionary<string,object> app) {
            var installed=Obj(app,"InstalledDepots");
            var depot=installed==null?null:Obj(installed,"2186681");
            return depot==null?null:Str(depot,"manifest");
        }
        public static Game ValidateRoot(string input) {
            var root=LocalFullPath(input);
            if(root==null || !Directory.Exists(root))throw new IOException("Invalid local game directory.");
            var d=new DirectoryInfo(root);
            if(d.Parent==null||d.Parent.Parent==null||d.Parent.Parent.Parent==null||
                !String.Equals(d.Parent.Name,"common",StringComparison.OrdinalIgnoreCase)||
                !String.Equals(d.Parent.Parent.Name,"steamapps",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Select the Rogue Trader folder in a Steam library.");
            var lib=d.Parent.Parent.Parent.FullName;
            var warnings=new List<string>();
            var result=Find(new[]{lib},warnings).SingleOrDefault(g=>String.Equals(g.Root,root,StringComparison.OrdinalIgnoreCase));
            if(result==null)throw new IOException("Official Steam AppID/manifests not found for the selected folder. "+String.Join("; ",warnings));
            return result;
        }
        public static List<Game> Find(IEnumerable<string> steamRoots, List<string> warnings) {
            var libraries=new HashSet<string>(CI);
            foreach(var raw in steamRoots) {
                try {
                    var root=LocalFullPath(raw);
                    if(root==null || !Directory.Exists(root)) continue;
                    libraries.Add(root);
                    var path=Path.Combine(root,"steamapps","libraryfolders.vdf");
                    if(!File.Exists(path)) continue;
                    var obj=Obj(Vdf.Read(path),"libraryfolders");
                    if(obj==null) {warnings.Add("Missing libraryfolders root: "+path);continue;}
                    foreach(var kv in obj) {
                        int n;if(!Int32.TryParse(kv.Key,out n)||n<0)continue;
                        var child=kv.Value as Dictionary<string,object>;
                        var lib=LocalFullPath(child!=null?Str(child,"path"):kv.Value as string);
                        if(lib!=null&&Directory.Exists(lib)) libraries.Add(lib);
                    }
                } catch(Exception e) { if(e is IOException||e is UnauthorizedAccessException||e is FormatException||e is ArgumentException||e is NotSupportedException) warnings.Add("Steam library: "+e.Message);else throw; }
            }
            var results=new List<Game>();var seen=new HashSet<string>(CI);
            foreach(var lib in libraries) {
                try {
                    var m=Path.Combine(lib,"steamapps","appmanifest_"+AppId+".acf");
                    if(!File.Exists(m)) continue;
                    var obj=Obj(Vdf.Read(m),"AppState");
                    if(obj==null||Str(obj,"appid")!=AppId) {warnings.Add("Wrong AppID: "+m);continue;}
                    var name=Str(obj,"installdir");
                    if(!SimpleFolder(name)) {warnings.Add("Invalid installation folder: "+m);continue;}
                    var root=Path.GetFullPath(Path.Combine(lib,"steamapps","common",name));
                    if(!File.Exists(Path.Combine(root,"WH40KRT.exe"))||
                       !File.Exists(Path.Combine(root,"WH40KRT_Data","StreamingAssets","Version.info"))) {
                        warnings.Add("Missing game files: "+root);continue;
                    }
                    if(!seen.Add(root)) continue;
                    int flags;
                    bool ok=Int32.TryParse(Str(obj,"StateFlags"),out flags)&&flags==4;
                    results.Add(new Game {Root=root,Library=lib,Build=Str(obj,"buildid"),FullyInstalled=ok,Version=ReadVersion(root),Depot=ReadDepot(obj)});
                } catch(Exception e) {if(e is IOException||e is UnauthorizedAccessException||e is FormatException||e is ArgumentException||e is NotSupportedException) warnings.Add("Manifest: "+e.Message);else throw;}
            }
            return results.OrderBy(x=>x.Root,CI).ToList();
        }
    }
}