// These tests construct ordinary packets in local memory. They never register a
// device, request user input, post a window message, or send anything to a game.
using System;
using System.Runtime.InteropServices;
namespace GameDesk {
 class TestDesktop{
  static void Require(bool v,string what){if(!v)throw new InvalidOperationException(what);}
  static void Sample(DeskControls p,long now,int keys,int buttons,int mx,int my,int pk=0,int pb=0){
   int a,b,x,y;p.Sample(now,pk,pb,out a,out b,out x,out y);
   Require(a==keys&&b==buttons&&x==mx&&y==my,"expected "+keys+" "+buttons+" "+mx+" "+my+", got "+a+" "+b+" "+x+" "+y);
  }
  static void Key(DeskControls p,int h,int vk,bool up,long now,int code=0,int extra=0){
   var buf=Marshal.AllocHGlobal(128);
   try{
    Marshal.WriteInt32(buf,0,1);Marshal.WriteInt16(buf,h,(short)code);
    Marshal.WriteInt16(buf,h+2,(short)(extra+(up?1:0)));Marshal.WriteInt16(buf,h+6,(short)vk);
    p.Packet(buf,(uint)(h+16),(uint)h,now);
   }finally{Marshal.FreeHGlobal(buf);}
  }
  static void Mouse(DeskControls p,int h,int flags,int b,int dx,int dy,long now){
   var buf=Marshal.AllocHGlobal(128);
   try{
    Marshal.WriteInt32(buf,0,0);Marshal.WriteInt16(buf,h,(short)flags);Marshal.WriteInt16(buf,h+4,(short)b);
    Marshal.WriteInt32(buf,h+12,dx);Marshal.WriteInt32(buf,h+16,dy);
    p.Packet(buf,(uint)(h+24),(uint)h,now);
   }finally{Marshal.FreeHGlobal(buf);}
  }
  static void Probe(){
   IntPtr home=new IntPtr(10),other=new IntPtr(11),switcher=new IntPtr(12);
   for(int expected=0;expected<8;expected++){
    var check=new DeskCheck();
    check.Start(5,home);check.Update(200,home,0x40,1,3,3);
    check.Update(300,switcher,0x40,1,3,3);check.Update(420,other,0x40,1,3,3);
    check.Update(700,other,0x40,1,3,3);Require(check.Phase==1&&check.Signals==0,"ignore initiating click and focus transition");
    check.Update(1200,other,expected&1,expected&4,0,expected&2);
    check.Update(1210,home,1,1,55,55);
    Require(check.Phase==3&&check.Signals==expected,"frozen before desktop input "+expected);
    check.Reset();Require(check.Phase==0&&check.Signals==0,"clear");
    check.Start(5,home);check.Update(30500,home,1,1,3,3);Require(check.Phase==4&&check.Signals==0,"time out with no focus switch");
    check.Start(5,home);check.Update(505,other,0,0,0,0);check.Update(1555,other,1,0,0,0);
    check.Update(20506,other,1,2,345,6);Require(check.Phase==3&&check.Signals==1,"time out with partial results");
   }
   Console.WriteLine("All 8 focus-test combinations, timeouts, late input and release OK.");
  }
  static void Feed(int h){
   var p=new DeskControls();
   foreach(int key in DeskControls.Keys){
    int mask=1<<Array.IndexOf(DeskControls.Keys,key);
    Key(p,h,key,false,10);Sample(p,11,mask,0,0,0);Sample(p,1500,mask,0,0,0);
    Key(p,h,key,true,1501);Sample(p,1510,0,0,0,0);
    Key(p,h,key,false,1600);Key(p,h,key,true,1601);
    Sample(p,1610,mask,0,0,0);Sample(p,1620,0,0,0,0);
   }
   for(int vk=0;vk<=255;vk++){
    if(Array.IndexOf(DeskControls.Keys,vk)>=0||(vk>=0xa0&&vk<=0xa3))continue;
    Key(p,h,vk,false,0);Sample(p,5,0,0,0,0);
   }
   Key(p,h,0x10,false,10,42);Key(p,h,0x10,false,11,54);Sample(p,18,512,0,0,0);
   Key(p,h,0x10,true,19,42);Sample(p,20,512,0,0,0);
   Key(p,h,0x10,true,21,54);Sample(p,22,0,0,0,0);
   Key(p,h,0x11,false,30,29,2);Key(p,h,0x11,false,31,29);Sample(p,32,1024,0,0,0);
   Key(p,h,0x11,true,33,29,2);Sample(p,34,1024,0,0,0);
   Key(p,h,0x11,true,35,29);Sample(p,36,0,0,0,0);
   for(int i=0;i<3;i++){
    Mouse(p,h,0,1<<(2*i),13,-17,200);
    Sample(p,201,0,1<<i,13,-17);Sample(p,202,0,1<<i,0,0);
    Mouse(p,h,0,2<<(2*i),0,0,210);Sample(p,211,0,0,0,0);
    Mouse(p,h,0,3<<(2*i),0,0,220);Sample(p,230,0,1<<i,0,0);
    Sample(p,240,0,0,0,0);
   }
   Mouse(p,h,1,0x400,48532,40015,250);Sample(p,260,0,4,0,0);
   Mouse(p,h,0,0,7,18,270);Mouse(p,h,0,0,5,-4,271);
   Sample(p,280,0x1,2,12,14,1,2);
   Key(p,h,0x57,false,300);Mouse(p,h,0,5,0,0,300);Sample(p,303,3,3,0,0,2,2);
   Sample(p,15305,0,0,0,0);
   Key(p,h,0x57,false,16000);Mouse(p,h,0,1,20,-50,16000);p.Clear();Sample(p,16001,0,0,0,0);
   p.Packet(IntPtr.Zero,42,(uint)h,1);p.Packet(IntPtr.Zero,uint.MaxValue,(uint)h,2);
   for(int i=0;i<8000;i++)p.Mouse(0,0,1,-1,i/8);
   Sample(p,1000,0,0,5000,-5000);Sample(p,1010,0,0,0,0);
   Console.WriteLine("Header "+h+": 15 controls, ignored keys, modifiers, short taps, simultaneous keys, relative movement, mouse up/down, wheel, high rate and fallback OK.");
  }
  public static int Main(){
   try{Feed(24);Feed(16);Probe();return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
 }
}
