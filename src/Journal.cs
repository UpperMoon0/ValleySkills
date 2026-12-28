using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

internal sealed class Journal : IClickableMenu
{
    private readonly ModEntry mod;
    private readonly IClickableMenu original;
    private bool profile, reveal;
    private Skill skill;
    private int at, scroll;
    private string query="", number="";
    private int edit; // 1 search, 2 level
    private bool tree;
    private int treeStart;
    private string? pending;
    private readonly List<(Rectangle Box,Action Click)> hits=new();
    private float scale;
    private int x0,y0;
    private SpriteBatch b=null!;
    private static readonly Color Ink=new(82,40,25), Brown=new(161,80,35), Green=new(32,101,78),
        Gold=new(252,179,65), Pale=new(255,231,177), White=new(255,246,204), Edge=new(190,122,61);
    private long Xp=>mod.Experience(skill);
    private int Rank=>skill.Level(Xp);
    private const int W=928,H=550;
    private List<Skill> Visible=>mod.Skills.Where(s=>s.Data.Name.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();

    internal Journal(ModEntry entry,IClickableMenu vanilla)
    {
        mod=entry;original=vanilla;
        skill=mod.Skills.Where(s=>s.Owner!="Stardew Valley").OrderByDescending(s=>s.Data.Rewards.Count).First();
        scroll=Math.Max(0,mod.Skills.IndexOf(skill)-7);
        at=Math.Max(1,Rank);
        xPositionOnScreen=vanilla.xPositionOnScreen; yPositionOnScreen=vanilla.yPositionOnScreen;
        width=vanilla.width; height=vanilla.height;
    }
    private void Go(long n)
    {
        at=(int)Math.Clamp(n,1,skill.Cap);
        pending=null;edit=0;tree=false;
    }
    private void Select(Skill s)
    {
        skill=s;Go(Math.Max(1,Rank));
        int i=Visible.IndexOf(skill);
        scroll=Math.Clamp(scroll,Math.Max(0,i-7),Math.Max(0,i));
    }
    private Rectangle Rect(int x,int y,int w,int h) => new(x0+(int)(x*scale), y0+(int)(y*scale),
        (int)((x+w)*scale)-(int)(x*scale),(int)((y+h)*scale)-(int)(y*scale));
    private void Fill(int x,int y,int w,int h,Color c)=>b.Draw(Game1.staminaRect,Rect(x,y,w,h),c);
    private void Box(int x,int y,int w,int h,Color c,Color border)
    {
        Fill(x,y,w,h,border);Fill(x+2,y+2,w-4,h-4,c);
        Fill(x+2,y+2,w-4,2,Color.White*0.28f);Fill(x+2,y+h-5,w-4,3,Color.Black*0.10f);
    }
    private void Text(string text,int x,int cy,int max,Color color,float z=1,bool center=false,bool bold=false)
    {
        var font=bold?Game1.dialogueFont:Game1.smallFont;
        Vector2 size=font.MeasureString(text);
        z=Math.Min(z,max/Math.Max(1,size.X));
        var pos=new Vector2(x0+(x+(center?(max-size.X*z)/2:0))*scale,y0+(cy-size.Y*z/2)*scale);
        b.DrawString(font,text,new Vector2((int)pos.X,(int)pos.Y),color,0,Vector2.Zero,z*scale,SpriteEffects.None,0.89f);
    }
    private void Icon(Skill s,int x,int y,int size)
    {
        var data=ItemRegistry.GetDataOrErrorItem(s.Data.Icon);
        b.Draw(data.GetTexture(),Rect(x,y,size,size),data.GetSourceRect(),Color.White);
    }
    private bool Hit(int x,int y,int w,int h,Action click)
    {
        var rect=Rect(x,y,w,h);hits.Add((rect,click));
        return rect.Contains(Game1.getMouseX(),Game1.getMouseY());
    }
    private void Button(string text,int x,int y,int w,int h,Action click,bool active=false,bool enabled=true)
    {
        bool hot=enabled && Hit(x,y,w,h,click);
        Box(x,y,w,h,active?Green:hot?White:enabled?new Color(255,209,127):new Color(220,177,123),hot?Ink:active?new Color(22,68,55):Edge);
        if(text is "<" or ">" or "up" or "down")
        {
            int cx=x+w/2,cy=y+h/2;
            for(int j=0;j<6;j++)
            {
                int offset=(j-3)*2;
                if(text is "up" or "down")
                    Fill(cx-j*2,cy+(text=="up"?offset:-offset),2+j*4,2,enabled?Ink:Brown);
                else Fill(cx+(text=="<"?offset:-offset),cy-j*2,2,2+j*4,enabled?Ink:Brown);
            }
        }
        else Text(text,x+5,y+h/2,w-10,active?White:enabled?Ink:Brown,1,true);
    }
    public override void draw(SpriteBatch batch)
    {
        b=batch;hits.Clear();
        if(Game1.activeClickableMenu is not GameMenu menu) return;
        scale=Math.Min((menu.width-72f)/W,(menu.height-108f)/H);
        x0=menu.xPositionOnScreen+(menu.width-(int)(W*scale))/2;
        y0=menu.yPositionOnScreen+78+(menu.height-98-(int)(H*scale))/2;
        if(profile)
        {
            original.draw(batch);
            Button("Skills",20,307,132,42,()=>profile=false);
            return;
        }
        DrawList();
        DrawDetails();
    }
    private void DrawList()
    {
        Fill(0,0,262,H,new Color(233,176,106));Fill(260,0,3,H,Brown);
        Text("Skills",14,23,144,Ink,1,false,true);
        var list=Visible;
        if(list.Count>8) Button("up",168,6,38,34,()=>scroll--,false,scroll>0);
        scroll=Math.Clamp(scroll,0,Math.Max(0,list.Count-8));
        if(list.Count>8) Button("down",212,6,38,34,()=>scroll++,false,scroll+8<list.Count);
        Button(query.Length==0 && edit!=1?"Find a skill...":query+(edit==1?"_":""),10,49,199,38,()=>edit=1,edit==1);
        Button("X",213,49,37,38,()=>{edit=0;query="";scroll=0;});
        for(int i=0;i<8 && i+scroll<list.Count;i++)
        {
            var s=list[i+scroll];
            int y=95+51*i;
            bool hot=Hit(8,y,244,49,()=>Select(s));
            bool chosen=s==skill;
            if(chosen||hot) Box(8,y,244,49,chosen?Green:White,chosen?new Color(22,68,55):Edge);
            else Fill(13,y+48,231,1,Edge);
            Icon(s,15,y+5,38);
            Text(s.Data.Name,61,y+24,125,chosen?White:Ink,1.04f);
            Text(s.Level(mod.Experience(s)).ToString(),188,y+24,57,chosen?White:Brown,1,true);
        }
        if(list.Count==0) Text("No matches",16,127,230,Ink);
        Text($"{list.Count} skills",15,524,225,Brown,0.9f);
    }
    private void DrawDetails()
    {
        const int x=284;
        int rank=Rank;
        Icon(skill,x,3,62);
        Text(skill.Data.Name,x+74,21,290,Ink,1.12f,false,true);
        Text(skill.Owner,x+74,51,309,Brown,0.93f);
        Text("Lv. "+rank+(skill.Data.MaxLevel==0?" +":" / "+skill.Cap),x+375,26,265,Green,0.98f,true,true);
        bool max=rank>=skill.Cap;
        long low=skill.Threshold(rank),cost=max?0:skill.Threshold(rank+1)-low;
        long xp=Xp-low;
        Text(max?"Maximum level":$"{xp:N0} / {cost:N0} XP",x,85,310,Ink);
        if(!max) Text($"{cost-xp:N0} XP to level {rank+1}",x+329,85,306,Brown);
        Fill(x,101,636,16,Ink);Fill(x+2,103,632,12,new Color(200,139,76));
        int length=max?632:(int)(632d*xp/Math.Max(1,cost));
        Fill(x+2,103,length,12,Green);Fill(x+2,103,length,4,new Color(122,193,100));
        var events=skill.Data.Rewards;
        var choices=events.Where(p=>p.Value.Choices.Count>0).ToArray();
        if(tree)
        {
            Text("Profession paths",x,150,405,Ink,1,false,true);
            Button("<",768,131,65,38,()=>treeStart-=4,false,treeStart>0);
            Button(">",844,131,74,38,()=>treeStart+=4,false,treeStart+4<choices.Length);
            int i=0;
            foreach(var (level,r) in choices.Skip(treeStart).Take(4))
            {
                int y=182+i++*75;
                string req=r.RequiresChoice==null || (!reveal && level>rank)?"": "  /  Requires "+r.RequiresChoice;
                Text("Level "+level+req,x,y+10,630,Brown,.92f);
                int j=0;
                foreach(var (key,name) in r.Choices)
                    Button(level<=rank||reveal?name:"Unknown",x+(j++)*322,y+25,312,40,()=>Go(level),mod.Pick(skill,level)==key);
            }
            if(choices.Length==0) Text("No extra professions for this skill.",x,225,630,Ink);
        }
        else
        {
            var upcoming=events.Where(p=>mod.Eligible(skill,p.Value) &&
                (p.Key>rank || (p.Value.Choices.Count>0 && mod.Pick(skill,p.Key)==null))).Take(3).ToList();
            bool hidden=!reveal && upcoming.Count>0 && upcoming[0].Key>rank;
            if(hidden)
            {
                int nextLevel=upcoming[0].Key;
                bool hot=Hit(x,138,634,88,()=>Go(nextLevel));
                Box(x,138,634,88,hot?White:Pale,hot?Ink:Edge);
                Text("Next unlock at level "+nextLevel,x+15,164,605,Green,0.85f,false,true);
                Text("Earn "+(skill.Threshold(nextLevel)-Xp).ToString("N0")+" more XP to discover it.",x+15,201,605,Ink);
            }
            else Text("Upcoming unlocks",x,142,410,Brown);
            for(int j=0;!hidden && j<upcoming.Count;j++)
            {
                var (level,r)=upcoming[j];
                int xx=x+214*j;
                bool hot=Hit(xx,160,205,66,()=>Go(level));
                Box(xx,160,205,66,hot?White:Pale,hot?Ink:Edge);
                Text((level<=rank?"Choose now":"Level "+level),xx+10,178,182,Green,.88f);
                Text(level<=rank||reveal?r.Name:"Unknown perk",xx+10,205,184,Ink);
            }
            if(upcoming.Count==0) Text(max?"All levels earned.":"No further named rewards.",x,192,622,Ink);
            int start=((at-1)/10)*10+1,end=(int)Math.Min(skill.Cap,(long)start+9);
            Text($"Levels {start} - {end}",x,261,306,Ink,0.9f,false,true);
            Button("<",612,241,54,39,()=>Go(start-10),false,start>1);
            Button("My level",675,241,178,39,()=>Go(Rank));
            Button(">",862,241,56,39,()=>Go((long)end+1),false,end<skill.Cap);
            for(int j=0;j<=end-start;j++)
            {
                int level=start+j,xx=x+j*64;
                if(level==at) Fill(xx-3,294,63,51,Ink);
                Button(level>=10000?".."+(level%100).ToString("00"):level.ToString(),xx,297,57,45,()=>Go(level),level<=rank);
                if(events.TryGetValue(level,out var item)&&item.Choices.Count>0) Fill(xx+6,336,45,5,Gold);
            }
            DrawReward(x,rank);
        }
        Fill(x,483,636,2,Edge);
        Button(tree?"Levels":"Professions",x,497,138,43,()=>{tree=!tree;treeStart=0;edit=0;pending=null;});
        Button(edit==2?number+"_":"Go to level",430,497,135,43,()=>{if(edit==2) Submit();else {edit=2;number="";}},edit==2);
        Button(reveal?"Hide spoilers":"Show spoilers",573,497,183,43,()=>reveal=!reveal,reveal);
        Button("Profile",765,497,153,43,()=>{profile=true;edit=0;pending=null;});
    }
    private void DrawReward(int x,int rank)
    {
        var r=skill.Data.Rewards.GetValueOrDefault(at);
        string? pick=mod.Pick(skill,at);
        bool eligible=r!=null && mod.Eligible(skill,r);
        string status=at>rank?"Locked":r!=null&&!eligible?"Unavailable":r?.Choices.Count>0 && pick==null?"Choose one":"Earned";
        Text("Level "+at+"  /  "+status,x,370,640,Brown,.9f);
        if(at>rank && !reveal && r!=null)
        {
            Text("Reach level "+at+" to discover this reward.",x,412,630,Ink);
            return;
        }
        string name=pick!=null && r!=null?r.Choices.GetValueOrDefault(pick,pick):r?.Name??(skill.Data.Name+" level "+at);
        Text(name,x,399,630,Ink,.93f,false,true);
        if(r!=null && r.Choices.Count>0 && pick==null)
        {
            int i=0;
            foreach(var (key,label) in r.Choices)
                Button(pending==key?"Confirm "+label:label,x+322*i++,426,312,43,()=>{
                    if(pending!=key) pending=key;
                    else {mod.Choose(skill,at,key);pending=null;}
                },pending==key,at<=rank && eligible);
        }
        else
        {
            string desc=r?.Description??(skill.Index>=0 && at<=10?"See the vanilla Skills page for base perks.":"No additional reward at this level.");
            string wrapped=Game1.parseText(desc,Game1.smallFont,630);
            int y=432;
            foreach(string line in wrapped.Split('\n').Take(2)){Text(line,x,y,632,Ink);y+=24;}
        }
    }
    public override bool readyToClose() => edit==0;
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        foreach(var hit in hits)
            if(hit.Box.Contains(x,y))
            {
                if(!hit.Box.Contains(Rect(430,497,135,43))) edit=0;
                hit.Click();
                if(playSound) Game1.playSound("smallSelect");
                return;
            }
        if(profile) original.receiveLeftClick(x,y,playSound);
        edit=0;
    }
    public override void performHoverAction(int x,int y)
    {
        if(profile) original.performHoverAction(x,y);
    }
    public override void receiveScrollWheelAction(int direction)
    {
        int d=direction>0?-1:1;
        if(Game1.getMouseX()<x0+263*scale) scroll=Math.Clamp(scroll+d,0,Math.Max(0,Visible.Count-8));
        else if(tree)
        {
            int count=skill.Data.Rewards.Values.Count(r=>r.Choices.Count>0);
            treeStart=Math.Clamp(treeStart+4*d,0,Math.Max(0,(count-1)/4*4));
        }
        else Go((long)at+10*d);
    }
    private void Submit()
    {
        if(edit==2 && int.TryParse(number,out int n)) Go(n);
        edit=0;
    }
    private void MoveSkill(int d)
    {
        var list=Visible;
        if(list.Count>0) Select(list[Math.Clamp(list.IndexOf(skill)+d,0,list.Count-1)]);
    }
    public override void receiveKeyPress(Keys key)
    {
        if(edit!=0)
        {
            if(key==Keys.Enter){Submit();return;}
            if(key==Keys.Escape){edit=0;return;}
            string v=edit==1?query:number;
            if(key==Keys.Back && v.Length>0) v=v[..^1];
            if(key>=Keys.D0 && key<=Keys.D9 && v.Length<10) v+=(key-Keys.D0).ToString();
            if(key>=Keys.NumPad0 && key<=Keys.NumPad9 && v.Length<10) v+=(key-Keys.NumPad0).ToString();
            if(edit==1)
            {
                if(key>=Keys.A && key<=Keys.Z && v.Length<27) v+=key.ToString().ToLowerInvariant();
                if(key==Keys.Space && v.Length<27) v+=" ";
                query=v;scroll=0;
            }
            else number=v;
            return;
        }
        switch(key)
        {
            case Keys.Left: Go(at-1);break;
            case Keys.Right: Go((long)at+1);break;
            case Keys.Up: MoveSkill(-1);break;
            case Keys.Down: MoveSkill(1);break;
            case Keys.Home: Go(Rank);break;

        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch(button)
        {
            case Buttons.DPadLeft: Go(at-1);break;
            case Buttons.DPadRight: Go((long)at+1);break;
            case Buttons.DPadUp: MoveSkill(-1);break;
            case Buttons.DPadDown: MoveSkill(1);break;
            case Buttons.X: treeStart=0;tree=!tree;break;
            case Buttons.Y: Go(Rank);break;

            default: base.receiveGamePadButton(button);break;
        }
    }
}
