// A self-limiting local integration test. The host is in preview mode,
// with no user input and no tray, browser launch, preferences or on-disk state.
using System;
using System.Threading;
using System.Windows.Forms;
using System.Text;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace GameDesk {
 static class TestPanel {
  static volatile int code=1;
  static JavaScriptSerializer json=new JavaScriptSerializer();
  static Dictionary<string,object> Next(StreamReader reader,Func<Dictionary<string,object>,bool> expect){
   for(int i=0;i<500;i++){
    string s=reader.ReadLine();if(s==null)throw new Exception("EOF");
    if(!s.StartsWith("data: "))continue;
    var row=json.Deserialize<Dictionary<string,object>>(s.Substring(6));
    if(row.ContainsKey("d")&&expect(row))return row;
   }
   throw new Exception("No matching frame");
  }
  static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
  static string Api(string name,bool post=false){
   using(var w=new WebClient()){
    w.Proxy=null;w.Encoding=Encoding.UTF8;
    if(post){w.Headers.Add("Origin",Bridge.Home);w.Headers.Add("X-Avatar-Control","panel");return w.UploadString(Bridge.Home+"/set/"+name,"POST","");}
    return w.DownloadString(Bridge.Home+name);
   }
  }
  static void Test(){
   try{
    ServicePointManager.DefaultConnectionLimit=10;
    Check(Api("/health")=="GameDesk/1","health");
    var profiles=json.Deserialize<object[][]>(Api("/profiles.json"));
    Check(profiles.Length>0 && (int)profiles[0][2]==0,"profiles");
    string pointer=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Live2D","entry.txt");
    string first=File.Exists(pointer)?File.ReadAllText(pointer).Trim():"Avatar";
    Check((string)profiles[0][0]==first,"default project");
    foreach(var row in profiles){
     if((int)row[2]!=0)continue;
     string id=(string)row[0],stem="/model/"+id;
     Check(Api(stem+".model3.json").Contains(id+".moc3"),"model references");
     Check(Api(stem+".cdi3.json").Contains("ParamDevice"),"controls");
     using(var client=new WebClient{Proxy=null}){
       var moc=client.DownloadData(Bridge.Home+stem+".moc3");
       var tex=client.DownloadData(Bridge.Home+stem+".2048.png");
       Check(Encoding.ASCII.GetString(moc,0,4)=="MOC3"&&tex[0]==137,"model resources");
     }
    }
    Check(Api("/").Contains("id=\"actor\"")&&Api("/stage").Contains("class=\"output\""),"HTML resources");
    Check(Api("/avatar.js").Length>10000&&Api("/ui.css").Length>1500,"UI bundle");
    Console.WriteLine("Assets OK. Profiles: "+profiles.Length);
    using(var v=new WebClient{Proxy=null})using(var a=new WebClient{Proxy=null})
    using(var scene=new StreamReader(v.OpenRead(Bridge.Home+"/events?v=2")))
    using(var screen=new StreamReader(a.OpenRead(Bridge.Home+"/monitor"))){
      Func<Dictionary<string,object>,bool> initial=x=>(int)x["stages"]==1&&(int)x["m"]==0&&(int)x["test"]==1&&(int)x["mic"]==0&&(string)x["actor"]==first;
      Next(scene,initial); Next(screen,initial);
      using(var legacy=new WebClient{Proxy=null})
      using(var prior=new StreamReader(legacy.OpenRead(Bridge.Home+"/events"))){
        Next(screen,x=>(int)x["legacy"]==1&&(int)x["stages"]==2);
      }
      Next(screen,x=>(int)x["legacy"]==0&&(int)x["stages"]==1);
      Console.WriteLine("Legacy source identification and refresh OK.");
      foreach(var row in profiles){
       if((int)row[2]!=0)continue;
       Api("profile-"+row[0],true);
       Func<Dictionary<string,object>,bool> actor=x=>(string)x["actor"]==(string)row[0];
       Next(scene,actor);Next(screen,actor);
       foreach(var pair in new[]{"xbox 1 0","demo 1 2","ps 2 2","keyboard 0 2","book 3 0","keyboard 0 0","live 0 1","pause 0 0"}){
        var p=pair.Split(' ');Api(p[0],true);
        Func<Dictionary<string,object>,bool> match=x=>actor(x)&&(int)x["d"]==int.Parse(p[1])&&(int)x["m"]==int.Parse(p[2])&&(int)x["k"]==0&&(int)x["mouse"]==0;
        Next(scene,match);Next(screen,match);
       }
       Console.WriteLine(row[0]+": 8 simultaneous panel / output mode switches OK.");
      }
      Api("profile-"+first,true);
      Api("keyboard",true);Api("live",true);Api("desk-check",true);
      Next(screen,x=>(int)x["check"]==1&&(int)x["received"]==0);
      var clean=Next(scene,x=>(int)x["m"]==1);
      Check(!clean.ContainsKey("check")&&!clean.ContainsKey("registered")&&!clean.ContainsKey("received"),"desk check is local");
      Api("desk-end",true);Next(screen,x=>(int)x["check"]==0);
      Api("desk-check",true);Api("pause",true);Next(screen,x=>(int)x["m"]==0&&(int)x["check"]==0);
      Console.WriteLine("Panel-only focus test, cancel and pause OK.");
      Api("clean",true);Next(scene,x=>(int)x["hud"]==0);
      Api("hud",true);Next(scene,x=>(int)x["hud"]==1);
      Console.WriteLine("Output toggles OK.");
      Api("mic-scan",true);
      Api("gain-68",true);Next(screen,x=>(int)x["gain"]==68);
      Console.WriteLine("Input names available (no PCM capture): "+json.Deserialize<object[][]>(Api("/microphones.json")).Length);
      Api("mic-on",true);
      var audible=Next(scene,x=>(int)x["mic"]==1&&(int)x["voice"]>=16);
      Check(!audible.ContainsKey("input")&&!audible.ContainsKey("level"),"public state");
      Next(screen,x=>(int)x["mic"]==1&&(int)x["level"]>10);
      Api("mic-calibrate",true);
      Next(screen,x=>(int)x["cal"]==1&&(int)x["voice"]==0);
      Api("mic-calibrate",true);Next(screen,x=>(int)x["cal"]==0&&(int)x["gain"]==68);
      Api("mic-calibrate",true);
      Next(screen,x=>(int)x["cal"]==2&&(int)x["gain"]==56);
      Check(!audible.ContainsKey("cal")&&!audible.ContainsKey("gain")&&!audible.ContainsKey("legacy"),"panel-only controls");
      Console.WriteLine("Calibrate, cancel and keep settings, then complete OK.");
      Api("live",true);Next(scene,x=>(int)x["m"]==1&&(int)x["mic"]==1);
      Api("book",true);Next(scene,x=>(int)x["mic"]==0&&(int)x["voice"]==0&&(int)x["d"]==3);
      Api("mic-on",true);Next(scene,x=>(int)x["mic"]==1&&(int)x["d"]==3);
      Api("pause",true);Next(scene,x=>(int)x["mic"]==0&&(int)x["voice"]==0);
      Api("keyboard",true);
      Console.WriteLine("Voice, game, reading, pause, data minimization OK.");
      foreach(var row in profiles){
       if((int)row[2]!=1)continue;
       string id=(string)row[0];
       Api("mic-on",true);Next(scene,x=>(int)x["mic"]==1);
       Api("profile-"+id,true);Next(scene,x=>(string)x["actor"]==id&&(int)x["mic"]==0&&(int)x["m"]==0&&(int)x["voice"]==0);
       Api("live",true);Api("mic-on",true);
       foreach(int k in new[]{1,0}){
        Api("still-"+k,true);
        Next(scene,x=>(string)x["actor"]==id&&(int)x["sheet"]==k&&(int)x["mic"]==0&&(int)x["m"]==0);
        using(var w=new WebClient{Proxy=null}){
         var bytes=w.DownloadData(Bridge.Home+"/stills/"+id+"/"+k+".png");
         Check(bytes.Length>100000&&bytes[0]==137,"static PNG");
        }
       }
       Api("profile-"+first,true);Next(scene,x=>(string)x["actor"]==first&&(int)x["sheet"]==-1&&(int)x["mic"]==0);
       Console.WriteLine(id+": independent still files, no live inputs OK");
      }
      Api("gain-52",true);Api("mic-try",true);
      Next(scene,x=>(int)x["mic"]==3&&(int)x["voice"]>=17);
      Next(scene,x=>(int)x["mic"]==0&&(int)x["voice"]==0);
      Console.WriteLine("4 second preview & auto stop OK.");
    }
    code=0;
   }catch(Exception ex){Console.WriteLine(ex);code=1;}
  }
  [STAThread] public static int Main(string[] args){
   bool inspect=args.Length==1 && args[0]=="--inspect";
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var host=new TrayHost(true))using(var timeout=new System.Windows.Forms.Timer())using(var idle=new System.Windows.Forms.Timer()){
     timeout.Interval=inspect?240000:25000;timeout.Tick+=delegate{host.ExitThread();};timeout.Start();
     var t=new Thread(Test){IsBackground=true};t.Start();
     idle.Interval=80;idle.Tick+=delegate{if(!t.IsAlive){idle.Stop();if(!inspect||code!=0)host.ExitThread();else Console.WriteLine("Private QA open for up to 240s");}};idle.Start();
     Application.Run(host);
   }
   return code;
  }
 }
}
