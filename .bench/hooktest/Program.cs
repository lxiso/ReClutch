using System; using System.Collections; using System.Diagnostics; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Threading;
// drives KeybindService as the app does and presses real keys, to see that the hook changes and the shortcuts still fire
static class P {
  [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Sequential)] struct KI { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Explicit)] struct U { [FieldOffset(0)] public MI mi; [FieldOffset(0)] public KI ki; }
  [StructLayout(LayoutKind.Sequential)] struct IN { public uint type; public U u; }
  [DllImport("user32.dll", SetLastError=true)] static extern uint SendInput(uint n, IN[] i, int size);
  static void Send(IN i) { SendInput(1, new[]{i}, Marshal.SizeOf<IN>()); Thread.Sleep(80); }
  static void Key(ushort vk) { var i = new IN{type=1}; i.u.ki.vk=vk; i.u.ki.scan=0x42; Send(i); i.u.ki.flags=2; Send(i); }
  static void Mouse4() { var i = new IN{type=0}; i.u.mi.data=1; i.u.mi.flags=0x80; Send(i); i.u.mi.flags=0x100; Send(i); }
  static int bad;
  static void Check(string what, bool ok) { Console.WriteLine((ok?"ok   ":"FAIL ")+what); if(!ok) bad++; }
  static int Main() {
    var asm = Assembly.LoadFrom(System.IO.Path.Combine(AppContext.BaseDirectory, "RePlays.dll"));
    const BindingFlags F = BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    var ks = asm.GetType("RePlays.Services.KeybindService"); var reg = asm.GetType("RePlays.Services.HotkeyRegistry");
    var type = ks.GetField("hookType", F); if (type == null) { Console.WriteLine("version without the change"); return 0; }
    var log = new System.IO.StringWriter(); var con = Console.Out; asm.GetType("RePlays.Utils.Logger").GetField("IsConsole").SetValue(null, true);
    Func<Action,string> During = a => { var w = TextWriter(); Console.SetOut(w); a(); Thread.Sleep(300); Console.SetOut(con); return w.ToString(); };
    Func<string> Type = () => type.GetValue(null).ToString();
    Action<string> Edit = id => ks.GetProperty("EditId", F).SetValue(null, id);
    Func<string> Keys = () => string.Join(",", ((IEnumerable)reg.GetProperty("Bindings").GetValue(null)).Cast<object>().Where(b => (string)b.GetType().GetProperty("Id").GetValue(b) == "CreateBookmark").Select(b => string.Join("+", (string[])b.GetType().GetProperty("Keys").GetValue(b))));
    var start = During(() => { ks.GetMethod("Start", F).Invoke(null, null); Thread.Sleep(1500); }); Console.WriteLine(start);
    Check("starts on the keyboard only: "+Type(), Type()=="Keyboard");
    Check("F8 fires the bookmark", During(() => Key(0x77)).Contains("Key: [F8]"));
    var w1 = Stopwatch.StartNew(); Edit("CreateBookmark"); while (Type()!="All" && w1.ElapsedMilliseconds<5000) Thread.Sleep(5);
    Check("choosing a shortcut listens to the mouse, after "+w1.ElapsedMilliseconds+" ms", Type()=="All"); Thread.Sleep(300);
    Console.WriteLine(During(Mouse4)); Check("the button was saved: "+Keys(), Keys()=="Mouse4"); Thread.Sleep(1500);
    Check("still listens to the mouse: "+Type(), Type()=="All");
    Check("the button fires", During(Mouse4).Contains("Key: [Mouse4]"));
    Edit("CreateBookmark"); Thread.Sleep(300); Console.WriteLine(During(() => Key(0x77))); Thread.Sleep(1500);
    Check("back to F8: "+Keys(), Keys()=="F8"); Check("back to the keyboard only: "+Type(), Type()=="Keyboard");
    Check("F8 fires again, once", During(() => Key(0x77)).Split("Key: [F8]").Length==2);
    for (int i=0;i<10;i++) { Edit("CreateBookmark"); Edit(null); } Thread.Sleep(4000);
    Check("after opening and closing the choice ten times: "+Type(), Type()=="Keyboard"); Check("F8 fires", During(() => Key(0x77)).Contains("Key: [F8]"));
    return bad;
  }
  static System.IO.TextWriter TextWriter() => System.IO.TextWriter.Synchronized(new System.IO.StringWriter());
}
