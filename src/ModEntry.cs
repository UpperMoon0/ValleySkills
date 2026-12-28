using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

public sealed class Settings { public bool ShowLockedRewards { get; set; } }

public sealed class ModEntry : Mod
{
    internal readonly List<Skill> Skills = new();
    internal const string Prefix = "NsTut.ValleySkills/";
    internal bool ShowLockedRewards { get; private set; }
    private bool Active => Skills.Count > 5 || Skills.Any(s=>s.Owner!="Stardew Valley");
    public override object GetApi() => new SkillsApi(this);

    public override void Entry(IModHelper helper)
    {
        ShowLockedRewards=helper.ReadConfig<Settings>().ShowLockedRewards;
        string[] icons={"(O)24","(O)145","(O)16","(T)Pickaxe","(W)4"};
        for(int i=0;i<5;i++)
        {
            var id=Skill.Vanilla[i];
            Skills.Add(new Skill(new Definition { Id=id, Name=id, Icon=icons[i] }, "Stardew Valley"));
        }
        helper.Events.GameLoop.GameLaunched += (_,_)=>{
            foreach(var pack in helper.ContentPacks.GetOwned().OrderBy(p=>p.Manifest.UniqueID))
            {
                try
                {
                    var defs=pack.ReadJsonFile<Definition[]>("skills.json") ?? throw new InvalidDataException("Missing skills.json");
                    var previous=Skills.ToArray();
                    try { foreach(var def in defs) Register(def,pack.Manifest.Name); }
                    catch { Skills.Clear(); Skills.AddRange(previous); throw; }
                }
                catch(Exception ex) { Monitor.Log($"Skipped {pack.Manifest.UniqueID}: {ex.Message}",LogLevel.Error); }
            }
        };
        helper.Events.Display.MenuChanged += (_,e)=>{
            if(!Context.IsWorldReady || !Active || e.NewMenu is not GameMenu menu) return;
            int i=menu.pages.FindIndex(p=>p.GetType()==typeof(SkillsPage));
            if(i>=0) menu.pages[i]=new Journal(this,menu.pages[i]);
        };
        helper.Events.GameLoop.OneSecondUpdateTicked += (_,_)=>{
            if(!Context.IsWorldReady || !Active) return;
            foreach(var skill in Skills)
            {
                var xp=Experience(skill);
                foreach(var (level,reward) in skill.Data.Rewards)
                {
                    if (skill.Threshold(level)>xp) break;
                    if (reward.Recipe is { Length:>0 } id && Eligible(skill,reward)
                        && CraftingRecipe.craftingRecipes.ContainsKey(id) && !Game1.player.craftingRecipes.ContainsKey(id))
                        Game1.player.craftingRecipes.Add(id,0);
                }
            }
        };
    }

    internal void Register(Definition def, string owner)
    {
        var item=new Skill(def,owner);
        int i=Skills.FindIndex(x=>x.Data.Id.Equals(def.Id,StringComparison.OrdinalIgnoreCase));
        if(string.IsNullOrWhiteSpace(owner) || owner=="Stardew Valley") throw new ArgumentException("Invalid skill provider");
        if(i<0) Skills.Add(item);
        else if(item.Index==i && Skills[i].Owner=="Stardew Valley") Skills[i]=item;
        else throw new ArgumentException("A provider already owns "+def.Id);
    }
    internal long Experience(Skill skill)
    {
        if(skill.Index>=0) return Math.Max(0,Game1.player.experiencePoints[skill.Index]);
        return Game1.player.modData.TryGetValue(Prefix+skill.Data.Id,out string raw)
            && long.TryParse(raw,out var value) ? Math.Clamp(value,0,long.MaxValue-1) : 0;
    }
    internal string? Pick(Skill s,int level)
    {
        string key=Prefix+s.Data.Id+"/"+level;
        return Game1.player.modData.TryGetValue(key,out string val)?val:null;
    }
    internal bool Eligible(Skill s, Reward r) => r.RequiresChoice==null ||
        s.Data.Rewards.Any(p=>p.Value.Choices.ContainsKey(r.RequiresChoice) && Pick(s,p.Key)==r.RequiresChoice);
    internal void Choose(Skill s,int level,string opt)
    {
        if(!s.Data.Rewards.TryGetValue(level,out var r) || !r.Choices.ContainsKey(opt) ||
            !Eligible(s,r) || Experience(s)<s.Threshold(level) || Pick(s,level)!=null) return;
        string key=Prefix+s.Data.Id+"/"+level;
        Game1.player.modData[key]=opt;
    }
}

public sealed class SkillsApi
{
    private readonly ModEntry mod;
    internal SkillsApi(ModEntry mod) => this.mod=mod;
    private Skill Find(string id) => mod.Skills.First(s=>s.Data.Id==id);
    public void RegisterSkill(string json,string provider)
    {
        var def=System.Text.Json.JsonSerializer.Deserialize<Definition>(json) ?? throw new ArgumentException("Missing definition");
        mod.Register(def,provider);
    }
    public string[] GetSkillIds() => mod.Skills.Select(s=>s.Data.Id).ToArray();
    public int GetLevel(string id) => Find(id).Level(GetExperience(id));
    public long GetExperience(string id) => Context.IsWorldReady ? mod.Experience(Find(id)) : 0;
    public string? GetChoice(string id,int level) => Context.IsWorldReady ? mod.Pick(Find(id),level) : null;
    public bool AddExperience(string id,int amount)
    {
        if(!Context.IsWorldReady || amount<=0 || Find(id).Index>=0) return false;
        long value=Math.Min(long.MaxValue-1-amount,GetExperience(id))+amount;
        Game1.player.modData[ModEntry.Prefix+id]=value.ToString();
        return true;
    }
}
