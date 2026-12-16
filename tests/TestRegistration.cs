// This process has no message loop, never calls Read, and never obtains key
// or mouse states. Query only this program's Windows registrations, then unbind.
using System;
using System.Runtime.InteropServices;
namespace GameDesk {
 internal static class TestRegistration {
  [StructLayout(LayoutKind.Sequential)]struct Entry{internal ushort page,usage;internal uint flags;internal IntPtr target;}
  [DllImport("user32.dll",SetLastError=true)]static extern uint GetRegisteredRawInputDevices([Out]Entry[] list, ref uint number,uint itemSize);
  static int Flags(IntPtr window){
   Entry[] items=new Entry[64];uint n=(uint)items.Length;
   uint actual=GetRegisteredRawInputDevices(items,ref n,(uint)Marshal.SizeOf(typeof(Entry)));
   if(actual==uint.MaxValue)throw new InvalidOperationException("Windows registration query failed");
   int result=0;
   for(int i=0;i<actual;i++){
    var e=items[i];if(e.target!=window||e.page!=1)continue;
    if((e.flags&0x100)==0||(e.flags&0x30)!=0)throw new InvalidOperationException("unexpected device settings");
    if(e.usage==2)result|=2;
    if(e.usage==6)result|=1;
   }
   return result;
  }
  [STAThread] public static int Main(){
    try{
     using(var pad=new Gamepads())using(var desk=new GameInput()){
      if(Flags(desk.Handle)!=0)throw new InvalidOperationException("premature registration");
      for(int i=0;i<3;i++){
       desk.Enable(true);int mask=Flags(desk.Handle),given=desk.Registered;
       desk.Enable(false);
       if(mask!=3||given!=3||Flags(desk.Handle)!=0||desk.Registered!=0)throw new InvalidOperationException("registration mismatch: "+mask);
      }
     }
     Console.WriteLine("Windows: registered keyboard and mouse on the application window with passive flags, then removed them, 3 cycles. No event read.");
     return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
 }
}
