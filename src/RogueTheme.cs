using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ReeLou.RogueTraderInstaller {
    // Presentation only; no installer or security logic.
    internal static class RogueTheme {
        private static readonly Color Ink=Color.FromArgb(21,22,25);
        private static readonly Color Panel=Color.FromArgb(32,34,38);
        private static readonly Color PanelRaised=Color.FromArgb(43,45,49);
        private static readonly Color Ivory=Color.FromArgb(235,231,221);
        private static readonly Color Muted=Color.FromArgb(190,186,178);
        private static readonly Color Brass=Color.FromArgb(192,157,94);
        private static readonly Color Burgundy=Color.FromArgb(91,36,43);
        private static readonly Color Border=Color.FromArgb(83,77,66);
        private static readonly Color Disabled=Color.FromArgb(53,54,57);
        private static readonly Color DisabledText=Color.FromArgb(155,153,151);
        private const string Asset="ReeLou.RogueTraderInstaller.ImperialDeck.png";

        public static string Welcome {
            get {
                return "PRŮVODCE INSTALACÍ\r\n\r\n"
                    +"01   Vyberte instalaci Rogue Trader nebo ji vyhledejte ve Steamu.\r\n\r\n"
                    +"02   Ověřit: kontrola verze, integrity souborů a českých fontů.\r\n\r\n"
                    +"03   Nainstalovat: bezpečné uložení zálohy a instalace češtiny.\r\n\r\n"
                    +"04   Vrátit předchozí stav: přesná obnova souborů ze zálohy.\r\n\r\n"
                    +"Ostatní modifikace a nastavení hry zůstanou beze změny.\r\n"
                    +"Počkejte na ukončení hry před instalací nebo obnovou.";
            }
        }
        public static void Apply(Form form, TableLayoutPanel original) {
            if(form==null||original==null||original.Parent!=form)
                throw new InvalidOperationException("Vizuální rozhraní očekává původní hlavní panel.");
            form.SuspendLayout();
            form.BackColor=Ink;
            form.ForeColor=Ivory;
            form.ClientSize=new Size(1160,660);
            form.MinimumSize=new Size(970,585);
            form.StartPosition=FormStartPosition.CenterScreen;
            // Keep the original accessible controls and handlers; decorate without changing their order.
            form.Controls.Remove(original);
            var shell=new TableLayoutPanel();
            shell.Name="ImperialShell";
            shell.Dock=DockStyle.Fill;
            shell.Margin=Padding.Empty;
            shell.Padding=Padding.Empty;
            shell.BackColor=Ink;
            shell.ColumnCount=2;
            shell.RowCount=1;
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30F));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,70F));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100F));
            var art=new Banner();
            art.Dock=DockStyle.Fill;
            art.Margin=Padding.Empty;
            art.TabStop=false;
            art.AccessibleName="Ilustrace gotického můstku vesmírné lodi";
            original.Margin=Padding.Empty;
            original.Padding=new Padding(28,22,28,21);
            original.BackColor=Ink;
            original.Dock=DockStyle.Fill;
            StyleTree(original);
            shell.Controls.Add(art,0,0);
            shell.Controls.Add(original,1,0);
            form.Controls.Add(shell);
            form.ResumeLayout(true);
        }

        private static void StyleTree(Control root) {
            foreach(Control c in root.Controls) {
                if(c is Button) {
                    var b=(Button)c;
                    b.FlatStyle=FlatStyle.Flat;
                    b.FlatAppearance.BorderSize=1;
                    b.FlatAppearance.BorderColor=Border;
                    b.UseVisualStyleBackColor=false;
                    b.Cursor=Cursors.Hand;
                    b.Font=new Font("Segoe UI",10F,FontStyle.Bold);
                    if(b.Text.IndexOf("Nainstalovat",StringComparison.OrdinalIgnoreCase)>=0)
                        b.FlatAppearance.BorderColor=Brass;
                    b.Paint+=delegate(object sender, PaintEventArgs e) {
                        if(b.Enabled)return;
                        using(var fill=new SolidBrush(Disabled)) e.Graphics.FillRectangle(fill,b.ClientRectangle);
                        using(var pen=new Pen(Border)) e.Graphics.DrawRectangle(pen,0,0,b.Width-1,b.Height-1);
                        TextRenderer.DrawText(e.Graphics,b.Text,b.Font,b.ClientRectangle,DisabledText,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                    };
                    b.EnabledChanged+=delegate { StyleButton(b); };
                    StyleButton(b);
                } else if(c is TextBoxBase) {
                    var tb=(TextBoxBase)c;
                    tb.BackColor=Panel;
                    tb.ForeColor=Ivory;
                    tb.BorderStyle=BorderStyle.FixedSingle;
                    tb.Font=new Font("Segoe UI",11F,FontStyle.Regular);
                    if(tb is TextBox) { ((TextBox)tb).WordWrap=true; ((TextBox)tb).ScrollBars=ScrollBars.Vertical; }
                } else if(c is ComboBox) {
                    var combo=(ComboBox)c;
                    combo.BackColor=PanelRaised;
                    combo.ForeColor=Ivory;
                    combo.FlatStyle=FlatStyle.Flat;
                    combo.DrawMode=DrawMode.OwnerDrawFixed;
                    combo.DrawItem+=delegate(object sender, DrawItemEventArgs e) {
                        bool selected=(e.State&DrawItemState.Selected)!=0;
                        using(var brush=new SolidBrush(selected?Burgundy:PanelRaised))e.Graphics.FillRectangle(brush,e.Bounds);
                        string label=e.Index>=0?combo.GetItemText(combo.Items[e.Index]):"Vyberte instalaci hry";
                        TextRenderer.DrawText(e.Graphics,label,combo.Font,e.Bounds,Ivory,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                        e.DrawFocusRectangle();
                    };
                } else if(c is Label) {
                    var label=(Label)c;
                    label.BackColor=Color.Transparent;
                    // Main headings get a restrained old-style serif; all operational UI stays Segoe.
                    if(label.Font.Bold && label.Font.Size>=14F) {
                        label.Font=new Font("Georgia",17F,FontStyle.Bold);
                        label.ForeColor=Brass;
                    } else {
                        label.ForeColor=Muted;
                    }
                } else if(c is Panel||c is TableLayoutPanel||c is FlowLayoutPanel) {
                    c.BackColor=Ink;
                    c.ForeColor=Ivory;
                }
                if(c.HasChildren) StyleTree(c);
            }
        }

        private static void StyleButton(Button b) {
            bool primary=b.Text.IndexOf("Nainstalovat",StringComparison.OrdinalIgnoreCase)>=0;
            bool restore=b.Text.IndexOf("Vrátit",StringComparison.OrdinalIgnoreCase)>=0;
            b.BackColor=!b.Enabled?Disabled:primary?Brass:restore?Burgundy:PanelRaised;
            b.ForeColor=!b.Enabled?DisabledText:primary?Ink:Ivory;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(223,185,111):Color.FromArgb(70,67,61);
            b.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(160,129,75):Panel;
        }

        private sealed class Banner : Control {
            private Image art;
            private Font kicker, headline, foot;
            public Banner() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                BackColor=Ink;
                using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream(Asset)) {
                    if(s!=null) using(Image i=Image.FromStream(s)) art=new Bitmap(i);
                }
                kicker=new Font("Segoe UI",10F,FontStyle.Bold);
                headline=new Font("Georgia",25F,FontStyle.Bold);
                foot=new Font("Segoe UI",9F,FontStyle.Regular);
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                Graphics g=e.Graphics;
                Rectangle bounds=ClientRectangle;
                if(bounds.Width<1||bounds.Height<1)return;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                if(art!=null) {
                    float scale=Math.Max((float)bounds.Width/art.Width,(float)bounds.Height/art.Height);
                    float w=art.Width*scale,h=art.Height*scale;
                    g.DrawImage(art,(bounds.Width-w)/2F,(bounds.Height-h)/2F,w,h);
                }
                int lower=(int)(bounds.Height*0.68);
                using(var overlay=new LinearGradientBrush(new Rectangle(0,lower,bounds.Width,bounds.Height-lower),Color.FromArgb(0,10,9,10),Color.FromArgb(235,12,11,13),90F))
                    g.FillRectangle(overlay,0,lower,bounds.Width,bounds.Height-lower);
                int inset=Math.Max(16,bounds.Width/12);
                int footY=bounds.Height-42;
                int titleY=footY-105;
                Rectangle label=new Rectangle(inset,titleY-28,bounds.Width-2*inset,24);
                TextRenderer.DrawText(g,"WARHAMMER 40,000",kicker,label,Brass,TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g,"ROGUE\nTRADER",headline,new Rectangle(inset,titleY,bounds.Width-2*inset,92),Ivory,TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.WordBreak);
                using(var rule=new Pen(Brass,1F))g.DrawLine(rule,inset,footY-9,bounds.Width-inset,footY-9);
                TextRenderer.DrawText(g,"Česká lokalizace  •  v0351",foot,new Rectangle(inset,footY,bounds.Width-2*inset,25),Muted,TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
                using(var edge=new Pen(Brass,2F))g.DrawLine(edge,bounds.Width-1,0,bounds.Width-1,bounds.Height);
            }
            protected override void Dispose(bool disposing) {
                if(disposing){if(art!=null)art.Dispose(); if(kicker!=null)kicker.Dispose();if(headline!=null)headline.Dispose();if(foot!=null)foot.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
