using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

public sealed class Settings { public bool ShowLockedRewards { get; set; } }

public sealed class ModEntry : Mod
{
    internal readonly Dictionary<string,FieldNote[]> Notes=new();
    internal readonly List<Skill> Skills = new();
    internal const string Prefix = "NsTut.ValleySkills/";
    internal bool ShowLockedRewards { get; private set; }
    private bool Active => Notes.Count>0 || Skills.Count > 5 || Skills.Any(s=>s.Owner!="Stardew Valley");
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
            if(i>=0) menu.pages[i]=new Journal(this,menu);
        };
        // GameMenu closes itself on Escape before forwarding keys to its page.
        // Consume Escape only while closing the nested notes or choice interaction.
        helper.Events.Input.ButtonPressed += (_,e)=>{
            if(!helper.Input.IsSuppressed(e.Button) &&
                ((e.Button==SButton.Escape && Journal.TryLeaveNotes()) || Journal.TryHandleController(e.Button)))
                helper.Input.Suppress(e.Button);
        };
        helper.Events.GameLoop.OneSecondUpdateTicked += (_,_)=>{
            if(!Context.IsWorldReady || !Active) return;
            foreach(var skill in Skills)
            {
                var xp=Experience(skill);
                if (Context.IsPlayerFree && Notes.TryGetValue(skill.Data.Id, out var entries))
                    AnnounceNotes(skill, entries, skill.Level(xp));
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

    private static void AnnounceNotes(Skill skill, FieldNote[] entries, int rank)
    {
        string id = skill.Data.Id;
        var data = Game1.player.modData;
        var added = entries.Where(n => data.ContainsKey(n.Pending(id)) && n.Visible(id, rank)).ToArray();
        if (added.Length == 0) return;
        var title = added.Length == 1 ? $"New field note: {added[0].Title}" : $"{added.Length} new field notes";
        Game1.addHUDMessage(new HUDMessage($"{title}  ({skill.Data.Name})", HUDMessage.newQuest_type));
        foreach (var note in added) data.Remove(note.Pending(id));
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
    public void RegisterFieldNotes(string id,string json)
    {
        var skill=Find(id);
        var notes=System.Text.Json.JsonSerializer.Deserialize<FieldNote[]>(json) ?? throw new ArgumentException("Missing notes");
        if(notes.Length==0) return;
        var ids=new HashSet<string>();
        foreach(var n in notes)
        {
            if(n==null || string.IsNullOrWhiteSpace(n.Id) || n.Id.Contains('/') || !ids.Add(n.Id)
                || string.IsNullOrWhiteSpace(n.Title) || string.IsNullOrWhiteSpace(n.Icon)
                || n.IconCell<0 || (n.IconTexture!=null && string.IsNullOrWhiteSpace(n.IconTexture))
                || n.Level<1 || n.Level>skill.Cap || string.IsNullOrWhiteSpace(n.Text)
                || n.Frames is not {Length:>0} || n.Frames.Any(f=>f==null || string.IsNullOrWhiteSpace(f.Caption)
                || f.Sprites==null || (string.IsNullOrWhiteSpace(f.Scene) && f.Sprites.Length==0) || f.Sprites.Any(s=>s==null || s.X<0 || s.Y<0 || s.Size is <1 or >5 ||
                    s.X>8-s.Size || s.Y>5-s.Size || s.Pixels<1 || s.Cell<0 ||
                    (string.IsNullOrWhiteSpace(s.Texture) && string.IsNullOrWhiteSpace(s.Item)))))
                throw new ArgumentException("Invalid field note for "+id);
        }
        if(mod.Notes.TryGetValue(skill.Data.Id,out var prior))
        {
            if(prior.Any(n=>ids.Contains(n.Id))) throw new ArgumentException("Duplicate field note for "+id);
            notes=prior.Concat(notes).OrderBy(n=>n.Level).ToArray();
        }
        mod.Notes[skill.Data.Id]=notes;
    }
    public bool DiscoverFieldNote(string id,string noteId)
    {
        if(!Context.IsWorldReady || !mod.Notes.TryGetValue(id,out var notes)) return false;
        var note=Array.Find(notes,n=>n.Id==noteId);
        if(note==null || Game1.player.modData.ContainsKey(note.Key(id))) return false;
        Game1.player.modData[note.Key(id)]="1";
        if (note.Hidden) Game1.player.modData[note.Pending(id)]="1";
        return true;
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
