using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

internal sealed partial class Journal
{
    private static readonly Color[] Bands={
        new(224,18,68),new(255,173,13),new(42,184,104),
        new(44,153,235),new(174,92,227),new(255,102,31)
    };
    private static Color Band(int level)=>Bands[((level-1)/10)%Bands.Length];

    private void DrawSegment(int x,int y,int width,int n,int rank,bool milestone)
    {
        int left=x+1,top=y+15,w=width-2;
        // Keep ten positions stable across layers, even for non-profession fifth levels.
        var dest=Rect(left,top,w,36);
        var src=new Rectangle(width>34?145:129,338,width>34?14:8,9);
        b.Draw(Game1.mouseCursors,new Rectangle(dest.X-3,dest.Y+4,w,36),src,Color.Black*.3f);
        b.Draw(Game1.mouseCursors,dest,src,Color.White);
        // Each slot retains its last earned color until the next layer replaces it.
        int slot=(n-1)%10+1;
        if(rank<slot) return;
        int filled=Math.Min(n,rank-(rank-slot)%10);
        Color c=Band(filled),rim=Color.Lerp(c,Ink,.51f);
        Fill(left+4,top,w-8,36,rim);
        Fill(left,top+4,w,28,rim);
        Fill(left+4,top+4,w-8,28,c);
        Fill(left+4,top+4,w-8,4,Color.Lerp(c,Color.White,.49f));
        Fill(left+4,top+28,w-8,4,Color.Lerp(c,Ink,.25f));
        if(milestone && n<=rank)
        {
            Fill(left+w/2-3,top+10,6,16,White);
            Fill(left+w/2-8,top+15,16,6,White);
        }
    }

    private sealed record Entry(string Label,string Detail,Texture2D Sheet,Rectangle Source,string Group,bool Chosen=false,string? Option=null);
    private readonly List<Entry> entries=new();
    private (Skill Skill,int Level,int Profession,int Parent,string? Pick,bool Eligible)? last;
    private readonly List<Entry[]> groups=new();
    private int unlockOffset;
    private int? innerGrab;
    private Rectangle details,innerTrack,innerThumb;
    private int InnerLimit=>Math.Max(0,groups.Count-2);

