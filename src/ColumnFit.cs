using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class ColumnFit
{
    private readonly ListView list;
    private readonly int[] minima, widths;
    private double[] preferred;
    private bool applying, queued;
    private int available;
    internal ColumnFit(ListView list,int[] minima)
    {
        this.list=list;this.minima=(int[])minima.Clone();
        widths=list.Columns.Cast<ColumnHeader>().Select(x=>x.Width).ToArray();
        preferred=widths.Select(w=>(double)w).ToArray();
        list.SizeChanged+=delegate{Queue();};list.HandleCreated+=delegate{Queue();};
        list.FontChanged+=delegate{Queue();};list.ColumnWidthChanging+=Changing;list.ColumnWidthChanged+=Changed;
        Queue();
    }
    private int ClientWidth
    {
        get { return list.ClientSize.Width; } // native client: border and scrollbar are outside this rectangle
    }
    internal void Queue()
    {
        if(queued||!list.IsHandleCreated||list.IsDisposed)return;
        queued=true;
        list.BeginInvoke((MethodInvoker)delegate{queued=false;if(!list.IsDisposed)Fit();});
    }
    internal static int[] Sizes(int total,int[] mins,double[] weights)
    {
        var result=new int[mins.Length];
        if(mins.Length==0||total<mins.Length)return result;
        int sum=mins.Sum(), assigned=0;
        double weight=weights.Sum(), carried=0;
        for(int i=0;i<mins.Length-1;i++)
        {
            double basis=total<sum ? (double)total*mins[i]/sum :
                mins[i]+(total-sum)*(weight>0 ? weights[i]/weight:1d/mins.Length);
            result[i]=Math.Max(1,(int)Math.Floor(basis+carried));
            carried+=basis-result[i];
            assigned+=result[i];
        }
        result[result.Length-1]=total-assigned;
        return result;
    }
    private void Write(int[] wanted)
    {
        applying=true;
        try
        {
            for(int i=0;i<widths.Length;i++)
            {
                widths[i]=wanted[i];
                if(list.Columns[i].Width!=wanted[i])list.Columns[i].Width=wanted[i];
            }
        }
        finally{applying=false;}
    }
    internal void Fit()
    {
        int current=ClientWidth;
        if(current<minima.Length)return;
        available=current;
        Write(Sizes(current,minima,preferred));
    }
    internal static int ClampPair(int index,int width,int[] previous,int[] mins)
    {
        if(index<0||index>=previous.Length-1)return index>=0&&index<previous.Length?previous[index]:0;
        int pair=previous[index]+previous[index+1];
        int lower=Math.Min(previous[index],mins[index]);
        int upper=Math.Max(previous[index],pair-mins[index+1]);
        return Math.Max(lower,Math.Min(upper,width));
    }
    private void Changing(object sender,ColumnWidthChangingEventArgs e)
    {
        if(applying||available==0)return;
        var at=e.ColumnIndex;
        if(at<0||at>=widths.Length)return;
        if(at==widths.Length-1)
        {
            e.NewWidth=widths[at];e.Cancel=true;return;
        }
        e.NewWidth=ClampPair(at,e.NewWidth,widths,minima);
    }
    private void Changed(object sender,ColumnWidthChangedEventArgs e)
    {
        if(applying||available==0)return;
        if(ClientWidth!=available){Fit();return;}
        int at=e.ColumnIndex;if(at<0||at>=widths.Length)return;
        var next=(int[])widths.Clone();
        if(at<widths.Length-1)
        {
            int w=ClampPair(at,list.Columns[at].Width,widths,minima);
            next[at+1]+=widths[at]-w;
            next[at]=w;
        }
        Write(next);
        preferred=widths.Select((w,i)=>(double)Math.Max(0,w-minima[i])).ToArray();
    }
    internal static int GuiTest()
    {
        if(Sizes(620,new[]{108,123,87,106,52},new[]{4d,4d,2d,2d,1d}).Sum()!=620 ||
            ClampPair(4,99,new[]{171,170,104,104,66},new[]{108,123,87,106,52})!=66)return 11;
        using(var form=new Form{ClientSize=new Size(795,310)})
        using(var list=new ListView{Dock=DockStyle.Fill,View=View.Details})
        {
            form.Controls.Add(list);
            foreach(var text in new[]{"Proceso","Papel","RAM","Comprometida","Hilos"})list.Columns.Add(text,130);
            for(int i=0;i<130;i++)list.Items.Add("Proceso de prueba "+i);
            var fit=new ColumnFit(list,new[]{108,123,87,106,52});
            int exit=12;
            form.Shown+=delegate{
                form.BeginInvoke((MethodInvoker)delegate{
                    fit.Fit();
                    bool exact=list.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)==list.ClientSize.Width;
                    int before=list.Columns[1].Width;
                    list.Columns[1].Width=before+10;
                    bool intermediate=list.Columns[1].Width==before+10 &&
                        list.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)==list.ClientSize.Width;
                    int last=list.Columns[4].Width;
                    list.Columns[4].Width=last+50;
                    bool locked=list.Columns[4].Width==last;
                    form.ClientSize=new Size(620,310);
                    form.PerformLayout();
                    fit.Fit();
                    bool fitsAfterResize=list.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)==list.ClientSize.Width;
                    if(exact&&intermediate&&locked&&fitsAfterResize)exit=0;
                    form.Close();
                });
            };
            form.ShowDialog();
            return exit;
        }
    }
}

