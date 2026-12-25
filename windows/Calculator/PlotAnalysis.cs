using System.Globalization;

namespace Isoletta;

internal enum Feature { Root, Crossing, Minimum, Maximum }

internal sealed record PlotPoint(Feature Kind,int First,int Second,double X,double Y)
{
    public const string Names="fghp";
    public static string Number(double n)
    {
        var s=(Math.Abs(n)<1e-12?0:n).ToString("G7",CultureInfo.InvariantCulture);
        return Locale.Turkish?s.Replace('.',','):s;
    }
    public string Coordinates=>Locale.Turkish?$"({Number(X)} ; {Number(Y)})":$"({Number(X)}, {Number(Y)})";
    public string Functions=>Second<0 ? Names[First].ToString() : $"{Names[First]} ∩ {Names[Second]}";
    public string Caption=>Kind switch {
        Feature.Root=>Tr("Kök","Root"),
        Feature.Crossing=>Tr("Kesişim","Crossing"),
        Feature.Minimum=>Tr("Minimum","Minimum"),
        _=>Tr("Maksimum","Maximum")
    };
}

// Sample once per viewport. A sign change is only a candidate, never proof of a root.
internal sealed class PlotAnalysis
{
    public const int Count=624;
    public readonly List<PlotPoint> Points=[];
    public readonly List<double[]> Samples=[];
    public bool Limited {get;private set;}
    readonly double left,step;
    readonly IReadOnlyList<PlotData> curves;
    double X(int i)=>left+i*step;

    public PlotAnalysis(IReadOnlyList<PlotData> curves,double left,double right,bool findPoints=true)
    {
        this.curves=curves;this.left=left;
        step=(right-left)/Count;
        foreach(var curve in curves)
            Samples.Add(Enumerable.Range(0,Count+1).Select(i=>curve.At(X(i))).ToArray());
        if(!findPoints)return;
        for(int a=0;a<curves.Count;a++)
        {
            Scan(a,-1);
            for(int b=a+1;b<curves.Count;b++)Scan(a,b);
        }
        Points.Sort((p,q)=>p.X.CompareTo(q.X));
    }

    void Scan(int a,int b)
    {
        double[] y=Samples[a];
        if(b>=0)y=y.Zip(Samples[b],(v,w)=>v-w).ToArray();
        double At(double x)=>curves[a].At(x)-(b>=0?curves[b].At(x):0);
        int candidates=0;
        void Add(Feature type,double x)
        {
            double value=curves[a].At(x);
            if(!double.IsFinite(value) || Points.Any(p=>p.Kind==type && p.First==a && p.Second==b &&
                Math.Abs(x-p.X)<step*.0001))return;
            Points.Add(new(type,a,b,x,type==Feature.Root?0:value));
        }
        void Zero(double x,double scale,bool crosses=false)
        {
            double residual=Math.Abs(At(x));
            if(!double.IsFinite(residual) || residual>Math.Min(crosses?double.MaxValue:1e-7,Math.Max(1e-14,scale*1e-8)))return;
            if(b>=0)
            {
                // Ignore coincident curves (including algebraically equivalent forms).
                double eps=1e-13*Math.Max(1,Math.Abs(curves[a].At(x)));
                if(Math.Abs(At(x-step*.5))<=eps && Math.Abs(At(x+step*.5))<=eps)return;
            }
            Add(b<0?Feature.Root:Feature.Crossing,x);
        }
        for(int i=0;i<=Count;i++)
        {
            if(candidates>=80){Limited=true;break;}
            double v=y[i],l=i>0?y[i-1]:double.NaN,r=i<Count?y[i+1]:double.NaN;
            if(!double.IsFinite(v))continue;
            if(v==0 && !(l==0 || r==0)){Zero(X(i),0);candidates++;}
            if(double.IsFinite(l) && l!=0 && v!=0 && Math.Sign(l)!=Math.Sign(v))
            {
                candidates++;
                double low=X(i-1),high=X(i);
                for(int k=0;k<56;k++)
                {
                    double mid=(low+high)/2,f=At(mid);
                    if(!double.IsFinite(f)){low=high=double.NaN;break;}
                    if(f==0){low=high=mid;break;}
                    if(Math.Sign(f)==Math.Sign(l))low=mid;else high=mid;
                }
                if(double.IsFinite(low))Zero((low+high)/2,Math.Max(Math.Abs(l),Math.Abs(v)),true);
            }
            if(!double.IsFinite(l) || !double.IsFinite(r))
            {
                // A finite domain boundary such as sqrt(x-a) can itself be a root.
                if(v!=0 && (i>0 && !double.IsFinite(l) || i<Count && !double.IsFinite(r)))
                {
                    double good=X(i),bad=X(i>0 && !double.IsFinite(l)?i-1:i+1);
                    for(int k=0;k<60;k++)
                    {
                        double mid=(good+bad)/2;
                        if(double.IsFinite(At(mid)))good=mid;else bad=mid;
                    }
                    Zero(good,Math.Abs(v));candidates++;
                }
                continue;
            }
            bool min=v<=l && v<r,max=v>=l && v>r;
            if(!min && !max)continue;
            double variation=Math.Max(Math.Abs(l-v),Math.Abs(r-v));
            if(variation<1e-13*Math.Abs(v))continue;
            if(b>=0 && Math.Abs(v)>variation*2)continue;
            candidates++;
            double lowX=X(i-1),highX=X(i+1);
            // Refine genuine turns, including cusps and zeroes with even multiplicity.
            for(int k=0;k<70;k++)
            {
                double u=lowX+(highX-lowX)/3,w=highX-(highX-lowX)/3;
                double fu=At(u),fw=At(w);
                if(!double.IsFinite(fu) || !double.IsFinite(fw)){lowX=double.NaN;break;}
                if(fu==fw){lowX=u;highX=w;}
                else if((fu<fw)==min)highX=w;else lowX=u;
            }
            if(!double.IsFinite(lowX))continue;
            double x=(lowX+highX)/2,peak=At(x);
            if(!double.IsFinite(peak))continue;
            if(At(X(i))==peak)x=X(i);
            double before=At(x-step*.25),after=At(x+step*.25);
            if(!double.IsFinite(before) || !double.IsFinite(after) ||
                !(min?peak<before && peak<after:peak>before && peak>after))continue;
            // Near a pole, closer samples keep moving away instead of converging.
            double nearLeft=At(x-step*.0001),nearRight=At(x+step*.0001);
            double outer=Math.Max(Math.Abs(peak-before),Math.Abs(peak-after));
            double inner=Math.Max(Math.Abs(peak-nearLeft),Math.Abs(peak-nearRight));
            if(!double.IsFinite(inner) || inner>.8*outer)continue;
            if(b<0)Add(min?Feature.Minimum:Feature.Maximum,x);
            if(min && l>0 && r>0 || max && l<0 && r<0)
                Zero(x,Math.Max(Math.Abs(l),Math.Abs(r)));
        }
    }
}
