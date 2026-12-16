using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace GameDesk {
 // A signed status is separate from level. A silent mic is still connected.
 // 0 off, 1 on, 2 muted, 3 visual test. A negative state never holds a device.
 internal sealed class Voice:IDisposable{
  readonly bool testing;
  readonly Envelope env=new Envelope();
  VoiceStream stream;
  List<MicDevice> endpoints=new List<MicDevice>();
  internal int Status{get;private set;}
  internal int Level{get{return env.Level;}}
  internal int Open{get{return env.Open;}}
  internal int Revision{get;private set;}
  internal string DeviceJSON{get;private set;}
  internal string Selected="default";
  internal int Sensitivity=52;
  internal int Calibration{get{return env.Room.State;}}
  long dismissAt;
  internal void Calibrate(){
   if(Status!=1)return;
   if(Calibration==1){env.Room.Clear();return;}
   env.Reset();env.Room.Begin();dismissAt=0;
  }
  internal void Adjust(int value){env.Room.Clear();Sensitivity=value;}
  void Result(long now){
   if(Calibration==0||Calibration==1)return;
   if(dismissAt==0){
    if(Calibration==2)Sensitivity=env.Room.Result;
    dismissAt=now+6500;
   }else if(now>=dismissAt)env.Room.Clear();
  }
  internal bool Active{get{return Status>0;}}
  long checkAt=-1,syntheticAt,previous,lastViewer;
  internal Voice(bool preview){testing=preview;DeviceJSON="[]";}
  internal void Refresh(long now,bool force=false){
   if(!force&&now<checkAt)return;checkAt=now+2300;
   try{
    var devices=MicDevice.List();var description=MicDevice.Describe(devices);
    endpoints=devices;
    if(description!=DeviceJSON){DeviceJSON=description;Revision++;}
    if(stream!=null){
     var chosen=Find();
     if(chosen==null||chosen.Code!=stream.BoundId)Stop(-1);
    }
   }catch(Exception){
    if(endpoints.Count>0){endpoints.Clear();DeviceJSON="[]";Revision++;}
    if(stream!=null)Stop(-3);
   }
  }
  MicDevice Find(){return endpoints.Find(d=>Selected=="default"?d.Default:d.Code==Selected);}
  internal void Select(string id,long now){
    if(id==Selected)return;
    // Never redirect an already open input to a new device behind the user's back.
    Stop();Refresh(now,true);
    if(id!="default"&&!endpoints.Exists(d=>d.Code==id)){Status=-1;return;}
    Selected=id;
  }
  internal void Start(long now,bool simulation){
   Stop();
   previous=syntheticAt=lastViewer=now;
   if(simulation){Status=3;return;}
   if(testing){Status=1;return;} // private test builds only use the generated level pattern
   Refresh(now,true);
   var d=Find();if(d==null){Status=-1;return;}
   try{stream=new VoiceStream(d,now);Status=1;}
   catch(UnauthorizedAccessException){Stop(-2);}
   catch(NotSupportedException){Stop(-5);}
   catch(COMException e){
    switch(unchecked((uint)e.ErrorCode)){
      case 0x80070005:Stop(-2);break;
      case 0x88890004:case 0x80070490:Stop(-1);break;
      case 0x8889000A:Stop(-6);break;
      default:Stop(-3);break;
    }
   }catch(Exception){Stop(-3);}
  }
  static readonly double[] syllables={.16,.36,.60,1.08,1.32,1.61,2.11,2.32,2.51,2.79,3.28,3.57};
  static readonly double[] amplitudes={.047,.126,.026,.085,.029,.168,.042,.082,.022,.102,.049,.18};
  internal static double DemoLevel(long ms){
    double t=(ms%4000)/1000.0,x=0;
    for(int i=0;i<syllables.Length;i++){
      double v=(t-syllables[i])/(.047+.012*(i%3));
      x=Math.Max(x,amplitudes[i]*Math.Exp(-v*v));
    }
    return 20*Math.Log10(.0001+x);
  }
  internal void Tick(long now,bool panel,bool viewer){
   if(viewer)lastViewer=now;
   if(!viewer&&Active&&now-lastViewer>=900){Stop();return;}
   if(panel||stream!=null)Refresh(now);
   if(!Active)return;
   if(Status==3||testing){
    if(Status==3&&now-syntheticAt>=4000){Stop();return;}
    long elapsed=now-previous;
    if(elapsed>0)env.Feed(Calibration==1?-54:DemoLevel(now-syntheticAt),elapsed,Sensitivity);
    Result(now);
    previous=now;
    return;
   }
   try{Status=stream.Pull(now,env,Sensitivity)?1:2;Result(now);}
   catch(TimeoutException){Stop(-4);}
   catch(COMException e){Stop(unchecked((uint)e.ErrorCode)==0x80070005?-2:-1);}
   catch(Exception){Stop(-3);}
  }
  internal void Stop(int code=0){
   var s=stream;stream=null;env.Reset();Status=code;
   if(s!=null)try{s.Dispose();}catch(COMException){}
  }
  public void Dispose(){Stop();}
 }
}
