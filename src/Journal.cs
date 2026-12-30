using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

internal sealed partial class Journal : IClickableMenu
{
    private readonly ModEntry mod;
    private readonly List<(Rectangle Box,Action Click)> hits=new();
    private const float scale=1f;
    private int x0,y0;
    private SpriteBatch b=null!;
    private static readonly Color Ink=new(82,40,25), Brown=new(161,80,35), Green=new(32,101,78),
        Gold=new(252,179,65), Pale=new(255,231,177), White=new(255,246,204), Edge=new(190,122,61);
    private const int Row=68, Slots=5, Track=264, Rail=627;
    private readonly List<Skill> rows;
    private readonly bool reveal;
    private int expanded=-1, first, focus, at=1;
    private string? pending, focusedChoice;
    private Rectangle thumb, bar;
    private int? grab;
    private int? levelY;
    private string? hint;
    private bool entering;
    private string digits="";
    private int Extra => expanded<0?0:2;
    private int Limit => Math.Max(0,rows.Count+Extra-Slots);
    private int BodyWidth => Limit==0?644:612;

    internal Journal(ModEntry entry,GameMenu menu)
    {
        mod=entry;reveal=entry.ShowLockedRewards;
        int[] order={0,3,2,1,4};
        rows=mod.Skills.OrderBy(s=>s.Index<0?5:Array.IndexOf(order,s.Index)).ToList();
        xPositionOnScreen=menu.xPositionOnScreen; yPositionOnScreen=menu.yPositionOnScreen;
        width=menu.width; height=menu.height;
    }
    private static int Start(int n)=>((Math.Max(1,n)-1)/10)*10+1;
    private int Rank(Skill s)=>s.Level(mod.Experience(s));
    private void Select(int index,int? target=null)
    {
        focus=index;
        expanded=index;
        Go(target??Rank(rows[index]));
        first=Math.Clamp(first,Math.Max(0,index-(Slots-Extra)+1),Math.Min(index,Limit));
    }
    private void Go(long n)
    {
        if(expanded<0) return;
        at=(int)Math.Clamp(n,1,rows[expanded].Cap);
        CancelChoice();
        unlockOffset=0;innerGrab=null;
        entering=false;
    }
    private void Collapse()
    {
        expanded=-1;
        CancelChoice(); entering=false;
        first=Math.Min(first,Limit);
    }
    private void Scroll(int offset)
    {
        first=Math.Clamp(offset,0,Limit);
        if(expanded>=0 && (expanded<first || expanded>=first+Slots-Extra)) Collapse();
        focus=Math.Clamp(focus,first,Math.Min(rows.Count-1,first+Slots-Extra-1));
    }
    private string Progress(Skill s,int rank)
    {
        if(rank==s.Cap) return "Max level";
        return $"Level {rank+1}   {s.Progress(rank+1,mod.Experience(s)).Label}";
    }
    // getEffectiveSkillLevel subtracts levels awaiting the overnight menu and omits food buffs.
    private static int TemporaryLevels(Skill s) => s.Index<0 ? 0 :
        Game1.player.GetSkillLevel(s.Index)-Game1.player.GetUnmodifiedSkillLevel(s.Index);

