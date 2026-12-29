using System.Runtime.InteropServices;
using System.Security.Cryptography;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Codex.Spt.CleanHealthCondition;
using EFT.UI;
using UnityEngine;
using UnityEngine.UI;
using SPTushonka.Reflection.Patching;
using static SPTushonka.Reflection.Patching.ModulePatch;

var dir = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
BasePlugin.TestConfig=Path.Combine(dir,Plugin.Id+".cfg");
var old=Path.Combine(dir,"local.codex.spt.healthrefinements.cfg");
TomlTypeConverter.AddConverter(typeof(Color),new BepInEx.Configuration.TypeConverter{
    ConvertToString=(o,_)=> {Color c=(Color)o;return string.Concat(new[]{c.r,c.g,c.b,c.a}.Select(f=>((int)Math.Round(f*255)).ToString("X2")));},
    ConvertToObject=(s,_)=> {var x=Convert.FromHexString(s.TrimStart('#'));return new Color(x[0]/255f,x[1]/255f,x[2]/255f,x[3]/255f);}
});
int checks=0;
void Check(bool ok,string label) {if(!ok) throw new Exception(label); checks++;}
string[] names=["battle_char_back","battle_head","battle_chest","battle_belly","battle_hand_left","battle_hand_right","battle_leg_left","battle_leg_right"];
int[] w=[148,41,60,56,47,45,50,48],h=[264,45,64,50,98,97,170,129];
var atlas=new Texture2D(1024,2048,TextureFormat.RGBA32,false,false){name="battlescreen"};
var imgs=names.Select((n,i)=>new Image{sprite=new Sprite{name=n,packed=true,texture=atlas,rect=new Rect(0,0,w[i],h[i])}}).ToArray();
var parts=imgs.Select(im=>new BodyPartImage{_bodyPartImage=im}).ToArray();
var panel=new CharacterHealthPanel{_background=imgs[0],_headImage=parts[1],_chestImage=parts[2],_stomachImage=parts[3],
    _leftHandImage=parts[4],_rightHandImage=parts[5],_leftLegImage=parts[6],_rightLegImage=parts[7]};
