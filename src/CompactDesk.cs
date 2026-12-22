using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Threading;
using System.Windows.Forms;

internal sealed class Node
{
    internal int Id,Parent,Threads;
    internal string Name,Role;
    internal bool Visible;
    internal long Start;
    internal long? Ram,Commit,Cpu;
}
internal sealed class AppGroup
{
    internal int Id;
    internal long Start;
    internal string Name;
    public override string ToString(){var known=Catalog.Find(Name);return (known==null?Name:known.Name)+" · "+Id;}
}
internal sealed class Snapshot
{
    internal List<Node> Nodes;
    internal double? Cpu;
    internal long? Ram {get{return Nodes.Any(n=>!n.Ram.HasValue)?(long?)null:Nodes.Sum(n=>n.Ram.Value);}}
}
internal static class Scan
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Mem
    {
        public uint Size, PageFaults;
        public UIntPtr Peak, Working, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, PrivateCommit, PrivateWorking;
        public ulong SharedCommit;
    }
    [DllImport("kernel32.dll", SetLastError=true)]
    private static extern SafeFileHandle OpenProcess(uint rights,bool inherit,int pid);
    [DllImport("psapi.dll", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessMemoryInfo(SafeFileHandle process,ref Mem buffer,uint length);

    private static void ReadMemory(Node n)
    {
        using(var h=OpenProcess(0x1000,false,n.Id))
        {
            if(h==null || h.IsInvalid)return;
            var m=new Mem { Size=(uint)Marshal.SizeOf(typeof(Mem)) };
            if(GetProcessMemoryInfo(h,ref m,m.Size))
            {
                n.Ram=(long)m.PrivateWorking.ToUInt64();
                n.Commit=(long)m.PrivateCommit.ToUInt64();
            }
        }
    }
    internal static string Role(string args,bool root)
    {
        if(root)return "Proceso principal";
        var type=Flag(args,"type");
        var service=Flag(args,"utility-sub-type");
        if(type=="renderer")return "Interfaz / renderizado";
        if(type=="gpu-process")return "Gráficos / GPU";
        if(type=="crashpad-handler")return "Informes de fallos";
        if(type=="utility")
        {
            if(service=="network.mojom.NetworkService")return "Servicio de red";
            if(service=="audio.mojom.AudioService")return "Servicio de audio";
            if(service=="video_capture.mojom.VideoCaptureService")return "Captura de vídeo";
            return "Utilidad (función no confirmada)";
        }
        return "Función no identificada";
    }
    private static string Flag(string args,string name)
    {
        var found=Regex.Match(args??"", "(?:^|\\s)--"+name+"=(?:\"([a-zA-Z0-9_.-]+)\"|([a-zA-Z0-9_.-]+))(?=\\s|$)",RegexOptions.CultureInvariant);
        return !found.Success?"":found.Groups[1].Success?found.Groups[1].Value:found.Groups[2].Value;
    }
    internal static string Risk(string role)
    {
        if(role=="Interfaz / renderizado")return "Podría dejar la ventana en blanco o destruir el estado de una vista.";
        if(role=="Servicio de audio")return "Podría cortar la reproducción, voz o salida de audio.";
        if(role=="Servicio de red")return "Podría cortar streaming, mensajes, sesiones o peticiones.";
        if(role=="Gráficos / GPU")return "Podría causar parpadeos, pérdida de vídeo o reiniciar la interfaz.";
        if(role=="Captura de vídeo")return "Podría interrumpir vídeo o captura que ya esté en curso.";
        if(role=="Informes de fallos")return "Podría perder informes de errores; la app puede relanzarlo.";
        if(role=="Proceso principal")return "Cerrar a la fuerza puede perder trabajo o cerrar toda la aplicación.";
        return "Impacto desconocido: podría ser indispensable para una función visible.";
    }
    private static List<Node> Topology()
    {
        int session;
        using(var own=Process.GetCurrentProcess())session=own.SessionId;
        var result=new List<Node>();
        using(var src=new ManagementObjectSearcher("SELECT Name,ProcessId,ParentProcessId,CreationDate FROM Win32_Process WHERE SessionId="+session))
        using(var rows=src.Get())
        foreach(ManagementObject row in rows) using(row)
        {
            string created=row["CreationDate"] as string;
            if(string.IsNullOrEmpty(created))continue;
            var n=new Node{Id=(int)(uint)row["ProcessId"],Parent=(int)(uint)row["ParentProcessId"],
                Name=(string)row["Name"],Start=ManagementDateTimeConverter.ToDateTime(created).ToUniversalTime().Ticks};
            try{using(var proc=Process.GetProcessById(n.Id)) n.Visible=proc.MainWindowHandle!=IntPtr.Zero;} catch (Exception){}
            result.Add(n);
        }
        return result;
    }
    internal static List<AppGroup> Apps()
    {
        var all=Topology();
        return all.Where(n=>n.Visible||Catalog.Find(n.Name)!=null)
            .Where(n=>!Regex.IsMatch(n.Name??"",@"^(explorer|taskmgr|CompactDesk.*)\.exe$",RegexOptions.IgnoreCase))
            .Where(n=>!all.Any(p=>n.Parent==p.Id&&p.Start<=n.Start&&string.Equals(n.Name,p.Name,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(n=>n.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(n=>n.Id)
            .Select(n=>new AppGroup{Id=n.Id,Start=n.Start,Name=Path.GetFileNameWithoutExtension(n.Name)}).ToList();
    }
    internal static Snapshot Read(AppGroup app,bool roles)
    {
        var nodes=Topology();
        var root=nodes.SingleOrDefault(n=>n.Id==app.Id&&n.Start==app.Start);
        if(root==null)throw new InvalidOperationException("El proceso principal cambió o cerró. Actualiza la lista.");
        var tree=new List<Node>{root};
        var ids=new HashSet<int>{root.Id};
        for(int i=0;i<tree.Count;i++)
        foreach(Node n in nodes.Where(n=>n.Parent==tree[i].Id&&n.Start>=tree[i].Start))
            if(!(n.Visible && !string.Equals(root.Name,n.Name,StringComparison.OrdinalIgnoreCase)) && ids.Add(n.Id))tree.Add(n);
        foreach(var n in tree)
        {
            try
            {
                using(var p=Process.GetProcessById(n.Id))
                {
                    if(Math.Abs(p.StartTime.ToUniversalTime().Ticks-n.Start)>=TimeSpan.TicksPerSecond)continue;
                    ReadMemory(n);
                    if(!n.Commit.HasValue)n.Commit=p.PrivateMemorySize64;
                    n.Cpu=p.TotalProcessorTime.Ticks;
                    n.Threads=p.Threads.Count;
                }
            }catch(Exception){}
            n.Role=Role(null,n==root);
        }
        for(int i=0;i<tree.Count;i+=40)
        {
            if(!roles)continue;
            string q=string.Join(" OR ",tree.Skip(i).Take(40).Select(n=>"ProcessId="+n.Id));
            try{
                using(var src=new ManagementObjectSearcher("SELECT ProcessId,CreationDate,CommandLine FROM Win32_Process WHERE "+q))
                using(var rows=src.Get())
                foreach(ManagementObject row in rows)using(row){
                    var n=tree.FirstOrDefault(p=>p.Id==(int)(uint)row["ProcessId"]);
                    if(n==null || row["CreationDate"]==null ||
                        ManagementDateTimeConverter.ToDateTime((string)row["CreationDate"]).ToUniversalTime().Ticks!=n.Start)continue;
                    n.Role=Role(row["CommandLine"] as string,n==root);
                }
            }catch(ManagementException){}
        }
        return new Snapshot{Nodes=tree};
    }
    internal static Snapshot Measure(AppGroup app)
    {
        var watch=Stopwatch.StartNew();
        var first=Read(app,false);
        long started=watch.ElapsedTicks;
        Thread.Sleep(4000);
        var next=Read(app,false);
        double seconds=(watch.ElapsedTicks-started)/(double)Stopwatch.Frequency;
        bool same=next.Nodes.Count==first.Nodes.Count;
        double ticks=0;
        foreach(var n in next.Nodes){
            var p=first.Nodes.FirstOrDefault(x=>x.Id==n.Id&&x.Start==n.Start);
            if(p==null || !p.Cpu.HasValue || !n.Cpu.HasValue || n.Cpu<p.Cpu){same=false;continue;}
            ticks+=(n.Cpu.Value-p.Cpu.Value);
        }
        if(same)next.Cpu=Math.Max(0,100*ticks/(seconds*TimeSpan.TicksPerSecond*Environment.ProcessorCount));
        return next;
    }
}
internal sealed class CompactMainForm : Form
{
    private readonly ListBox apps=new ListBox();
    private readonly ListView parts=new AnimationList();
    private readonly Label status=new Label(), detail=new Label(), catalogLabel=new Label();
    private readonly Button refresh, assistant, compact, appearanceButton;
    private AppearanceController appearance;
    private readonly ColumnFit columnFit;
    private bool busy,pendingRefresh,loading;
    private Snapshot view;
    private AppGroup inspected;

    internal CompactMainForm()
    {
        Text="CompactDesk 0.9 · Procesos y recursos";Size=new Size(1220,730);MinimumSize=new Size(945,600);
        Font=new Font("Segoe UI",10f);StartPosition=FormStartPosition.CenterScreen;WindowState=FormWindowState.Maximized;KeyPreview=true;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var root=new AnimationSurface{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(14)};
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,275));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));Controls.Add(root);
        var top=new AnimationRow{AutoSize=true,Dock=DockStyle.Top,Padding=new Padding(0,0,0,5)};
        refresh=Btn("Actualizar",LoadApps);assistant=Btn("Asistente de selección",OpenAssistant);compact=Btn("Compactar",OpenWizard);appearanceButton=Btn("Apariencia",delegate{appearance.Open();});
        top.Controls.AddRange(new Control[]{refresh,assistant,compact,appearanceButton});
        root.Controls.Add(top,0,0);root.SetColumnSpan(top,2);
        var side=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
        side.RowStyles.Add(new RowStyle(SizeType.AutoSize));side.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        catalogLabel.AutoSize=true;catalogLabel.MaximumSize=new Size(263,0);catalogLabel.Padding=new Padding(2,3,0,4);
        side.Controls.Add(catalogLabel,0,0);apps.Dock=DockStyle.Fill;side.Controls.Add(apps,0,1);root.Controls.Add(side,0,1);
        apps.SelectedIndexChanged+=delegate{if(!busy&&!loading)Inspect();};
        parts.Dock=DockStyle.Fill;parts.View=View.Details;parts.CheckBoxes=true;parts.FullRowSelect=true;
        parts.Columns.Add("Proceso / PID",192);parts.Columns.Add("Papel probable",185);parts.Columns.Add("RAM privada",104);
        parts.Columns.Add("Comprometida",124);parts.Columns.Add("Hilos",58);
        columnFit=new ColumnFit(parts,new[]{105,112,86,106,50});
        parts.ItemChecked+=delegate{if(!loading)UpdateSelection();};
        parts.SelectedIndexChanged+=delegate{if(!loading)UpdateSelection();};root.Controls.Add(parts,1,1);
        detail.AutoSize=true;detail.MaximumSize=new Size(920,0);detail.Padding=new Padding(0,7,0,5);
        status.AutoSize=true;status.MaximumSize=new Size(920,0);status.Padding=new Padding(0,4,0,0);
        root.Controls.Add(detail,0,2);root.SetColumnSpan(detail,2);
        root.Controls.Add(status,0,3);root.SetColumnSpan(status,2);
        appearance=new AppearanceController(this,root);
        UpdateSelection();
        Shown+=delegate{LoadApps();};
        KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.F5){e.Handled=true;LoadApps();}};
    }
    internal bool UiGate(){return refresh.Enabled && appearanceButton.Enabled && !assistant.Enabled && !compact.Enabled;}
    private static Button Btn(string label,Action click)
    {
        var b=new CompactDeskAppearance.MotionButton{AutoSize=true,Text=label,Padding=new Padding(7,3,7,3)};
        b.Click+=delegate{click();};return b;
    }
    private void OpenAssistant()
    {
        if(!assistant.Enabled||inspected==null||view==null)return;
        var rows=parts.Items.Cast<ListViewItem>().Where(row=>row.Tag is Node).ToList();
        var seen=rows.Where(row=>row.Checked).Select(row=>((Node)row.Tag).Id).ToArray();
        var app=Catalog.Find(inspected.Name);
        if(app==null)return;
        using(var dialog=new SelectionAssistant(app.Name,view.Nodes,seen))
        {
            dialog.Icon=Icon;appearance.Style(dialog);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            loading=true;
            try
            {
                foreach(var row in rows)
                {
                    bool mark;
                    if(dialog.Changes.TryGetValue(((Node)row.Tag).Role,out mark))row.Checked=mark;
                }
            }
            finally {loading=false;}
            UpdateSelection();
        }
    }
    private void UpdateSelection()
    {
        var checkedRows=parts.CheckedItems.Cast<ListViewItem>().Select(x=>x.Tag as Node).Where(n=>n!=null).ToList();
        compact.Enabled=Display.CanCompact(view,checkedRows.Count,busy);
        assistant.Enabled=!busy && view!=null && inspected!=null && Catalog.Find(inspected.Name)!=null;
        if(view==null){detail.Text="Selecciona una aplicación para ver sus procesos.";return;}
        string msg="RAM privada del grupo: "+Display.Ram(view.Nodes)+".";
        if(checkedRows.Count>0)msg+=" RAM en uso por la selección: "+Display.Ram(checkedRows)+". No es ahorro previsto.";
        if(parts.SelectedItems.Count>0 && parts.SelectedItems[0].Tag is Node)msg+=" "+Scan.Risk(((Node)parts.SelectedItems[0].Tag).Role);
        detail.Text=msg;
    }
    private void Clear()
    {
        view=null;inspected=null;loading=true;parts.Items.Clear();columnFit.Queue();loading=false;
        catalogLabel.Text="Aplicaciones · "+Catalog.Count+" perfiles conocidos";UpdateSelection();
    }
    private void Work<T>(string label,Func<T> work,Action<T> done)
    {
        if(busy)return;
        busy=true;apps.Enabled=parts.Enabled=false;UpdateSelection();status.Text=label;
        var bw=new BackgroundWorker();
        bw.DoWork+=delegate(object sender,DoWorkEventArgs e){e.Result=work();};
        bw.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
            bw.Dispose();if(IsDisposed)return;
            busy=false;apps.Enabled=parts.Enabled=true;
            if(e.Error!=null)status.Text="No disponible: "+e.Error.Message;
            else done((T)e.Result);
            if(pendingRefresh){pendingRefresh=false;LoadApps();return;}UpdateSelection();
        };
        bw.RunWorkerAsync();
    }
    private void LoadApps()
    {
        if(busy){pendingRefresh=true;status.Text="Actualización programada al terminar la lectura actual.";return;}
        var former=apps.SelectedItem as AppGroup;Clear();
        Work("Buscando aplicaciones abiertas…",Scan.Apps,delegate(List<AppGroup> found){
            loading=true;apps.Items.Clear();apps.Items.AddRange(found.ToArray());
            int previous=former==null?-1:found.FindIndex(a=>a.Id==former.Id&&a.Start==former.Start);
            if(previous>=0)apps.SelectedIndex=previous;
            loading=false;status.Text=found.Count+" grupos encontrados. Selecciona uno para inspeccionarlo.";
            if(previous>=0&&!pendingRefresh)Inspect();
        });
    }
    private void Inspect()
    {
        var app=apps.SelectedItem as AppGroup;Clear();if(app==null)return;
        var profile=Catalog.Find(app.Name);
        Work("Leyendo procesos y memoria privada…",delegate{return Scan.Read(app,true);},delegate(Snapshot snap){
            view=snap;inspected=app;loading=true;parts.BeginUpdate();
            foreach(var n in snap.Nodes)
            {
                var row=new ListViewItem(new[]{n.Name+" · "+n.Id,n.Role,Display.MiB(n.Ram),Display.MiB(n.Commit),
                    n.Threads>0?n.Threads.ToString():"—"});row.Tag=n;parts.Items.Add(row);
            }
            parts.EndUpdate();columnFit.Queue();loading=false;
            catalogLabel.Text=profile!=null?profile.Name+" · "+profile.Family:"Aplicación sin perfil · selección manual";
            status.Text=profile!=null?"Marca procesos o abre el Asistente de selección.":"Marca los procesos que quieres revisar. Los papeles sin evidencia no se adivinan.";
            UpdateSelection();
        });
    }
    private void OpenWizard()
    {
        if(!compact.Enabled||view==null||inspected==null)return;
        var chosen=parts.CheckedItems.Cast<ListViewItem>().Select(x=>(Node)x.Tag).ToList();
        using(var wizard=new CompactWizard(inspected,view,chosen,Catalog.Find(inspected.Name)))
        {
            wizard.Icon=Icon;appearance.Style(wizard);wizard.ShowDialog(this);
        }
    }
}
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(args.Length==1 && args[0]=="--text-ui-test")return TextColorQa.Run();
        if(args.Length==2&&args[0]=="--self-test"){
            if(!CompactWizard.SelfTest())return 5;
            if(Scan.Role("--type=renderer",false)!="Interfaz / renderizado"||
                Scan.Role("--type=utility --utility-sub-type=network.mojom.NetworkService",false)!="Servicio de red"||
                Scan.Role("--fake--type=renderer",false)!="Función no identificada"||
                Scan.Role(null,true)!="Proceso principal")return 2;
            var result=new List<string>();
            var apps=Scan.Apps();
            if(apps.Count==0)return 3;
            foreach(var a in apps.OrderByDescending(a=>Regex.IsMatch(a.Name,"^(ChatGPT|Spotify)$",RegexOptions.IgnoreCase)).Take(6)){
                try{var snap=Scan.Read(a,true);result.Add(a+" | "+snap.Nodes.Count+" procesos | RAM disponible: "+snap.Ram.HasValue+" | "+string.Join(", ",snap.Nodes.Select(n=>n.Role).Distinct()));}
                catch(InvalidOperationException){}
            }
            var sample=apps.FirstOrDefault(a=>a.Name=="ChatGPT")??apps[0];
            try
            {
                var measure=Scan.Measure(sample);
                result.Add("Muestra real CPU (4 s): "+(measure.Cpu.HasValue?measure.Cpu.Value.ToString("0.00")+"%":"cambió el grupo")+
                    " | RAM por procesos: "+measure.Nodes.Count(n=>n.Ram.HasValue)+"/"+measure.Nodes.Count);
            }
            catch(InvalidOperationException){}
            result.Add("Perfiles: "+Catalog.Count);File.WriteAllLines(args[1],result);
            return result.Any(line=>line.Contains("RAM disponible: True"))?0:4;
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1 && args[0]=="--table-frame-test")return TableFrameQa.Run();
        if(args.Length==1 && args[0]=="--columns-ui-test")return ColumnFit.GuiTest();
        if(args.Length==1 && args[0]=="--assistant-ui-test")return SelectionAssistant.SelfTest();
        if(args.Length==1 && args[0]=="--ui-test")
        {
            using(var main=new CompactMainForm())
            using(var wizard=new CompactWizard(new AppGroup{Name="App demo"},new Snapshot{Nodes=new List<Node>()},new Node[0],null))
            {
                main.CreateControl();wizard.CreateControl();
                bool valid=main.UiGate();
                // Test the same initial button states on a shown modal; no action is applied.
                wizard.Shown+=delegate{valid=valid&&wizard.UiGate();wizard.BeginInvoke((MethodInvoker)delegate{wizard.Close();});};
                wizard.ShowDialog();
                return valid?0:6;
            }
        }
        Application.Run(new CompactMainForm());return 0;
    }
}

