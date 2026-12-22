using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class SelectionAssistant : Form
{
    private static readonly string[] Captions={
        "Informes de errores","Cámara y captura de vídeo","Audio, voz y reproducción",
        "Red y sincronización","Interfaz y vistas","Aceleración gráfica y efectos"
    };
    private readonly CheckBox[] boxes=new CompactDeskAppearance.MotionCheckBox[Catalog.Roles.Length];
    private readonly CheckState[] original=new CheckState[Catalog.Roles.Length];
    private readonly Button apply=new CompactDeskAppearance.MotionButton();
    internal readonly Dictionary<string,bool> Changes=new Dictionary<string,bool>();
    internal SelectionAssistant(string app,IEnumerable<Node> snapshot,IEnumerable<int> marked)
    {
        var nodes=snapshot.ToArray();
        var covered=new HashSet<int>(marked);
        Text="Asistente de selección · "+app;
        AutoScaleMode=AutoScaleMode.Font;
        Font=new Font("Segoe UI",10.5f);
        ClientSize=new Size(600,392);
        MinimumSize=new Size(582,418);
        StartPosition=FormStartPosition.CenterParent;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=5};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        var title=new Label{Text="¿Qué no usas o prefieres revisar?",AutoSize=true,Font=new Font(Font,FontStyle.Bold),Margin=new Padding(0,0,0,6)};
        layout.Controls.Add(title,0,0);
        var summary=new Label{Text="Elige las funciones que quieres revisar en "+app+".",AutoSize=true,
            MaximumSize=new Size(510,0),Margin=new Padding(0,0,0,11)};
        layout.Controls.Add(summary,0,1);
        var list=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,
            WrapContents=false,AutoScroll=true,Padding=new Padding(0,1,0,0)};
        layout.Controls.Add(list,0,2);
        for(int i=0;i<boxes.Length;i++)
        {
            string role=Catalog.Roles[i];
            var members=nodes.Where(n=>n.Role==role).ToList();
            int selected=members.Count(n=>covered.Contains(n.Id));
            original[i]=selected==0?CheckState.Unchecked:(selected==members.Count?CheckState.Checked:CheckState.Indeterminate);
            string count=members.Count==0?"No detectado":members.Count==1?"1 proceso":members.Count+" procesos";
            var b=new CompactDeskAppearance.MotionCheckBox {Text=Captions[i]+"  ·  "+count,AutoSize=true,
                Margin=new Padding(0,3,8,6),Enabled=members.Count>0,CheckState=original[i]};
            boxes[i]=b;
            list.Controls.Add(b);
            b.CheckStateChanged+=delegate{UpdateChanges();};
        }
        var note=new Label{Text="Aplicar solo cambia las marcas de la lista principal. No desactiva ni cierra procesos. Las opciones sin un proceso identificado quedan bloqueadas.",
            AutoSize=true,MaximumSize=new Size(510,0),Margin=new Padding(0,9,0,9)};
        layout.Controls.Add(note,0,3);
        var bar=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,AutoSize=true,Dock=DockStyle.Fill};
        apply.Text="Aplicar selección";apply.AutoSize=true;apply.Padding=new Padding(7,3,7,3);
        apply.Click+=delegate{if(Changes.Count>0){DialogResult=DialogResult.OK;Close();}};
        var cancel=new CompactDeskAppearance.MotionButton{Text="Cancelar",AutoSize=true,DialogResult=DialogResult.Cancel,Padding=new Padding(6,3,6,3)};
        bar.Controls.Add(apply);bar.Controls.Add(cancel);
        layout.Controls.Add(bar,0,4);AcceptButton=apply;CancelButton=cancel;
        UpdateChanges();
    }
    private void UpdateChanges()
    {
        Changes.Clear();
        for(int i=0;i<boxes.Length;i++)
            if(boxes[i]!=null && boxes[i].Enabled && boxes[i].CheckState!=original[i] && boxes[i].CheckState!=CheckState.Indeterminate)
                Changes[Catalog.Roles[i]]=boxes[i].Checked;
        apply.Enabled=Changes.Count>0;
    }
    internal static int SelfTest()
    {
        var nodes=new[]{new Node{Id=1,Role=Catalog.Roles[0]},new Node{Id=2,Role=Catalog.Roles[2]},
            new Node{Id=3,Role=Catalog.Roles[2]}};
        using(var f=new SelectionAssistant("Spotify",nodes,new[]{2}))
        {
            int exit=7;
            f.Shown+=delegate{
                bool fit=true;
                // Verify the real form layout in normal, minimum-width and maximized states.
                for(int variant=0;variant<3;variant++)
                {
                    if(variant==1)f.Size=f.MinimumSize;
                    if(variant==2)f.WindowState=FormWindowState.Maximized;
                    f.PerformLayout();
                    var list=f.boxes[0].Parent;
                    list.PerformLayout();
                    for(int i=0;i<f.boxes.Length;i++)
                    {
                        var row=f.boxes[i];
                        var ideal=row.GetPreferredSize(Size.Empty);
                        if(row.Width<ideal.Width || row.Height<ideal.Height || row.Right>list.ClientSize.Width ||
                           !row.Text.StartsWith(Captions[i]+"  ·  ") || i>0 &&
                           (row.Top<=f.boxes[i-1].Top || row.Top-f.boxes[i-1].Bottom>16)) fit=false;
                    }
                    if(f.Controls.OfType<TableLayoutPanel>().First().GetControlFromPosition(0,2).Controls.Count!=f.boxes.Length)fit=false;
                }
                fit=fit&&f.boxes[0].Text.EndsWith("1 proceso")&&f.boxes[2].Text.EndsWith("2 procesos")&&
                    f.boxes[5].Text.EndsWith("No detectado");
                bool model=!f.apply.Enabled && f.boxes[0].Enabled && !f.boxes[1].Enabled &&
                    f.boxes[2].CheckState==CheckState.Indeterminate;
                f.boxes[0].Checked=true;
                if(fit && model && f.apply.Enabled && f.Changes.Count==1 && f.Changes[Catalog.Roles[0]])
                    exit=0;
                f.BeginInvoke((MethodInvoker)delegate{f.Close();});
            };
            f.ShowDialog();
            return exit;
        }
    }
}
