using System;
using System.Windows.Forms;
class UiSmoke {
 [STAThread] static int Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var w=new CompactMainForm()){w.CreateControl();if(!w.Text.StartsWith("CompactDesk")||w.Visible||!w.UiGate())return 1;}
  Console.WriteLine("PASS: CompactDesk ventana inicial y estados, sin mostrarla.");return 0;
 }
}