using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Principal;

namespace ReeLou.RogueTraderInstaller {
    internal sealed class MainForm : Form {
        readonly ComboBox games=new ComboBox();
        readonly Button browse=new Button(), check=new Button(), install=new Button(), restore=new Button(), rescan=new Button();
        readonly Label status=new Label();
        readonly TextBox details=new TextBox();
        readonly string payload=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"payload");
        readonly string journals=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ReeLou","RogueTraderCZ","transactions");
        bool busy=false;
        public MainForm(bool discover) {
            Text="Rogue Trader – Čeština v0351 (testovací sestavení)";
            StartPosition=FormStartPosition.CenterScreen;
            Size=new Size(880,575);MinimumSize=new Size(680,460);
            Font=new Font("Segoe UI",10f);
            var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=6};
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,49));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,51));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,57));
            var title=new Label{Text="Warhammer 40,000: Rogue Trader – česká lokalizace",Font=new Font("Segoe UI",15f,FontStyle.Bold),Dock=DockStyle.Fill};
            panel.Controls.Add(title);
            panel.Controls.Add(new Label{Text="Steam build 27628873 · verze 1.7.2.2549 · 85 598 položek · v0351\nLokální, nepodepsaný prototyp. Smart App Control nevypínejte.",Dock=DockStyle.Fill});
            var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,135));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,135));
            games.DropDownStyle=ComboBoxStyle.DropDownList;games.Dock=DockStyle.Fill;
            browse.Text="Vybrat složku";browse.Dock=DockStyle.Fill;
            rescan.Text="Najít Steam";rescan.Dock=DockStyle.Fill;
            row.Controls.Add(games,0,0);row.Controls.Add(browse,1,0);row.Controls.Add(rescan,2,0);panel.Controls.Add(row);
            status.Text="Vyberte instalaci hry.";status.Dock=DockStyle.Fill;panel.Controls.Add(status);
            details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Both;details.WordWrap=false;details.Dock=DockStyle.Fill;
            panel.Controls.Add(details);
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=false};
            check.Text="Ověřit";check.Width=120;check.Height=39;
            install.Text="Nainstalovat";install.Width=155;install.Height=39;
            restore.Text="Vrátit předchozí stav";restore.Width=215;restore.Height=39;
            buttons.Controls.Add(check);buttons.Controls.Add(install);buttons.Controls.Add(restore);panel.Controls.Add(buttons);
            Controls.Add(panel);
            check.Click+=async (s,e)=>await CheckGame();
            install.Click+=async (s,e)=>await ChangeGame(false);
            restore.Click+=async (s,e)=>await ChangeGame(true);
            browse.Click+=(s,e)=>Browse();
            rescan.Click+=(s,e)=>Discover();
            games.SelectedIndexChanged+=(s,e)=>SelectionChanged();
            FormClosing+=(s,e)=>{if(busy&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;status.Text="Operace právě běží. Počkejte na ověření nebo bezpečné obnovení."; }};
            RogueTheme.Apply(this,panel);
            if(discover)Discover();else { details.Text=RogueTheme.Welcome; SelectionChanged(); }
        }
        sealed class Item {
            public SteamDiscovery.Game Game;
            public override string ToString(){return Game.Root+" | "+Game.Build+(Game.Compatible?" | kompatibilní":" | nekompatibilní");}
        }
        SteamDiscovery.Game Selected {get {var i=games.SelectedItem as Item;return i==null?null:i.Game;}}
        void SelectionChanged() {
            bool valid=Selected!=null&&Selected.Compatible;
            check.Enabled=valid&&!busy;install.Enabled=false;restore.Enabled=false;
            if(Selected!=null)status.Text=valid?"Kompatibilní Steam instalace. Nejdříve ověřte soubory.":"Jiná verze nebo neúplná aktualizace. Instalace blokována.";
        }
        void Discover() {
            try{
                var warnings=new List<string>();var res=SteamDiscovery.Find(SteamDiscovery.RegistryRoots(),warnings);
                games.Items.Clear();foreach(var g in res)games.Items.Add(new Item{Game=g});
                if(games.Items.Count>0)games.SelectedIndex=0;else status.Text="Steam instalace nenalezena. Vyberte složku ručně.";
                details.Text=warnings.Count==0?RogueTheme.Welcome:String.Join(Environment.NewLine,warnings)+Environment.NewLine+Environment.NewLine+RogueTheme.Welcome;
                SelectionChanged();
            }catch(Exception e){Error(e);}
        }
        void Browse() {
            using(var f=new FolderBrowserDialog{Description="Vyberte složku Rogue Trader, která obsahuje WH40KRT.exe",ShowNewFolderButton=false}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    var g=SteamDiscovery.ValidateRoot(f.SelectedPath);
                    for(int i=0;i<games.Items.Count;i++)if(String.Equals(((Item)games.Items[i]).Game.Root,g.Root,StringComparison.OrdinalIgnoreCase)){
                        games.Items[i]=new Item{Game=g};games.SelectedIndex=i;SelectionChanged();return;
                    }
                    games.Items.Add(new Item{Game=g});games.SelectedIndex=games.Items.Count-1;
                }catch(Exception e){Error(e);}
            }
        }
        void SetBusy(bool value){
            busy=value;games.Enabled=browse.Enabled=rescan.Enabled=!value;
            check.Enabled=!value&&Selected!=null&&Selected.Compatible;
            if(value)install.Enabled=restore.Enabled=false;
            UseWaitCursor=value;
        }
        void Progress(string message){if(IsDisposed)return;BeginInvoke((Action)(()=>{status.Text=message;details.AppendText(message+Environment.NewLine);}));}
        void ShowCheck(SafeInstall.Check c) {
            details.Text=String.Join(Environment.NewLine,c.Lines)+Environment.NewLine+"Zálohy: "+c.Journal;
            install.Enabled=c.CanInstall;restore.Enabled=c.CanRestore;
            if(c.AllAfter&&!c.CanRestore)status.Text="Aktuální čeština je už ve hře. Tento instalátor nemá vlastní zálohu.";
            else if(c.State=="interrupted")status.Text="Nedokončená transakce. Zvolte obnovení předchozího stavu.";
            else if(c.CanRestore)status.Text="Instalátor má zálohu předchozího stavu.";
            else status.Text="Soubory ověřeny, připraveno k instalaci.";
        }
        async Task CheckGame(){
            var g=Selected;if(g==null)return;
            SetBusy(true);status.Text="Ověřuji build, soubory hry a instalační balík. Tento krok může chvíli trvat.";
            try{
                var r=await Task.Run(()=>SafeInstall.Inspect(g.Root,journals,payload,SafeInstall.Assets,true,()=>SafeInstall.GameGuard(g.Root)));
                SetBusy(false);ShowCheck(r);
            }catch(Exception e){SetBusy(false);Error(e);}
        }
        async Task ChangeGame(bool rollback){
            var g=Selected;if(g==null)return;
            var explanation=rollback?"Obnoví se přesně čtyři soubory ze zálohy tohoto instalátoru. Ostatní mody zůstanou beze změny. Pokračovat?"
                :"Instalátor ověří build a hashe. Mimo složku hry zazálohuje 4 soubory a nahradí pouze známé soubory češtiny. Ostatní mody zůstanou beze změny. Pokračovat?";
            if(MessageBox.Show(this,explanation,rollback?"Obnovení":"Instalace",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            SetBusy(true);details.Clear();
            try{
                string tx=await Task.Run(()=>rollback?
                    SafeInstall.Restore(g.Root,journals,SafeInstall.Assets,()=>SafeInstall.GameGuard(g.Root),Progress):
                    SafeInstall.Install(g.Root,journals,payload,SafeInstall.Assets,()=>SafeInstall.GameGuard(g.Root),Progress,null));
                status.Text=tx==null?"Čeština už je v aktuální verzi.":"Dokončeno a ověřeno.";
                if(tx!=null)details.AppendText("Záloha: "+tx+Environment.NewLine);
                MessageBox.Show(this,tx==null?"Čeština už je aktuální.":(rollback?"Předchozí stav byl obnoven a ověřen.":"Čeština je nainstalována a ověřena."),"Výsledek",MessageBoxButtons.OK,MessageBoxIcon.Information);
                SetBusy(false);await CheckGame();
            }catch(Exception e){SetBusy(false);Error(e);}
        }
        void Error(Exception e) {
            string hint=e is UnauthorizedAccessException?"\nNemáte právo zápisu. U her v Program Files může být nutné spustit instalátor jako správce (pokud Windows důvěřuje souboru).":"";
            status.Text="Operace zastavena. "+e.Message;
            details.AppendText(Environment.NewLine+e.ToString()+hint);
            MessageBox.Show(this,e.Message+hint,"Operace zastavena",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        internal bool ControlsReady(){return Text.Contains("v0351")&&check.Text=="Ověřit"&&install.Text=="Nainstalovat"&&restore.Text=="Vrátit předchozí stav"&&!install.Enabled&&!restore.Enabled;}
    }
    internal static class Program {
        [STAThread]
        static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2&&args[0]=="--self-test") {
                return SelfTests.Run(args[1]);
            }
            if(args.Length==2&&args[0]=="--discover") {
                // Read-only actual discovery; output log path restricted to an existing staging directory.
                try{
                    var p=Path.GetFullPath(args[1]);
                    if(!Directory.Exists(p))return 2;
                    var log=new List<string>();var warnings=new List<string>();
                    foreach(var g in SteamDiscovery.Find(SteamDiscovery.RegistryRoots(),warnings)){
                        log.Add(g.Root+" | "+g.Build+" | "+g.Version+" | "+g.Depot+" | compatible="+g.Compatible);
                        if(g.Compatible){
                            var c=SafeInstall.Inspect(g.Root,
                                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ReeLou","RogueTraderCZ","transactions"),
                                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"payload"),SafeInstall.Assets,true,
                                ()=>{var current=SteamDiscovery.ValidateRoot(g.Root);if(!current.Compatible)throw new IOException("Build changed");});
                            log.AddRange(c.Lines);log.Add("AllAfter="+c.AllAfter+"; CanInstall="+c.CanInstall+"; CanRestore="+c.CanRestore);
                        }
                    }
                    log.AddRange(warnings);
                    File.WriteAllLines(Path.Combine(p,"discover-report-"+Guid.NewGuid().ToString("N")+".txt"),log.ToArray(),new UTF8Encoding(false));return 0;
                }catch(Exception e){
                    File.WriteAllText(Path.Combine(args[1],"discover-error-"+Guid.NewGuid().ToString("N")+".txt"),e.ToString());return 1;
                }
            }
            if(args.Length!=0)return 2;
            Application.Run(new MainForm(true));return 0;
        }
    }
}
