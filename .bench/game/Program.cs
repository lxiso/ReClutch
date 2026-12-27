using System; using System.Runtime.InteropServices;
// a window of the class the Unreal games have, which is what the app takes for a game
static class G {
  delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct WC { public uint style; public Proc proc; public int a, b; public IntPtr inst, icon, cursor, brush; public string menu, name; }
  [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern ushort RegisterClassW(ref WC c);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
  [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
  [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  static void Main() {
    Proc p = DefWindowProcW; var c = new WC { proc = p, name = "UnrealWindow", brush = (IntPtr)6 }; RegisterClassW(ref c);
    var h = CreateWindowExW(0, "UnrealWindow", "Test Arena", 0x90000000, 0, 0, 960, 540, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); SetForegroundWindow(h);
    while (GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) DispatchMessageW(ref m); GC.KeepAlive(p);
  }
}
