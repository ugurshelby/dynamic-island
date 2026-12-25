using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    enum Study { Keys, Graph, Steps }
    Study study;
    bool brief;
    MathInk resultInk=null!,lowerInk=null!,upperInk=null!;
    bool CalculusMode=>calcMode is CalcMode.Derivative or CalcMode.Integral;
    string CalcLower=>calcMode==CalcMode.Derivative?point:lower;

    void StudyView(Study target)
    {
        if(target!=Study.Keys && string.IsNullOrWhiteSpace(formula)){Message(Tr("Önce bir ifade yaz","Enter an expression first"));editor?.Focus();return;}
        var before=study;
        var previous=study==Study.Graph && target==Study.Graph?plot:null;
        study=target;
        ShowPage(Page.Calculator,false);
        if(previous!=null)plot?.MatchView(previous);
        if(!preview && Fx.Pointer && before!=target)Fx.Enter(panel,target==Study.Keys?-9:9,0,150);
    }

    void FormulaField()
    {
        bool integral=calcMode==CalcMode.Integral;
        double x=CalculusMode?64:29,w=334-x;
        if(integral)
        {
            var symbol=panel.At(Label("∫",27,CalcAccent),24,108);
            symbol.FontFamily=new FontFamily("Cambria Math");
            upperInk=panel.At(new MathInk(upper,12,CalcAccent,26,19),37,104);
            lowerInk=panel.At(new MathInk(lower,12,CalcAccent,26,19),37,126);

        }
        if(calcMode==CalcMode.Derivative)
        {
            panel.At(new MathInk("d",16,CalcAccent,18,20),32,104);
            panel.At(Pill(26,1,CalcAccent,0),27,124);
            panel.At(new MathInk("dx",16,CalcAccent,27,20),29,125);
        }
        editor=CreateField(Tr("İşlem","Expression"),formula,w,42,20);
        panel.At(editor,x,104);
        var hint=panel.At(Label(CalculusMode?Tr("Fonksiyonu yaz","Enter a function"):Tr("İşlem yaz","Enter an expression"),14,Muted),x+5,116);
        hint.IsHitTestVisible=false;
        void Placeholder()=>hint.Visibility=editor.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        Placeholder();
        editor.TextChanged+=(_,_)=>Placeholder();
        panel.At(new MathInk("",22,White,w,42,!CalculusMode,editor){Differential=integral},x,104);
        panel.At(Pill(308,1,"#292B31",0),26,148);
    }

    void ResultRow()
    {
        copyResult=panel.At(Round(Tr("Sonucu kopyala","Copy result"),"\uE8C8",CopyCalculation,29,"Transparent",Muted,14),21,153);
        var chart=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,1 V17 H19 M3,13 C8,13 7,5 12,8 S16,7 18,2"),
            Stroke=Ink(CalcAccent),StrokeThickness=1.6,Width=19,Height=18,StrokeLineJoin=PenLineJoin.Round};
        panel.At(ActionButton(Tr("Grafik · Ctrl+G","Graph · Ctrl+G"),chart,32,29,()=>StudyView(Study.Graph),"#172530"),53,153);
        if(CalculusMode)
            panel.At(ActionButton(Tr("Çözüm adımları · Ctrl+J","Solution steps · Ctrl+J"),Label(Tr("Adımlar","Steps"),12,CalcAccent,true),61,29,
                ()=>StudyView(Study.Steps),"#172530"),90,153);
        double start=CalculusMode?157:91,w=334-start;
        result=CreateField(Tr("Sonuç","Result"),"",w,39,23);
        result.IsReadOnly=true;result.IsTabStop=false;result.Foreground=Ink(CalcAccent);
        AutomationProperties.SetLiveSetting(result,AutomationLiveSetting.Polite);
        panel.At(result,start,149);
        resultInk=panel.At(new MathInk("",23,CalcAccent,w,39,true,result),start,149);
    }

    static void AttachInput(TextBox box,Action<string> insert,Action commit)
    {
        box.PreviewTextInput+=(_,e)=>{
            bool pair=e.Text=="(" || e.Text==")" && box.SelectionLength==0 &&
                box.CaretIndex<box.Text.Length && box.Text[box.CaretIndex]==')';
            if(e.Text=="="){e.Handled=true;commit();}
            else if(pair){e.Handled=true;insert(e.Text);}
        };
        box.PreviewKeyDown+=(_,e)=>{
            if(box.SelectionLength!=0 || Keyboard.Modifiers!=ModifierKeys.None)return;
            var s=box.Text;int p=box.CaretIndex;
            if(e.Key==Key.Back && p>0 && p<s.Length && s[p-1]=='(' && s[p]==')')
            {e.Handled=true;insert("⌫");}
            if(e.Key==Key.Space && p<s.Length && s[p] is ')' or ';'){e.Handled=true;box.CaretIndex++;}
        };
    }

    void StudyPage()
    {
        bool graph=study==Study.Graph;
        panel.At(Round(Tr("Geri","Back"),Back,()=>StudyView(Study.Keys),35,Tile,White,14),24,71);
        var engine=new Calculation(degrees,entryAnswer);
        try
        {
            if(graph)GraphPage(engine);
            else
            {
                panel.At(Label(Tr("Çözüm adımları","Solution steps"),18,White,true),70,76);
                string toggleLabel=brief?Tr("Açıkla","Explain"):Tr("Özet","Summary");
                panel.At(ActionButton(toggleLabel,Label(toggleLabel,12,CalcAccent,true),64,32,
                    ()=>{brief=!brief;StudyView(Study.Steps);},CalcOp),272,73);
                panel.At(Label(degrees?"DEG":"RAD",11,Muted,true),238,82);
                panel.At(new MathInk("f(x) = "+formula,20,White,311,44){Spoken=true},23,109);
                var steps=engine.Explain(formula,calcMode,CalcLower,upper);
                var list=ListArea(155,283);
                int index=0;
                foreach(var step in steps)
                {
                    var row=new StackPanel{Width=293,Margin=new Thickness(0,3,0,7)};
                    var header=new DockPanel();
                    var number=Label((++index).ToString("00"),12,CalcAccent,true);
                    number.Width=27;number.VerticalAlignment=VerticalAlignment.Top;
                    header.Children.Add(number);
                    var title=Label(step.Title,13.5,White,true);
                    title.TextWrapping=TextWrapping.Wrap;header.Children.Add(title);
                    row.Children.Add(header);
                    if(!brief)
                    {
                        var why=Label(step.Why,12.5,"#B6BBC6");
                        why.TextWrapping=TextWrapping.Wrap;why.TextTrimming=TextTrimming.None;
                        why.Margin=new Thickness(27,5,0,3);why.LineHeight=17;
                        row.Children.Add(why);
                    }
                    double width=step.Formula.Length>36?step.Formula.Length*8.5:265;
                    var math=new MathInk(step.Formula,17,index==steps.Count?CalcAccent:"#E0E8F4",width,39){Spoken=true};
                    row.Children.Add(new ScrollViewer{Width=265,Margin=new Thickness(27,0,0,3),Content=math,
                        HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
                    row.Children.Add(Pill(293,1,"#28292F",0));
                    list.Children.Add(row);
                }
                string graphLabel=Tr("Grafik","Graph"),editLabel=Tr("Düzenle","Edit");
                panel.At(ActionButton(graphLabel,Label(graphLabel,14,White,true),151,38,()=>StudyView(Study.Graph),Tile),24,450);
                panel.At(ActionButton(editLabel,Label(editLabel,14,CalcAccent,true),151,38,()=>StudyView(Study.Keys),CalcOp),185,450);
            }
        }
        catch(CalcException error)
        {
            var hint=panel.At(Label(error.Message,15,Muted),27,210);
            hint.TextWrapping=TextWrapping.Wrap;hint.Width=301;
            panel.At(ActionButton(Tr("Düzenle","Edit"),Label(Tr("İşleme dön","Back to expression"),15,CalcAccent,true),312,43,()=>StudyView(Study.Keys),CalcOp),24,277);
        }
    }
}
