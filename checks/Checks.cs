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
                void Click(int x,int y)=>page.receiveLeftClick(Field<int>("x0")+(int)(Field<float>("scale")*x),Field<int>("y0")+(int)(Field<float>("scale")*y));
                void Require(bool ok){if(!ok)throw new Exception("step "+step);}
                switch(step++)
                {
                    case 0: Require(Field<int>("at")==12);Click(810,519);break;
                    case 1: Require(Field<bool>("profile"));Click(70,326);break;
                    case 2: Require(!Field<bool>("profile"));Click(625,518);Click(372,180);break;
                    case 3: Require(Field<bool>("reveal") && Field<int>("at")==13);Game1.player.gainExperience(3,2360);Click(733,258);break;
                    case 4: Require(Field<int>("at")==15);Click(375,442);break;
                    case 5: Click(375,442);break;
                    case 6: Require(Game1.player.modData["NsTut.ValleySkills/Mining/15"]=="Engineer");Click(346,515);break;
                    case 7: Require(Field<bool>("tree"));Click(55,420);break;
                    case 8: Click(480,520);foreach(var k in "1000000")page.receiveKeyPress(Keys.D0+(k-'0'));page.receiveKeyPress(Keys.Enter);break;
                    case 9: Require(Field<int>("at")==1000000);gm.changeTab(GameMenu.inventoryTab);gm.changeTab(GameMenu.skillsTab);Click(90,63);break;
                    case 10: gm.receiveKeyPress(Keys.G);gm.receiveKeyPress(Keys.E);Require(Field<string>("query")=="ge" && Game1.activeClickableMenu==gm); gm.receiveKeyPress(Keys.Enter);break;
                    case 11: Click(86,122);break;
                    case 12: Require(Field<int>("at")==4);File.WriteAllText(Path.Combine(helper.DirectoryPath,"result.txt"),"PASS");Game1.game1.Exit();break;
                }
            }
            catch(Exception ex){File.WriteAllText(Path.Combine(helper.DirectoryPath,"result.txt"),ex.ToString());Game1.game1.Exit();}
        };
    }
}
