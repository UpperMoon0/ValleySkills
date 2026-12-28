using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace ValleySkills;

internal sealed partial class Journal
{
    private int junimoClicks;
    private static readonly (int Area,string Mail,string Key,int X,int Y)[] Areas={
        (5,"ccBulletin","BulletinBoard",0,0), (3,"ccBoilerRoom","BoilerRoom",60,28),
        (4,"ccVault","Vault",60,88), (1,"ccCraftsRoom","CraftsRoom",-60,28),
        (2,"ccFishTank","FishTank",-60,88), (0,"ccPantry","Pantry",0,120)
    };
    private bool Over(int x,int y,int w,int h)=>Rect(x,y,w,h).Contains(Game1.getMouseX(),Game1.getMouseY());
    private void Sprite(Texture2D sheet,Rectangle src,int x,int y,int zoom=4)
        => b.Draw(sheet,Rect(x,y,src.Width*zoom,src.Height*zoom),src,Color.White);

    private void DrawFarmer()
    {
        var f=Game1.player;
        bool night=Game1.timeOfDay>=1900;
        b.Draw(night?Game1.nightbg:Game1.daybg,new Vector2(x0-128,y0+16),Color.White);
        bool walking=Over(-128,16,128,192);
        int frame=f.bathingClothes.Value?108:walking?(int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds/170)%4:0;
        bool previous=FarmerRenderer.isDrawingForUI;
        try
        {
            FarmerRenderer.isDrawingForUI=true;
            f.FarmerRenderer.draw(b,new FarmerSprite.AnimationFrame(frame,0,false,false),frame,
                new Rectangle(frame%6*16,frame/6*32,16,32),new Vector2(x0-96,y0+48),
                Vector2.Zero,0.8f,2,Color.White,0,1,f);
        }
        finally {FarmerRenderer.isDrawingForUI=previous;}
        if(night) Fill(-124,20,120,184,Color.DarkBlue*0.18f);
        Text(f.Name,-146,227,162,Ink,1,true);
        Text(f.getTitle(),-146,256,162,Ink,1,true);
        int nuts=Game1.netWorldState.Value.GoldenWalnuts;
        int y=274;
        foreach(var (id,count) in new[]{("73",nuts),("858",f.QiGems)})
        {
            if(count<=0) continue;
            var item=ItemRegistry.GetDataOrErrorItem("(O)"+id);
            Sprite(item.GetTexture(),item.GetSourceRect(),-115,y,2);
            Text(count.ToString("N0"),-78,y+15,84,Ink);
            if(Over(-118,y,128,32)) hint=item.DisplayName;
            y+=35;
        }
    }

    private void DrawTown()
    {
        var sheet=Game1.mouseCursors_1_6;
        var owner=Game1.MasterPlayer;
        var f=Game1.player;
        bool joja=owner.mailReceived.Contains("JojaMember");
        if(!joja && !owner.hasOrWillReceiveMail("canReadJunimoText") && !f.hasOrWillReceiveMail("canReadJunimoText"))
        {
            Sprite(sheet,new Rectangle(414,250,52,47),-148,360);
            return;
        }
        if(joja) Sprite(sheet,new Rectangle(363,250,51,48),-148,360);
        var cc=Game1.getLocationFromName("CommunityCenter") as CommunityCenter;
        foreach(var (area,flag,key,dx,dy) in Areas)
        {
            if(joja && area==5) continue;
            bool done=owner.hasOrWillReceiveMail(flag);
            int x=-68+dx, y=376+dy;
            Sprite(sheet,new Rectangle(done?374:363,joja?309:298,11,11),x,y);
            if(joja) continue;
            bool available=!done && cc?.shouldNoteAppearInArea(area)==true;
            if(Over(x,y,44,44)) hint=done||available?
                Game1.content.LoadString(@"Strings\Locations:CommunityCenter_AreaName_"+key):"???";
            if(available) Hit(x,y,44,44,()=>{
                Game1.activeClickableMenu=new JunimoNoteMenu(true,area,true) {gameMenuTabToReturnTo=GameMenu.skillsTab};
            });
        }
        if(joja || !owner.hasCompletedCommunityCenter() || Utility.hasFinishedJojaRoute()) return;
        if(f.mailReceived.Contains("activatedJungleJunimo"))
            Sprite(sheet,new Rectangle(311,251,51,48),-148,360);
        else
        {
            int k=junimoClicks;
            b.Draw(sheet,Rect(-72-k,428-k,52+k*2,60+k*2),new Rectangle(386,299,13,15),Color.White);
            Hit(-73,427,56,62,()=>{
                if(++junimoClicks>6)
                {
                    f.mailReceived.Add("activatedJungleJunimo");
                    Game1.playSound("discoverMineral");
                    Game1.playSound("leafrustle");
                }
                else Game1.playSound("hammer");
            });
        }
    }

