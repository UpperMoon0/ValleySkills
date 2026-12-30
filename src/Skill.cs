using System.Numerics;

namespace ValleySkills;

public sealed class Unlock
{
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class Reward
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Icon { get; set; }
    public List<Unlock> Extras { get; set; } = new();
    public string? Recipe { get; set; }
    public Dictionary<string,string> Choices { get; set; } = new();
    public string? RequiresChoice { get; set; }
}

public sealed class Definition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "(O)72";
    public int MaxLevel { get; set; } = 10; // 0 is open-ended
    public int BaseXp { get; set; } = 1000;
    public SortedDictionary<int,int> XpPerLevel { get; set; } = new();
    public double Growth { get; set; } = 1;
    public SortedDictionary<int,Reward> Rewards { get; set; } = new();
}

internal sealed class Skill
{
    internal static readonly string[] Vanilla = { "Farming","Fishing","Foraging","Mining","Combat" };
    internal static readonly int[] Stages = {0,100,380,770,1300,2150,3300,4800,6900,10000,15000};
    internal readonly Definition Data;
    internal readonly int Index;
    internal string Owner;
    private readonly int[] changedLevels;
    private readonly long[] changedTotals;
    internal int Cap => Data.MaxLevel == 0 ? int.MaxValue : Data.MaxLevel;
    internal int Start => Index < 0 ? 0 : 10;
    internal Skill(Definition definition,string owner)
    {
        Data = definition;
        Owner = owner;
        Index = Array.IndexOf(Vanilla, Data.Id);
        if (string.IsNullOrWhiteSpace(Data.Id) || Data.Id.Any(c=>!char.IsLetterOrDigit(c) && c!='.' && c!='_')
            || string.IsNullOrWhiteSpace(Data.Name) || string.IsNullOrWhiteSpace(Data.Icon)
            || Cap < Start || Data.BaseXp < 1 || Data.Growth < 1 || !double.IsFinite(Data.Growth)
            || Data.Rewards == null) throw new ArgumentException("Invalid definition for "+Data.Id);
        if(Data.XpPerLevel==null) throw new ArgumentException("Missing XP table for "+Data.Id);
        changedLevels=Data.XpPerLevel.Keys.ToArray();
        changedTotals=new long[changedLevels.Length];
        int previous=Start;
        long total=Stages[Start];
        for(int i=0;i<changedLevels.Length;i++)
        {
            int level=changedLevels[i], cost=Data.XpPerLevel[level];
            if(level<=Start || level>Cap || cost<1)
                throw new ArgumentException($"Invalid XP cost in {Data.Id} at level {level}");
            // Only evaluate the intervening default levels. A replaced level may
            // have a nominal cost greater than the entire representable XP range.
            total=Add(Add(total,DefaultCost(previous,level-1)),cost);
            changedTotals[i]=total;
            previous=level;
        }
        var options = new HashSet<string>();
        foreach (var (level,r) in Data.Rewards)
        {
            if (level <= 0 || level > Cap || r == null || string.IsNullOrWhiteSpace(r.Name)
                || r.Extras == null || r.Extras.Any(e=>e==null || string.IsNullOrWhiteSpace(e.Name) || string.IsNullOrWhiteSpace(e.Icon) || e.Description==null)
                || r.Description == null || r.Choices == null || r.Choices.Count > 2
                || (r.RequiresChoice != null && !options.Contains(r.RequiresChoice))
                || r.Choices.Any(p=>string.IsNullOrWhiteSpace(p.Key) || string.IsNullOrWhiteSpace(p.Value) || !options.Add(p.Key)))
                throw new ArgumentException($"Invalid reward in {Data.Id} at level {level}");
        }
    }

    private static long Add(long xp,long cost) => cost>=long.MaxValue-xp ? long.MaxValue : xp+cost;

    private static long Multiply(long a,long b) => a==0 || b==0 ? 0 : a>long.MaxValue/b ? long.MaxValue : a*b;
    private static (long Power,long Sum) IntegerSeries(long growth,int count)
    {
        long power=1,sum=0,blockPower=growth,blockSum=1;
        while(count>0)
        {
            if((count&1)!=0)
            {
                sum=Add(sum,Multiply(power,blockSum));
                power=Multiply(power,blockPower);
            }
            count>>=1;
            if(count==0) break;
            blockSum=Multiply(blockSum,Add(1,blockPower));
            blockPower=Multiply(blockPower,blockPower);
        }
        return (power,sum);
    }

