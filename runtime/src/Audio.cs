// All operations on a shared WASAPI stream, including release, use the owning STA.
// There is no audio file, playback path, network audio, or speech recognizer.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;

namespace GameDesk {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class EndpointFactory {}
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
 internal interface IDevices {
  void EnumAudioEndpoints(int flow,uint mask,out IDeviceList endpoints);
  void GetDefaultAudioEndpoint(int flow,int role,out IDevice endpoint);
  void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
 internal interface IDeviceList {
  void GetCount(out uint n);
  void Item(uint index,out IDevice endpoint);
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("D666063F-1587-4E43-81F1-B948E807363F")]
 internal interface IDevice {
  void Activate(ref Guid iid,int context,IntPtr init,[MarshalAs(UnmanagedType.IUnknown)] out object result);
  void OpenPropertyStore(uint mode,out IAudioProps properties);
  void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
  void GetState(out uint state);
 }
 [StructLayout(LayoutKind.Sequential)]internal struct AudioKey {internal Guid format;internal uint property;}
 [StructLayout(LayoutKind.Explicit,Size=24)]internal struct AudioValue {
  [FieldOffset(0)]internal ushort type;
  [FieldOffset(8)]internal IntPtr text;
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
 internal interface IAudioProps {
  void Unused0(); void Unused1();
  void GetValue(ref AudioKey key,out AudioValue value);
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
 internal interface IMuteState {
  void Slot0();void Slot1();void Slot2();void Slot3();void Slot4();void Slot5();
  void GetMasterVolumeLevelScalar(out float v);
  void Slot7();void Slot8();void Slot9();void Slot10();void Slot11();
  void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")]
 internal interface IAudioStream {
  void Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
  void BufferSizeSlot();void LatencySlot();void PaddingSlot();void FormatSlot();
  void GetMixFormat(out IntPtr format);
  void PeriodSlot();
  void Start();
  void Stop();
  void ResetSlot();void EventSlot();
  void GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object result);
 }
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317")]
 internal interface IAudioPackets {
  [PreserveSig]int GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr timestamp);
  void ReleaseBuffer(uint readFrames);
  void GetNextPacketSize(out uint frames);
 }

 internal sealed class MicDevice {
  internal readonly string Name,Code,Endpoint;
  internal readonly bool Default;
  internal MicDevice(string id,string label,bool preferred){
   Endpoint=id;Name=label;Default=preferred;
   using(var sha=SHA256.Create()){
    var hash=sha.ComputeHash(Encoding.UTF8.GetBytes(id));
    Code=BitConverter.ToString(hash,0,8).Replace("-","").ToLowerInvariant();
   }
  }
  [DllImport("ole32.dll")]static extern int PropVariantClear(ref AudioValue value);
  internal static void Drop(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
  static string Label(IDevice d,int index){
   IAudioProps props=null;var value=new AudioValue();
   try{
    d.OpenPropertyStore(0,out props);
    var key=new AudioKey{format=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),property=14};
    props.GetValue(ref key,out value);
    if(value.type==31&&value.text!=IntPtr.Zero){
      string s=Marshal.PtrToStringUni(value.text);
      if(!String.IsNullOrWhiteSpace(s))return s.Length>140?s.Substring(0,140):s;
    }
   }catch(COMException){}finally{PropVariantClear(ref value);Drop(props);}
   return "麦克风 "+(index+1);
  }
  internal static List<MicDevice> List(){
   IDevices api=null;IDeviceList all=null;IDevice preferred=null;
   var result=new List<MicDevice>();
   try{
    api=(IDevices)new EndpointFactory();string def="";
    try{api.GetDefaultAudioEndpoint(1,1,out preferred);preferred.GetId(out def);}catch(COMException){}
    api.EnumAudioEndpoints(1,1,out all);
    uint n;all.GetCount(out n);
    for(uint i=0;i<Math.Min(n,64u);i++){
     IDevice d=null;
     try{
      all.Item(i,out d);string id;d.GetId(out id);
      result.Add(new MicDevice(id,Label(d,result.Count),id==def));
     }catch(COMException){}finally{Drop(d);}
    }
   }finally{Drop(preferred);Drop(all);Drop(api);}
   return result;
  }
  internal static string Describe(List<MicDevice> devices){
   var b=new StringBuilder("[");
   foreach(var d in devices){
    if(b.Length>1)b.Append(',');
    b.Append("[\"").Append(d.Code).Append("\",\"");
    foreach(char c in d.Name){
     if(c<' '||c=='\\'||c=='"'||c=='<'||c=='>'||c=='&')b.Append("\\u").Append(((int)c).ToString("x4"));
     else b.Append(c);
    }
    b.Append("\",").Append(d.Default?1:0).Append("]");
   }
   return b.Append(']').ToString();
  }
 }
 // Remove DC for each channel. The loudest channel avoids a silent stereo partner
 // attenuating a single-channel microphone, without summing phase-inverted signals.
 internal sealed class Rms {
  internal readonly int Channels,Bits,Rate,Block;
  internal readonly bool Float;
  readonly double[] mix,power;
  internal Rms(int channels,int bits,int rate,int stride,bool fp){
    if(channels<1||channels>32||rate<8000||rate>384000||stride!=channels*(bits/8)||
      (fp?bits!=32:bits!=16&&bits!=24&&bits!=32))throw new NotSupportedException("麦克风格式");
    Channels=channels;Bits=bits;Rate=rate;Block=stride;Float=fp;
    mix=new double[channels];power=new double[channels];
  }
  internal static Rms FromFormat(IntPtr fmt){
    int tag=(ushort)Marshal.ReadInt16(fmt,0),ch=(ushort)Marshal.ReadInt16(fmt,2);
    int rate=Marshal.ReadInt32(fmt,4),block=(ushort)Marshal.ReadInt16(fmt,12),bits=(ushort)Marshal.ReadInt16(fmt,14);
    if(tag==65534 && (ushort)Marshal.ReadInt16(fmt,16)>=22){
     Guid format=(Guid)Marshal.PtrToStructure(IntPtr.Add(fmt,24),typeof(Guid));
     if(format==new Guid("00000003-0000-0010-8000-00aa00389b71"))tag=3;
     if(format==new Guid("00000001-0000-0010-8000-00aa00389b71"))tag=1;
    }
    if(tag!=1&&tag!=3)throw new NotSupportedException("音频编码");
    return new Rms(ch,bits,rate,block,tag==3);
  }
  // Read in place from the current Windows packet. Only sum and sum-of-squares
  // live for the duration of this call. No PCM is copied into a managed array.
  internal unsafe double Db(IntPtr input,int frames){
   if(input==IntPtr.Zero||frames<=0)return -90;
   if(frames>Rate)throw new InvalidOperationException();
   byte* p=(byte*)input;int step=Bits/8;
   for(int k=0;k<frames;k++)for(int j=0;j<Channels;j++,p+=step){
     double x;
     if(Float){x=*(float*)p;if(double.IsNaN(x)||double.IsInfinity(x))x=0;x=Math.Max(-1,Math.Min(1,x));}
     else if(Bits==16)x=(*(short*)p)/32768.0;
     else if(Bits==24)x=((p[0]<<8)|(p[1]<<16)|(p[2]<<24))/2147483648.0;
     else x=(*(int*)p)/2147483648.0;
     mix[j]+=x;power[j]+=x*x;
   }
   double best=0;
   for(int c=0;c<Channels;c++){
     double mean=mix[c]/frames;
     best=Math.Max(best,power[c]/frames-mean*mean);
     mix[c]=power[c]=0;
   }
   return Math.Max(-90,10*Math.Log10(Math.Max(1e-9,best)));
  }
 }
 internal sealed class VoiceStream:IDisposable {
  IAudioStream stream;IAudioPackets packets;IMuteState mute;IDevice device;
  bool started,muteFlag;
  internal long LastPacket,NextMuteCheck;
  internal readonly string BoundId;
  readonly Rms format;
#if CHECK
  internal VoiceStream(IAudioPackets generator,IMuteState state,Rms layout){
    packets=generator;mute=state;format=layout;BoundId="test";
  }
#endif
  internal VoiceStream(MicDevice selected,long now){
    IDevices api=null;IntPtr fmt=IntPtr.Zero;
    try{
     api=(IDevices)new EndpointFactory();api.GetDevice(selected.Endpoint,out device);
     uint state;device.GetState(out state);if(state!=1)throw new InvalidOperationException();
     BoundId=selected.Code;object obj;
     var type=typeof(IAudioStream).GUID;
     device.Activate(ref type,23,IntPtr.Zero,out obj);stream=(IAudioStream)obj;
     stream.GetMixFormat(out fmt);format=Rms.FromFormat(fmt);
     // A 100 ms ring buffer in shared mode. Never change the endpoint, mixer,
     // system mute state or volume, and never take exclusive use away from OBS.
     stream.Initialize(0,0,1000000,0,fmt,IntPtr.Zero);
     type=typeof(IAudioPackets).GUID;
     stream.GetService(ref type,out obj);packets=(IAudioPackets)obj;
     try{
       type=typeof(IMuteState).GUID;
       device.Activate(ref type,23,IntPtr.Zero,out obj);mute=(IMuteState)obj;
     }catch(COMException){mute=null;}
     stream.Start();started=true;LastPacket=now;
    }catch{Dispose();throw;}
    finally{if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);MicDevice.Drop(api);}
  }
  internal bool Pull(long now,Envelope env,int sensitivity){
    if(now>=NextMuteCheck){
     NextMuteCheck=now+120;
     if(mute!=null){bool flag;float gain;mute.GetMute(out flag);mute.GetMasterVolumeLevelScalar(out gain);muteFlag=flag||gain<.0001;}
    }
    for(int count=0;count<28;count++){
     uint frames,flags;IntPtr data;
     packets.GetNextPacketSize(out frames);if(frames==0)break;
     int hr=packets.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
     if(hr<0)Marshal.ThrowExceptionForHR(hr);
     if(frames==0)break;
     try{
      double db=muteFlag||(flags&2u)!=0?-90:format.Db(data,checked((int)frames));
      env.Feed(db,frames*1000.0/format.Rate,sensitivity);LastPacket=now;
     }finally{packets.ReleaseBuffer(frames);}
    }
    if(now-LastPacket>150||muteFlag)env.Reset();
    if(now-LastPacket>3200)throw new TimeoutException();
    return !muteFlag;
  }
  public void Dispose(){
   if(started&&stream!=null)try{stream.Stop();}catch(COMException){}
   started=false;MicDevice.Drop(packets);packets=null;MicDevice.Drop(mute);mute=null;
   MicDevice.Drop(stream);stream=null;MicDevice.Drop(device);device=null;
  }
 }
}