    private void DrawMilestones()
    {
        var f=Game1.player;
        var sheet=Game1.mouseCursors_1_6;
        Fill(-148,357,804,4,Brown*.42f);
        Fill(52,361,4,185,Brown*.42f);
        DrawTown();
        int mastery=MasteryTrackerMenu.getCurrentMasteryLevel();
        uint xp=Game1.stats.Get("MasteryExp");
        if(xp==0 && f.Level<25)
            Sprite(sheet,new Rectangle(366,236,142,12),74,388);
        else
        {
            Sprite(sheet,new Rectangle(457,298,11,11),76,388);
            Text(Game1.content.LoadString(@"Strings\1_6_Strings:Mastery").TrimEnd(':'),126,411,110,Ink);
            const int left=247, top=396;
            Box(left-4,top-4,368,40,new Color(95,61,36),Ink);
            MasteryTrackerMenu.drawBar(b,new Vector2(x0+left-112,y0+top-144),.625f);
            Text(mastery.ToString(),613,411,40,Ink,1,true);
            if(Over(74,386,580,50)) hint=mastery>=5?"Mastery complete":
                $"{xp:N0} / {MasteryTrackerMenu.getMasteryExpNeededForLevel(mastery+1):N0} XP";
        }

        int depth=MineShaft.lowestLevelReached;
        int stars=Utility.numStardropsFound(f);
        Sprite(Game1.mouseCursors,new Rectangle(653,880,10,10),84,480);
        Text(Game1.content.LoadString(@"Strings\UI:Inventory_PortraitHover_Level",f.HouseUpgradeLevel+1),130,500,99,Ink);
        Sprite(sheet,new Rectangle(depth==0?434:385,315,13,13),237,475);
        if(depth>120) Sprite(sheet,new Rectangle(412,319,8,9),245,491);
        if(depth>0) Text((depth>120?depth-120:depth).ToString(),293,500,68,Ink);
        if(Over(232,466,124,68)) hint=depth>120?"Skull Cavern":"The Mines";
        Sprite(sheet,new Rectangle(stars>0?399:421,314,12,14),374,472);
        if(stars>0) Text("x "+stars,426,500,62,Ink);
        if(Over(370,470,120,60) && stars>0) hint="Stardrops";
        int season=Game1.seasonIndex,day=Game1.dayOfMonth;
        bool festival=(season,day) is (0,13) or (1,11) or (2,27) or (3,25);
        var artwork=new Rectangle(festival?(season==1?460:427):394,120+23*season,33,23);
        if(Game1.isGreenRain) artwork=new Rectangle(427,143,33,23);
        if(f.activeDialogueEvents.ContainsKey("married")) artwork=new Rectangle(427,97,33,23);
        Sprite(sheet,artwork,508,454);
        if(Game1.IsWinter && day>=18 && (day<25 || day==25 && Game1.timeOfDay<1500)
            && f.mailReceived.Contains("sawSecretSanta"+Game1.year)
            && Utility.GetRandomWinterStarParticipant() is { } npc)
        {
            b.Draw(npc.Sprite.Texture,Rect(560,480,48,48),npc.getMugShotSourceRect(),Color.White);
            if(Over(550,470,74,68)) hint=npc.displayName;
        }
    }
}
