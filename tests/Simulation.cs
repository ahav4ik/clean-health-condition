// Real BepInEx.Core configuration, simulated patch dispatcher and Unity objects.
// No game process, native engine or player data is required.
using System.Reflection;
using UnityEngine.UI;
using BepInEx.Configuration;
namespace BepInEx.Unity.IL2CPP
{
    public class Reporter
    {
        public void LogInfo(string s) => Console.WriteLine(s);
        public void LogWarning(string s) => throw new InvalidOperationException(s);
        public void LogError(string s) => throw new InvalidOperationException(s);
    }
    public abstract class BasePlugin
    {
        public static string TestConfig;
        public ConfigFile Config = new(TestConfig,false);
        public Reporter Log = new();
        public T AddComponent<T>() => (T)Activator.CreateInstance(typeof(T),IntPtr.Zero);
        public abstract void Load();
        public abstract bool Unload();
    }
}
namespace SPTushonka.Reflection.Patching
{
    public class PatchPostfixAttribute : Attribute {}
    public abstract class ModulePatch
    {
        public static Dictionary<Type,MethodInfo> Hooks = new();
        public bool IsActive;
        protected abstract MethodBase GetTargetMethod();
        public void Enable()
        {
            var m = GetTargetMethod() ?? throw new MissingMethodException();
            var p = GetType().GetMethods(BindingFlags.Static|BindingFlags.NonPublic)
                .Single(x=>x.GetCustomAttribute<PatchPostfixAttribute>() != null);
            if (p.GetParameters().Single().ParameterType != m.DeclaringType) throw new Exception("target");
            Hooks.Add(m.DeclaringType,p);
            IsActive=true;
        }
        public void Disable() { Hooks.Remove(GetTargetMethod().DeclaringType); IsActive=false; }
        public static void Run(object o) => Hooks[o.GetType()].Invoke(null,[o]);
    }
}
namespace EFT.HealthSystem { public interface IHealthController {} }
namespace EFT.UI
{
    public class CharacterHealthPanel
    {
        public Image _background;
        public BodyPartImage _headImage, _chestImage, _stomachImage, _leftHandImage, _rightHandImage, _leftLegImage, _rightLegImage;
        public void Show(HealthSystem.IHealthController controller) {}
    }
    public class BodyPartImage { public Image _bodyPartImage; public void ApplyColor() {} }
}
namespace UnityEngine
{
    public class Object
    {
        private static int count;
        public IntPtr Pointer = ++count;
        public string name;
        public HideFlags hideFlags;
        public bool destroyed;
        public static void Destroy(Object obj) { if(obj.destroyed) throw new Exception("duplicate destruction"); obj.destroyed=true; }
    }
    public class MonoBehaviour : Object { public MonoBehaviour(IntPtr p) {} }
    public struct Color32 { public byte r,g,b,a; }
    public struct Color(float red,float green,float blue,float alpha) { public float r=red,g=green,b=blue,a=alpha; }
    public struct Vector2(float a,float b) { public float x=a,y=b; }
    public struct Vector4 { public static Vector4 operator *(Vector4 v,int scale) => v; }
    public struct Rect(float a,float b,float w,float h) { public float x=a,y=b,width=w,height=h; }
    public enum TextureFormat {RGBA32}
    public enum SpriteMeshType {FullRect}
    public enum HideFlags {HideAndDontSave}
    public enum FilterMode {Bilinear}
    public enum TextureWrapMode {Clamp}
    public class Texture2D(int w,int h,TextureFormat fmt,bool mips,bool linear) : Object
    {
        public int width=w,height=h;
        public bool isDataSRGB=!linear;
        public FilterMode filterMode;
        public TextureWrapMode wrapMode;
        public Color32[] data;
        public static int Writes;
        public void SetPixels32(Color32[] pixels,int mip)
        {
            if (destroyed || fmt!=TextureFormat.RGBA32 || mip!=0 || mips || pixels.Length!=width*height) throw new Exception("size");
            data=(Color32[])pixels.Clone();
            Writes++;
        }
        public void Apply(bool a,bool b) {}
    }
    public class Sprite : Object
    {
        public bool packed;
        public Texture2D texture, associatedAlphaSplitTexture;
        public Rect rect;
        public Vector2 pivot;
        public float pixelsPerUnit=100;
        public Vector4 border;
        public static Sprite Create(Texture2D t, Rect r, Vector2 p,float u,uint extrude,SpriteMeshType type,Vector4 b,bool physics)
            => new Sprite {texture=t,rect=r,pivot=p,pixelsPerUnit=u,border=b};
    }
}
namespace UnityEngine.UI
{
    public class Image : Object
    {
        public enum Type {Simple}
        public Type type;
        public bool preserveAspect,useSpriteMesh;
        public Color color=new(1,1,1,1);
        public Sprite sprite;
        private Sprite active;
        public Sprite overrideSprite { get => active ?? sprite; set => active=value; }
    }
}
