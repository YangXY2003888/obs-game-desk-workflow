using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
namespace GameDesk {
internal class TestInput{
 const CallingConvention CC=CallingConvention.Cdecl;
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern uint SDL_AttachVirtualJoystick(IntPtr desc);
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern IntPtr SDL_OpenJoystick(uint instance);
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_SetJoystickVirtualButton(IntPtr p,int num,byte val);
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_SetJoystickVirtualAxis(IntPtr p,int num,short val);
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern byte SDL_DetachVirtualJoystick(uint i);
 [DllImport("SDL3.dll",CallingConvention=CC)] static extern void SDL_CloseJoystick(IntPtr p);
 static void Check(bool cond,string msg){if(!cond)throw new Exception(msg);}
 [STAThread]public static int Main(){
  using(Gamepads g=new Gamepads()){
   Console.WriteLine("SDL ready="+g.HasSDL+" physical controller connected="+(g.Read(0,true).Type!=0));
   Check(g.HasSDL,"library");
   // Virtual device is in this SDL instance only. Never generates system input.
   IntPtr desc=Marshal.AllocHGlobal(136);Marshal.Copy(new byte[136],0,desc,136);
   Marshal.WriteInt32(desc,0,136);Marshal.WriteInt16(desc,4,1);Marshal.WriteInt16(desc,12,6);Marshal.WriteInt16(desc,14,15);
   Marshal.WriteInt32(desc,28,32767);Marshal.WriteInt32(desc,32,63);
   IntPtr name=Marshal.StringToHGlobalAnsi("Rig self test");Marshal.WriteIntPtr(desc,40,name);
   uint id=SDL_AttachVirtualJoystick(desc);Check(id!=0,"private virtual controller");
   IntPtr o=SDL_OpenJoystick(id);Check(o!=IntPtr.Zero,"open");
   try{
    for(int i=0;i<6;i++)SDL_SetJoystickVirtualAxis(o,i,(short)(i<4?0:-32768));
    var first=g.Read(1200);
    Check(first.Type!=0&&!first.Active,"detected");
    for(int i=0;i<15;i++){if(i==5)continue;SDL_SetJoystickVirtualButton(o,i,1);Pad s=g.Read(1201+i);
      Check(s.Bits==(1<<i),"button "+i+" -> "+s.Bits);SDL_SetJoystickVirtualButton(o,i,0);}
    Console.WriteLine("14 gamepad buttons OK");
    for(int i=0;i<6;i++)SDL_SetJoystickVirtualAxis(o,i,(short)(i==1||i==2?-32768:32767));
    var v=g.Read(1300);Console.WriteLine("Axes "+v.LX+","+v.LY+" "+v.RX+","+v.RY+" triggers "+v.LT+","+v.RT);
    Check(v.LX==100&&v.LY==-100&&v.RX==-100&&v.RY==100&&v.LT>=99&&v.RT>=99,"axes");
    Frame f=new Frame{m=1,d=0,auto=1,face=2};InputDriver driver=new InputDriver();driver.Clear(0);
    driver.Step(f,500,0,0,0,0,v);Check(f.d==2&&f.leftX==100,"auto ps");
    driver.Step(f,590,1,1,-140,20,new Pad());Check(f.d==0&&f.mouse==1&&f.k==1&&f.mx>0&&f.my>0,"desktop");
    driver.Step(f,615,0,0,0,0,new Pad());Check(f.mouse==1&&f.k==1,"tap persistence");
    driver.Step(f,700,0,0,0,0,new Pad());Check(f.mouse==0&&f.k==0,"release");
    for(int j=0;j<15;j++){int index=1<<j;driver.Step(f,800+j*100,index,0,0,0,new Pad());Check(f.k==index,"key "+j);}
    var x=Gamepads.FromX(new Gamepads.XI{buttons=0x1000|0x200|0x0001,ly=32767,rt=255});
    Check(x.Bits==((1<<0)|(1<<10)|(1<<11))&&x.LY==-100&&x.RT==100,"xinput");
    Console.WriteLine("Auto switch, XInput, 15 key signals, mouse, tap retention and release OK");
   }finally{SDL_CloseJoystick(o);SDL_DetachVirtualJoystick(id);Marshal.FreeHGlobal(name);Marshal.FreeHGlobal(desc);}
   Console.WriteLine("After disconnect, connected="+(g.Read(2500,true).Type!=0));
  }
  return 0;
 }
}
}
