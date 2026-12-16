// A fake packet producer exercises the same consumers as a WASAPI endpoint.
// No real audio client or microphone is created by this test.
using System;
using System.Runtime.InteropServices;
namespace GameDesk {
 class TestAudioPull : IAudioPackets, IMuteState, IDisposable{
   int pending,released;bool muted,silent,bad;float gain=1;
   IntPtr buf=Marshal.AllocHGlobal(480*4);
   TestAudioPull(){
     var samples=new float[480];
     for(int j=0;j<samples.Length;j++)samples[j]=(float)(.2*Math.Sin(2*Math.PI*600*j/48000.0));
     Marshal.Copy(samples,0,buf,samples.Length);
   }
   public void Dispose(){if(buf!=IntPtr.Zero)Marshal.FreeHGlobal(buf);buf=IntPtr.Zero;}
   public void Slot0(){}public void Slot1(){}public void Slot2(){}public void Slot3(){}public void Slot4(){}public void Slot5(){}
   public void Slot7(){}public void Slot8(){}public void Slot9(){}public void Slot10(){}public void Slot11(){}
   public void GetMasterVolumeLevelScalar(out float x){x=gain;}
   public void GetMute(out bool value){value=muted;}
   public void GetNextPacketSize(out uint size){size=pending>0?480u:0;}
   public int GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr pos,IntPtr ts){
    data=silent?IntPtr.Zero:buf;frames=bad?60000u:480u;flags=silent?2u:0u;return 0;
   }
   public void ReleaseBuffer(uint n){pending--;released++;}
   static void Check(bool valid,string msg){if(!valid)throw new InvalidOperationException(msg);}
   [STAThread] public static int Main(){
    try{
     var e=new Envelope();
     using(var mock=new TestAudioPull())using(var stream=new VoiceStream(mock,mock,new Rms(1,32,48000,4,true))){
      mock.pending=8;Check(stream.Pull(1,e,52)&&e.Open>=80&&mock.released==8,"loud");
      mock.silent=true;mock.pending=21;
      Check(stream.Pull(100,e,52)&&e.Open==0&&mock.released==29,"silent flag and buffer release");
      mock.muted=true;mock.silent=false;mock.pending=10;
      Check(!stream.Pull(220,e,52)&&e.Open==0&&mock.released==39,"mute");
      mock.muted=false;mock.gain=0;mock.pending=7;
      Check(!stream.Pull(400,e,52)&&e.Open==0,"gain");
      mock.gain=1;mock.pending=8;
      Check(stream.Pull(550,e,52)&&e.Open>80,"unmuted");
      Check(stream.Pull(760,e,52)&&e.Open==0,"no packets");
      bool timedOut=false;try{stream.Pull(4000,e,52);}catch(TimeoutException){timedOut=true;}
      Check(timedOut,"disconnect");
      mock.bad=true;mock.pending=1;bool rejected=false;
      try{stream.Pull(4001,e,52);}catch(InvalidOperationException){rejected=true;}
      Check(rejected&&mock.pending==0,"release even on invalid frame count");
     }
     Console.WriteLine("Synthetic packet reader: sound, silent flag, volume zero, mute/unmute, timeouts, invalid packet release OK.");
     return 0;
    }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
   }
 }
}
