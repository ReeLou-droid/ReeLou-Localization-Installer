using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
namespace ReeLou.RogueTraderInstaller {
    internal static class SelfTests {
        static readonly Encoding U=new UTF8Encoding(false);
        static List<string> log;static int count;
        static void Pass(bool ok,string name){if(!ok)throw new IOException("FAIL: "+name);count++;log.Add("PASS: "+name);}
        static bool Reject(Action test){try{test();return false;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}}
        static string Quote(string s){return "\""+s.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
        static string Put(string p,string s){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,s,U);return p;}
        static string Manifest(string lib,string folder,string build,string app,string flags,string depot,bool files) {
            string sa=Path.Combine(lib,"steamapps");
            Put(Path.Combine(sa,"appmanifest_2186680.acf"),"\"AppState\" { \"appid\" "+Quote(app)+" \"installdir\" "+Quote(folder)+" \"buildid\" "+Quote(build)+" \"StateFlags\" "+Quote(flags)+" \"InstalledDepots\" { \"2186681\" { \"manifest\" "+Quote(depot)+" } } }");
            string root=Path.Combine(sa,"common",folder);
            if(files){Put(Path.Combine(root,"WH40KRT.exe"),"Non executable fixture");Put(Path.Combine(root,"WH40KRT_Data","StreamingAssets","Version.info"),"2026-Dec-23 15:00 fixture 1.7.2.2549 release/fixture\n");}
            return root;
        }
        static void DiscoverTests(string t){
            string primary=Path.Combine(t,"Steam root"),a=Path.Combine(t,"Knihovna č. 1"),b=Path.Combine(t,"Library 2"),bad=Path.Combine(t,"malformed"),c=Path.Combine(t,"Wrong App");
            var good=Manifest(a,"Warhammer 40,000 Rogue Trader","27628873","2186680","4","7295965855754149972",true);
            Manifest(b,"Rogue Trader baňka","999","2186680","4","7295965855754149972",true);
            Manifest(c,"Wrong","27628873","999","4","7295965855754149972",true);
            Manifest(bad,"..\\escape","27628873","2186680","4","7295965855754149972",false);
            var lf=Put(Path.Combine(primary,"steamapps","libraryfolders.vdf"),"\"libraryfolders\" { \"0\" { \"path\" "+Quote(a)+" \"apps\" { \"2186680\" \"1\" } } // comment\n \"1\" "+Quote(b)+" \"2\" { \"path\" "+Quote(bad)+" } \"3\" "+Quote(c)+" \"4\" "+Quote(a)+" \"5\" \"relative\" \"6\" "+Quote(Path.Combine(t,"missing"))+" }");
            var warnings=new List<string>();var res=SteamDiscovery.Find(new[]{primary},warnings);
            Pass(res.Count==2,"two unique libraries, duplicate and absent ignored");
            Pass(res.Count(g=>g.Compatible)==1&&res.Single(g=>g.Compatible).Root==good,"exact build + version + depot");
            Pass(res.Any(g=>g.Root.Contains("Knihovna č. 1")),"Unicode and spaces");
            Pass(warnings.Any(w=>w.Contains("Invalid installation folder"))&&warnings.Any(w=>w.Contains("Wrong AppID")),"reject traversal and wrong AppID");
            Pass(SteamDiscovery.ValidateRoot(good).Compatible,"manual game folder validated using manifest");
            Pass(Reject(()=>SteamDiscovery.ValidateRoot(t)),"manual arbitrary folder rejected");
            Manifest(a,"Warhammer 40,000 Rogue Trader","27628873","2186680","6","7295965855754149972",false);
            Pass(!SteamDiscovery.ValidateRoot(good).Compatible,"reject incomplete update");
            Manifest(a,"Warhammer 40,000 Rogue Trader","27628873","2186680","4","999",false);
            Pass(!SteamDiscovery.ValidateRoot(good).Compatible,"reject unknown Steam depot");
            Manifest(a,"Warhammer 40,000 Rogue Trader","27628873","2186680","4","7295965855754149972",false);
            Put(Path.Combine(good,"WH40KRT_Data","StreamingAssets","Version.info"),"2026-Dec-23 15:00 fixture 1.7.2.9999 release/test");
            Pass(!SteamDiscovery.ValidateRoot(good).Compatible,"reject unexpected Version.info");
            Put(lf,"\"libraryfolders\" { \"0\" {");
            warnings.Clear();res=SteamDiscovery.Find(new[]{primary},warnings);
            Pass(res.Count==0&&warnings.Count>0,"malformed VDF rejected");
        }
        static void TransactionTests(string p) {
            var root=Path.Combine(p,"synthetic-game");var journals=Path.Combine(p,"journals");var payload=Path.Combine(p,"payload");
            Directory.CreateDirectory(root);Directory.CreateDirectory(payload);
            var assets=new Asset[4];
            for(int i=0;i<4;i++){
                string rel=SafeInstall.Assets[i].Relative, name=SafeInstall.Assets[i].Payload;
                var before=Put(Path.Combine(root,rel),"original-"+i);
                var after=Put(Path.Combine(payload,name),"cz-"+i);
                assets[i]=new Asset(rel,name,SafeInstall.HashFile(after),SafeInstall.HashFile(before));
            }
            var other=Put(Path.Combine(root,"Modding","OtherMod","custom.txt"),"untouched");
            Action guard=()=>{};Action<string> progress=s=>{};
            Func<bool> originals=()=>assets.All(a=>SafeInstall.HashFile(Path.Combine(root,a.Relative))==a.Before[0]);
            Func<bool> patched=()=>assets.All(a=>SafeInstall.HashFile(Path.Combine(root,a.Relative))==a.After);
            var inspect=SafeInstall.Inspect(root,journals,payload,assets,true,guard);
            Pass(inspect.CanInstall&&!inspect.CanRestore&&!inspect.AllAfter,"initial verified state");
            var tx=SafeInstall.Install(root,journals,payload,assets,guard,progress,null);
            Pass(patched()&&File.Exists(Path.Combine(tx,"success")),"install committed and verified");
            Pass(Enumerable.Range(0,4).All(i=>SafeInstall.HashFile(Path.Combine(tx,"backup-"+i+".bin"))==assets[i].Before[0]),"all four exact backups");
            Pass(File.ReadAllText(other)=="untouched","other mods untouched");
            inspect=SafeInstall.Inspect(root,journals,payload,assets,true,guard);
            Pass(inspect.AllAfter&&inspect.CanRestore&&!inspect.CanInstall&&inspect.State=="installed","inspection recognizes own install");
            Pass(Reject(()=>SafeInstall.Install(root,journals,payload,assets,guard,progress,null)),"no overlapping transaction");
            SafeInstall.Restore(root,journals,assets,guard,progress);
            Pass(originals()&&File.Exists(Path.Combine(tx,"restored")),"uninstall restores exact prior state");
            SafeInstall.Restore(root,journals,assets,guard,progress);
            Pass(originals(),"idempotent uninstall");
            Pass(Reject(()=>SafeInstall.Install(root,journals,payload,assets,guard,progress,i=>{if(i==1)throw new IOException("injected failure");}))&&originals(),"mid-install failure rolled back");
            bool blocked=false;
            Action blockGuard=()=>{if(blocked)throw new IOException("simulated game running / interrupted");};
            Pass(Reject(()=>SafeInstall.Install(root,journals,payload,assets,blockGuard,progress,i=>{if(i==0){blocked=true;throw new IOException("simulated interruption");}}))&&!originals(),"interruption journal remains recoverable");
            blocked=false;
            inspect=SafeInstall.Inspect(root,journals,payload,assets,true,guard);
            Pass(inspect.State=="interrupted"&&inspect.CanRestore&&!inspect.CanInstall,"interrupted state detected on reopening");
            SafeInstall.Restore(root,journals,assets,guard,progress);
            Pass(originals(),"recovery after interruption");
            var victim=Path.Combine(root,assets[0].Relative);
            Put(victim,"unknown user modification");
            Pass(Reject(()=>SafeInstall.Install(root,journals,payload,assets,guard,progress,null))&&File.ReadAllText(victim)=="unknown user modification","reject unknown target without overwrite");
            Put(victim,"original-0");
            var data=Path.Combine(payload,assets[1].Payload);Put(data,"damaged payload");
            Pass(Reject(()=>SafeInstall.Install(root,journals,payload,assets,guard,progress,null))&&originals(),"reject damaged payload before writes");
            Put(data,"cz-1");
            tx=SafeInstall.Install(root,journals,payload,assets,guard,progress,null);
            Put(victim,"external modification");
            Pass(Reject(()=>SafeInstall.Restore(root,journals,assets,guard,progress))&&assets.Skip(1).All(a=>SafeInstall.HashFile(Path.Combine(root,a.Relative))==a.After),"unknown external modification blocks entire restore");
            Put(victim,"cz-0");
            var backup=Path.Combine(tx,"backup-1.bin");Put(backup,"damaged backup");
            Pass(Reject(()=>SafeInstall.Restore(root,journals,assets,guard,progress))&&patched(),"damaged backup blocks entire restore");
            Put(backup,"original-1");
            SafeInstall.Restore(root,journals,assets,guard,progress);
            Pass(originals(),"repaired backup allows restore");
            Put(victim,"cz-0");
            tx=SafeInstall.Install(root,journals,payload,assets,guard,progress,null);
            Pass(patched()&&SafeInstall.HashFile(Path.Combine(tx,"backup-0.bin"))==assets[0].After,"mixed original/current install backs up all four");
            SafeInstall.Restore(root,journals,assets,guard,progress);
            Pass(File.ReadAllText(victim)=="cz-0"&&assets.Skip(1).All(a=>SafeInstall.HashFile(Path.Combine(root,a.Relative))==a.Before[0]),"uninstall preserves pre-existing Czech");
            for(int i=1;i<4;i++)Put(Path.Combine(root,assets[i].Relative),"cz-"+i);
            Pass(SafeInstall.Install(root,journals,payload,assets,guard,progress,null)==null&&patched(),"already current no new transaction");
            Pass(Reject(()=>SafeInstall.Install(root,Path.Combine(root,"bad-journal"),payload,assets,guard,progress,null)),"backup inside game refused");
            Pass(File.ReadAllText(other)=="untouched","other mod intact across failures and recoveries");
        }
        public static int Run(string parent){
            log=new List<string>();count=0;
            string path=Path.Combine(Path.GetFullPath(parent),"self-test-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(path);
                using(var form=new MainForm(false))Pass(form.ControlsReady(),"actual GUI form initializes, mutation disabled before verification");
                DiscoverTests(path);TransactionTests(path);
                log.Add("TESTS PASSED: "+count);File.WriteAllLines(Path.Combine(path,"report.txt"),log.ToArray(),U);return 0;
            }catch(Exception e){
                log.Add(e.ToString());try{File.WriteAllLines(Path.Combine(path,"report.txt"),log.ToArray(),U);}catch{}return 1;
            }
        }
    }
}