    private string Bonuses(Skill s)
    {
        var list=new List<string>();
        if(s.Index>=0)
        {
            int buff=TemporaryLevels(s);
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
        b=batch; hits.Clear();hint=null;details=innerThumb=innerTrack=Rectangle.Empty;levelY=null;
        if(Game1.activeClickableMenu is not GameMenu menu) return;
        x0=menu.xPositionOnScreen+184;
        y0=menu.yPositionOnScreen+100;
        if(pages!=null){DrawNotes();return;}
        DrawFarmer();
        DrawMilestones();
        int y=10;
        for(int i=first;i<Math.Min(rows.Count,first+Slots-Extra);i++)
        {
            DrawRow(i,y);
            y+=Row;
            if(i==expanded){DrawDetails(rows[i],y);y+=2*Row;}
        }
        if(Limit>0) DrawScrollbar();
        else {thumb=bar=Rectangle.Empty;grab=null;}
        if(hint!=null && grab==null && innerGrab==null) drawHoverText(batch,hint,Game1.smallFont);
    }
    private Reward? AvailableReward(Skill skill,int level)
    {
        var reward=skill.Data.Rewards.GetValueOrDefault(level);
        return reward!=null && mod.Eligible(skill,reward) ? reward : null;
    }

    private void DrawRow(int i,int y)
    {
        Skill s=rows[i];
        int rank=Rank(s), w=BodyWidth;
        bool open=i==expanded;
        bool hot=Over(4,y,w-4,Row);
        if(open || hot || (Game1.options.gamepadControls && i==focus))
            Fill(4,y+3,w-4,Row-6,Color.White*(open?.29f:.16f));
        int start=Start(open?at:rank);
        string heading=s.Data.Name+"  "+rank+(s.Data.MaxLevel==0?"+":" / "+s.Cap);
        if(hot) hint=heading+"\n"+Progress(s,rank)+Bonuses(s);
        float labelWidth=Math.Min(115,Game1.smallFont.MeasureString(s.Data.Name).X);
        Text(s.Data.Name,120-(int)labelWidth,y+35,115,open?Green:Game1.textColor);
        if(s.Index>=0)
        {
            int icon=s.Index switch {0=>10,1=>20,2=>60,3=>30,_=>120};
            Sprite(Game1.mouseCursors,new Rectangle(icon,428,10,10),127,y+14);
        }
        else Icon(s,126,y+13,42);
        int xx=174;
        for(int j=0;j<10;j++)
        {
            int cell=(j%5==4)?52:34;
            if((long)start+j>s.Cap)
            {
                // Partial final layer. Keep the prior slots without creating invalid level buttons.
                if(start>10) DrawSegment(xx,y,cell,start-10+j,rank,false);
                xx+=cell;
                continue;
            }
            int n=start+j;
            bool earned=n<=rank;
            var reward=AvailableReward(s,n);
            bool milestone=(s.Index>=0 && n is 5 or 10) || reward?.Choices.Count>0;
            bool active=open && at==n;
            bool hover=Hit(xx,y+7,cell,52,()=>Select(i,n));
            DrawSegment(xx,y,cell,n,rank,milestone);
            if(active || hover) Fill(xx+2,y+56,cell-4,4,active?Green:Brown);
            if(hover)
            {
                string name=earned||reveal ? (reward==null && !(s.Index>=0 && n is 5 or 10) ? "View details" : RewardName(s,n,reward)) : "Locked";
                hint=$"{heading}\nLevel {n}  /  {name}\n{s.Progress(n,mod.Experience(s)).Label}"+Bonuses(s);
            }
            xx+=cell;
        }
        bool buff=TemporaryLevels(s)>0;
        if(rank<100)
        {
            var pos=new Vector2(x0+597,y0+y+34);
            NumberSprite.draw(rank,b,pos+new Vector2(-3,4),Color.Black*.32f,1,.85f,1,0,0);
            NumberSprite.draw(rank,b,pos,buff?Color.LightGreen:Color.White,1,.87f,1,0,0);
        }
        else Text(rank.ToString(),554,y+34,62,buff?Green:Ink,1,true);
        Hit(4,y,w-4,Row,()=>{if(open) Collapse();else Select(i);});
    }
    private string RewardName(Skill s,int n,Reward? r)
    {
        if(r==null && s.Index>=0 && n is 5 or 10)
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
        Box(5,y,w-5,126,Pale,Edge);
        Button("<",12,y+7,32,32,()=>Go(start-10),false,start>1);
        Button(entering?digits+"_":$"{start} - {end}",49,y+7,137,32,()=>{
            if(entering) Submit();else {entering=true;digits="";}
        },entering);
        if(Rect(49,y+7,137,32).Contains(Game1.getMouseX(),Game1.getMouseY())) hint="Type a level and press Enter";
        Button(">",191,y+7,32,32,()=>Go((long)end+1),false,end<s.Cap);
        bool hasNotes=HasNotes(s);
        Button("Current",229,y+7,hasNotes?78:90,32,()=>Go(Rank(s)));
        if(hasNotes)
        {
            Button("Notes",311,y+7,72,32,OpenNotes);
            if(Over(311,y+7,72,32)) hint="Field notes (N)  /  Controller Y";
        }
        Text($"Level {at}",hasNotes?389:330,y+17,hasNotes?72:98,Ink,.9f,true);
        long xp=mod.Experience(s);
        var progress=s.Progress(at,xp);
        string label=s.ProgressLabel(at,xp,reveal);
        int xpX=hasNotes?465:433;
        Text(label,xpX,y+17,w-xpX-13,Green,.85f,true);
        if(label!=progress.Label && Rect(hasNotes?389:330,y+4,w-(hasNotes?397:338),36).Contains(Game1.getMouseX(),Game1.getMouseY()))
            hint=$"Level {at}  /  {progress.Label}\n{label}";
        int barX=hasNotes?389:334;
        int span=w-barX-15;
        Fill(barX,y+30,span,8,Edge);
        int pixels=(int)((span-2)*progress.Fraction);
        if(pixels>0) Fill(barX+1,y+31,pixels,6,Green);
        var r=s.Data.Rewards.GetValueOrDefault(at);
        bool locked=at>rank;
        if(locked&&!reveal)
        {
            Text("Locked",15,y+67,w-25,Ink);
            Text(s.Threshold(at)==long.MaxValue?"Beyond the XP limit.":$"Earn {s.Threshold(at)-xp:N0} more XP to reach this level.",15,y+98,w-25,Brown,.93f);
            return;
        }
        DrawUnlocks(s,r,y,w);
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
        if(focusedChoice!=null) CancelChoice();
        if(entering && !(levelY is int line && Rect(49,line+Row+7,137,32).Contains(x,y))) entering=false;
        if(innerTrack.Contains(x,y))
        {
            if(innerThumb.Contains(x,y)) innerGrab=y-innerThumb.Y;
            else unlockOffset=Math.Clamp(unlockOffset+(y<innerThumb.Y?-1:1),0,InnerLimit);
            return;
        }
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

    }
    public override void leftClickHeld(int x,int y)
    {
        if(innerGrab is int dy && innerTrack.Height>innerThumb.Height)
            unlockOffset=(int)Math.Round(Math.Clamp((y-innerTrack.Y-dy)/(double)(innerTrack.Height-innerThumb.Height),0,1)*InnerLimit);
        else if(grab is int g && bar.Height>thumb.Height)
            Scroll((int)Math.Round(Math.Clamp((y-bar.Y-g)/(double)(bar.Height-thumb.Height),0,1)*Limit));
    }
    public override void releaseLeftClick(int x,int y)=>innerGrab=grab=null;
    public override void receiveScrollWheelAction(int direction)
    {
        int sign=direction>0?-1:1;
        if(focusedChoice!=null) CancelChoice();
        if(pages!=null){ChangeNote(noteIndex+sign);return;}
        if(expanded>=0 && InnerLimit>0 && details.Contains(Game1.getMouseX(),Game1.getMouseY()))
            unlockOffset=Math.Clamp(unlockOffset+sign,0,InnerLimit);
        else if(expanded>=0 && levelY is int y && Rect(174,y,380,Row).Contains(Game1.getMouseX(),Game1.getMouseY()))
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
        if(pages!=null){NoteKey(key);return;}
        if(focusedChoice!=null)
        {
            if(key is Keys.Left or Keys.Up) MoveChoice(-1);
            else if(key is Keys.Right or Keys.Down) MoveChoice(1);
            else if(key==Keys.Enter) BeginOrConfirmChoice();
            else if(key is Keys.Escape or Keys.Back) CancelChoice();
            return;
        }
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
            case Keys.N: OpenNotes();break;
            case Keys.Left: Go(at-1);break;
            case Keys.Right: Go((long)at+1);break;
            case Keys.Up: Move(-1);break;
            case Keys.Down: Move(1);break;
            case Keys.Home: if(expanded>=0) Go(Rank(rows[expanded]));break;
            case Keys.Enter: if(expanded<0) Select(focus);else if(!BeginOrConfirmChoice()) Collapse();break;
        }
    }
    public override void receiveGamePadButton(Buttons button)
    {
        if(pages!=null)
        {
            NoteKey(button switch {
                Buttons.DPadLeft=>Keys.Left,Buttons.DPadRight=>Keys.Right,
                Buttons.DPadUp=>Keys.Up,Buttons.DPadDown=>Keys.Down,
                Buttons.X=>Keys.Space,Buttons.Y=>Keys.Back,Buttons.B=>Keys.Back,
                _=>Keys.None});
            return;
        }
        if(entering)
        {
            if(button==Buttons.A) Submit();
            else if(button is Buttons.X or Buttons.B or Buttons.Y) entering=false;
            return;
        }
        if(focusedChoice!=null)
        {
            if(button is Buttons.DPadLeft or Buttons.DPadUp) MoveChoice(-1);
            else if(button is Buttons.DPadRight or Buttons.DPadDown) MoveChoice(1);
            else if(button==Buttons.A) BeginOrConfirmChoice();
            else if(button is Buttons.X or Buttons.B) CancelChoice();
            return;
        }
        switch(button)
        {
            case Buttons.DPadLeft: Go(at-1);break;
            case Buttons.DPadRight: Go((long)at+1);break;
            case Buttons.DPadUp: Move(-1);break;
            case Buttons.DPadDown: Move(1);break;
            case Buttons.A: if(expanded>=0) BeginOrConfirmChoice();break;
            case Buttons.X: if(expanded>=0) Collapse();else Select(focus);break;
            case Buttons.Y: if(expanded>=0){if(HasNotes(rows[expanded])) OpenNotes();else Go(Rank(rows[expanded]));}break;
            default: base.receiveGamePadButton(button);break;
        }
    }
}
