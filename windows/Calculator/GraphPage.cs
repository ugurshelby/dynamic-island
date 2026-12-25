using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    readonly List<string> comparisons=[];
    Canvas? graphSheet;
    IInputElement? beforeSheet;
    FunctionPlot? plot;

    void GraphPage(Calculation engine)
    {
        var sources=new[]{formula}.Concat(comparisons).ToArray();
        var curves=new List<PlotData>{engine.Plot(formula,calcMode,CalcLower,upper)};
        foreach(var s in comparisons)curves.Add(engine.Plot(s,CalcMode.Basic));
        panel.At(Label(Tr("Grafik","Graph"),19,White,true),69,75);
        panel.At(Label(degrees?"DEG":"RAD",12,Muted,true),176,81);
        panel.At(ActionButton(Tr("Fonksiyonlar","Functions"),Label(Tr("＋ Fonksiyon","＋ Function"),13,CalcAccent,true),111,32,
            ()=>CurveSheet(),CalcOp),225,72);
        double w=sources.Length>1?153:312;
        for(int i=0;i<sources.Length;i++)
        {
            int index=i;
            var ink=new MathInk(PlotPoint.Names[i]+"(x) = "+sources[i],sources.Length>1?16:20,
                FunctionPlot.Palette[i],w-4,sources.Length>2?26:38);
            string label=PlotPoint.Names[i]+"(x) = "+sources[i];
            var edit=ActionButton(label,ink,w,ink.Height,()=>{if(index==0)StudyView(Study.Keys);else CurveSheet(index);});
            panel.At(edit,24+i%2*159,sources.Length>2?107+i/2*27:115);
        }
        var hint=panel.At(Label("",12.5,Muted),24,414);
        hint.Width=312;hint.TextAlignment=TextAlignment.Center;
        plot=panel.At(new FunctionPlot(curves,s=>{hint.Text=s;hint.ToolTip=s;}),24,164);
        void Btn(string name,string caption,int x,int width,Action run,bool active=false)
        {
            panel.At(ActionButton(name,Label(caption,width<43?19:12.5,active?CalcAccent:White,true),
                width,38,run,active?CalcOp:Tile),x,448);
        }
        Btn(Tr("Uzaklaştır","Zoom out"),"−",24,36,()=>plot.Zoom(1.35));
        Btn(Tr("Yakınlaştır","Zoom in"),"+",65,36,()=>plot.Zoom(1/1.35));
        string resetLabel=Tr("Sıfırla","Reset"),pointsLabel=Tr("Noktalar","Points"),editLabel=Tr("Düzenle","Edit");
        Btn(resetLabel,resetLabel,106,56,plot.Reset);
        Btn(pointsLabel,pointsLabel,167,85,()=>PointSheet(),true);
        Btn(editLabel,editLabel,257,79,()=>StudyView(Study.Keys));
    }

    void CloseGraphSheet()
    {
        if(graphSheet!=null)panel.Children.Remove(graphSheet);
        graphSheet=null;
        if(!preview)beforeSheet?.Focus();
        beforeSheet=null;
    }

    Canvas Sheet(string title)
    {
        bool opening=graphSheet==null;
        if(opening)beforeSheet=Keyboard.FocusedElement;
        else panel.Children.Remove(graphSheet);
        graphSheet=panel.At(Surface(319,425),21,68);
        // Tab must not reach the buttons that the sheet covers.
        KeyboardNavigation.SetTabNavigation(graphSheet,KeyboardNavigationMode.Cycle);
        graphSheet.Background=Ink("#050506");
        graphSheet.At(Round(Tr("Grafiğe dön","Back to graph"),Back,CloseGraphSheet,35,Tile,White,14),3,3);
        graphSheet.At(Label(title,18,White,true),49,8);
        if(opening && !preview && Fx.Pointer)Fx.Enter(graphSheet,8,0,150);
        return graphSheet;
    }

    void CurveSheet(int focus=0)
    {
        var sheet=Sheet(Tr("Fonksiyonlar","Functions"));
        sheet.At(new MathInk("f(x) = "+formula,19,CalcAccent,232,40){Spoken=true},5,48);
        sheet.At(ActionButton(Tr("Ana ifadeyi düzenle","Edit main expression"),Label(Tr("Düzenle","Edit"),12,White),74,32,
            ()=>StudyView(Study.Keys),Tile),240,51);
        var fields=new List<TextBox>();
        var hint=sheet.At(Label(Tr("Karşılaştırmak için bir ifade yaz.","Enter an expression to compare."),12.5,Muted),6,336);
        hint.Width=307;hint.TextWrapping=TextWrapping.Wrap;
        void Apply()
        {
            var entries=new List<string>();
            var engine=new Calculation(degrees,entryAnswer);
            foreach(var field in fields)
            {
                string s=field.Text.Trim();
                if(s.Length==0)continue;
                try{engine.Plot(s,CalcMode.Basic);}
                catch(CalcException ex)
                {
                    hint.Foreground=Ink(Coral);
                    hint.Text=PlotPoint.Names[fields.IndexOf(field)+1]+"(x)  ·  "+ex.Message;
                    field.Focus();return;
                }
                entries.Add(s);
            }
            comparisons.Clear();comparisons.AddRange(entries);
            StudyView(Study.Graph);
        }
        for(int i=1;i<=3;i++)
        {
            double y=94+(i-1)*59;
            var background=sheet.At(Pill(312,50,"#191B21",10),3,y);
            string name=PlotPoint.Names[i]+"(x)";
            string color=FunctionPlot.Palette[i];
            sheet.At(new MathInk(name+" =",16,color,53,37),12,y+6);
            var field=sheet.At(CreateField(name,comparisons.ElementAtOrDefault(i-1)??"",210,43,16),65,y+4);
            fields.Add(field);
            var placeholder=sheet.At(Label(new[]{Tr("Örn.  x² − 2","e.g.  x² − 2"),Tr("Örn.  sin(x)","e.g.  sin(x)"),Tr("Örn.  x + 1","e.g.  x + 1")}[i-1],13,Muted),69,y+15);
            placeholder.IsHitTestVisible=false;
            void Hint()=>placeholder.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            Hint();field.TextChanged+=(_,_)=>Hint();
            field.GotKeyboardFocus+=(_,_)=>{background.BorderBrush=Ink(color);background.BorderThickness=new Thickness(1);};
            field.LostKeyboardFocus+=(_,_)=>background.BorderThickness=new Thickness(0);
            sheet.At(new MathInk("",17,White,210,43,false,field),65,y+4);
            sheet.At(Round(Tr($"{name} sil",$"Clear {name}"),"close",()=>{field.Clear();field.Focus();},27,"Transparent",Muted,12),281,y+11);
            field.PreviewKeyDown+=(_,e)=>{
                if(e.Key==Key.Enter){e.Handled=true;Apply();}
            };
            AttachInput(field,key=>{
                if(key=="⌫"){field.Select(field.CaretIndex-1,2);field.SelectedText="";}
                else if(key==")")field.CaretIndex++;
                else
                {
                    int p=field.SelectionStart;string selected=field.SelectedText;
                    if(field.Text.Length+2>field.MaxLength)return;
                    field.SelectedText="("+selected+")";field.CaretIndex=p+selected.Length+1;
                }
            },Apply);
        }
        var current=fields[focus>0?focus-1:Math.Min(comparisons.Count,2)];
        foreach(var f in fields)f.GotKeyboardFocus+=(_,_)=>current=f;
        int col=0;
        foreach(string key in new[]{"x","x²","√","sin","cos","π"})
        {
            var btn=ActionButton(Tr("Ekle · ","Insert · ")+key,Label(key,15,CalcAccent,true),47,36,()=>{
                string v=key switch{"x²"=>"x^2","√"=>"sqrt()", "sin" or "cos"=>key+"()",_=>key};
                if(current.Text.Length+v.Length>current.MaxLength)return;
                int at=current.SelectionStart;
                current.SelectedText=v;current.Focus();
                current.CaretIndex=at+v.Length-(v.EndsWith(')')?1:0);
            },"#16232D");
            AutomationProperties.SetName(btn,Tr("Ekle · ","Insert · ")+SpokenKey(key));
            btn.Focusable=false;sheet.At(btn,3+53*col++,278);
        }
        string clearLabel=Tr("Temizle","Clear"),plotLabel=Tr("Birlikte çiz","Plot together");
        sheet.At(ActionButton(clearLabel,Label(clearLabel,14,White),112,41,()=>{foreach(var f in fields)f.Clear();fields[0].Focus();},Tile),3,378);
        sheet.At(ActionButton(plotLabel,Label(plotLabel,14,"#0A1924",true),192,41,Apply,CalcAccent),123,378);
        if(!preview)Dispatcher.BeginInvoke(new Action(()=>{if(graphSheet==sheet){current.Focus();current.SelectAll();}}));
    }

    void PointSheet(int filter=0)
    {
        if(plot==null)return;
        var sheet=Sheet(Tr("Önemli noktalar","Key points"));
        var items=plot.Points.Where(q=>filter switch{
            1=>q.Kind==Feature.Root,2=>q.Kind==Feature.Crossing,
            3=>q.Kind is Feature.Minimum or Feature.Maximum,_=>true}).ToList();
        sheet.At(Label(items.Count.ToString(),14,CalcAccent,true),282,11);
        int pos=3;
        foreach(var (name,width,index) in new[]{(Tr("Tümü","All"),55,0),(Tr("Kökler","Roots"),65,1),(Tr("Kesişim","Crossings"),82,2),(Tr("Min / Maks","Min / Max"),95,3)})
        {
            sheet.At(ActionButton(name,Label(name,12,index==filter?White:Muted,true),width,31,()=>PointSheet(index),
                index==filter?CalcOp:Tile),pos,53);
            pos+=width+5;
        }
        var list=new StackPanel();
        var scroll=sheet.At(new ScrollViewer{Content=list,Width=315,Height=258,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},3,98);
        scroll.Resources[typeof(ScrollBar)]=FindResource("NearbyScroll");
        if(items.Count==0)
        {
            var note=Label(filter==2 && comparisons.Count==0?Tr("Kesişim için bir fonksiyon daha ekle.","Add another function to find crossings."):Tr("Bu aralıkta ayrık nokta bulunamadı.","No distinct points found in this range."),14,Muted);
            note.Margin=new Thickness(5,18,0,0);
            list.Children.Add(note);
        }
        foreach(var point in items)
        {
            var row=Surface(294,43);
            row.At(Label(point.Functions,13,FunctionPlot.Palette[point.First],true),5,12);
            row.At(Label(point.Caption,12.5,White,true),50,12);
            var coord=row.At(Label(point.Coordinates,point.Coordinates.Length>21?11:13,CalcAccent,true),125,12);
            coord.Width=162;coord.TextAlignment=TextAlignment.Right;
            var entry=ActionButton(point.Caption+" · "+point.Functions+" "+point.Coordinates,row,296,43,
                ()=>{CloseGraphSheet();plot.SelectPoint(point);});
            list.Children.Add(entry);
        }
        var message=sheet.At(Label(plot.Limited?Tr("Çok fazla nokta var. Yakınlaştırarak tekrar bak.","Too many points. Zoom in to check again."):
            filter switch{
                1=>Tr("f(x) = 0 koşulunu ara. Eğri ekseni kesebilir veya ona sadece dokunabilir.","Look for f(x) = 0. The curve may cross or just touch the axis."),
                2=>Tr("İki eğrinin aynı x için aynı y değerini aldığı yeri ara. Örneğin f(x) − g(x) = 0.","Look for where two curves share the same y at the same x, e.g. f(x) − g(x) = 0."),
                3=>Tr("Yerel minimum çevresinden daha alçak, yerel maksimum daha yüksektir. İki yanı da kontrol et.","A local minimum is lower than its neighbors, a local maximum is higher. Check both sides."),
                _=>Tr("Görünen x aralığındaki yaklaşık değerler. Bir satır seçerek grafikte göster.","Approximate values in the visible x range. Pick a row to highlight it on the graph.")},12,Muted),6,366);
        message.Width=302;message.TextWrapping=TextWrapping.Wrap;
        if(!preview)Dispatcher.BeginInvoke(new Action(()=>{if(graphSheet==sheet)sheet.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}));
    }
}