    // Sum (after, through] in logarithmic time. Retain the original cumulative
    // rounding for fractional curves and avoid subtracting saturated totals.
    private long DefaultCost(int after,int through)
    {
        int count=through-after;
        if(count==0) return 0;
        if(Data.Growth==1) return (long)count*Data.BaseXp;
        int skip=after-Start;
        double growth=Data.Growth;
        // Integral curves are exact and saturate without passing through double precision.
        if(growth==Math.Truncate(growth))
        {
            long g=growth>=long.MaxValue ? long.MaxValue : (long)growth;
            return Multiply(Multiply(IntegerSeries(g,skip).Power,IntegerSeries(g,count).Sum),Data.BaseXp);
        }
        return FractionalCost(growth,skip,count,Data.BaseXp);
    }

    // A finite double >= 1 is a dyadic rational. Evaluate its geometric sum
    // using enclosing fixed-point bounds, avoiding both cancellation and rounded
    // integer boundaries. Operations are logarithmic in level; refine only if
    // an interval straddles a nearest-even rounding boundary. The cap is larger
    // than int.MaxValue * long.MaxValue, so reaching it proves the final cost
    // alone exceeds any representable XP, even if all preceding costs were replaced.
    private static long FractionalCost(double growth,int skip,int count,int baseXp)
    {
        long raw=BitConverter.DoubleToInt64Bits(growth);
        long mantissa=(raw&((1L<<52)-1)) | (1L<<52);
        int exponent=(int)((raw>>52)&0x7ff)-1023-52;
        for(int bits=128;;bits=checked(bits*2))
        {
            BigInteger scale=BigInteger.One<<bits;
            BigInteger cap=(BigInteger)long.MaxValue*((long)int.MaxValue+1)*scale;
            BigInteger g=(BigInteger)mantissa<<(bits+exponent);
            BigInteger Clamp(BigInteger value)=>BigInteger.Min(value,cap);
            BigInteger Sum(int n,bool upper)
            {
                BigInteger Mul(BigInteger a,BigInteger b)=>Clamp((a*b+(upper?scale-1:BigInteger.Zero))>>bits);
                BigInteger power=scale,sum=0,blockPower=g,blockSum=scale;
                while(n>0)
                {
                    if((n&1)!=0)
                    {
                        sum=Clamp(sum+Mul(power,blockSum));
                        power=Mul(power,blockPower);
                    }
                    n>>=1;
                    if(n==0) break;
                    blockSum=Mul(blockSum,Clamp(scale+blockPower));
                    blockPower=Mul(blockPower,blockPower);
                }
                return Clamp(sum*baseXp);
            }
            BigInteger Rounded(BigInteger value)
            {
                BigInteger integer=value>>bits, fraction=value&(scale-1), half=scale>>1;
                return fraction>half || (fraction==half && !integer.IsEven) ? integer+1 : integer;
            }
            BigInteger endLow=Sum(skip+count,false);
            if(endLow>=cap) return long.MaxValue;
            BigInteger endHigh=Sum(skip+count,true);
            BigInteger beforeLow=Sum(skip,false),beforeHigh=Sum(skip,true);
            BigInteger low=Rounded(endLow)-Rounded(beforeHigh);
            if(low>=long.MaxValue) return long.MaxValue;
            BigInteger high=Rounded(endHigh)-Rounded(beforeLow);
            if(low==high) return (long)low;
        }
    }
    internal long Threshold(int level)
    {
        if(level<=0) return 0;
        if(level<=Start) return Stages[level];
        int index=Array.BinarySearch(changedLevels,level);
        if(index>=0) return changedTotals[index];
        index=~index-1;
        int after=index<0 ? Start : changedLevels[index];
        long xp=index<0 ? Stages[Start] : changedTotals[index];
        return Add(xp,DefaultCost(after,level));
    }

    internal string ChoiceLabel(string id) =>
        Data.Rewards.Values.Select(r=>r.Choices.GetValueOrDefault(id)).First(label=>label!=null)!;

    internal (string Label,double Fraction) Progress(int level,long xp)
    {
        long high=Threshold(level);
        if(high==long.MaxValue) return ("XP limit",0);
        long low=Threshold(level-1),cost=high-low;
        long earned=Math.Clamp(xp-low,0,cost);
        return ($"{earned:N0} / {cost:N0} XP",earned==cost?1:(double)earned/cost);
    }

    internal string ProgressLabel(int level,long xp,bool showLockedRewards)
    {
        // The reward preview replaces the normal locked panel, including the XP distance.
        long target=Threshold(level);
        return showLockedRewards && target!=long.MaxValue && xp<target
            ? $"{target-xp:N0} XP left" : Progress(level,xp).Label;
    }

    internal int Level(long xp)
    {
        int lo=0, hi=Cap;
        while (lo < hi)
        {
            int mid=lo+(int)(((long)hi-lo+1)/2);
            if (Threshold(mid) <= xp) lo=mid;
            else hi=mid-1;
        }
        return lo;
    }
}
