// Minimal finite, loopback-only web surface. The browser source receives only bounded
// avatar state. No URL maps to arbitrary files. No executable downloads or commands.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
namespace GameDesk {
 internal sealed class Bridge:IDisposable {
#if CHECK
  public const int Port=17694;
  public const string Home="http://127.0.0.1:17694";
#else
  public const int Port=17682;
  public const string Home="http://127.0.0.1:17682";
#endif
  readonly TcpListener listener=new TcpListener(IPAddress.Loopback,Port);
  readonly Dictionary<string,byte[]> files=new Dictionary<string,byte[]>();
  readonly HashSet<TcpClient> open=new HashSet<TcpClient>();
  readonly Dictionary<string,string> cast=new Dictionary<string,string>(StringComparer.Ordinal);
  readonly HashSet<string> stills=new HashSet<string>(StringComparer.Ordinal);
  internal bool IsStill(string id){return stills.Contains(id);}
  volatile string microphones="[]";
  internal void Devices(string json){microphones=json;}
  // A still is served byte-for-byte from a fixed pair of PNGs, with no model,
  // animation data, playback clock, controller binding or audio attachment.
  void LoadStill(string folder){
    if(stills.Count>=10||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
    var slug=Path.GetFileName(folder);
    if(!System.Text.RegularExpressions.Regex.IsMatch(slug,@"\A[A-Za-z][A-Za-z0-9_-]{0,21}\z"))return;
    string id="still-"+slug;
    if(cast.ContainsKey(id)||cast.ContainsKey(slug))return;
    var label=new FileInfo(Path.Combine(folder,"name.txt"));
    if(!label.Exists||label.Length>144||(label.Attributes&FileAttributes.ReparsePoint)!=0)return;
    var name=File.ReadAllText(label.FullName,Encoding.UTF8).Trim();
    if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"\A[\u3400-\u9fffA-Za-z0-9 _·-]{1,20}\z"))return;
    var imgs=new List<byte[]>();
    foreach(var leaf in new[]{"keyboard.png","controller.png"}){
      var f=new FileInfo(Path.Combine(folder,leaf));
      if(!f.Exists||f.Length<32||f.Length>16777216||(f.Attributes&FileAttributes.ReparsePoint)!=0)return;
      var bytes=File.ReadAllBytes(f.FullName);
      if(bytes[0]!=137||Encoding.ASCII.GetString(bytes,1,3)!="PNG")return;
      imgs.Add(bytes);
    }
    for(int k=0;k<2;k++)files.Add("/stills/"+id+"/"+k+".png",imgs[k]);
    stills.Add(id);cast.Add(id,name);
  }
  public readonly string DefaultActor;
  public bool HasActor(string id){return id!=null&&cast.ContainsKey(id);}
  public IEnumerable<KeyValuePair<string,string>> Cast{get{return cast;}}
  static readonly string[] extensions={".moc3",".2048.png",".model3.json",".cdi3.json"};
  void LoadActor(string root,string id,string name){
    // Only these four local resources are available to a scene. Folder names are never URL paths.
    if(cast.Count>=12||cast.ContainsKey(id)||!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[A-Za-z][A-Za-z0-9_-]{0,31}\z"))return;
    if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return;
    var data=new List<byte[]>();
    foreach(string suffix in extensions){
      var f=new FileInfo(Path.Combine(root,id+suffix));
      if(!f.Exists||f.Length<5||f.Length>16777216||(f.Attributes&FileAttributes.ReparsePoint)!=0)return;
      data.Add(File.ReadAllBytes(f.FullName));
    }
    if(Encoding.ASCII.GetString(data[0],0,4)!="MOC3"||data[1][0]!=137||Encoding.ASCII.GetString(data[1],1,3)!="PNG")return;
    var label=new FileInfo(Path.Combine(root,"name.txt"));
    if(label.Exists&&label.Length<144&&(label.Attributes&FileAttributes.ReparsePoint)==0){
      string n=File.ReadAllText(label.FullName,Encoding.UTF8).Trim();
      if(System.Text.RegularExpressions.Regex.IsMatch(n,@"\A[\u3400-\u9fffA-Za-z0-9 _·-]{1,20}\z"))name=n;
    }
    for(int j=0;j<data.Count;j++)files.Add("/model/"+id+extensions[j],data[j]);
    cast.Add(id,name);
  }
  readonly object sync=new object();readonly Action<string> command;
  long seq; string state="{}",cleanState="{}"; int count,stages,panels,legacyStages;
  volatile bool closed;
  public int Count {get{return Volatile.Read(ref count);}}
  public int Stages {get{return Volatile.Read(ref stages);}}
  public int LegacyStages {get{return Volatile.Read(ref legacyStages);}}
  public int Panels {get{return Volatile.Read(ref panels);}}
  public Bridge(string dir,Action<string> cmd) {
    command=cmd;
    var asm=Assembly.GetExecutingAssembly();
    foreach(string path in new[]{"index.html","stage.html","avatar.js","ui.css","favicon.png"}){
      using(Stream s=asm.GetManifestResourceStream("site."+path)){
        if(s==null)throw new IOException(path);
        using(MemoryStream m=new MemoryStream()){s.CopyTo(m); files.Add("/"+path,m.ToArray());}
      }
    }
    string library=Path.Combine(dir,"Live2D");
    var pointer=new FileInfo(Path.Combine(library,"entry.txt"));
    DefaultActor=pointer.Exists&&pointer.Length<=48&&(pointer.Attributes&FileAttributes.ReparsePoint)==0?File.ReadAllText(pointer.FullName,Encoding.UTF8).Trim():"Avatar";
    LoadActor(library,DefaultActor,DefaultActor);
    if(!HasActor(DefaultActor))throw new IOException("默认角色的模型或贴图不完整。");
    string[] folders=Directory.GetDirectories(library);Array.Sort(folders,StringComparer.Ordinal);
    foreach(var folder in folders){
      string id=Path.GetFileName(folder);
      try{LoadActor(folder,id,id);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    var shelf=Path.Combine(dir,"插画");
    if(Directory.Exists(shelf)&&(File.GetAttributes(shelf)&FileAttributes.ReparsePoint)==0){
      var album=Directory.GetDirectories(shelf);Array.Sort(album,StringComparer.Ordinal);
      foreach(string path in album)try{LoadStill(path);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    var rows=new List<string>();
    foreach(var kv in cast)rows.Add("[\""+kv.Key+"\",\""+kv.Value+"\","+(IsStill(kv.Key)?"1":"0")+"]");
    files.Add("/profiles.json",Encoding.UTF8.GetBytes("["+string.Join(",",rows)+"]"));
    files.Add("/health",Encoding.ASCII.GetBytes("GameDesk/1"));
    listener.ExclusiveAddressUse=true;listener.Start(20);
    new Thread(Accept){IsBackground=true,Name="Avatar-local"}.Start();
  }
  void Accept(){
   while(!closed)try{
    TcpClient c=listener.AcceptTcpClient();
    lock(open){
     if(closed||open.Count>=30){c.Close();continue;}
     open.Add(c);
    }
    c.NoDelay=true;c.ReceiveTimeout=2200;c.SendTimeout=1800;
    ThreadPool.QueueUserWorkItem(Serve,c);
   }catch(SocketException){if(!closed)Thread.Sleep(120);}catch(ObjectDisposedException){return;}
  }
  static void Send(Stream stream,string s){byte[] b=Encoding.UTF8.GetBytes(s); stream.Write(b,0,b.Length);}
  const string Common="Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nCross-Origin-Resource-Policy: same-origin\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'self'; connect-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'\r\n";
  static void Reply(Stream s,int status,string ct,byte[] data){
   Send(s,"HTTP/1.1 "+status+(status==200?" OK":" Error")+"\r\n"+Common+"Content-Type: "+ct+"\r\nContent-Length: "+data.Length+"\r\nConnection: close\r\n\r\n");
   s.Write(data,0,data.Length);
  }
  static void Reject(Stream s,int code){Reply(s,code,"text/plain",new byte[0]);}
  static string Mime(string path){
   switch(Path.GetExtension(path)){
    case ".html":return "text/html; charset=utf-8";
    case ".js":return "application/javascript; charset=utf-8";
    case ".css":return "text/css; charset=utf-8";
    case ".png":return "image/png";
    case ".json":return "application/json; charset=utf-8";
    default:return "application/octet-stream";
   }
  }
  static string Header(NetworkStream s){
    // Small limit and absolute deadline even if a client sends one byte at a time.
    byte[] buf=new byte[8192];var deadline=Stopwatch.StartNew();
    int n=0;
    while(n<buf.Length && deadline.ElapsedMilliseconds<3200){
      int v=s.ReadByte(); if(v<0)return null;buf[n++]=(byte)v;
      if(n>=4&&v==10&&buf[n-2]==13&&buf[n-3]==10&&buf[n-4]==13)return Encoding.ASCII.GetString(buf,0,n-4);
    }
    return null;
  }
  void Serve(object client){
    TcpClient c=(TcpClient)client;
    try{
      using(NetworkStream s=c.GetStream()){
       string header=Header(s);if(header==null)return;
       string[] lines=header.Split(new[]{"\r\n"},StringSplitOptions.None);
       string[] req=lines[0].Split(' ');if(req.Length!=3)return;
       Dictionary<string,string> h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
       for(int i=1;i<lines.Length;i++){
         int ix=lines[i].IndexOf(':');if(ix<=0)continue;
         string k=lines[i].Substring(0,ix).Trim();
         if(h.ContainsKey(k)){Reject(s,400);return;}
         h[k]=lines[i].Substring(ix+1).Trim();
       }
       string host,origin,site;
       if(!h.TryGetValue("Host",out host)||host!="127.0.0.1:"+Port||(h.TryGetValue("Origin",out origin)&&origin!=Home)||(h.TryGetValue("Sec-Fetch-Site",out site)&&site=="cross-site")){
         Reject(s,403);return;
       }
       string path=req[1].Split('?')[0];
       if(req[0]=="POST"&&path.StartsWith("/set/",StringComparison.Ordinal)){
          string v;if(origin!=Home||!h.TryGetValue("X-Avatar-Control",out v)||v!="panel"){Reject(s,403);return;}
          string name=path.Substring(5);
          bool profile=name.StartsWith("profile-",StringComparison.Ordinal)&&HasActor(name.Substring(8));
          bool control=System.Text.RegularExpressions.Regex.IsMatch(name,@"\A(?:desk-(?:check|end)|mic-(?:on|off|try|scan|calibrate)|gain-(?:[0-9]{1,2}|100)|input-(?:default|[0-9a-f]{16})|still-[01])\z");
          if(!control&&!profile&&Array.IndexOf(new[]{"keyboard","xbox","ps","book","auto","manual","pause","live","demo","hud","clean","edge","plain","quit"},name)<0){Reject(s,404);return;}
          Reply(s,200,"text/plain",Encoding.ASCII.GetBytes("ok"));command(name);return;
       }
       if(req[0]!="GET"){Reject(s,405);return;}
       if(path=="/microphones.json"){Reply(s,200,Mime(path),Encoding.UTF8.GetBytes(microphones));return;}
       if(path=="/events"||path=="/monitor"){
         Subscribe(c,s,path=="/events",path=="/events"&&req[1]!="/events?v=2");return;
       }
       if(path=="/")path="/index.html"; else if(path=="/stage")path="/stage.html";
       byte[] data;if(files.TryGetValue(path,out data)){Reply(s,200,Mime(path),data);return;}
       Reject(s,404);
      }
    }catch(IOException){}catch(ObjectDisposedException){}catch(SocketException){}catch(InvalidOperationException){}
    finally{lock(open){open.Remove(c);}try{c.Close();}catch{}}
  }
  void Subscribe(TcpClient c,NetworkStream s,bool audience,bool legacy){
   Send(s,"HTTP/1.1 200 OK\r\n"+Common+"Content-Type: text/event-stream; charset=utf-8\r\nConnection: keep-alive\r\nX-Accel-Buffering: no\r\n\r\nretry: 1200\n\n");
   Interlocked.Increment(ref count);
   if(audience)Interlocked.Increment(ref stages);else Interlocked.Increment(ref panels);
   if(legacy)Interlocked.Increment(ref legacyStages);
   try{
    long last=-1;
    while(!closed){
      string msg;
      lock(sync){
       if(last==seq)Monitor.Wait(sync,800);
       if(closed)break;last=seq;msg=audience?cleanState:state;
      }
      if(c.Client.Poll(0,SelectMode.SelectRead)&&c.Available==0)break;
      Send(s,"data: "+msg+"\n\n");
    }
   }finally{
     if(legacy)Interlocked.Decrement(ref legacyStages);
     Interlocked.Decrement(ref count);if(audience)Interlocked.Decrement(ref stages);else Interlocked.Decrement(ref panels);
   }
  }
  internal void Publish(string json,string audience){
   lock(sync){state=json;cleanState=audience;seq++;Monitor.PulseAll(sync);}
  }
  public void Dispose(){
    if(closed)return;
    closed=true;
    lock(sync){Monitor.PulseAll(sync);}
    listener.Stop();
    lock(open)foreach(TcpClient c in open)try{c.Close();}catch{}

  }
 }
}
