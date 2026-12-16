using System;
namespace GameDesk {
 // An explicit, one-shot estimate based on the time spent at each level.
 // Discard the first 400 ms, then use an upper percentile, not a peak, so a
 // single click cannot set the threshold. No sound or ordered samples are kept.
 internal sealed class Ambient {
  readonly double[] histogram=new double[91];
  double elapsed,total;
  internal int State{get;private set;} // 1 running, 2 success, -1 silent, -2 loud
  internal int Result{get;private set;}
  internal void Clear(){Array.Clear(histogram,0,histogram.Length);elapsed=total=0;State=0;}
  internal void Begin(){Clear();State=1;}
  internal void Observe(double db,double dt){
   if(State!=1)return;
   elapsed+=dt;
   if(elapsed<=400)return;
   double span=Math.Min(elapsed-400,dt);
   int i=(int)Math.Round(90+Math.Max(-90,Math.Min(0,db)));
   histogram[i]+=span;total+=span;
   if(total<1999.95)return;
   double sum=0;int q=0;
   for(;q<90;q++){sum+=histogram[q];if(sum>=total*.85)break;}
   int floor=q-90;
   Clear();
   if(floor<=-85)State=-1;
   else if(floor> -34)State=-2;
   else{
     Result=Math.Max(0,Math.Min(78,(int)Math.Round((-26-(floor+8))/.36)));
     State=2;
   }
  }
 }
 internal sealed class Envelope{
  internal readonly Ambient Room=new Ambient();
  double volume,mouth,above,quiet;
  bool voiced;
  internal int Level{get{return (int)Math.Round(volume*100);}}
  internal int Open{get{return (int)Math.Round(mouth*100);}}
  internal static double Gate(int sensitivity){return -26-.36*Math.Max(0,Math.Min(100,sensitivity));}
  internal void Reset(){volume=mouth=above=quiet=0;voiced=false;Room.Clear();}
  static double Unit(double x){return Math.Max(0,Math.Min(1,x));}
  internal void Feed(double db,double duration,int sensitivity){
   if(Double.IsInfinity(db)||Double.IsNaN(db))db=-90;
   double threshold=Gate(sensitivity);
   double dt=Math.Max(.05,Math.Min(duration,100));
   double meter=Unit((db+72)/72);
   volume+=(meter-volume)*(1-Math.Exp(-dt/(meter>volume?13:100)));
   if(Room.State==1){
    Room.Observe(db,dt);
    mouth=above=quiet=0;voiced=false;
    return;
   }
   // Short impulse rejection and a 4 dB closing margin prevent key clicks and
   // constant ventilation noise from making the mouth flutter around silence.
   if(!voiced){
    above=db>threshold?above+dt:0;
    if(above>=19){voiced=true;quiet=0;}
   }else{
    quiet=db<threshold-4?quiet+dt:0;
    if(quiet>=48){voiced=false;above=0;}
   }
   double target=voiced?.205+.795*Unit((db-threshold+3)/32):0;
   mouth+=(target-mouth)*(1-Math.Exp(-dt/(target>mouth?15:voiced?35:39)));
   if(mouth<.015)mouth=0;
   if(volume<.005)volume=0;
  }
 }
}
