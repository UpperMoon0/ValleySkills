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
    private readonly List<(Rectangle Box,Action Click)> hits=new();
    private const float scale=1f;
    private int x0,y0;
    private SpriteBatch b=null!;
    private static readonly Color Ink=new(82,40,25), Brown=new(161,80,35), Green=new(32,101,78),
        Gold=new(252,179,65), Pale=new(255,231,177), White=new(255,246,204), Edge=new(190,122,61);
    private const int Row=56, Slots=6, Track=264, Rail=627;
    private readonly List<Skill> rows;
    private readonly bool reveal;
    private int expanded=-1, first, focus, at=1;
    private string? pending;
    private Rectangle thumb, bar;
    private int? grab;
    private int? levelY;
    private string? hint;
    private bool entering;
    private string digits="";
    private int Extra => expanded<0?0:2;
    private int Limit => Math.Max(0,rows.Count+Extra-Slots);
    private int BodyWidth => Limit==0?644:612;

    internal Journal(ModEntry entry,IClickableMenu vanilla)
    {
        mod=entry;original=vanilla;reveal=entry.ShowLockedRewards;
        int[] order={0,3,2,1,4};
        rows=mod.Skills.OrderBy(s=>s.Index<0?5:Array.IndexOf(order,s.Index)).ToList();
        xPositionOnScreen=vanilla.xPositionOnScreen; yPositionOnScreen=vanilla.yPositionOnScreen;
        width=vanilla.width; height=vanilla.height;
    }
    private static int Start(int n)=>((Math.Max(1,n)-1)/10)*10+1;
    private int Rank(Skill s)=>s.Level(mod.Experience(s));
    private void Select(int index,int? target=null)
    {
        focus=index;
        expanded=index;
        Go(target??Rank(rows[index]));
        first=Math.Clamp(first,Math.Max(0,index-3),Math.Min(index,Limit));
    }
    private void Go(long n)
    {
        if(expanded<0) return;
        at=(int)Math.Clamp(n,1,rows[expanded].Cap);
        pending=null;
        entering=false;
    }
    private void Collapse()
    {
        expanded=-1;
        pending=null; entering=false;
        first=Math.Min(first,Limit);
    }
    private void Scroll(int offset)
    {
        first=Math.Clamp(offset,0,Limit);
        if(expanded>=0 && (expanded<first || expanded>=first+4)) Collapse();
        focus=Math.Clamp(focus,first,Math.Min(rows.Count-1,first+Slots-Extra-1));
    }
    private string Progress(Skill s,int rank)
    {
        if(rank==s.Cap) return "Max level";
        long a=s.Threshold(rank);
        return $"{mod.Experience(s)-a:N0} / {s.Threshold(rank+1)-a:N0} XP";
    }
    private string Bonuses(Skill s)
    {
        var list=new List<string>();
        if(s.Index>=0)
        {
            int buff=Game1.player.getEffectiveSkillLevel(s.Index)-Game1.player.GetUnmodifiedSkillLevel(s.Index);
            if(buff!=0) list.Add($"Temporary level {buff:+0;-0}");
            foreach(int level in new[]{5,10})
            {
                int p=Game1.player.getProfessionForSkill(s.Index,level);
                if(p>=0) list.Add(LevelUpMenu.getProfessionTitleFromNumber(p));
            }
        }
        foreach(var (level,r) in s.Data.Rewards)
            if(r.Choices.Count>0 && mod.Pick(s,level) is string id && r.Choices.TryGetValue(id,out var name)) list.Add(name);
        return list.Count==0?"":"\n"+string.Join(", ",list);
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
        b=batch; hits.Clear();hint=null;levelY=null;
        if(Game1.activeClickableMenu is not GameMenu menu) return;
        original.draw(batch);
        // Vanilla page uses fixed UI pixels relative to the game menu.
        x0=menu.xPositionOnScreen+184; y0=menu.yPositionOnScreen+100;
        // The native two-digit ranks reach the inside edge of the frame.
        // Cover the full skill region, leaving the portrait and lower panel intact.
        Box(0,0,660,356,new Color(255,205,134),Edge);
        int y=10;
        for(int i=first;i<Math.Min(rows.Count,first+Slots-Extra);i++)
        {
            DrawRow(i,y);
            y+=Row;
            if(i==expanded){DrawDetails(rows[i],y);y+=2*Row;}
        }
        if(Limit>0) DrawScrollbar();
        else {thumb=bar=Rectangle.Empty;grab=null;}
        if(hint!=null && grab==null) drawHoverText(batch,hint,Game1.smallFont);
    }
    private void DrawRow(int i,int y)
    {
        Skill s=rows[i];
        int rank=Rank(s), w=BodyWidth;
        bool open=i==expanded;
        bool hot=Rect(4,y,w-4,Row).Contains(Game1.getMouseX(),Game1.getMouseY());
        if(open || hot) Fill(4,y,w-4,Row-1,open?new Color(255,229,166):new Color(255,218,147));
        if(hot) hint=s.Data.Name+"  /  "+Progress(s,rank)+Bonuses(s);
        if(Game1.options.gamepadControls && i==focus) Fill(4,y,4,Row-2,Green);
        Icon(s,12,y+9,37);
        Text(s.Data.Name,56,y+27,123,open?Green:Ink);
        int start=Start(open?at:rank);
        for(int j=0;j<10;j++)
        {
            if((long)start+j>s.Cap) break;
            int n=start+j,xx=186+j*30;
            bool earned=n<=rank;
            var reward=s.Data.Rewards.GetValueOrDefault(n);
            bool milestone=(s.Index>=0 && n is 5 or 10) || reward?.Choices.Count>0;
            bool active=open && at==n;
            bool hover=Hit(xx,y+6,30,44,()=>Select(i,n));
            if(active || hover) Fill(xx,y+8,29,38,active?Green:Ink);
            Color fill=earned?(milestone?new Color(255,176,21):new Color(218,43,71)):new Color(210,146,71);
            int inset=milestone?2:4;
            Box(xx+inset,y+11,29-2*inset,32,fill,earned?new Color(148,54,27):new Color(164,97,37));
            if(milestone) Fill(xx+inset+2,y+13,25-2*inset,4,Gold);
            if(open) Text(n<1000?n.ToString():(n%100).ToString("00"),xx+inset+1,y+27,27-2*inset,earned&&!milestone?White:Ink,.78f,true);
            if(hover)
            {
                string name=earned||reveal?RewardName(s,n,reward):"Locked";
                hint=$"{s.Data.Name}  /  Level {n}\n{name}\n{Progress(s,rank)}"+Bonuses(s);
            }
        }
        string value=s.Data.MaxLevel==0?rank+"+":rank+"/"+s.Cap;
        Text(value,489,y+27,w-521,open?Green:Ink,1,true);
        for(int j=0;j<5;j++) Fill(w-18-j*2,y+23+(open?j:4-j)*2,2+j*4,2,Brown);
        Fill(8,y+Row-1,w-12,1,Edge);
        Hit(4,y,w-4,Row,()=>{if(open) Collapse();else Select(i);});
    }
    private string RewardName(Skill s,int n,Reward? r)
    {
        if(s.Index>=0 && n is 5 or 10)
        {
            int p=Game1.player.getProfessionForSkill(s.Index,n);
            if(p>=0) return LevelUpMenu.getProfessionTitleFromNumber(p);
        }
        if(r!=null && mod.Pick(s,n) is string pick) return r.Choices.GetValueOrDefault(pick,pick);
        return r?.Name??s.Data.Name+" level "+n;
    }
    private void DrawDetails(Skill s,int y)
    {
        int rank=Rank(s), start=Start(at), end=(int)Math.Min((long)start+9,s.Cap), w=BodyWidth;
        levelY=y-Row;
        Box(5,y,w-5,110,Pale,Edge);
        Button("<",12,y+7,32,32,()=>Go(start-10),false,start>1);
        Button(entering?digits+"_":$"{start} - {end}",49,y+7,137,32,()=>{
            if(entering) Submit();else {entering=true;digits="";}
        },entering);
        if(Rect(49,y+7,137,32).Contains(Game1.getMouseX(),Game1.getMouseY())) hint="Type a level and press Enter";
        Button(">",191,y+7,32,32,()=>Go((long)end+1),false,end<s.Cap);
        Button("Current",229,y+7,90,32,()=>Go(Rank(s)));
        Text(Progress(s,rank),331,y+17,w-344,Green,.9f,true);
        int span=w-349;
        Fill(334,y+30,span,8,Edge);
        long low=s.Threshold(rank);
        double fraction=rank==s.Cap?1:(double)(mod.Experience(s)-low)/Math.Max(1,s.Threshold(rank+1)-low);
        Fill(335,y+31,(int)((span-2)*fraction),6,Green);
        var r=s.Data.Rewards.GetValueOrDefault(at);
        bool locked=at>rank;
        if(locked&&!reveal)
        {
            Text($"Level {at}   /   Locked",15,y+59,w-25,Ink);
            Text($"Earn {s.Threshold(at)-mod.Experience(s):N0} more XP to reach this level.",15,y+87,w-25,Brown,.93f);
            return;
        }
        if(r!=null && r.Choices.Count>0 && mod.Pick(s,at)==null)
        {
            bool eligible=mod.Eligible(s,r);
            Text(eligible?r.Name:"Requires "+r.RequiresChoice,15,y+54,w-30,Ink,.9f);
            int j=0;
            foreach(var (key,label) in r.Choices)
            {
                int level=at;
                Button(pending==key?"Confirm "+label:label,15+j++*290,y+68,282,35,()=>{
                    if(pending!=key) pending=key;
                    else {mod.Choose(s,level,key);pending=null;}
                },pending==key,!locked&&eligible);
            }
            return;
        }
        Text($"Level {at}   /   "+RewardName(s,at,r),15,y+59,w-30,Ink);
        string desc=r?.Description??"";
        if(s.Index>=0 && at is 5 or 10 && Game1.player.getProfessionForSkill(s.Index,at) is int prof && prof>=0)
            desc=string.Join(" ",LevelUpMenu.getProfessionDescription(prof).Skip(1));
        if(desc.Length==0) desc=s.Owner;
        Text(desc.Replace('\n',' '),15,y+87,w-30,Brown,.92f);
        if(Rect(12,y+45,w-20,60).Contains(Game1.getMouseX(),Game1.getMouseY()) && Game1.smallFont.MeasureString(desc).X>w-30)
            hint=Game1.parseText(desc,Game1.smallFont,380);
    }
    private void DrawScrollbar()
    {
        Button("up",Rail,6,24,28,()=>Scroll(first-1),false,first>0);
        Button("down",Rail,310,24,28,()=>Scroll(first+1),false,first<Limit);
        bar=Rect(Rail,40,24,Track);
        Box(Rail+5,40,14,Track,new Color(195,127,59),Brown);
        int size=Math.Max(32,Track*Slots/(Slots+Limit));
        int y=40+(int)Math.Round((Track-size)*(double)first/Limit);
        thumb=Rect(Rail,y,24,size);
        Box(Rail,y,24,size,grab!=null||thumb.Contains(Game1.getMouseX(),Game1.getMouseY())?White:Gold,Brown);
        for(int i=-1;i<=1;i++) Fill(Rail+6,y+size/2+i*5,12,2,Brown);
    }
    private void Submit()
    {
        if(int.TryParse(digits,out int n)) Go(n);
        entering=false;
    }
    public override bool readyToClose()=>!entering;
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(entering && !(levelY is int line && Rect(49,line+Row+7,137,32).Contains(x,y))) entering=false;
        if(Limit>0 && bar.Contains(x,y))
        {
            if(thumb.Contains(x,y)) grab=y-thumb.Y;
            else Scroll(first+(y<thumb.Y?-1:1)*(Slots-Extra));
            return;
        }
        foreach(var hit in hits)
            if(hit.Box.Contains(x,y))
            {
                hit.Click();
                if(playSound) Game1.playSound("smallSelect");
                return;
            }
        if(!Rect(0,0,660,356).Contains(x,y)) original.receiveLeftClick(x,y,playSound);
    }
    public override void leftClickHeld(int x,int y)
    {
        if(grab is int g && bar.Height>thumb.Height)
            Scroll((int)Math.Round(Math.Clamp((y-bar.Y-g)/(double)(bar.Height-thumb.Height),0,1)*Limit));
    }
    public override void releaseLeftClick(int x,int y)=>grab=null;
    public override void performHoverAction(int x,int y)
    {
        if(Rect(0,0,660,356).Contains(x,y)) original.performHoverAction(-1,-1);
        else original.performHoverAction(x,y);
    }
    public override void receiveScrollWheelAction(int direction)
    {
        int sign=direction>0?-1:1;
        if(expanded>=0 && levelY is int y && Rect(186,y,300,Row).Contains(Game1.getMouseX(),Game1.getMouseY()))
            Go((long)at+sign*10);
        else Scroll(first+sign);
    }
    private void Move(int sign)
    {
        focus=Math.Clamp(focus+sign,0,rows.Count-1);
        if(expanded>=0) Select(focus);
        else Scroll(Math.Clamp(first,focus-Slots+1,focus));
    }
    public override void receiveKeyPress(Keys key)
    {
        if(entering)
        {
            if(key==Keys.Enter) Submit();
            if(key==Keys.Escape) entering=false;
            if(key==Keys.Back && digits.Length>0) digits=digits[..^1];
            if(key>=Keys.D0 && key<=Keys.D9 && digits.Length<10) digits+=(key-Keys.D0).ToString();
            if(key>=Keys.NumPad0 && key<=Keys.NumPad9 && digits.Length<10) digits+=(key-Keys.NumPad0).ToString();
            return;
        }
        switch(key)
        {
            case Keys.Left: Go(at-1);break;
            case Keys.Right: Go((long)at+1);break;
            case Keys.Up: Move(-1);break;
            case Keys.Down: Move(1);break;
            case Keys.Home: if(expanded>=0) Go(Rank(rows[expanded]));break;
            case Keys.Enter: if(expanded>=0) Collapse();else Select(focus);break;
        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        switch(button)
        {
            case Buttons.DPadLeft: Go(at-1);break;
            case Buttons.DPadRight: Go((long)at+1);break;
            case Buttons.DPadUp: Move(-1);break;
            case Buttons.DPadDown: Move(1);break;
            case Buttons.X: if(expanded>=0) Collapse();else Select(focus);break;
            case Buttons.Y: if(expanded>=0) Go(Rank(rows[expanded]));break;
            default: base.receiveGamePadButton(button);break;
        }
    }
}
