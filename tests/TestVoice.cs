// Offline, generated waveforms only. No device or audio stream is opened.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace GameDesk {
 class TestVoice {
  static void Verify(bool ok,string what){if(!ok)throw new InvalidOperationException(what);}
  static unsafe double Level(int hz,int bits,int channels,bool fp,bool extended){
   IntPtr fmt=Marshal.AllocHGlobal(40);
   try{
    ushort type=(ushort)(fp?3:1);
    Marshal.WriteInt16(fmt,0,(short)(extended? -2:(int)type));
    Marshal.WriteInt16(fmt,2,(short)channels);Marshal.WriteInt32(fmt,4,hz);
    Marshal.WriteInt16(fmt,12,(short)(channels*bits/8));Marshal.WriteInt16(fmt,14,(short)bits);Marshal.WriteInt16(fmt,16,22);
    var g=new Guid((fp?"00000003":"00000001")+"-0000-0010-8000-00aa00389b71").ToByteArray();
    Marshal.Copy(g,0,IntPtr.Add(fmt,24),16);
    var p=Rms.FromFormat(fmt);int n=hz/100;
    var block=new byte[n*p.Block];
    for(int j=0;j<n;j++){
     double t=j/(double)hz,val=.2*Math.Sin(2*Math.PI*600*t)+.05;
     int i=j*p.Block+(channels-1)*bits/8;
     if(fp)Buffer.BlockCopy(BitConverter.GetBytes((float)val),0,block,i,4);
     else {
      int sample=(int)Math.Round(val*Math.Pow(2,bits-1));
      for(int b=0;b<bits/8;b++)block[i+b]=(byte)(sample>>(b*8));
     }
    }
    fixed(byte* bp=block){
     double measured=p.Db((IntPtr)bp,n);
     Array.Clear(block,0,block.Length);
     Verify(p.Db((IntPtr)bp,n)==-90,"release of stale samples");
     return measured;
    }
   }finally{Marshal.FreeHGlobal(fmt);}
  }
  [STAThread] public static int Main(){
   try{
    int tests=0;
    foreach(int hz in new[]{16000,44100,48000,96000})foreach(int ch in new[]{1,2,4})foreach(bool ext in new[]{false,true})
     foreach(int format in new[]{16,24,32,-32}){
       var db=Level(hz,Math.Abs(format),ch,format<0,ext);
       Verify(Math.Abs(db+16.9897)<.015,"level "+db);tests++;
     }
    Console.WriteLine(tests+" audio format/channel/RMS tests passed");
    var e=new Envelope();
    for(int i=0;i<100;i++)e.Feed(-60,10,52);
    Verify(e.Open==0,"silence");
    e.Feed(-15,10,52);
    Verify(e.Open==0,"ignore single 10ms spike");
    e.Feed(-60,10,52);
    for(int i=0;i<7;i++)e.Feed(-38,10,52);int quiet=e.Open;
    for(int i=0;i<8;i++)e.Feed(-21,10,52);int loud=e.Open;
    Verify(quiet>=30&&loud>quiet&&loud>=77,"dynamics");
    int decay=0;while(e.Open>0&&decay<500){e.Feed(-90,10,52);decay+=10;}
    Verify(decay<=230,"release delay");
    Console.WriteLine("Gate, noise rejection, quiet "+quiet+"%, loud "+loud+"%, release "+decay+"ms");
    e.Reset();for(int i=0;i<8;i++)e.Feed(-50,10,20);
    Verify(e.Open==0,"lower sensitivity");for(int i=0;i<8;i++)e.Feed(-50,10,95);
    Verify(e.Open>0,"higher sensitivity");
    foreach(int noise in new[]{-90,-76,-58,-54,-47,-39,-26}){
     e.Reset();e.Room.Begin();
     for(int i=0;i<240;i++){
       e.Feed(i<38||i==150?-17:noise,10,52);
       Verify(e.Open==0,"mute during noise calibration");
     }
     int status=noise<=-85?-1:noise> -34?-2:2;
     Verify(e.Room.State==status,"ambient state for "+noise);
     if(status==2)Verify(Math.Abs(Envelope.Gate(e.Room.Result)-Math.Max(-54.08,noise+8))<.2,"ambient result");
    }
    e.Reset();Verify(e.Room.State==0,"cancel calibration");
    Console.WriteLine("7 ambient levels, saturation, quiet, mouse click rejection and calibration cancellation OK");
    var v=new Voice(true);v.Start(0,false);v.Tick(500,false,false);v.Tick(1100,false,false);
    Verify(v.Status==0&&v.Open==0,"close when all clients leave");
    v.Start(2000,true);
    List<int> q=new List<int>();
    for(int ms=2000;ms<6300;ms+=10){
      v.Tick(ms,true,true);q.Add(v.Open);Verify(v.Open>=0&&v.Open<=100,"bounded output");
    }
    Verify(v.Status==0&&v.Open==0,"demo ends");
    Verify(q.Exists(x=>x>20)&&q[q.Count-1]==0,"speaking then silence");
    Console.WriteLine("Sensitivity, cut-off on disconnect, and simulated speaking OK");return 0;
   }catch(Exception e){Console.WriteLine(e);return 1;}
  }
 }
}