    private void AddItem(string id,string label,string detail,string group="Mechanics",bool chosen=false,string? option=null)
    {
        var data=ItemRegistry.GetDataOrErrorItem(id);
        entries.Add(new(label,detail,data.GetTexture(),data.GetSourceRect(),group,chosen,option));
    }
    private void AddRecipe(string name,bool cooking)
    {
        var recipe=new CraftingRecipe(name,cooking);
        var data=recipe.GetItemData(true);
        if(data==null) return;
        entries.Add(new(recipe.DisplayName,recipe.description,data.GetTexture(),data.GetSourceRect(),
            cooking?"Cooking":"Crafting"));
    }
    private void LoadEntries(Skill s,Reward? reward)
    {
        int prof=s.Index>=0 && at is 5 or 10?Game1.player.getProfessionForSkill(s.Index,at):-1;
        string? pick=mod.Pick(s,at);
        bool eligible=reward==null || mod.Eligible(s,reward);
        int parent=s.Index>=0 && at==10?Game1.player.getProfessionForSkill(s.Index,5):-1;
        var key=(s,at,prof,parent,pick,eligible);
        if(last==key) return;
        entries.Clear();
        unlockOffset=0;
        groups.Clear();
        if(s.Index>=0 && at<=10)
        {
            // The LevelUpMenu constructor changes multiplayer end-of-night state.
            void Bonus(string suffix,string icon)
            {
                string text=Game1.content.LoadString(@"Strings\UI:LevelUp_ExtraInfo_"+suffix);
                AddItem(icon,text,text,suffix=="Foraging2"?"Mechanics":"Stats");
            }
            if(at is 5 or 10)
            {
                // Each vanilla skill has two roots followed by two specializations per root.
                int root=s.Index*6;
                for(int branch=0;branch<(at==5?1:2);branch++)
                {
                    if(at==10 && parent>=0 && parent!=root+branch) continue;
                    int firstId=at==5?root:root+2+branch*2;
                    string group=at==10 && parent<0?LevelUpMenu.getProfessionTitleFromNumber(root+branch)+" path":"Profession";
                    for(int id=firstId;id<firstId+2;id++)
                    {
                        string detail=string.Join("\n",LevelUpMenu.getProfessionDescription(id).Skip(1));
                        if(prof<0) detail+="\n"+(at==10 && parent<0?"Choose a level 5 path first.":"Choose when you sleep.");
                        entries.Add(new(LevelUpMenu.getProfessionTitleFromNumber(id),detail,Game1.mouseCursors,
                            new Rectangle(id%6*16,624+id/6*16,16,16),group,id==prof));
                    }
                }
            }
            if(s.Index!=4 || at is not (5 or 10))
                switch(s.Index)
                {
                    case 0: Bonus("Farming1","(T)WateringCan"); Bonus("Farming2","(T)Hoe"); break;
                    case 1:
                        Bonus("Fishing","(T)BambooPole");
                        if(at is 2 or 6)
                        {
                            string rod=at==2?"(T)FiberglassRod":"(T)IridiumRod";
                            AddItem(rod,ItemRegistry.GetDataOrErrorItem(rod).DisplayName,"Available from Willy's shop.","Shop");
                        }
                        break;
                    case 2:
                        Bonus("Foraging1","(T)Axe");
                        if(at==1) Bonus("Foraging2","(O)309");
                        if(at is 4 or 8) Bonus("Foraging3","(O)296");
                        break;
                    case 3: Bonus("Mining","(T)Pickaxe");break;
                    case 4: Bonus("Combat","(O)773");break;
                }
            foreach(bool cooking in new[]{false,true})
                foreach(var (name,data) in cooking?CraftingRecipe.cookingRecipes:CraftingRecipe.craftingRecipes)
                    if(CraftingRecipe.TryParseLevelRequirement(name,data,cooking,out int skill,out int level,false)
                        && skill==s.Index && level==at && (cooking || !eligible || name!=reward?.Recipe))
                        AddRecipe(name,cooking);
        }
        if(reward!=null && eligible)
        {
            foreach(var (id,name) in reward.Choices)
                AddItem(reward.Icon??s.Data.Icon,name,reward.Description,"Profession",id==pick,pick==null?id:null);
            if(reward.Recipe is string recipe && CraftingRecipe.craftingRecipes.ContainsKey(recipe)) AddRecipe(recipe,false);
            else if(reward.Choices.Count==0) AddItem(string.IsNullOrWhiteSpace(reward.Icon)?s.Data.Icon:reward.Icon,
                reward.Name,reward.Description);
            foreach(var extra in reward.Extras) AddItem(extra.Icon,extra.Name,extra.Description);
        }
        foreach(var group in entries.GroupBy(e=>e.Group).OrderBy(g=>g.Key=="Profession"?0:g.Key=="Stats"?1:2))
            groups.AddRange(group.Chunk(2));
        last=key;
    }

    private void CancelChoice() { focusedChoice=null; pending=null; }

