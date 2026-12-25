using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Isoletta.Kit;

namespace Isoletta;

internal sealed partial class Sidebar
{
    sealed record SavedCalculation(CalcMode Mode,string Expression,string Lower,string Upper,bool Degrees,
        double? Answer,MathResult Result);
    readonly List<SavedCalculation> calculations=[];
    CalcMode calcMode;
    string formula="",point="",lower="",upper="";
    bool degrees,afterEquals;
    double? answer,entryAnswer;
    int evaluation;
    MathResult? lastResult;
    TextBox? editor,activeField,loField,hiField;
    TextBox result=null!;
    Button copyResult=null!;
    const string CalcAccent="#9ADBFF", CalcPad="#24252A", CalcOp="#173A51";
    static string[] CalcTabs()=>[Tr("Temel","Basic"),Tr("Bilimsel","Scientific"),Tr("Türev","Derivative"),Tr("İntegral","Integral")];

    void LeaveCalculator()
    {
        ++evaluation;
        graphSheet=null;plot=null;
        activeField=editor=loField=hiField=null;
    }

    void CalculatorPage()
    {
        if(study!=Study.Keys){StudyPage();return;}
        panel.At(Round(Tr("Geri","Back"),Back,()=>ShowPage(Page.Home),35,Tile,White,14),24,71);
        panel.At(Label(Tr("Hesap makinesi","Calculator"),17,White,true),69,76);
        var angle=ActionButton(degrees?Tr("Dereceden radyana geç","Switch from degrees to radians"):Tr("Radyandan dereceye geç","Switch from radians to degrees"),
            Label(degrees?"DEG":"RAD",12,CalcAccent,true),53,32,()=>{
                degrees=!degrees;KeepExpression();ShowPage(Page.Calculator,false);
            },CalcOp);
        panel.At(angle,239,73);
        Button? history=null;
        history=Round(Tr("İşlem geçmişi","Calculation history"),"clock",()=>ShowMenu(history!),35,Tile,White,17);
        DynamicMenu(history,HistoryMenu);
        panel.At(history,301,71);

        FormulaField();
        activeField=editor!;
        AttachInput(editor!,Insert,()=>Calculate(true));
        editor!.GotKeyboardFocus+=(_,_)=>activeField=editor;
        editor.TextChanged+=(_,_)=>{formula=editor.Text;ExpressionChanged();};
        editor.PreviewTextInput+=(_,e)=>{
            if(e.Handled)return;
            if(afterEquals && editor.SelectionLength==0 && editor.CaretIndex==formula.Length)
            { e.Handled=true;Insert(e.Text); }
        };

        ResultRow();
        panel.At(Pill(312,35,"#191A1F",10),24,188);
        var tabs=CalcTabs();
        for (int i=0;i<tabs.Length;i++)
        {
            var choice=(CalcMode)i;
            bool selected=choice==calcMode;
            var tab=ActionButton(tabs[i],Label(tabs[i],12.5,selected?White:Muted,true),
                76,29,()=>SwitchMode(choice),selected?"#3B3D45":"Transparent");
            panel.At(tab,27+76.5*i,191);
        }

        string dec=Tr(",",".");
        if(calcMode==CalcMode.Basic)
        {
            KeyRow(228,35,["(",")","√","x²","%"],true);
            KeyRow(270,40,["AC","±","⌫","÷"]);
            KeyRow(315,40,["7","8","9","×"]);
            KeyRow(360,40,["4","5","6","−"]);
            KeyRow(405,40,["1","2","3","+"]);
            KeyRow(450,40,["Ans","0",dec,"="]);
        }
        else
        {
            if(calcMode==CalcMode.Science)KeyRow(228,32,["x²","∛","!","|x|","%","exp"],true);
            if(calcMode==CalcMode.Derivative)
            {
                loField=Bound("x =",Tr("x değeri","x value"),point,24,153,s=>point=s);
                panel.At(Label(Tr("Boşsa formül","Blank for formula"),13,Muted),200,235);
            }
            if(calcMode==CalcMode.Integral)
            {
                loField=Bound(Tr("Alt","Low"),Tr("Alt sınır","Lower limit"),lower,24,153,s=>{lower=s;lowerInk.SetValue(s);});
                hiField=Bound(Tr("Üst","High"),Tr("Üst sınır","Upper limit"),upper,183,153,s=>{upper=s;upperInk.SetValue(s);});
            }
            KeyRow(266,33,["sin","cos","tan","ln","log","π"],true);
            KeyRow(305,34,["AC","(",")","⌫","÷"]);
            KeyRow(343,34,["√","7","8","9","×"]);
            KeyRow(381,34,["xʸ","4","5","6","−"]);
            KeyRow(419,34,["x","1","2","3","+"]);
            KeyRow(457,34,["e","0",dec,"Ans","="]);
        }
        if(formula.Length==0)ShowResult(null,null);
        else if(afterEquals && lastResult!=null)ShowResult(lastResult,null);
        else if(!preview)Calculate(false);
        if(!preview)
        {
            var box=editor;
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                if(page==Page.Calculator && editor==box){box.Focus();box.CaretIndex=box.Text.Length;}
            }));
        }
    }

    static TextBox CreateField(string name,string text,double width,double height,double font)
    {
        var box=new TextBox {Width=width,Height=height,FontSize=font,
            FontFamily=new FontFamily("Segoe UI"),Text=text,MaxLength=220,
            Padding=new Thickness(1,0,1,0),Background=Brushes.Transparent,
            Foreground=Ink(White),SelectionBrush=Ink("#348AC7"),CaretBrush=Ink(CalcAccent),
            TextAlignment=TextAlignment.Right,VerticalContentAlignment=VerticalAlignment.Center,
            BorderThickness=new Thickness(0),HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,FocusVisualStyle=null};
        AutomationProperties.SetName(box,name);
        return box;
    }

    TextBox Bound(string label,string spoken,string initial,double x,double width,Action<string> save)
    {
        var shell=panel.At(Pill(width,32,"#17191E",9),x,229);
        shell.BorderThickness=new Thickness(1);
        shell.BorderBrush=Ink("#373A43");
        panel.At(Label(label,12,Muted,true),x+11,236);
        double pad=label.Length>3?42:36;
        var box=CreateField(spoken,initial,width-pad-11,30,14);
        box.MaxLength=55;
        AttachInput(box,Insert,()=>Calculate(true));
        panel.At(box,x+pad,230);
        panel.At(new MathInk("",16,White,width-pad-11,30,true,box),x+pad,230);
        box.GotKeyboardFocus+=(_,_)=>{activeField=box;shell.BorderBrush=Ink(CalcAccent);};
        box.LostKeyboardFocus+=(_,_)=>shell.BorderBrush=Ink("#373A43");
        box.TextChanged+=(_,_)=>{save(box.Text);ExpressionChanged();};
        return box;
    }

    static string SpokenKey(string key)=>key switch{
        "("=>Tr("Aç parantez","Open parenthesis"),
        ")"=>Tr("Kapat parantez","Close parenthesis"),
        "√"=>Tr("Karekök","Square root"),
        "∛"=>Tr("Küp kök","Cube root"),
        "x²"=>Tr("Kare","Square"),
        "xʸ"=>Tr("Üs","Power"),
        "%"=>Tr("Yüzde","Percent"),
        "!"=>Tr("Faktöriyel","Factorial"),
        "|x|"=>Tr("Mutlak değer","Absolute value"),
        "exp"=>Tr("Üstel fonksiyon","Exponential"),
        "AC"=>Tr("Tümünü temizle","Clear all"),
        "±"=>Tr("İşaret değiştir","Toggle sign"),
        "⌫"=>Tr("Geri sil","Backspace"),
        "÷"=>Tr("Böl","Divide"),
        "×"=>Tr("Çarp","Multiply"),
        "−"=>Tr("Çıkar","Subtract"),
        "+"=>Tr("Topla","Add"),
        "="=>Tr("Eşittir","Equals"),
        "," or "."=>Tr("Ondalık ayırıcı","Decimal point"),
        "Ans"=>Tr("Son sonuç","Last answer"),
        "sin"=>Tr("Sinüs","Sine"),
        "cos"=>Tr("Kosinüs","Cosine"),
        "tan"=>Tr("Tanjant","Tangent"),
        "ln"=>Tr("Doğal logaritma","Natural logarithm"),
        "log"=>Tr("Logaritma","Logarithm"),
        "π"=>Tr("Pi","Pi"),
        "e"=>Tr("Euler sayısı","Euler's number"),
        "x"=>Tr("x değişkeni","Variable x"),
        _=>key
    };

    void KeyRow(double y,double height,string[] keys,bool functions=false)
    {
        double gap=6,width=(312-gap*(keys.Length-1))/keys.Length;
        for(int i=0;i<keys.Length;i++)
        {
            var key=keys[i];
            bool op=key is "÷" or "×" or "−" or "+" or "±";
            bool utility=key is "AC" or "⌫";
            string color=key=="="?"#09141D":key=="AC"?Coral:op || functions || key is "Ans" or "x" or "xʸ" or "√" or "e"?CalcAccent:White;
            string bg=key=="="?CalcAccent:op?CalcOp:utility?"#33343C":functions?"#141C23":CalcPad;
            double size=functions?15:key.Length>1?14:op || key=="="?21:18;
            UIElement face=key is "xʸ" or "x²"?new MathInk(key=="xʸ"?"x^y":"x^2",19,color,23,28):Label(key,size,color,true);
            var b=ActionButton(key,face,width,height,()=>Insert(key),bg);
            AutomationProperties.SetName(b,SpokenKey(key));
            b.Focusable=false;
            ToolTipService.SetIsEnabled(b,false);
            if(key is "sin" or "cos" or "tan")
                b.ContextMenu=Menu(("arc"+key,()=>Insert("a"+key)),("cot",()=>Insert("cot")));
            if(key=="√") b.ContextMenu=Menu((Tr("Küp kök","Cube root"),()=>Insert("∛")),(Tr("n. dereceden kök","nth root"),()=>Insert("root")));
            if(key=="xʸ") b.ContextMenu=Menu((Tr("Kare","Square"),()=>Insert("x²")),(Tr("Küp","Cube"),()=>Insert("x³")));
            if(key=="Ans") DynamicMenu(b,HistoryMenu);
            panel.At(b,24+i*(width+gap),y);
        }
    }

    void SwitchMode(CalcMode selected)
    {
        if(selected==calcMode)return;
        calcMode=selected;
        KeepExpression();
        ShowPage(Page.Calculator,false);
    }

    // Ans keeps the value it had when it was written. An expression without Ans follows the newest result.
    void KeepExpression()
    {
        bool uses=new[]{formula,point,lower,upper}.Any(s=>s.Contains("ans",StringComparison.OrdinalIgnoreCase));
        if(!uses)entryAnswer=answer;
        afterEquals=false;
    }

    void ExpressionChanged()
    {
        if(afterEquals)entryAnswer=answer;
        KeepExpression();
        if (!preview)Calculate(false);
    }

    void Insert(string key)
    {
        if(editor==null)return;
        if(key=="="){Calculate(true);return;}
        var box=key=="x"?editor:activeField??editor;
        if (key=="AC")
        {
            ++evaluation;
            afterEquals=false;
            entryAnswer=answer;
            editor.Clear();loField?.Clear();hiField?.Clear();
            activeField=editor;editor.Focus();ShowResult(null,null);return;
        }
        string text=box.Text;
        int pos=box.SelectionStart,len=box.SelectionLength;
        bool finish=box==editor && afterEquals && len==0 && pos==text.Length;
        if(finish && key is not ("⌫" or ")"))
        {
            bool chain=key is "+" or "-" or "−" or "*" or "×" or "/" or "÷" or "^" or "xʸ" or "x²" or "x³" or "%" or "!" or "±";
            // A result such as 2·x has no number to continue from, so the expression itself continues.
            if(!chain)text="";
            else if(lastResult?.Value!=null)text="Ans";
            pos=text.Length;len=0;
        }
        if(key=="Ans" || finish)entryAnswer=answer;
        string selection=text.Substring(pos,len);
        if(key is "x²" or "x³" or "xʸ" && len>0)
        {
            text=text.Remove(pos,len).Insert(pos,"("+selection+")");
            pos+=len+2;len=0;
        }
        int offset=0;
        string token=key switch{
            "xʸ"=>"^","x²"=>"^2","x³"=>"^3","√"=>"sqrt","∛"=>"cbrt","|x|"=>"abs",_=>key};
        if(token.StartsWith('^') && pos==0 && box==editor && CalculusMode)token="x"+token;
        if (token=="⌫")
        {
            if(len==0 && pos>0)
            {
                len=pos<text.Length && text[pos]==')' && text[pos-1]=='('?2:1;
                pos--;
                if(len==2)
                {
                    foreach(var name in new[]{"sqrt","cbrt","asin","acos","atan","sin","cos","tan","cot","abs","log","ln","exp","^"})
                        if(text[..pos].EndsWith(name,StringComparison.Ordinal)){pos-=name.Length;len+=name.Length;break;}
                }
            }
            token="";
        }
        else if(token=="±")
        {
            if(len>0)token="-("+selection+")";
            else if(text.Length==0)token="-";
            else
            {
                token=text.StartsWith("-(") && text.EndsWith(')') && IsOuterGroup(text[1..]) ? text[2..^1] : "-("+text+")";
                pos=0;len=text.Length;
            }
        }
        else if(token=="root")
        {
            token="root(;"+selection+")";
            offset=2+selection.Length;
        }
        else if(token is "sin" or "cos" or "tan" or "cot" or "asin" or "acos" or "atan" or
            "sqrt" or "cbrt" or "ln" or "log" or "abs" or "exp" or "(")
        {
            token=(token=="("?"":token)+"("+selection+")";
            if(len==0)offset=1;
        }
        // "2.5e+1" typed on a keyboard is a power of ten. The key is Euler's number, so it multiplies.
        else if(token=="e" && pos>0 && (char.IsAsciiDigit(text[pos-1]) || text[pos-1] is '.' or ','))token="×e";
        else if(token==")" && len==0 && pos<text.Length && text[pos] is ')' or ';')
        {box.Focus();box.CaretIndex=pos+1;return;}
        var next=text.Remove(pos,len).Insert(pos,token);
        if(next.Length>box.MaxLength)return;
        box.BeginChange();
        box.Select(0,box.Text.Length);box.SelectedText=next;
        box.EndChange();
        box.Focus();
        box.CaretIndex=pos+token.Length-offset;
        if(!preview && afterEquals)ExpressionChanged();
    }

    static bool IsOuterGroup(string value)
    {
        int count=0;
        for(int i=0;i<value.Length;i++)
        {
            if(value[i]=='(')count++;
            if(value[i]==')' && --count==0)return i==value.Length-1;
        }
        return false;
    }

    void Calculate(bool commit)
    {
        if(editor==null)return;
        int current=++evaluation;
        if(string.IsNullOrWhiteSpace(formula)){ShowResult(null,null);return;}
        var request=new SavedCalculation(calcMode,formula,calcMode==CalcMode.Derivative?point:lower,upper,degrees,entryAnswer,default);
        if (!commit) {lastResult=null;ShowResult(null,"…");}
        _=Compute(request,current,commit);
    }

    async Task Compute(SavedCalculation request,int current,bool commit)
    {
        try
        {
            if(!commit)await Task.Delay(155);
            if(current!=evaluation)return;
            var solution=await Task.Run(()=>new Calculation(request.Degrees,request.Answer)
                .Solve(request.Expression,request.Mode,request.Lower,request.Upper));
            if(current!=evaluation)return;
            ShowResult(solution,null);
            if(!commit)return;
            if(solution.Value.HasValue)answer=solution.Value;
            var saved=request with {Result=solution};
            calculations.Remove(saved);
            calculations.Insert(0,saved);
            if(calculations.Count>12)calculations.RemoveAt(12);
            afterEquals=true;
            editor!.Focus();editor.CaretIndex=editor.Text.Length;
        }
        catch(CalcException error)
        {
            if(current==evaluation)ShowResult(null,error.Message,commit,error.Kind);
        }
    }

    void ShowResult(MathResult? value,string? error,bool commit=false,CalcError kind=CalcError.Other)
    {
        lastResult=value;
        string placeholder=calcMode switch{
            CalcMode.Derivative=>Tr("Örnek   x³ + sin(x)","Example   x³ + sin(x)"),
            CalcMode.Integral=>Tr("Sınırlar isteğe bağlı","Limits optional"),
            _=>"0"};
        if(kind!=CalcError.Other && !commit)
        {
            placeholder=kind==CalcError.MissingBound?Tr("Diğer sınırı gir","Enter the other limit"):"…";
            error=null;
        }
        string display=value is {} v?(v.Approximate?"≈ ":"")+v.Text:error??placeholder;
        string previous=result.Text;
        result.Text=display;
        result.Foreground=Ink(value!=null?CalcAccent:error==null || error=="…"?Muted:Coral);
        bool asMath=value!=null;
        resultInk.Visibility=asMath?Visibility.Visible:Visibility.Collapsed;
        result.Opacity=asMath?0:1;
        result.TextWrapping=error!=null && CalculusMode?TextWrapping.Wrap:TextWrapping.NoWrap;
        resultInk.InvalidateVisual();
        result.FontSize=display.Length switch{>22=>11.5,>15=>12,>10=>14,_=>19};
        result.CaretIndex=0;
        result.ScrollToHome();
        copyResult.IsEnabled=value!=null;
        result.ToolTip=display.Length>16?display:null;
        if(!preview && display!=previous && display!="…" &&
            AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(result)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    void CopyCalculation()
    {
        if(lastResult is not {} value)return;
        try{Clipboard.SetText(value.Text);Message(Tr("Sonuç kopyalandı","Result copied"));}
        catch(Exception){Message(Tr("Panoya erişilemedi","Could not access clipboard"));}
    }

    ContextMenu HistoryMenu()
    {
        var entries=new List<(string,Action?)>{(calculations.Count==0?Tr("Geçmiş boş","History is empty"):Tr("Son işlemler","Recent calculations"),null)};
        foreach(var saved in calculations)
        {
            string mode=saved.Mode switch {
                CalcMode.Derivative=>saved.Lower==""?"d/dx ":$"d/dx ({saved.Lower}) ",
                CalcMode.Integral=>saved.Lower==""?"∫ ":$"∫ [{saved.Lower}, {saved.Upper}] ",_=>""};
            string unit=saved.Degrees?"DEG":"RAD";
            string line=$"{unit}   {mode}{saved.Expression} {(saved.Result.Approximate?"≈":"=")} {saved.Result.Text}";
            entries.Add((line.Length>48 ? line[..47]+"…" : line,()=>Restore(saved)));
        }
        if(calculations.Count>0)entries.Add((Tr("Geçmişi temizle","Clear history"),()=>calculations.Clear()));
        return Menu(entries.ToArray());
    }

    void Restore(SavedCalculation saved)
    {
        formula=saved.Expression;degrees=saved.Degrees;calcMode=saved.Mode;
        if(calcMode==CalcMode.Derivative)point=saved.Lower;
        if(calcMode==CalcMode.Integral){lower=saved.Lower;upper=saved.Upper;}
        entryAnswer=saved.Answer;
        lastResult=saved.Result;
        afterEquals=true;
        if(saved.Result.Value.HasValue)answer=saved.Result.Value;
        ShowPage(Page.Calculator,false);
    }

    bool HandleCalcKey(KeyEventArgs e)
    {
        if(graphSheet!=null && e.Key==Key.Escape){CloseGraphSheet();e.Handled=true;return true;}
        if(graphSheet==null && plot!=null && Keyboard.Modifiers==ModifierKeys.Control &&
            e.Key is Key.D0 or Key.NumPad0 or Key.Add or Key.OemPlus or Key.Subtract or Key.OemMinus)
        {
            if(e.Key is Key.D0 or Key.NumPad0)plot.Reset();
            else plot.Zoom(e.Key is Key.Add or Key.OemPlus?1/1.35:1.35);
            e.Handled=true;return true;
        }
        if(graphSheet==null && plot!=null && Keyboard.Modifiers==ModifierKeys.None && e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            plot.Pan(e.Key==Key.Left?-24:e.Key==Key.Right?24:0,e.Key==Key.Down?-24:e.Key==Key.Up?24:0);
            e.Handled=true;return true;
        }
        if(study==Study.Graph && Keyboard.Modifiers==ModifierKeys.Control && e.Key is Key.N or Key.M)
        {if(e.Key==Key.N)CurveSheet();else PointSheet();e.Handled=true;return true;}
        if(study!=Study.Keys && e.Key==Key.Escape){StudyView(Study.Keys);e.Handled=true;return true;}
        if(editor==null)return false;
        if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.G)StudyView(Study.Graph);
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.J && CalculusMode)StudyView(Study.Steps);
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.R)Insert("√");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.U)Insert("xʸ");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.P)Insert("π");
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key is >=Key.D1 and <=Key.D4)
            SwitchMode((CalcMode)(e.Key-Key.D1));
        else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.L)
        {editor.Focus();editor.SelectAll();}
        else if(e.Key==Key.Enter && e.OriginalSource is TextBox)Calculate(true);
        else if(e.Key==Key.Tab && e.OriginalSource is TextBox current && loField!=null &&
            Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            var fields=hiField==null ? new[]{editor,loField} : new[]{editor,loField,hiField};
            int i=Array.IndexOf(fields,current)+(Keyboard.Modifiers==ModifierKeys.Shift?-1:1);
            if(i<0 || i>=fields.Length)return false;
            fields[i].Focus();fields[i].SelectAll();
        }
        else if(e.Key==Key.Delete && Keyboard.Modifiers==ModifierKeys.Control)Insert("AC");
        else return false;
        e.Handled=true;
        return true;
    }
}
