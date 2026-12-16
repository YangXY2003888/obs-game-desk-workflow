// Polls only a fixed set of game controls while the user enables the scene.
// No keyboard hooks, keystroke translation, screen capture, process access or logs.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
namespace GameDesk {
 internal struct Pad {
  internal int Bits, LX, LY, RX, RY, LT, RT, Type;
  internal bool Active {get{return Bits!=0 || Math.Abs(LX)+Math.Abs(LY)+Math.Abs(RX)+Math.Abs(RY)>14 || LT+RT>8;}}
  internal static int Axis(int v) {return Math.Sign(v)*Math.Min(100, Math.Max(0,Math.Abs(v)-4900)*100/27867);}
  internal static int Trigger(int v) {return Math.Min(100,Math.Max(0,v-2400)*100/30367);}
 }
 internal sealed class Gamepads:IDisposable {
  const CallingConvention CC=CallingConvention.Cdecl;
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr h,uint flags);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_SetHint(string key,string value);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_Init(uint f);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_Quit();
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_UpdateGamepads();
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_PumpEvents();
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_FlushEvents(uint min,uint max);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern IntPtr SDL_GetGamepads(out int count);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern IntPtr SDL_OpenGamepad(uint instance);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_CloseGamepad(IntPtr p);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_GamepadConnected(IntPtr p);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern short SDL_GetGamepadAxis(IntPtr p,int button);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern int SDL_GetGamepadType(IntPtr p);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_GetGamepadButton(IntPtr p,int button);
  [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_free(IntPtr p);
  [StructLayout(LayoutKind.Sequential)]internal struct XI{public uint packet; public ushort buttons;public byte lt,rt;public short lx,ly,rx,ry;}
  [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")]static extern uint XGet(uint i,out XI state);
  static readonly int[] xmask={0x1000,0x2000,0x4000,0x8000,32,0,16,64,128,256,512,1,2,4,8};
  readonly IntPtr[] opened=new IntPtr[8]; readonly uint[] ids=new uint[8];
  bool ready;long scan=-1;uint xi=10;
  internal bool HasSDL { get {return ready;} }
  internal Gamepads(){
   try{
    string dll=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SDL3.dll");
    if(!File.Exists(dll)||LoadLibraryEx(dll,IntPtr.Zero,0x00000900)==IntPtr.Zero)return;
    SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");
    SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS5_RUMBLE","0");
    SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS4_RUMBLE","0");
    ready=SDL_Init(0x00002000)!=0;
   }catch(Exception){ready=false;}
  }
  void Detect(){
   int num; IntPtr set=SDL_GetGamepads(out num); if(set==IntPtr.Zero)return;
   try{
    for(int k=0;k<Math.Min(32,num);k++){
     var id=unchecked((uint)Marshal.ReadInt32(set,k*4));
     if(id==0||Array.IndexOf(ids,id)>=0)continue;
     int j=Array.IndexOf(ids,(uint)0);if(j<0)break;
     IntPtr p=SDL_OpenGamepad(id);if(p==IntPtr.Zero)continue;
     ids[j]=id; opened[j]=p;
    }
   }finally{SDL_free(set);}
  }
  internal static Pad FromX(XI x){
   int b=0;for(int j=0;j<15;j++)if((x.buttons&xmask[j])!=0)b|=1<<j;
   return new Pad{Bits=b,LX=Pad.Axis(x.lx),LY=Pad.Axis(-x.ly),RX=Pad.Axis(x.rx),RY=Pad.Axis(-x.ry),
     LT=(int)x.lt*100/255,RT=(int)x.rt*100/255,Type=1};
  }
  [DllImport("xinput1_4.dll",EntryPoint="XInputGetCapabilities")]static extern uint XCapabilities(uint i,uint flags,[Out] byte[] capabilities);
  internal Pad Read(long now,bool connectionOnly=false){
   Pad best=new Pad();bool search=now>=scan;
   if(search)scan=now+950;
   if(ready){
    SDL_PumpEvents();SDL_FlushEvents(0,0xFFFF);if(search)Detect();SDL_UpdateGamepads();
    for(int i=0;i<opened.Length;i++){
     IntPtr p=opened[i];if(p==IntPtr.Zero)continue;
     if(SDL_GamepadConnected(p)==0){SDL_CloseGamepad(p);ids[i]=0;opened[i]=IntPtr.Zero;continue;}
     int t=SDL_GetGamepadType(p),b=0;
     if(connectionOnly)return new Pad{Type=t>=4&&t<=6?2:1};
     for(int j=0;j<15;j++)if(j!=5 && SDL_GetGamepadButton(p,j)!=0)b|=1<<j;
     var state=new Pad{Type=t>=4&&t<=6?2:1,Bits=b,LX=Pad.Axis(SDL_GetGamepadAxis(p,0)),LY=Pad.Axis(SDL_GetGamepadAxis(p,1)),RX=Pad.Axis(SDL_GetGamepadAxis(p,2)),RY=Pad.Axis(SDL_GetGamepadAxis(p,3)),LT=Pad.Trigger(SDL_GetGamepadAxis(p,4)),RT=Pad.Trigger(SDL_GetGamepadAxis(p,5))};
     if(state.Active)return state;if(best.Type==0)best=state;
    }
   }
   if(connectionOnly){
    try{var caps=new byte[40];for(uint k=0;k<4;k++)if(XCapabilities(k,1,caps)==0)return new Pad{Type=1};}catch(DllNotFoundException){}
    return best;
   }
   if(search||xi<4){
    try{
     XI x;
     if(xi<4 && XGet(xi,out x)==0){
      var state=FromX(x); if(state.Active||best.Type==0)return state;
     }else{
      xi=10;
      if(search)for(uint j=0;j<4;j++){if(XGet(j,out x)==0){xi=j;if(best.Type==0||FromX(x).Active)return FromX(x);break;}}
     }
    }catch(DllNotFoundException){xi=10;}
   }
   return best;
  }
  public void Dispose(){if(ready){foreach(var p in opened)if(p!=IntPtr.Zero)SDL_CloseGamepad(p);SDL_Quit();ready=false;}}
 }
 // Standard passive Windows input. The registration is restricted to the user-
 // enabled keyboard/mouse scene. It never requests exclusive or legacy suppression.
 internal sealed class GameInput:NativeWindow,IDisposable{
  [StructLayout(LayoutKind.Sequential)]struct Device{public ushort page,usage;public uint flags;public IntPtr target;}
  [StructLayout(LayoutKind.Sequential)]struct Point{public int x,y;}
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int vk);
  [DllImport("user32.dll")]static extern bool GetCursorPos(out Point p);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices([In] Device[] dev,uint n,uint size);
  [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr input,uint cmd,IntPtr buf,ref uint size,uint header);
  const int WM_INPUT=0x00ff,WM_INPUT_DEVICE_CHANGE=0x00fe;
  const uint RIDEV_INPUTSINK=0x100,RIDEV_DEVNOTIFY=0x2000,RIDEV_REMOVE=1;
  readonly DeskControls channels=new DeskControls();
  readonly Stopwatch clock=Stopwatch.StartNew();
  bool enabled,initialized;
  Point previous;
  IntPtr focus;
  long lastRelative=-500;
  internal IntPtr Foreground{get{return focus;}}
  internal int Registered{get;private set;}
  static bool Down(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
  internal GameInput(){CreateHandle(new CreateParams{Caption="Avatar desktop controls",Parent=new IntPtr(-3)});}
  bool Configure(ushort usage,bool on){
   Device device=new Device{page=1,usage=usage,flags=on?RIDEV_INPUTSINK|RIDEV_DEVNOTIFY:RIDEV_REMOVE,target=on?Handle:IntPtr.Zero};
   return RegisterRawInputDevices(new[]{device},1,(uint)Marshal.SizeOf(typeof(Device)));
  }
  void Reset(){
    channels.Clear();initialized=false;previous=new Point();lastRelative=-500;
  }
  internal void Enable(bool on){
   if(on==enabled)return;
   enabled=on;
   if(on){
    if(Configure(2,true))Registered|=2;
    if(Configure(6,true))Registered|=1;
   }else{
    if((Registered&2)!=0)Configure(2,false);
    if((Registered&1)!=0)Configure(6,false);
    Registered=0;
   }
   Reset();focus=on?GetForegroundWindow():IntPtr.Zero;
  }
  void CheckFocus(){
   var now=GetForegroundWindow();
   if(focus!=now){focus=now;Reset();}
  }
  protected override unsafe void WndProc(ref Message m){
   if(enabled&&m.Msg==WM_INPUT_DEVICE_CHANGE)Reset();
   if(enabled&&m.Msg==WM_INPUT){
    uint size=128,h=IntPtr.Size==8?24u:16u;
    byte* packet=stackalloc byte[128];
    IntPtr ptr=(IntPtr)packet;
    uint n=GetRawInputData(m.LParam,0x10000003,ptr,ref size,h);
    if(n<=128&&n>=h+16){
     // Synchronize a new foreground before its first press, so an Alt+Tab
     // or disconnect cannot strand a held button in the animation.
     if(Marshal.ReadInt32(ptr)==1||Marshal.ReadInt16(ptr,(int)h+4)!=0)CheckFocus();
     channels.Packet(ptr,n,h,clock.ElapsedMilliseconds);
    }
   }
   base.WndProc(ref m);
  }
  internal void Read(out int keys,out int buttons,out int dx,out int dy){
   keys=buttons=dx=dy=0;if(!enabled)return;
   CheckFocus();long now=clock.ElapsedMilliseconds;
   int polled=0;
   for(int i=0;i<DeskControls.Keys.Length;i++)if(Down(DeskControls.Keys[i]))polled|=1<<i;
   int clicks=(Down(1)?1:0)|(Down(2)?2:0)|(Down(4)?4:0);
   channels.Sample(now,polled,clicks,out keys,out buttons,out dx,out dy);
   if(dx!=0||dy!=0)lastRelative=now;
   // Accept cursor movement for devices that only expose absolute coordinates,
   // never double-counting the relative packets sent by ordinary gaming mice.
   Point pt;
   if(GetCursorPos(out pt)){
    if(initialized&&now-lastRelative>65){
     int tx=pt.x-previous.x,ty=pt.y-previous.y;
     if(Math.Abs((long)tx)<900&&Math.Abs((long)ty)<900){dx=tx;dy=ty;}
    }
    previous=pt;initialized=true;
   }else initialized=false;
  }
  public void Dispose(){Enable(false);DestroyHandle();}
 }
}
