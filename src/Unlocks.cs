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

    private sealed record Entry(string Label,string Detail,Texture2D Sheet,Rectangle Source);
    private readonly List<Entry> entries=new();
    private (Skill Skill,int Level,int Profession,string? Pick,bool Eligible)? last;
    private int unlockPage;

    private void AddItem(string id,string label,string detail)
    {
        var data=ItemRegistry.GetDataOrErrorItem(id);
        entries.Add(new(label,detail,data.GetTexture(),data.GetSourceRect()));
    }
    private void AddRecipe(string name,bool cooking)
    {
        var recipe=new CraftingRecipe(name,cooking);
        var data=recipe.GetItemData(true);
        if(data==null) return;
        string kind=cooking?"Cooking recipe":"Crafting recipe";
        entries.Add(new(kind+"  ·  "+recipe.DisplayName,recipe.description,
            data.GetTexture(),data.GetSourceRect()));
    }
    private void LoadEntries(Skill s,Reward? reward)
    {
        int prof=s.Index>=0 && at is 5 or 10?Game1.player.getProfessionForSkill(s.Index,at):-1;
        string? pick=mod.Pick(s,at);
        bool eligible=reward==null || mod.Eligible(s,reward);
        var key=(s,at,prof,pick,eligible);
        if(last==key) return;
        entries.Clear();
        unlockPage=0;
        if(s.Index>=0 && at<=10)
        {
            // The LevelUpMenu constructor changes multiplayer end-of-night state.
            void Bonus(string suffix,string icon)
            {
                string text=Game1.content.LoadString(@"Strings\UI:LevelUp_ExtraInfo_"+suffix);
                AddItem(icon,text,text);
            }
            if(at is 5 or 10)
            {
                if(prof>=0)
                    entries.Add(new(LevelUpMenu.getProfessionTitleFromNumber(prof),
                        string.Join("\n",LevelUpMenu.getProfessionDescription(prof)),Game1.mouseCursors,
                        new Rectangle(prof%6*16,624+prof/6*16,16,16)));
                else AddItem(s.Data.Icon,"Profession choice","Choose a profession when you sleep.");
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
                            AddItem(rod,ItemRegistry.GetDataOrErrorItem(rod).DisplayName,"Available from Willy's shop.");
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
                        && skill==s.Index && level==at && (cooking || name!=reward?.Recipe))
                        AddRecipe(name,cooking);
        }
        if(reward!=null && eligible)
        {
            if(reward.Recipe is string recipe && CraftingRecipe.craftingRecipes.ContainsKey(recipe)) AddRecipe(recipe,false);
            else AddItem(string.IsNullOrWhiteSpace(reward.Icon)?s.Data.Icon:reward.Icon,
                RewardName(s,at,reward),reward.Description);
            foreach(var extra in reward.Extras) AddItem(extra.Icon,extra.Name,extra.Description);
        }
        last=key;
    }

    private void DrawUnlocks(Skill s,Reward? reward,int y,int w)
    {
        LoadEntries(s,reward);
        Fill(14,y+44,w-29,2,Edge*.55f);
        Fill(108,y+51,2,66,Edge*.55f);
        int pages=(entries.Count+3)/4;
        Text("Level",12,y+61,91,Brown,.87f,true);
        Text(at.ToString(),12,y+(pages>1?82:93),91,Ink,1,true,true);
        if(pages>1)
        {
            Button("<",13,y+98,25,24,()=>unlockPage--,false,unlockPage>0);
            Text($"{unlockPage+1}/{pages}",39,y+110,36,Ink,.78f,true);
            Button(">",76,y+98,25,24,()=>unlockPage++,false,unlockPage+1<pages);
        }
        if(entries.Count==0)
        {
            Text(reward==null?"No new unlocks":"Requires a different profession",125,y+84,w-146,Brown);
            return;
        }
        int count=Math.Min(4,entries.Count-unlockPage*4);
        int columns=count>2?2:1, width=(w-130)/columns;
        for(int i=0;i<count;i++)
        {
            var entry=entries[unlockPage*4+i];
            int x=120+i%columns*width,cy=y+(count==1?84:66+37*(i/columns));
            int size=count==1?52:36;
            var src=entry.Source;
            float zoom=(float)size/Math.Max(src.Width,src.Height);
            int iw=(int)(src.Width*zoom),ih=(int)(src.Height*zoom);
            b.Draw(entry.Sheet,Rect(x+(size-iw)/2,cy-ih/2,iw,ih),src,Color.White);
            bool caption=count==1 && entry.Detail.Length>0 && entry.Detail!=entry.Label;
            string label=columns==2 && entry.Label.Contains("  ·  ")?entry.Label.Split("  ·  ",2)[1]:entry.Label;
            Text(label,x+size+6,cy-(caption?14:0),width-size-12,Ink);
            if(caption) Text(entry.Detail.Split('\n')[0],x+size+6,cy+14,width-size-12,Brown,.92f);
            if(Over(x,cy-size/2,width,size))
                hint=Game1.parseText(entry.Detail==entry.Label || entry.Detail.Length==0?entry.Label:
                    entry.Label+"\n"+entry.Detail,Game1.smallFont,380);
        }
    }
}
