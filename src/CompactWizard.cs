using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

internal static class Display
{
    internal static string MiB(long? n){return n.HasValue?(n.Value/1048576d).ToString("0.0")+" MiB":"No disponible";}
    internal static string Ram(IEnumerable<Node> list)
    {
        var nodes=list.ToList();
        var known=nodes.Where(n=>n.Ram.HasValue).ToList();
        if(known.Count==0)return "No disponible";
        string used=MiB(known.Sum(n=>n.Ram.Value));
        return known.Count==nodes.Count?used:"Al menos "+used+" ("+known.Count+"/"+nodes.Count+" medidos)";
    }
    internal static string Cpu(double? v){return v.HasValue?v.Value.ToString("0.0")+"% del equipo":"No comparable";}
    internal static string Delta(Snapshot before,Snapshot after)
    {
        if(!before.Ram.HasValue||!after.Ram.HasValue)return "RAM: faltan datos comparables.";
        long diff=after.Ram.Value-before.Ram.Value;
        return "Variación de RAM: "+(diff/1048576d).ToString("+0.0;-0.0;0.0")+" MiB"+
            (before.Ram.Value>0?" ("+(100d*diff/before.Ram.Value).ToString("+0.0;-0.0;0.0")+"%)":"")+".";
    }
    internal static bool CanCompact(Snapshot snap,int selection,bool busy)
    {return !busy && snap!=null && selection>0;}
}
internal sealed class CompactWizard : Form
{
    private readonly AppGroup app;
    private readonly Node[] chosen;
    private readonly Snapshot original;
    private readonly KnownApp profile;
    private readonly Label heading=new Label(), hint=new Label();
    private readonly TextBox report=new TextBox();
    private readonly CheckBox accept=new CompactDeskAppearance.MotionCheckBox();
    private readonly Button next=new CompactDeskAppearance.MotionButton(), cancel=new CompactDeskAppearance.MotionButton();
    private Snapshot before;
    private int stage;
    private bool busy;
    internal CompactWizard(AppGroup app,Snapshot snap,IEnumerable<Node> selection,KnownApp profile)
    {
        this.app=app;original=snap;chosen=selection.ToArray();this.profile=profile;
        Text="Compactar · "+app.Name;Size=new Size(820,630);MinimumSize=new Size(710,510);
        StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10F);
        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(17)};
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        heading.AutoSize=true;heading.Font=new Font(Font,FontStyle.Bold);heading.Padding=new Padding(0,0,0,8); layout.Controls.Add(heading,0,0);
        hint.AutoSize=true;hint.MaximumSize=new Size(650,0);hint.Padding=new Padding(0,0,0,8);layout.Controls.Add(hint,0,1);
        report.Multiline=true;report.ReadOnly=true;report.Dock=DockStyle.Fill;report.ScrollBars=ScrollBars.Vertical;layout.Controls.Add(report,0,2);
        accept.AutoSize=true;accept.Padding=new Padding(0,8,0,2);accept.CheckedChanged+=delegate{SetButtons();};layout.Controls.Add(accept,0,3);
        var bar=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,AutoSize=true,Dock=DockStyle.Fill};layout.Controls.Add(bar,0,4);
        next.AutoSize=true;next.Padding=new Padding(9,3,9,3);next.Click+=delegate{Continue();};
        cancel.Text="Cancelar";cancel.AutoSize=true;cancel.Padding=new Padding(7,3,7,3);cancel.DialogResult=DialogResult.Cancel;
        bar.Controls.Add(next);bar.Controls.Add(cancel);
        CancelButton=cancel;AcceptButton=next;
        Render();
    }
    private static string SettingAdvice(KnownApp p)
    {
        return p==null ? "Si la app tiene un ajuste para la función elegida, usa ese ajuste. Si no, no fuerces su proceso." : p.Advice();
    }
    internal static bool SameTarget(Node n,IEnumerable<Node> current)
    {return current.Any(a=>a.Id==n.Id&&a.Start==n.Start&&a.Role==n.Role);}
    internal static bool SelfTest()
    {
        var a=new Node {Id=51,Start=12,Ram=10*1048576,Role="Servicio de red"};
        var b=new Node {Id=51,Start=13,Ram=5*1048576,Role="Servicio de red"};
        var old=new Snapshot{Nodes=new List<Node>{a}};
        var newer=new Snapshot{Nodes=new List<Node>{b}};
        return Catalog.Count>=150 && Catalog.Find("spotify.EXE").Name=="Spotify" && Catalog.Find("ChatGPT")!=null &&
            Catalog.Find("x-not-catalogued")==null &&
            Catalog.Match(a,new HashSet<string>{a.Role}) &&
            !Catalog.Match(new Node{Role="Proceso principal"},new HashSet<string>{"Proceso principal"}) &&
            Display.CanCompact(old,1,false)&&!Display.CanCompact(old,0,false)&&!Display.CanCompact(old,1,true) &&
            !Display.CanCompact(null,1,false) && SameTarget(a,new[]{a}) && !SameTarget(a,new[]{b}) &&
            Display.Delta(old,newer).Contains("-50") && Display.Ram(new[]{new Node(),a}).Contains("1/2");
    }
    internal bool UiGate(){return !next.Enabled&&accept.Visible;}
    private void Render()
    {
        accept.Checked=false;
        if(stage==0)
        {
            heading.Text="1 de 3 · Advertencias e impacto previsto";
            hint.Text="Marcar una fila no desactiva nada. CompactDesk no fuerza el cierre de procesos ni puede predecir con fiabilidad los MiB que se liberarían.";
            var s=new StringBuilder();
            s.AppendLine("RAM privada del grupo en la inspección: "+Display.Ram(original.Nodes));
            s.AppendLine("RAM privada usada por "+chosen.Length+" procesos seleccionados: "+Display.Ram(chosen));
            if(original.Ram.GetValueOrDefault()>0&&chosen.All(n=>n.Ram.HasValue))
                s.AppendLine("Proporción de la RAM privada medida: "+(100d*chosen.Sum(n=>n.Ram.Value)/original.Ram.Value).ToString("0.0")+"% (no equivale a ahorro).");
            s.AppendLine("CPU y ahorro: se comparan después de probar un cambio; no se estiman a partir de los hilos.").AppendLine();
            foreach(var g in chosen.GroupBy(n=>n.Role)){
                s.AppendLine(g.Key+" · "+g.Count()+" · "+Display.Ram(g));
                s.AppendLine("PIDs: "+string.Join(", ",g.Select(n=>n.Id))+". "+Scan.Risk(g.Key)).AppendLine();
            }
            s.AppendLine("Alternativa: "+SettingAdvice(profile));
            report.Text=s.ToString();
            accept.Text="Entiendo que la selección no es una estimación de ahorro.";
        }
        else if(stage==1)
        {
            heading.Text="2 de 3 · Antes y ajuste manual";
            hint.Text="Aplica un único cambio reversible en la app y repite la misma actividad. No reinicies la app durante esta comparación.";
            report.Text="ANTES · RAM privada: "+Display.Ram(before.Nodes)+" · CPU: "+Display.Cpu(before.Cpu)+Environment.NewLine+Environment.NewLine+
                SettingAdvice(profile)+Environment.NewLine+Environment.NewLine+
                "También puedes probar el modo de eficiencia de Windows si está disponible (Ctrl+Mayús+Esc). Cambia la prioridad de CPU: no es una reducción de RAM. Puede ralentizar la app activa. Revierte el cambio si notas problemas.";
            accept.Text="Apliqué un cambio y puedo repetir la misma prueba.";
        }
        else
        {
            heading.Text="3 de 3 · Resultado";
            hint.Text="Comparación medida de la misma instancia. Es una observación, no una garantía ni una prueba de causalidad.";
        }
        SetButtons();
    }
    private void SetButtons()
    {
        accept.Visible=stage<2;accept.Enabled=!busy;
        next.Text=stage==0?"Continuar · medir antes":stage==1?"Medir después":"Cerrar";
        next.Enabled=!busy&&(stage==2||accept.Checked);
        cancel.Visible=stage<2;
    }
    private void Continue()
    {
        if(!next.Enabled)return;
        if(stage==2){DialogResult=DialogResult.OK;Close();return;}
        int measuringStage=stage;
        busy=true;SetButtons();hint.Text="Midiendo unos segundos…";
        var work=new BackgroundWorker();
        work.DoWork+=delegate(object sender,DoWorkEventArgs e){
            if(measuringStage==0)
            {
                var snap=Scan.Read(app,true);
                if(chosen.Any(n=>!SameTarget(n,snap.Nodes)))
                    throw new InvalidOperationException("Cambió algún proceso seleccionado. Cancela, pulsa Actualizar y vuelve a elegir.");
            }
            e.Result=Scan.Measure(app);
        };
        work.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            work.Dispose();if(IsDisposed)return;
            busy=false;
            if(e.Error!=null){hint.Text=e.Error.Message;accept.Checked=false;SetButtons();return;}
            var snap=(Snapshot)e.Result;
            if(measuringStage==0){before=snap;stage=1;Render();return;}
            stage=2;Render();
            report.Text="ANTES · RAM privada: "+Display.Ram(before.Nodes)+" · CPU: "+Display.Cpu(before.Cpu)+Environment.NewLine+
                "DESPUÉS · RAM privada: "+Display.Ram(snap.Nodes)+" · CPU: "+Display.Cpu(snap.Cpu)+Environment.NewLine+
                Environment.NewLine+Display.Delta(before,snap)+Environment.NewLine+
                "Procesos observados: "+before.Nodes.Count+" → "+snap.Nodes.Count+"."+Environment.NewLine+
                "Si cambió la carga de trabajo, repite antes de concluir que el ajuste ayudó.";
        };
        work.RunWorkerAsync();
    }
}

