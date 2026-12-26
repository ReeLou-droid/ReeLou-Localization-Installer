using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Globalization;

namespace ReeLou.RogueTraderInstaller {
    internal sealed class Asset {
        public readonly string Relative, Payload, After;
        public readonly string[] Before;
        public Asset(string relative,string payload,string after,params string[] before) {
            Relative=relative;Payload=payload;After=after;Before=before;
        }
        public bool Accepts(string hash) {return hash==After||Before.Contains(hash);}
    }
    internal static class SafeInstall {
        static readonly StringComparison CI=StringComparison.OrdinalIgnoreCase;
        static readonly UTF8Encoding U=new UTF8Encoding(false,true);
        const int Buffer=1024*1024;
        public static readonly Asset[] Assets={
            new Asset(@"WH40KRT_Data\StreamingAssets\Localization\enGB.json","enGB.json.cz",
                "02f5d0b53cc5a792ac137cf519fa0f43ab7f5918e2bd2814f3f1564819193f5c",
                "78394ac2d694b1332c06e71dfc2e160f2e9f341fa46e04ba8454aae059bc1998",
                "f4aa3d4371dcf3c549c6f5f63e1d7b07eba13cf54efe26d1c773a99bd2594316",
                "85ba1174f17c5c353ca33aac29cda6e40034e78677bdaef02aea880f844be66d",
                "86dfd036c06c0fbbd1601ab01d2c98f3ffbcf439191433bf16f4a0e6a9140e73"),
            new Asset(@"WH40KRT_Data\resources.assets","resources.assets.cz",
                "92ec9eb69363ffda94452ae83abc54b1238b854ca7d5f7bfdb4d4ebe44f705b9",
                "985a1117ca7376bb4dcbcedc110f265818e22f9907b39e54472ae01acd022b57"),
            new Asset(@"WH40KRT_Data\sharedassets0.assets","sharedassets0.assets.cz",
                "08cbee5f8cccd198a39186d90283f3c28b2a40a1472d5e77407a54537e00a99a",
                "ff69c71e7715607900a60d1becce6bad69e1b4e60a1f6254d0a1d56ccd77d708"),
            new Asset(@"Bundles\ui","ui.cz",
                "7c8a4774d1bd117ec2a8f2c71b0c140820fe3fe98feb90f453b6b04331ef9964",
                "e1eed8db6cfb4374f87e68c8d898ca6c93fdd691e5139e665ab563862a57c405")
        };
        sealed class Record {public Asset A; public string Before; public int Index;}
        public sealed class Check {public string Game,Journal,State; public bool AllAfter,CanInstall,CanRestore; public List<string> Lines=new List<string>();}
        public static string HashString(string text) {using(var h=SHA256.Create()) return Hex(h.ComputeHash(U.GetBytes(text)));}
        static string Hex(byte[] b) {return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
        public static string HashFile(string path) {
            using(var h=SHA256.Create()) using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,Buffer,FileOptions.SequentialScan)) return Hex(h.ComputeHash(fs));
        }
        static void NoReparse(string absolute) {
            // Validate every existing ancestor; do not traverse junctions/symlinks.
            string full=Path.GetFullPath(absolute), drive=Path.GetPathRoot(full);
            if(drive==null||drive.Length!=3||drive[1]!=':'||!Char.IsLetter(drive[0]))throw new IOException("Only local drive paths are supported.");
            string part=drive;
            foreach(string item in full.Substring(drive.Length).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)) {
                if(item=="."||item==".."||item.EndsWith(".")||item.Trim()!=item||item.IndexOf(':')>=0)throw new IOException("Unsafe path.");
                part=Path.Combine(part,item);
                try {if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new IOException("Junction/symlink refused: "+part);}
                catch(FileNotFoundException){} catch(DirectoryNotFoundException){}
            }
        }
        static string Root(string p) {
            string full=Path.GetFullPath(p).TrimEnd('\\');
            if(full.Length<4||!Directory.Exists(full))throw new IOException("Directory does not exist: "+full);
            NoReparse(full);return full;
        }
        static string FileAt(string root,string relative) {
            if(String.IsNullOrEmpty(relative)||Path.IsPathRooted(relative)||relative.Contains(":")||relative.Contains("/"))throw new IOException("Unsafe relative path");
            foreach(var p in relative.Split('\\'))if(p.Length==0||p=="."||p==".."||p.Trim()!=p||p.EndsWith(".")||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new IOException("Unsafe path component.");
            string full=Path.GetFullPath(Path.Combine(root,relative));
            if(!full.StartsWith(root+"\\",CI)||Directory.Exists(full))throw new IOException("Unsafe target.");
            NoReparse(full);return full;
        }
        static string DirAt(string root,string relative) {
            if(relative.IndexOfAny(new[]{'\\','/',':'})>=0||relative=="."||relative==".."||relative.Trim()!=relative||relative.Length==0)
                throw new IOException("Unsafe directory.");
            var d=Path.Combine(root,relative);NoReparse(d);if(File.Exists(d))throw new IOException("Not a directory.");return d;
        }
        public static void GameGuard(string root) {
            var g=SteamDiscovery.ValidateRoot(root);
            if(!g.Compatible)throw new IOException("Incompatible Steam build/version/depot, or Steam is updating.");
            var ps=Process.GetProcessesByName("WH40KRT");
            try{if(ps.Length!=0)throw new IOException("Close Rogue Trader before changing files.");}
            finally{foreach(var p in ps)p.Dispose();}
        }
        public static string JournalLocation(string basePath,string game) {
            var root=Root(game);string parent=Path.GetFullPath(basePath).TrimEnd('\\');
            NoReparse(parent);
            if(parent.StartsWith(root+"\\",CI)||String.Equals(parent,root,CI))throw new IOException("Backups must be outside game.");
            return Path.Combine(parent,HashString(root.ToUpperInvariant()));
        }
        static string EnsureJournal(string basePath,string game) {
            var j=JournalLocation(basePath,game);Directory.CreateDirectory(j);NoReparse(j);return Root(j);
        }
        static string Marker(string tx,string n) {return FileAt(tx,n);}
        static string ActiveTx(string journal) {
            var p=FileAt(journal,"active.txt");
            if(!File.Exists(p))return null;
            if(new FileInfo(p).Length>128)throw new IOException("Invalid transaction pointer.");
            var name=File.ReadAllText(p,U).Trim();
            Guid id;if(name.Length!=35||!name.StartsWith("tx-")||!Guid.TryParseExact(name.Substring(3),"N",out id))throw new IOException("Invalid transaction pointer.");
            return Root(DirAt(journal,name));
        }
        static void NewBytes(string file,byte[] content) {
            NoReparse(file);
            using(var fs=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){
                fs.Write(content,0,content.Length);fs.Flush(true);
            }
        }
        static void NewCopy(string source,string dest,string expected) {
            NoReparse(source);NoReparse(dest);
            using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,Buffer,FileOptions.SequentialScan))
            using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,Buffer,FileOptions.WriteThrough)){
                input.CopyTo(output,Buffer);output.Flush(true);
            }
            if(HashFile(dest)!=expected||HashFile(source)!=expected)throw new IOException("Copy verification failed: "+dest);
        }
        static string B64(string s){return Convert.ToBase64String(U.GetBytes(s));}
        static string UnB64(string s){return U.GetString(Convert.FromBase64String(s));}
        static string Backup(string tx,int i){return FileAt(tx,"backup-"+i+".bin");}
        static void WriteManifest(string tx,string root,Record[] records){
            var lines=new List<string>{"RT-CZ-0351",B64(root)};
            foreach(var r in records)lines.Add(r.Index.ToString(CultureInfo.InvariantCulture)+"|"+B64(r.A.Relative)+"|"+r.Before+"|"+r.A.After);
            NewBytes(Marker(tx,"manifest.txt"),U.GetBytes(String.Join("\n",lines)+"\n"));
        }
        static Record[] ReadManifest(string tx,string root,Asset[] assets) {
            string mf=Marker(tx,"manifest.txt");if(new FileInfo(mf).Length>16384)throw new IOException("Journal too large.");
            var lines=File.ReadAllLines(mf,U);
            if(lines.Length!=assets.Length+2||lines[0]!="RT-CZ-0351"||!String.Equals(UnB64(lines[1]),root,CI))throw new IOException("Wrong transaction journal/root.");
            var records=new Record[assets.Length];
            for(int i=0;i<assets.Length;i++){
                var a=assets[i];var fields=lines[i+2].Split('|');
                if(fields.Length!=4||fields[0]!=i.ToString(CultureInfo.InvariantCulture)||UnB64(fields[1])!=a.Relative||
                    !a.Accepts(fields[2])||fields[3]!=a.After)throw new IOException("Unexpected journal record.");
                records[i]=new Record{A=a,Before=fields[2],Index=i};
            }
            return records;
        }
        static void ReplaceExact(string path,string source,string expectedOld,string expectedNew,Action guard) {
            if(expectedOld==expectedNew)return;
            guard();
            if(HashFile(path)!=expectedOld)throw new IOException("Target changed during transaction: "+path);
            string stage=Path.Combine(Path.GetDirectoryName(path),".reelou-"+Guid.NewGuid().ToString("N")+".stage");
            try{
                NewCopy(source,stage,expectedNew);
                guard();
                if(HashFile(path)!=expectedOld)throw new IOException("Target changed before commit: "+path);
                NoReparse(path);NoReparse(stage);
                File.Replace(stage,path,null);
                if(HashFile(path)!=expectedNew)throw new IOException("Committed file failed verification: "+path);
            }finally{
                if(File.Exists(stage)){
                    NoReparse(stage);
                    File.Delete(stage);
                }
            }
        }
        static string JournalState(string tx) {
            if(File.Exists(Marker(tx,"restored")))return "restored";
            if(File.Exists(Marker(tx,"success")))return "installed";
            return "interrupted";
        }
        public static Check Inspect(string game,string basePath,string payload,Asset[] assets,bool verifyPayload,Action guard) {
            string root=Root(game);guard();
            var j=JournalLocation(basePath,root);var check=new Check{Game=root,Journal=j,AllAfter=true,CanInstall=true,State="ready"};
            if(Directory.Exists(j)){
                j=Root(j);var tx=ActiveTx(j);
                if(tx!=null){check.State=JournalState(tx);ReadManifest(tx,root,assets);check.CanRestore=check.State!="restored";check.CanInstall=!check.CanRestore;check.Lines.Add("Transaction: "+tx+" ("+check.State+")");}
            }
            foreach(var a in assets){
                var path=FileAt(root,a.Relative);
                string hash=HashFile(path);
                if(!a.Accepts(hash))throw new IOException("Unknown or externally modified file: "+a.Relative);
                bool after=hash==a.After;
                check.AllAfter&=after;
                check.Lines.Add((after?"CZ / current":"Known / previous")+" | "+a.Relative+" | "+hash);
                if(verifyPayload&&HashFile(FileAt(Root(payload),a.Payload))!=a.After)throw new IOException("Invalid package payload: "+a.Payload);
            }
            if(check.AllAfter)check.CanInstall=false;
            return check;
        }
        static void SpaceCheck(string root,string j,Record[] records,string payload) {
            long backup=0,large=0;
            foreach(var r in records){
                backup=checked(backup+new FileInfo(FileAt(root,r.A.Relative)).Length);
                if(r.Before!=r.A.After)large=Math.Max(large,new FileInfo(FileAt(payload,r.A.Payload)).Length);
            }
            string gd=Path.GetPathRoot(root),jd=Path.GetPathRoot(j);
            const long reserve=64L*1024*1024;
            if(String.Equals(gd,jd,CI)){if(new DriveInfo(gd).AvailableFreeSpace<backup+large+reserve)throw new IOException("Insufficient disk space for backup and staging.");}
            else if(new DriveInfo(jd).AvailableFreeSpace<backup+reserve||new DriveInfo(gd).AvailableFreeSpace<large+reserve)throw new IOException("Insufficient disk space for backup or staging.");
        }
        static Record[] ValidateRestore(string root,string tx,Asset[] assets) {
            var records=ReadManifest(tx,root,assets);
            foreach(var r in records){
                string current=HashFile(FileAt(root,r.A.Relative));
                if(current!=r.Before&&current!=r.A.After)throw new IOException("External modification; nothing restored: "+r.A.Relative);
                if(HashFile(Backup(tx,r.Index))!=r.Before)throw new IOException("Damaged backup; nothing restored: "+r.A.Relative);
            }
            return records;
        }
        static void RestoreInside(string root,string tx,Asset[] assets,Action guard,Action<string> progress) {
            guard();var rec=ValidateRestore(root,tx,assets);
            for(int i=rec.Length-1;i>=0;i--){
                var r=rec[i];string path=FileAt(root,r.A.Relative);
                var hash=HashFile(path);
                if(hash==r.Before)continue;
                if(hash!=r.A.After)throw new IOException("External modification during restore: "+r.A.Relative);
                progress("Restoring "+r.A.Relative);
                ReplaceExact(path,Backup(tx,r.Index),r.A.After,r.Before,guard);
            }
            foreach(var r in rec)if(HashFile(FileAt(root,r.A.Relative))!=r.Before)throw new IOException("Restore verification failed.");
            if(!File.Exists(Marker(tx,"restored")))NewBytes(Marker(tx,"restored"),new byte[0]);
        }
        public static string Restore(string game,string basePath,Asset[] assets,Action guard,Action<string> progress) {
            string root=Root(game);guard();
            string j=JournalLocation(basePath,root);
            if(!Directory.Exists(j))throw new IOException("No installer backup exists for this game.");
            j=Root(j);
            using(var gate=new FileStream(FileAt(j,"installer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                var tx=ActiveTx(j);if(tx==null)throw new IOException("No installer transaction.");
                if(JournalState(tx)=="restored")return tx;
                RestoreInside(root,tx,assets,guard,progress);return tx;
            }
        }
        static void PublishPointer(string journal,string tx) {
            string pointer=FileAt(journal,"active.txt");
            string temp=FileAt(journal,"pointer-"+Guid.NewGuid().ToString("N")+".tmp");
            NewBytes(temp,U.GetBytes(Path.GetFileName(tx)+"\n"));
            if(File.Exists(pointer))File.Replace(temp,pointer,null);else File.Move(temp,pointer);
            if(!String.Equals(ActiveTx(journal),tx,CI))throw new IOException("Transaction pointer verification failed.");
        }
        public static string Install(string game,string basePath,string payload,Asset[] assets,Action guard,Action<string> progress,Action<int> testHook) {
            string root=Root(game), pay=Root(payload);guard();
            string journal=EnsureJournal(basePath,root);
            using(var gate=new FileStream(FileAt(journal,"installer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                string active=ActiveTx(journal);
                if(active!=null&&JournalState(active)!="restored")throw new IOException("Uninstall or recover the previous transaction first.");
                var records=new Record[assets.Length];
                bool any=false;
                for(int i=0;i<assets.Length;i++){
                    var a=assets[i];progress("Verifying "+a.Relative);
                    string current=HashFile(FileAt(root,a.Relative));
                    if(!a.Accepts(current))throw new IOException("Unknown or externally modified file: "+a.Relative);
                    if(HashFile(FileAt(pay,a.Payload))!=a.After)throw new IOException("Invalid package payload: "+a.Payload);
                    any|=current!=a.After;records[i]=new Record{A=a,Before=current,Index=i};
                }
                if(!any)return null;
                SpaceCheck(root,journal,records,pay);
                string tx=DirAt(journal,"tx-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tx);tx=Root(tx);
                // All FOUR files are backed up, even files unchanged by this installation.
                foreach(var r in records){
                    progress("Backing up "+r.A.Relative);
                    NewCopy(FileAt(root,r.A.Relative),Backup(tx,r.Index),r.Before);
                }
                WriteManifest(tx,root,records);guard();ValidateRestore(root,tx,assets);
                // Commit durable journal BEFORE any live replacement.
                PublishPointer(journal,tx);
                try{
                    foreach(var r in records){
                        progress("Installing "+r.A.Relative);
                        ReplaceExact(FileAt(root,r.A.Relative),FileAt(pay,r.A.Payload),r.Before,r.A.After,guard);
                        if(testHook!=null)testHook(r.Index);
                    }
                    guard();
                    foreach(var r in records)if(HashFile(FileAt(root,r.A.Relative))!=r.A.After)throw new IOException("Final file verification failed.");
                    NewBytes(Marker(tx,"success"),new byte[0]);return tx;
                }catch(Exception e){
                    try{RestoreInside(root,tx,assets,guard,progress);}
                    catch(Exception recovery){throw new IOException("Installation interrupted. Backup preserved at "+tx+". Recovery incomplete: "+recovery.Message,e);}
                    throw new IOException("Installation failed; previous version restored and verified. "+e.Message,e);
                }
            }
        }
    }
}