    private string[] SelectableChoices()
    {
        if(expanded<0 || entering) return Array.Empty<string>();
        var s=rows[expanded];
        if(at>Rank(s) || mod.Pick(s,at)!=null) return Array.Empty<string>();
        var reward=AvailableReward(s,at);
        if(reward==null) return Array.Empty<string>();
        LoadEntries(s,reward);
        return groups.SelectMany(g=>g).Where(e=>e.Option!=null).Select(e=>e.Option!).ToArray();
    }
    private void FocusChoice(string option)
    {
        if(focusedChoice!=option) pending=null;
        focusedChoice=option;
        int group=groups.FindIndex(g=>g.Any(e=>e.Option==option));
        if(group>=0) unlockOffset=Math.Clamp(group,0,InnerLimit);
    }
    private void MoveChoice(int direction)
    {
        var options=SelectableChoices();
        int index=Array.IndexOf(options,focusedChoice);
        if(index<0) {CancelChoice();return;}
        FocusChoice(options[Math.Clamp(index+direction,0,options.Length-1)]);
    }
    private void ConfirmChoice(Skill s,int level,string option)
    {
        if(pending!=option) pending=option;
        else {mod.Choose(s,level,option);CancelChoice();}
    }
    private bool BeginOrConfirmChoice()
    {
        var options=SelectableChoices();
        if(options.Length==0) {CancelChoice();return false;}
        if(focusedChoice==null || !options.Contains(focusedChoice)) FocusChoice(options[0]);
        else ConfirmChoice(rows[expanded],at,focusedChoice);
        return true;
    }

    private void DrawUnlocks(Skill s,Reward? reward,int y,int w)
    {
        LoadEntries(s,reward);
        Fill(14,y+44,w-29,2,Edge*.55f);
        if(entries.Count==0)
        {
            Text(reward?.RequiresChoice is string required?"Requires "+s.ChoiceLabel(required):"No new unlocks",16,y+84,w-32,Brown);
            return;
        }
        details=Rect(8,y+46,w-10,78);
        int right=w-(InnerLimit>0?32:10);
        if(InnerLimit>0)
        {
            innerTrack=Rect(w-26,y+49,19,72);
            int h=Math.Max(16,144/groups.Count);
            int top=y+49+(72-h)*unlockOffset/InnerLimit;
            innerThumb=Rect(w-26,top,19,h);
            Box(w-22,y+49,11,72,Edge,Brown);
            Box(w-26,top,19,h,innerGrab.HasValue?White:Gold,Brown);
            Fill(w-22,top+h/2,11,2,Brown);
        }
        bool canChoose=at<=Rank(s);
        int level=at;
        for(int row=0;row<2 && row+unlockOffset<groups.Count;row++)
        {
            var items=groups[unlockOffset+row];
            int cy=y+65+row*39;
            if(row>0) Fill(14,cy-20,right-18,2,Edge*.3f);
            Text(items[0].Group,15,cy,104,Brown,.9f);
            int width=(right-125)/items.Length;
            for(int j=0;j<items.Length;j++)
            {
                var e=items[j];
                int x=125+j*width;
                bool confirm=e.Option!=null && pending==e.Option;
                bool active=e.Chosen || confirm;
                bool focused=e.Option!=null && focusedChoice==e.Option;
                bool hot=Over(x,cy-18,width-4,36);
                if(e.Option is string key && canChoose)
                    Hit(x,cy-18,width-4,36,()=>ConfirmChoice(s,level,key));
                if(active || e.Option!=null)
                    Box(x,cy-18,width-4,36,active?Green:hot||focused?White:Gold,active||focused?Ink:Edge);
                var src=e.Source;
                float zoom=32f/Math.Max(src.Width,src.Height);
                int iw=(int)(src.Width*zoom),ih=(int)(src.Height*zoom);
                b.Draw(e.Sheet,Rect(x+20-iw/2,cy-ih/2,iw,ih),src,Color.White);
                string label=confirm?"Confirm "+e.Label:e.Chosen?e.Label+" (chosen)":focused?"Select "+e.Label:e.Label;
                Text(label,x+40,cy,width-50,active?White:Ink);
                if(hot||focused)
                {
                    string tip=e.Detail==e.Label || e.Detail.Length==0?label:label+"\n"+e.Detail;
                    if(e.Option!=null && canChoose) tip+=focused?"\nArrows/D-pad: choose. Enter/A twice: confirm. Escape/X: cancel.":"\nClick twice to choose, or press Enter/A to focus.";
                    hint=Game1.parseText(tip,Game1.smallFont,380);
                }
            }
        }
    }
}
