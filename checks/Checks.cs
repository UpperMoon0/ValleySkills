using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System.Reflection;
namespace PreviewCheck;

public sealed class Checks : Mod
{
    private int frames, step;
    private bool booted,opened;
    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.UpdateTicked += (_,e)=>{
            if(booted) Game1.saveOnNewDay=false;
            if(!booted && e.Ticks>130 && Game1.activeClickableMenu is TitleMenu)
            {
                booted=true;
                Game1.game1.loadForNewGame(false);
                Game1.saveOnNewDay=false;
                Game1.player.eventsSeen.Add("60367");
                Game1.player.currentLocation=Utility.getHomeOfFarmer(Game1.player);
                Game1.player.Position=new Vector2(9,9)*64;
                Game1.player.isInBed.Value=true;
                Game1.player.Name="Tester";
                Game1.player.farmName.Value="Skills sandbox";
                Game1.player.mailReceived.Add("button_tut_1");
                Game1.player.mailReceived.Add("button_tut_2");
                Game1.NewDay(0);
                Game1.exitActiveMenu();
                Game1.setGameMode(3);
            }
            if(booted && !opened && Context.IsWorldReady && e.Ticks>260 && Game1.activeClickableMenu==null && !Game1.fadeToBlack)
            {
                opened=true;
                var f=Game1.player;
                f.experiencePoints[3]=17640; f.miningLevel.Value=10;
                f.professions.Add(18); f.professions.Add(21);
                f.experiencePoints[1]=32640; f.fishingLevel.Value=10;
                f.modData["NsTut.ValleySkills/Valley.Geology"]="4640";
                f.modData["NsTut.ValleySkills/Valley.Navigation"]="33640";
                f.modData["NsTut.ValleySkills/Valley.Alchemy"]="2640";
                Game1.activeClickableMenu=new GameMenu(GameMenu.skillsTab);
            }
        };
        helper.Events.Display.Rendered += (_,e)=>{
            if(!opened || Game1.activeClickableMenu is not GameMenu gm || gm.GetCurrentPage() is not { } page ||
                page.GetType().Name!="Journal" || ++frames%25!=0 || File.Exists(Path.Combine(helper.DirectoryPath,"manual"))) return;
            try
            {
                var device=e.SpriteBatch.GraphicsDevice;
                var target=Game1.game1.uiScreen ?? (device.GetRenderTargets().FirstOrDefault().RenderTarget as RenderTarget2D);
                int w=target?.Width??device.PresentationParameters.BackBufferWidth,h=target?.Height??device.PresentationParameters.BackBufferHeight;
                var buffer=new Color[w*h];
                if(target!=null) target.GetData(buffer);
                else
                {
                    device.GetBackBufferData(buffer);
                    Array.Reverse(buffer);
                    for(int row=0;row<h;row++) Array.Reverse(buffer,row*w,w);
                }
                using(var texture=new Texture2D(device,w,h))
                using(var file=File.Create(Path.Combine(helper.DirectoryPath,$"shot{step}.png")))
                {
                    texture.SetData(buffer);
                    texture.SaveAsPng(file,w,h);
                }
                T Field<T>(string name)=>(T)page.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(page)!;
                void Click(int x,int y)=>page.receiveLeftClick(Field<int>("x0")+(int)(x),Field<int>("y0")+(int)(y));
                void Require(bool ok){if(!ok)throw new Exception("step "+step);}
                // Emulate the exact Game1 dispatch distinction: an intercepted button is
                // suppressed before GameMenu receives it and before its fallback mouse click.
                void Pad(SButton button, Buttons native)
                {
                    bool suppressed=(bool)page.GetType().GetMethod("TryHandleController",BindingFlags.NonPublic|BindingFlags.Static)!
                        .Invoke(null,new object[]{button})!;
                    if(!suppressed)
                    {
                        gm.receiveGamePadButton(native);
                        if(native==Buttons.A && !gm.areGamePadControlsImplemented())
                            gm.receiveLeftClick(Game1.getMouseX(),Game1.getMouseY());
                    }
                    Require(suppressed);
                }
                void CheckBar(int expected)
                {
                    int first=(Field<int>("y0")+146+33)*w+Field<int>("x0")+335;
                    Require(buffer.Skip(first).Take(261).Count(c=>c==new Color(32,101,78))==expected);
                }
                switch(step++)
                {
                    case 0:
                        var miningRow=Field<System.Collections.IList>("rows")[1];
                        string Bonuses()=>(string)page.GetType().GetMethod("Bonuses",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(page,new[]{miningRow})!;
                        var farmer=Game1.player;
                        farmer.newLevels.Add(new Point(3,10));
                        Require(!Bonuses().Contains("Temporary level"));
                        var effects=new StardewValley.Buffs.BuffEffects();
                        effects.MiningLevel.Value=2;
                        farmer.applyBuff(new Buff("ValleySkillsChecks",duration:10000,effects:effects));
                        Require(Bonuses().Contains("Temporary level +2") && farmer.miningLevel.Value==10);
                        farmer.buffs.Remove("ValleySkillsChecks");
                        farmer.newLevels.Remove(new Point(3,10));
                        Require(!Bonuses().Contains("Temporary level"));
                        // Sample the interior above the old stripe for all ten slots.
                        int x=Field<int>("x0")+174;
                        for(int j=0;j<10;j++)
                        {
                            Color Pixel(int row)=>buffer[(Field<int>("y0")+10+68*row+27)*w+x+10];
                            var gold=new Color(255,173,13);
                            Require(Pixel(1)==(j<2?gold:new Color(224,18,68)));
                            Require(Pixel(3)==(j<7?new Color(42,184,104):gold));
                            x+=j%5==4?52:34;
                        }
                        Require(Field<int>("expanded")==-1 && !Field<Rectangle>("thumb").IsEmpty);
                        Require(!(bool)page.GetType().GetMethod("TryHandleController",BindingFlags.NonPublic|BindingFlags.Static)!
                            .Invoke(null,new object[]{SButton.ControllerA})!);
                        Click(95,88);break;
                    case 1: CheckBar(261); Require(Field<int>("at")==12 && Field<int>("expanded")==1);Click(255,89);break;
                    case 2: CheckBar(167); Require(Field<int>("at")==13);Game1.player.gainExperience(3,2360);Click(255,165);break;
                    case 3:
                        Require(Field<int>("at")==15);
                        var priorMode=Game1.options.gamepadMode;
                        Game1.options.gamepadMode=Options.GamepadModes.ForceOff;
                        Require(!(bool)page.GetType().GetMethod("TryHandleController",BindingFlags.NonPublic|BindingFlags.Static)!
                            .Invoke(null,new object[]{SButton.ControllerA})! && Field<string?>("focusedChoice")==null);
                        Game1.options.gamepadMode=priorMode;
                        Click(80,163);gm.receiveKeyPress(Keys.D1);gm.receiveKeyPress(Keys.D5);
                        Require(Field<bool>("entering"));
                        Pad(SButton.ControllerA,Buttons.A);
                        Require(!Field<bool>("entering") && Field<string?>("focusedChoice")==null && Field<int>("at")==15);
                        Click(80,163);gm.receiveKeyPress(Keys.D1);gm.receiveKeyPress(Keys.D4);
                        Pad(SButton.ControllerB,Buttons.B);
                        Require(!Field<bool>("entering") && Field<int>("at")==15);
                        Click(80,163);
                        Require((bool)page.GetType().GetMethod("TryLeaveNotes",BindingFlags.NonPublic|BindingFlags.Static)!
                            .Invoke(null,null)! && !Field<bool>("entering"));
                        Pad(SButton.ControllerA,Buttons.A);
                        Require(Field<string>("focusedChoice")=="Engineer");
                        Pad(SButton.DPadRight,Buttons.DPadRight);
                        Require(Field<string>("focusedChoice")!="Engineer");
                        Pad(SButton.ControllerA,Buttons.A);
                        Pad(SButton.ControllerX,Buttons.X);
                        Require(Field<string?>("pending")==null && Field<string?>("focusedChoice")==null &&
                            !Game1.player.modData.ContainsKey("NsTut.ValleySkills/Mining/15"));
                        gm.receiveKeyPress(Keys.Enter);
                        Require(Field<string>("focusedChoice")=="Engineer");
                        gm.receiveKeyPress(Keys.Enter);
                        Require(Field<string>("pending")=="Engineer");
                        break;
                    case 4:
                        gm.receiveKeyPress(Keys.Enter);
                        Require(Game1.player.modData["NsTut.ValleySkills/Mining/15"]=="Engineer");
                        Game1.player.modData.Remove("NsTut.ValleySkills/Mining/15");
                        Pad(SButton.ControllerA,Buttons.A);
                        Pad(SButton.ControllerA,Buttons.A);
                        Pad(SButton.ControllerA,Buttons.A);
                        Require(Game1.player.modData["NsTut.ValleySkills/Mining/15"]=="Engineer");
                        break;
                    case 5: Require(Game1.player.modData["NsTut.ValleySkills/Mining/15"]=="Engineer");Click(85,90);break;
                    case 6:
                        var thumb=Field<Rectangle>("thumb");
                        page.receiveLeftClick(thumb.Center.X,thumb.Center.Y);
                        page.leftClickHeld(thumb.Center.X,thumb.Bottom+400);
                        page.releaseLeftClick(thumb.Center.X,thumb.Bottom+400);
                        break;
                    case 7: Require(Field<int>("first")==3);Click(77,254);break;
                    case 8: Require(Field<int>("at")==33);Click(80,236);foreach(var k in "1000000")page.receiveKeyPress(Keys.D0+(k-'0'));page.receiveKeyPress(Keys.Enter);break;
                    case 9: Require(Field<int>("at")==1000000);gm.changeTab(GameMenu.inventoryTab);gm.changeTab(GameMenu.skillsTab);Click(630,18);break;
                    case 10: Require(Field<int>("first")==3);Click(80,180);break;
                    case 11: Require(Field<int>("at")==4);Click(80,180);break;
                    case 12: Require(Field<int>("expanded")==-1);Click(630,47);break;
                    case 13: Click(630,47);break;
                    case 14:
                        Require(Field<int>("first")==0);
                        var rows=Field<System.Collections.IList>("rows");
                        while(rows.Count>5) rows.RemoveAt(rows.Count-1);
                        break;
                    case 15: Require(Field<Rectangle>("thumb").IsEmpty);Click(90,90);break;
                    case 16: Require(!Field<Rectangle>("thumb").IsEmpty);Click(90,90);break;
                    case 17: Require(Field<Rectangle>("thumb").IsEmpty);
                        Game1.player.mailReceived.Add("canReadJunimoText");
                        Game1.stats.Set("MasteryExp",15000u);
                        Game1.player.mailReceived.Add("ccBoilerRoom");
                        break;
                    case 18: Require(MasteryTrackerMenu.getCurrentMasteryLevel()>0);Click(480,90);break;
                    case 19: Require(Field<int>("at")==19);for(int j=0;j<10;j++)page.receiveKeyPress(Keys.Left);break;
                    case 20:
                        Require(Field<int>("at")==9);
                        var entries=Field<System.Collections.IList>("entries");
                        Require(entries.Count>=2 && entries.Cast<object>().Any(e=>e.ToString()!.Contains("Crystalarium")));
                        Click(285,90);
                        break;
                    case 21:
                        var skills=Field<System.Collections.IList>("rows");
                        var load=page.GetType().GetMethod("LoadEntries",BindingFlags.NonPublic|BindingFlags.Instance)!;
                        var go=page.GetType().GetMethod("Go",BindingFlags.NonPublic|BindingFlags.Instance)!;
                        var log=new List<string>();
                        foreach(var skill in skills)
                        for(int level=1;level<=10;level++)
                        {
                            go.Invoke(page,new object[]{(long)level});
                            load.Invoke(page,new object?[]{skill,null});
                            var list=Field<System.Collections.IList>("entries");
                            Require(list.Count>0);
                            log.Add(level+" "+string.Join(" ",list.Cast<object>()));
                        }
                        File.WriteAllLines(Path.Combine(helper.DirectoryPath,"entries.txt"),log);
                        Game1.player.experiencePoints[0]=380;
                        Click(220,34);
                        break;
                    case 22:
                        Require(Field<System.Collections.IList>("entries").Count==5);
                        var inner=Field<Rectangle>("innerThumb");
                        Require(!inner.IsEmpty);
                        page.receiveLeftClick(inner.Center.X,inner.Center.Y);
                        page.leftClickHeld(inner.Center.X,inner.Bottom+100);
                        page.releaseLeftClick(inner.Center.X,inner.Bottom+100);
                        break;
                    case 23:
                        Require(Field<int>("unlockOffset")==1);
                        Click(594,132);
                        break;
                    case 24:
                        Require(Field<int>("unlockOffset")==0);
                        Click(90,32);break;
                    case 25: Click(90,92);break;
                    case 26: Click(24,165);break;
                    case 27:
                        Require(Field<int>("at")==1);
                        Click(330,92);break;
                    case 28:
                        Require(Field<int>("at")==5 && Field<Rectangle>("innerThumb").IsEmpty);
                        Require(Field<System.Collections.IList>("entries").Count==3);
                        Click(520,92);break;
                    case 29:
                        Require(Field<int>("at")==10);
                        var choices=Field<System.Collections.IList>("entries").Cast<object>().Take(2).ToArray();
                        Require(choices.Length==2 && choices[0].ToString()!.Contains("Blacksmith") &&
                            choices[1].ToString()!.Contains("Prospector") && choices[1].ToString()!.Contains("Chosen = True"));
                        Game1.player.experiencePoints[3]=17640;
                        for(int i=0;i<14;i++) page.receiveKeyPress(Keys.Right);
                        break;
                    case 30:
                        Require(Field<int>("at")==24);
                        CheckBar(0);
                        const BindingFlags methods=BindingFlags.NonPublic|BindingFlags.Instance;
                        var skillRow=Field<System.Collections.IList>("rows")[1]!;
                        var offered=page.GetType().GetMethod("AvailableReward",methods)!;
                        object? Level25()=>offered.Invoke(page,new object[]{skillRow,25});
                        Require(Level25()!=null);
                        Game1.player.modData["NsTut.ValleySkills/Mining/15"]="Surveyor";
                        Require(Level25()==null);
                        // A hidden provider entry must not suppress the vanilla Crystalarium.
                        var conditional=Activator.CreateInstance(offered.ReturnType)!;
                        offered.ReturnType.GetProperty("RequiresChoice")!.SetValue(conditional,"Engineer");
                        offered.ReturnType.GetProperty("Recipe")!.SetValue(conditional,"Crystalarium");
                        page.GetType().GetField("at",methods)!.SetValue(page,9);
                        page.GetType().GetMethod("LoadEntries",methods)!.Invoke(page,new[]{skillRow,conditional});
                        var nativeName=new CraftingRecipe("Crystalarium",false).DisplayName;
                        Require(Field<System.Collections.IList>("entries").Cast<object>().Count(entry=>
                            (string)entry.GetType().GetProperty("Label")!.GetValue(entry)! == nativeName)==1);
                        var mining=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Mining",Name="Mining",MaxLevel=30,XpPerLevel={{11,1200},{12,1800}}},"test");
                        var preview=new ValleySkills.Skill(new ValleySkills.Definition{Id="Mining",Name="Mining",MaxLevel=30},"test");
                        Require(preview.ProgressLabel(15,17640,true)==$"{2360:N0} XP left");
                        Require(preview.ProgressLabel(15,17640,false)==preview.Progress(15,17640).Label);
                        Require(preview.ProgressLabel(15,20000,true)==preview.Progress(15,20000).Label);
                        Require(mining.Threshold(10)==15000 && mining.Threshold(11)==16200 &&
                            mining.Threshold(12)==18000 && mining.Threshold(13)==19000);
                        Require(mining.Level(17999)==11 && mining.Level(18000)==12);
                        Require(mining.Progress(12,17100).Fraction==.5 && mining.Progress(12,18000).Fraction==1);
                        var custom=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Test",Name="Test",BaseXp=100,Growth=2,MaxLevel=0,XpPerLevel={{1,50},{3,75}}},"test");
                        Require(custom.Threshold(1)==50 && custom.Threshold(2)==250 &&
                            custom.Threshold(3)==325 && custom.Threshold(4)==1125);
                        var powers=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Powers",Name="Powers",BaseXp=1,Growth=2,MaxLevel=0},"test");
                        Require(powers.Threshold(54)==18_014_398_509_481_983L && powers.Level(18_014_398_509_481_983L)==54);
                        Require(powers.Threshold(62)==4_611_686_018_427_387_903L && powers.Threshold(63)==long.MaxValue);
                        var fractional=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Fractional",Name="Fractional",BaseXp=1,Growth=1.5,MaxLevel=0},"test");
                        Require(fractional.Threshold(2)==2 && fractional.Threshold(3)==5);
                        Require(fractional.Threshold(84)==1_237_929_055_314_007L &&
                            fractional.Level(1_237_929_055_314_007L)==84 && fractional.Level(1_237_929_055_314_006L)==83);
                        var fractional2=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Fractional",Name="Fractional",BaseXp=1,Growth=2.5,MaxLevel=0},"test");
                        Require(fractional2.Threshold(40)==5_514_537_417_020_184L);
                        var gentle=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Gentle",Name="Gentle",BaseXp=100,Growth=1.000000000000001,MaxLevel=0},"test");
                        Require(gentle.Threshold(3)==300 && gentle.Level(299)==2 && gentle.Level(300)==3);
                        var gentleLarge=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Gentle",Name="Gentle",BaseXp=1_000_000_000,Growth=1.000000000000001,MaxLevel=0},"test");
                        Require(Math.Abs(gentleLarge.Threshold(1_000_000)-1_000_000_000_555_111L)<10);
                        var gentleTwo=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Gentle",Name="Gentle",BaseXp=1_000_000_000,Growth=1.00000001,MaxLevel=0},"test");
                        Require(gentleTwo.Threshold(2)==2_000_000_010L && gentleTwo.Level(2_000_000_009L)==1);
                        var gentleOverride=new ValleySkills.Skill(new ValleySkills.Definition{
                            Id="Gentle",Name="Gentle",BaseXp=100,Growth=1.000000000000001,MaxLevel=0,XpPerLevel={{2,50}}},"test");
                        Require(gentleOverride.Threshold(3)==250 && gentleOverride.Progress(3,200).Fraction==.5);
                        var overrides=new ValleySkills.Definition{Id="Steep",Name="Steep",BaseXp=1,Growth=10,MaxLevel=0};
                        overrides.Rewards[5]=new ValleySkills.Reward{Name="Path",Choices={{"pack.route_1","Engineer"}}};
                        overrides.Rewards[10]=new ValleySkills.Reward{Name="Tools",RequiresChoice="pack.route_1"};
                        for(int n=1;n<=20;n++) overrides.XpPerLevel[n]=100;
                        var steep=new ValleySkills.Skill(overrides,"test");
                        Require(steep.Threshold(20)==2000 && steep.Level(2000)==20 && steep.Threshold(21)==long.MaxValue);
                        Require(steep.ChoiceLabel("pack.route_1")=="Engineer");
                        overrides.XpPerLevel.Remove(19);
                        var gap=new ValleySkills.Skill(overrides,"test");
                        Require(gap.Threshold(20)==1_000_000_000_000_001_900L);
                        foreach(int level in new[]{0,10,11,31})
                        {
                            try
                            {
                                _=new ValleySkills.Skill(new ValleySkills.Definition{Id="Mining",Name="Mining",
                                    MaxLevel=30,XpPerLevel={{level,level==11?0:100}}},"test");
                                Require(false);
                            }
                            catch(ArgumentException){}
                        }
                        // Exercise the full width of the diagram beside both captions.
                        var api=Field<Mod>("mod").GetApi()!;
                        object? Call(string name,params object[] args)=>api.GetType().GetMethod(name)!.Invoke(api,args);
                        Require((long)Call("GetExperience","Valley.Geology")! == 4640 &&
                            (int)Call("GetLevel","Valley.Geology")! == 4);
                        Require(!(bool)Call("AddExperience","Valley.Geology",0)! && !(bool)Call("AddExperience","Mining",100)!);
                        var hiddenJson=System.Text.Json.JsonSerializer.Serialize(new[]{new {
                            Id="hidden-test",Title="Hidden lesson",Icon="(O)390",Level=5,Hidden=true,Text="Hidden until rank 5",
                            Frames=new[]{new {Caption="Find a stone",Sprites=new[]{new {Item="(O)390",X=0,Y=0}}}}
                        }});
                        Call("RegisterFieldNotes","Valley.Geology",hiddenJson);
                        Require((bool)Call("DiscoverFieldNote","Valley.Geology","hidden-test")! &&
                            !(bool)Call("DiscoverFieldNote","Valley.Geology","hidden-test")! &&
                            !(bool)Call("DiscoverFieldNote","Valley.Geology","missing")!);
                        const string geo="NsTut.ValleySkills/Valley.Geology", hidden="NsTut.ValleySkills/Notes/Valley.Geology/hidden-test",
                            notice="NsTut.ValleySkills/PendingNotes/Valley.Geology/hidden-test";
                        Require(Game1.player.modData[hidden]=="1" && Game1.player.modData[notice]=="1");
                        Require((bool)Call("AddExperience","Valley.Geology",360)! &&
                            (int)Call("GetLevel","Valley.Geology")! == 5 && Game1.player.modData[geo]=="5000");
                        var other=new Farmer();
                        {
                            Require(!other.modData.ContainsKey(geo) && !other.modData.ContainsKey(hidden) &&
                                !other.modData.ContainsKey(notice));
                        }
                        var noteJson=System.Text.Json.JsonSerializer.Serialize(new[]{
                            new { Id="test", Title="Diagram", Icon="(O)390", IconTexture=" ", Level=1, Text="Edge cells",
                                Frames=new object[]{new {Caption="Compare", Scene=" ", Before="Before 123", After="After 456",
                                    Sprites=new[]{new {Item="(T)Pickaxe",Texture=" ",X=0,Y=2,Motion="swing",Cell=0},new {Item="(O)390",Texture="Mods/ValleySkillsChecks/Missing",X=7,Y=2,Motion="pulse",Cell=0},new {Item="",Texture="Maps/springobjects",X=3,Y=1,Motion="",Cell=int.MaxValue},new {Item="",Texture="Mods/ValleySkillsChecks/Missing",X=4,Y=1,Motion="",Cell=0}} },
                                    new {Caption="Comparison only",Before="1",After="2",Sprites=Array.Empty<object>()},
                                    new {Caption="Caption only",Scene=" ",Sprites=Array.Empty<object>()}}
                            }
                        });
                        api.GetType().GetMethod("RegisterFieldNotes")!.Invoke(api,new object[]{"Mining",noteJson});
                        try
                        {
                            api.GetType().GetMethod("RegisterFieldNotes")!.Invoke(api,new object[]{"Mining",
                                "[{\"Id\":\"invalid\",\"Title\":\"Invalid\",\"Icon\":\"(O)390\",\"Level\":1,\"Text\":\"Empty\",\"Frames\":[{\"Caption\":\"\",\"Scene\":\" \",\"Sprites\":[]}]}]"});
                            Require(false);
                        }
                        catch(TargetInvocationException ex) when(ex.InnerException is ArgumentException){}
                        gm.receiveKeyPress(Keys.N);
                        Require(Field<Array>("pages").Length==1 && gm.readyToClose());
                        break;
                    case 31:
                        // Both missing textures and out-of-sheet cells render the same question mark.
                        int xNote=Field<int>("x0")+231,yNote=Field<int>("y0")+218;
                        Color[] CellPixels(int cx)=>Enumerable.Range(0,36).SelectMany(dy=>buffer.Skip((yNote+36+dy)*w+xNote+cx*36).Take(36)).ToArray();
                        var invalidCell=CellPixels(3);var missingTexture=CellPixels(4);
                        Require(invalidCell.SequenceEqual(missingTexture) && invalidCell.Distinct().Count()>1);
                        gm.receiveKeyPress(Keys.Right);
                        break;
                    case 32:
                        Require(Field<int>("frame")==1);
                        int ox=Field<int>("x0"),oy=Field<int>("y0");
                        int Variety(int x,int y,int width,int height)=>Enumerable.Range(0,height)
                            .SelectMany(dy=>buffer.Skip((oy+y+dy)*w+ox+x).Take(width)).Distinct().Count();
                        Require(Variety(137,250,80,80)>1 && Variety(525,250,80,80)>1);
                        gm.receiveKeyPress(Keys.Right);
                        break;
                    case 33:
                        Require(Field<int>("frame")==2);
                        int tx=Field<int>("x0")+230,ty=Field<int>("y0")+295;
                        Require(Enumerable.Range(0,32).SelectMany(dy=>buffer.Skip((ty+dy)*w+tx).Take(290)).Distinct().Count()>1);
                        bool LeaveNotes() => (bool)page.GetType().GetMethod("TryLeaveNotes",
                            BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,null)!;
                        // Simulate SMAPI suppressing Escape before GameMenu can close itself.
                        void Escape() { if(!LeaveNotes()) gm.receiveKeyPress(Keys.Escape); }
                        Escape();
                        Require(Game1.activeClickableMenu==gm && Field<Array?>("pages")==null &&
                            Field<int>("expanded")==1);
                        gm.receiveKeyPress(Keys.N);
                        Require(Field<Array>("pages").Length==1);
                        gm.changeTab(GameMenu.inventoryTab);
                        Require(!LeaveNotes());
                        gm.changeTab(GameMenu.skillsTab);
                        Require(LeaveNotes() && !LeaveNotes());
                        File.WriteAllText(Path.Combine(helper.DirectoryPath,"result.txt"),"PASS");Game1.game1.Exit();break;
                }
            }
            catch(Exception ex){File.WriteAllText(Path.Combine(helper.DirectoryPath,"result.txt"),ex.ToString());Game1.game1.Exit();}
        };
    }
}