var plugin=new Plugin();
plugin.Load();
ConfigEntryBase Entry(string key) => plugin.Config[plugin.Config.Keys.Single(x=>x.Key==key)];
void Set(string key,string value) { Entry(key).SetSerializedValue(value);Plugin.Tick(); }
Color32[] Data(int i)=>imgs[i].overrideSprite.texture.data;
byte[] Raw(int i)=>MemoryMarshal.AsBytes(Data(i).AsSpan()).ToArray();
string Hash(int i)=>Convert.ToHexString(SHA256.HashData(Raw(i)));
void Dump(string name)
{
    if (args.Length == 0) return;
    Directory.CreateDirectory(args[0]);
    for(int i=0;i<8;i++) File.WriteAllBytes(Path.Combine(args[0],name+i+".rgba"),Raw(i));
}
Check(plugin.Config.Keys.Count==15 && Hooks.Count==2,"configuration and patch targets");
Check((int)Entry("Glow Brightness").BoxedValue==48 && Entry("Reference").BoxedValue.ToString()=="Clean","defaults");
Run(panel);
for(int i=0;i<8;i++) Check(Data(i).Length==9*w[i]*h[i] && Data(i).Any(p=>p.a>0),"layer "+i);
Check(atlas.data==null && imgs.All(x=>x.overrideSprite.texture!=atlas),"packed sources never modified");
Dump("Default");
int writes=Texture2D.Writes;
Run(panel);
for(int i=0;i<1000;i++){Plugin.Tick();Run(parts[5]);}
Check(writes==Texture2D.Writes,"idle frames and repeated Show");
var presets=new HashSet<string>();
foreach(var name in new[]{"StockEFT","Photo1","Photo2","Photo3","Clean"})
{
    Set("Reference",name);
    Check(presets.Add(Hash(0)),name);
    Dump(name);
}
void Changed(string key,string value,int layer=0)
{
    string oldHash=Hash(layer);
    Set(key,value);
    Check(oldHash!=Hash(layer),key);
}
Changed("Glow Brightness","0");
Changed("Left Arm Fill","0",5);
Changed("Round Left Shoulder","false");
Changed("Smooth Right Arm","false");
Changed("Shadow Opacity","100");
Changed("Shadow Spread","25");
Changed("Even Shadow","false");
Changed("Shadow Spread","200");
Changed("Color Palette","Custom");
Changed("Contour Color","FF803CFF");
Changed("Fill Color","FFB753FF");
Changed("Shadow Color","392214FF");
Changed("Fill Opacity","35");
Set("Round Left Shoulder","true"); Set("Smooth Right Arm","true"); Set("Even Shadow","true");
Set("Glow Brightness","80"); Set("Left Arm Fill","80"); Set("Shadow Spread","120");
Dump("Amber");
Changed("Damage Edges","Strict",2);
Set("Fill Opacity","0");
for(int i=1;i<=7;i++)
{
    var reduced=Hash(i);
    imgs[i].color=new(1,.12f,.03f,1);Run(parts[i]);
    Check(Data(i).Sum(p=>(long)p.a)>0 && Hash(i)!=reduced,"damage "+i);
    Check(imgs[i].color.g==.12f,"native tint "+i);
    imgs[i].color=new(1,1,1,1);Run(parts[i]);
    Check(Hash(i)==reduced,"healing "+i);
}
Dump("Strict");
Set("Fill Opacity","300"); Check((int)Entry("Fill Opacity").BoxedValue==100,"clamp");
Set("Enabled","false");Check(imgs.All(x=>x.sprite==x.overrideSprite),"disable");
Set("Enabled","true");Check(imgs.All(x=>x.sprite!=x.overrideSprite),"enable");
Set("Reference","StockEFT");Set("Left Arm Fill","100"); Set("Shadow Spread","100");
Check(imgs.All(x=>x.sprite!=x.overrideSprite),"stock with extras");
Set("Glow Brightness","0"); Set("Even Shadow","false");Set("Color Palette","Original");
Set("Round Left Shoulder","false"); Set("Smooth Right Arm","false");Set("Damage Edges","Original");
Check(imgs.All(x=>x.sprite==x.overrideSprite),"native passthrough");
Set("Reference","Clean");
var ours=imgs.Select(x=>x.overrideSprite).ToArray();
var foreign=imgs[2].overrideSprite=new Sprite();
Set("Enabled","false"); Check(imgs[2].overrideSprite==foreign,"foreign sprite");
plugin.Unload();Check(Hooks.Count==0 && ours.All(x=>x.destroyed && x.texture.destroyed),"cleanup");
Check(!atlas.destroyed && atlas.data==null,"shared atlas left intact");
File.WriteAllText(BasePlugin.TestConfig,"[Health Condition]\nFill Opacity = 64\n[Lighting and Colors]\nGlow Brightness = 17\n");
string legacy="[Refinements]\nDamage Edges = Strict\nEven Shadow = false\nSmooth Right Arm = false\nRound Left Shoulder = false\n[Lighting and Colors]\nGlow Brightness = 88\nFill Color = 112233FF\nContour Color = FFFFFFFF\nShadow Color = 040506FF\nColor Palette = Custom\n";
File.WriteAllText(old,legacy);
plugin=new Plugin();plugin.Load();
Check((int)Entry("Fill Opacity").BoxedValue==64 && (int)Entry("Glow Brightness").BoxedValue==17,"base priority");
Check(Entry("Damage Edges").BoxedValue.ToString()=="Strict" && !(bool)Entry("Even Shadow").BoxedValue,"legacy import");
Check(Entry("Fill Color").GetSerializedValue()=="112233FF" && File.ReadAllText(old)==legacy,"RGB import and source intact");
Set("Even Shadow","true");plugin.Unload();
plugin=new Plugin();plugin.Load(); Check((bool)Entry("Even Shadow").BoxedValue,"new settings persist"); plugin.Unload();
Console.WriteLine($"PASS {checks} checks. Five unique presets, seven injury/heal cycles, legacy migration and cleanup.");
