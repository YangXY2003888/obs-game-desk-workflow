// These are animation channels. No text translation, scans of other windows,
// hooks, injection, or input history. Only the 15 controls on the drawing exist.
using System;
using System.Runtime.InteropServices;
namespace GameDesk {
 internal sealed class DeskControls {
  internal static readonly int[] Keys={0x57,0x41,0x53,0x44,0x51,0x45,0x52,0x46,0x20,0x10,0x11,0x31,0x32,0x33,0x34};
  int heldKeys,tapKeys,heldMouse,tapMouse,shift,ctrl,x,y;
  // A missed release must not leave a streaming overlay stuck permanently.
  // These timers only apply to controls currently held, never to a key sequence.
  readonly long[] until=new long[18];
  internal void Clear(){
    heldKeys=tapKeys=heldMouse=tapMouse=shift=ctrl=x=y=0;
    Array.Clear(until,0,until.Length);
  }
  internal void Key(int key,int make,int flags,long now){
   if(key==0xff||make==0xff)return;
   int slot;
   switch(key){
    case 0xa0:case 0xa1:case 0x10:slot=9;break;
    case 0xa2:case 0xa3:case 0x11:slot=10;break;
    default:slot=Array.IndexOf(Keys,key);if(slot<0)return;break;
   }
   bool down=(flags&1)==0;
   if(slot==9){
    int side=(key==0xa1||make==0x36)?2:1;
    shift=down?shift|side:shift&~side;down=shift!=0;
   }
   if(slot==10){
    int side=(key==0xa3||(flags&2)!=0)?2:1;
    ctrl=down?ctrl|side:ctrl&~side;down=ctrl!=0;
   }
   int bit=1<<slot;
   if(down){heldKeys|=bit;tapKeys|=bit;until[slot]=now+15000;}
   else{heldKeys&=~bit;until[slot]=0;}
  }
  internal void Mouse(int flags,int buttons,int dx,int dy,long now){
   // MOUSE_MOVE_ABSOLUTE is a position, not a movement. Never treat it as a delta.
   if((flags&1)==0){
    x=Math.Max(-5000,Math.Min(5000,x+Math.Max(-200,Math.Min(200,dx))));
    y=Math.Max(-5000,Math.Min(5000,y+Math.Max(-200,Math.Min(200,dy))));
   }
   if(buttons==0)return;
   for(int i=0;i<3;i++){
    int down=1<<(2*i),bit=1<<i;
    if((buttons&down)!=0){heldMouse|=bit;tapMouse|=bit;until[i+15]=now+15000;}
    if((buttons&(down<<1))!=0){heldMouse&=~bit;until[i+15]=0;}
   }
   if((buttons&0x400)!=0)tapMouse|=4;
  }
  // Parse only the known Windows RAWMOUSE / RAWKEYBOARD fields, right on the stack.
  internal void Packet(IntPtr p,uint bytes,uint header,long now){
    if(p==IntPtr.Zero||bytes<header+16||bytes>128||(header!=16&&header!=24))return;
    int kind=Marshal.ReadInt32(p),off=(int)header;
    if(kind==0&&bytes>=header+24){
      Mouse(Marshal.ReadInt16(p,off), (ushort)Marshal.ReadInt16(p,off+4),
         Marshal.ReadInt32(p,off+12),Marshal.ReadInt32(p,off+16),now);
    }else if(kind==1){
      Key((ushort)Marshal.ReadInt16(p,off+6),(ushort)Marshal.ReadInt16(p,off),Marshal.ReadInt16(p,off+2),now);
    }
  }
  internal void Sample(long now,int polledKeys,int polledMouse,out int keys,out int buttons,out int dx,out int dy){
    for(int i=0;i<18;i++){
      if(until[i]==0||now<until[i])continue;
      if(i<15)heldKeys&=~(1<<i);else heldMouse&=~(1<<(i-15));
      if(i==9)shift=0;
      if(i==10)ctrl=0;
      until[i]=0;
    }
    keys=(polledKeys|tapKeys|heldKeys)&0x7fff;
    buttons=(polledMouse|tapMouse|heldMouse)&7;
    dx=x;dy=y;
    x=y=tapKeys=tapMouse=0;
  }
 }
 // Optional focus test, entirely local. Only the three yes/no answers are ever
 // returned to the control panel. It never requests a window title or process ID.
 internal sealed class DeskCheck {
   // 0 hidden, 1 waiting, 2 checking, 3 results, 4 timed out
   internal int Phase{get;private set;}
   internal int Signals{get;private set;}
   long begin,entered;
   IntPtr panel,other;
   internal void Reset(){Phase=Signals=0;panel=other=IntPtr.Zero;}
   internal void Start(long now,IntPtr current){
    Reset();if(current==IntPtr.Zero){Phase=4;return;}
    panel=current;begin=now;Phase=1;
   }
   void Finish(int result){Phase=result;panel=other=IntPtr.Zero;}
   internal void Update(long now,IntPtr current,int keys,int clicks,int dx,int dy){
    if(Phase==1){
      if(now-begin>=30000){Finish(4);return;}
      if(current==IntPtr.Zero||current==panel){other=IntPtr.Zero;return;}
      if(current!=other){other=current;entered=now;return;}
      if(now-entered<650)return;
      Phase=2;
    }
    if(Phase!=2)return;
    if(now-entered>=20000||current!=other){Finish(3);return;}
    if((keys&0x7fff)!=0)Signals|=1;
    if(dx!=0||dy!=0)Signals|=2;
    if((clicks&7)!=0)Signals|=4;
    if(Signals==7)Finish(3);
   }
 }
}
