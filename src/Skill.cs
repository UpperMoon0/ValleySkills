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

    // Cumulative thresholds, evaluated on demand. Avoid allocating one row per level.
    internal long Threshold(int level)
    {
        if (level <= 0) return 0;
        if (Index >= 0 && level <= 10) return Stages[level];
        int n = level - Start;
        long offset = Stages[Start];
        if (Data.Growth == 1) return offset + (long)n * Data.BaseXp;
        double total = Data.BaseXp * ((Math.Pow(Data.Growth,n)-1)/(Data.Growth-1));
        return total >= long.MaxValue - offset ? long.MaxValue : offset + (long)Math.Round(total);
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
