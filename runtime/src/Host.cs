using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.Sockets;
namespace GameDesk {
 internal sealed class Frame {
  // All analog fields are percentages relative to the animated prop, never screen coordinates.
  public int d,m,auto,face=1,edge=1,hud=1,pad,stages,k,mouse,b,leftX,leftY,rightX,rightY,lt,rt,mx,my,sdl,test;
  public string actor="Avatar";
  public int sheet=-1, mic, voice, level,gain=52,sources,legacy,cal,check,received,registered;
  public string input="default";
  public void Neutral(){k=mouse=b=leftX=leftY=rightX=rightY=lt=rt=mx=my=0;}
  public string Encode(int time,bool audience=false){
   var common=string.Format(CultureInfo.InvariantCulture,
    "{{\"d\":{0},\"m\":{1},\"auto\":{2},\"edge\":{3},\"hud\":{4},\"pad\":{5},\"stages\":{6},\"k\":{7},\"mouse\":{8},\"b\":{9},\"lx\":{10},\"ly\":{11},\"rx\":{12},\"ry\":{13},\"lt\":{14},\"rt\":{15},\"mx\":{16},\"my\":{17},\"ms\":{18},\"sdl\":{19},\"test\":{20},\"face\":{21},\"actor\":\"{22}\",\"sheet\":{23},\"mic\":{24},\"voice\":{25}",
    d,m,auto,edge,hud,pad,stages,k,mouse,b,leftX,leftY,rightX,rightY,lt,rt,mx,my,time,sdl,test,face,actor,sheet,mic,voice);
   if(audience)return common+"}";
   return common+string.Format(CultureInfo.InvariantCulture,",\"level\":{0},\"gain\":{1},\"sources\":{2},\"input\":\"{3}\",\"legacy\":{4},\"cal\":{5},\"check\":{6},\"received\":{7},\"registered\":{8}}}",level,gain,sources,input,legacy,cal,check,received,registered);
  }
 }
 internal sealed class InputDriver {
  double mx,my;int prevBtn,prevPad;long lasts,ignoreClicks;
  readonly long[] lift=new long[33];
  static int Latch(int mask,int length,int offset,long[] lift,long ms){
    int m=0;
    for(int i=0;i<length;i++){
     if((mask&(1<<i))!=0)lift[i+offset]=ms+65;
     if(lift[i+offset]>ms)m|=1<<i;
    }
    return m;
  }
  public void Clear(long ms){
    mx=my=0;prevBtn=prevPad=0;lasts=ms;ignoreClicks=ms+340;Array.Clear(lift,0,lift.Length);
  }
  public void Step(Frame f,long ms,int keys,int clicks,int dx,int dy,Pad game){
   if(ms<ignoreClicks){dx=dy=clicks=0;}
   var elapsed=Math.Min(90,Math.Max(1,ms-lasts));lasts=ms;
   double decay=Math.Exp(-elapsed/530.0);
   mx=Math.Min(100,Math.Max(-100,mx*decay-dx*.39));my=Math.Min(100,Math.Max(-100,my*decay+dy*.39));
   int pb=game.Bits;
   if(f.auto==1&&f.d!=3){
    if(game.Active && ((pb&~prevPad)!=0||keys==0&&clicks==0))f.d=f.face;
    else if(keys!=0||(clicks&~prevBtn)!=0||Math.Abs(dx)+Math.Abs(dy)>12&&!game.Active)f.d=0;
   }
   prevBtn=clicks;prevPad=pb;
   f.k=Latch(f.d==0?keys:0,15,0,lift,ms);f.mouse=Latch(f.d==0?clicks:0,3,15,lift,ms);
   f.mx=f.d==0?(int)mx:0;f.my=f.d==0?(int)my:0;
   f.b=game.Type==0?0:Latch(f.d==0?0:pb,15,18,lift,ms);
   if(f.d==0){f.leftX=f.leftY=f.rightX=f.rightY=f.lt=f.rt=f.b=0;}
   else{f.k=f.mouse=0;f.leftX=game.LX;f.leftY=game.LY;f.rightX=game.RX;f.rightY=game.RY;f.lt=game.LT;f.rt=game.RT;}
  }
 }
 internal sealed class TrayHost:ApplicationContext {
  readonly Frame f=new Frame();
  readonly Voice speech; int illustration=0;string tooltip="";
  readonly InputDriver driver=new InputDriver();
  readonly DeskCheck deskCheck=new DeskCheck();
  readonly Control post=new Control();
  readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer();
  readonly Stopwatch timer=Stopwatch.StartNew();
  readonly Bridge bridge;
  readonly Gamepads gamepads; readonly GameInput desk;
  readonly NotifyIcon tray;readonly Icon icon;
  readonly bool testing;
  readonly string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"布局.ini");
  long lastEmit=-1000,lastDeviceCheck=-1000; string prior="";int started,priorDevice;bool stopped,engaged;
  internal static void Open(){
   try{Process.Start(new ProcessStartInfo(Bridge.Home+"/"){UseShellExecute=true});}
   catch{MessageBox.Show("请在浏览器打开 "+Bridge.Home+"/","游戏直播桌");}
  }
  void LoadPrefs(){
    if(testing)return;
    try{
     var file=settings;
     if(!File.Exists(file))return;
     if(new FileInfo(file).Length>240)return;
     var s=File.ReadAllText(file).Trim();
     string[] fields=s.Split('|');s=fields[0];
     if(s.Length!=5)return;
     if(fields.Length>1&&bridge.HasActor(fields[1]))f.actor=fields[1];
     int gain;
     if(fields.Length>2&&int.TryParse(fields[2],out gain))speech.Sensitivity=Math.Min(100,Math.Max(0,gain));
     if(fields.Length>3&&System.Text.RegularExpressions.Regex.IsMatch(fields[3],@"\A[0-9a-f]{16}\z"))speech.Selected=fields[3];
     if(fields.Length>4&&fields[4]=="1")illustration=1;
     f.sheet=bridge.IsStill(f.actor)?illustration:-1;
     if(s[0]>='0'&&s[0]<='2')f.d=s[0]-'0';
     f.face=s[1]=='2'?2:1;f.edge=s[2]=='0'?0:1;f.hud=s[3]=='0'?0:1;f.auto=s[4]=='1'?1:0;
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void SavePrefs(){
   if(testing)return;
   try{File.WriteAllText(settings,""+(f.d==3?priorDevice:f.d)+f.face+f.edge+f.hud+f.auto+"|"+f.actor+"|"+speech.Sensitivity+"|"+speech.Selected+"|"+illustration);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  public TrayHost(bool test){
   testing=test;f.test=test?1:0;var h=post.Handle;
   bridge=new Bridge(AppDomain.CurrentDomain.BaseDirectory,delegate(string s){
    if(!stopped&&!post.IsDisposed)post.BeginInvoke(new Action<string>(Change),s);
   });
   f.actor=bridge.DefaultActor;
   speech=new Voice(testing);
   LoadPrefs();
   if(!testing){
     gamepads=new Gamepads();f.sdl=gamepads.HasSDL?1:0;desk=new GameInput();
     var menu=new ContextMenuStrip();
     menu.Items.Add("打开控制台",null,delegate{Open();});
     var startItem=menu.Items.Add("开始游戏联动",null,delegate{Change("live");});
     var stopItem=menu.Items.Add("暂停全部联动",null,delegate{Change("pause");});
     var silence=menu.Items.Add("关闭麦克风口型",null,delegate{Change("mic-off");});
     menu.Items.Add(new ToolStripSeparator());
     var castMenu=new ToolStripMenuItem("切换角色");
     foreach(var kv in bridge.Cast){string id=kv.Key;castMenu.DropDownItems.Add(kv.Value+(bridge.IsStill(id)?" · 静态图":" · Live2D"),null,delegate{Change("profile-"+id);});}
     if(castMenu.DropDownItems.Count>1)menu.Items.Add(castMenu);else castMenu.Dispose();
     var keyboard=menu.Items.Add("键鼠",null,delegate{Change(f.sheet<0?"keyboard":"still-0");});
     var xbox=menu.Items.Add("手柄  ABXY",null,delegate{Change(f.sheet<0?"xbox":"still-1");});
     var ps=menu.Items.Add("手柄  △○×□",null,delegate{Change("ps");});
     var book=menu.Items.Add("读书休息",null,delegate{Change("book");});
     menu.Opening+=delegate{
       bool art=f.sheet>=0;
       startItem.Visible=stopItem.Visible=ps.Visible=book.Visible=!art;
       silence.Visible=speech.Active;stopItem.Enabled=f.m!=0||speech.Active;
       keyboard.Text=art?"键鼠图":"键鼠";xbox.Text=art?"手柄图":"手柄  ABXY";
     };
     menu.Items.Add(new ToolStripSeparator());
     menu.Items.Add("复制直播源地址",null,delegate{try{Clipboard.SetText(Bridge.Home+"/stage");}catch{}});
     menu.Items.Add("退出助手",null,delegate{Change("quit");});
     icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
     tray=new NotifyIcon{Text="游戏直播桌 · 未开始",Icon=icon,ContextMenuStrip=menu,Visible=true};
     tray.DoubleClick+=delegate{Open();};
   }
   pulse.Interval=15;pulse.Tick+=Tick;pulse.Start();
   Tick(null,EventArgs.Empty);
   if(!testing)Open();
  }
  void Change(string op){
    if(stopped)return;
    if(op=="quit"){ExitThread();return;}
    long ms=timer.ElapsedMilliseconds;
    if(op.StartsWith("profile-",StringComparison.Ordinal)){
     var next=op.Substring(8);
     if(bridge.HasActor(next)){
       bool still=bridge.IsStill(next);
       if(still||f.sheet>=0){
        speech.Stop();f.Neutral();f.m=0;driver.Clear(ms);
        if(f.d==3)f.d=priorDevice;
        if(still&&f.sheet<0)illustration=f.d==0?0:1;
       }
       f.actor=next;f.sheet=still?illustration:-1;SavePrefs();prior="";Tick(null,EventArgs.Empty);
     }
     return;
    }
    if(f.sheet>=0){
     if(op=="still-0"||op=="still-1"){illustration=f.sheet=op=="still-1"?1:0;SavePrefs();Tick(null,EventArgs.Empty);}
     return;
    }
    if(op=="desk-check"||op=="desk-end"){
      if(op=="desk-end")deskCheck.Reset();
      else if(f.d==0&&f.m==1&&bridge.Panels>0)deskCheck.Start(ms,testing?new IntPtr(1):desk.Foreground);
      prior="";Tick(null,EventArgs.Empty);return;
    }
    if(op.StartsWith("mic-",StringComparison.Ordinal)||op.StartsWith("input-",StringComparison.Ordinal)||op.StartsWith("gain-",StringComparison.Ordinal)){
      if(op=="mic-off")speech.Stop();
      else if(op=="mic-calibrate"&&bridge.Panels>0)speech.Calibrate();
      else if(op=="mic-scan")speech.Refresh(ms,true);
      else if(op=="mic-on"||op=="mic-try"){
        if(bridge.Panels==0||f.m==2)return;
        if(!speech.Active)speech.Start(ms,op=="mic-try");
      }else if(op.StartsWith("gain-",StringComparison.Ordinal)){
       int g;if(int.TryParse(op.Substring(5),out g)&&g>=0&&g<=100){speech.Adjust(g);SavePrefs();}
      }else if(op.StartsWith("input-",StringComparison.Ordinal)){
       speech.Select(op.Substring(6),ms);SavePrefs();
      }
      prior="";Tick(null,EventArgs.Empty);return;
    }
    switch(op){
     case "live":if(f.d==3)f.d=0;f.m=1;break;
     case "demo":speech.Stop();if(f.d==3)f.d=0;f.m=2;started=(int)ms;break;
     case "pause":speech.Stop();f.m=0;break;
     case "auto":f.auto=1;break;
     case "manual":f.auto=0;break;
     case "edge":f.edge=1;break;
     case "plain":f.edge=0;break;
     case "hud":f.hud=1;break;
     case "clean":f.hud=0;break;
     case "keyboard":f.d=0;f.auto=0;break;
     case "xbox":f.face=f.d=1;f.auto=0;break;
     case "ps":f.face=f.d=2;f.auto=0;break;
     case "book":speech.Stop();if(f.d!=3)priorDevice=f.d;f.d=3;f.m=0;break;
     default:return;
    }
    if(op=="keyboard"||op=="xbox"||op=="ps"||op=="auto"||op=="manual"||op=="edge"||op=="plain"||op=="hud"||op=="clean")SavePrefs();
    if(f.m!=2)started=0;
    f.Neutral();driver.Clear(ms);prior="";lastDeviceCheck=-1000;

    Tick(null,EventArgs.Empty);
  }
  void Tick(object sender,EventArgs evt){
   if(stopped)return;
   long ms=timer.ElapsedMilliseconds;
   if(testing&&ms>3600000){ExitThread();return;}
   f.stages=bridge.Stages;f.legacy=bridge.LegacyStages;
   bool desired=!testing&&bridge.Count>0&&f.m==1&&f.d!=3&&f.sheet<0;
   if(desired!=engaged){
    driver.Clear(ms);engaged=desired;f.Neutral();
   }
   if(!testing)desk.Enable(engaged&&(f.d==0||f.auto!=0));
   speech.Tick(ms,bridge.Panels>0&&f.sheet<0,bridge.Count>0);
   f.voice=speech.Open;f.mic=speech.Status;f.level=speech.Level;f.sources=speech.Revision;
   if(f.cal!=2&&speech.Calibration==2)SavePrefs();
   f.cal=speech.Calibration;f.gain=speech.Sensitivity;f.input=speech.Selected;bridge.Devices(speech.DeviceJSON);
   if(!testing){
    string msg="游戏直播桌 · "+(f.sheet>=0?"静态图":f.d==3?"读书":f.m==1?"游戏联动":f.m==2?"动作演示":"待机")
      +(f.mic==1?" · 麦克风已开":f.mic==2?" · 麦克风静音":f.mic==3?" · 口型演示":"");
    if(tooltip!=msg){tray.Text=msg;tooltip=msg;}
   }
   int interval=engaged||speech.Active?10:65;if(pulse.Interval!=interval)pulse.Interval=interval;
   if(engaged){
    int k=0,b=0,dx=0,dy=0;
    if(f.d==0||f.auto==1)desk.Read(out k,out b,out dx,out dy);
    if(deskCheck.Phase>0)deskCheck.Update(ms,desk.Foreground,k,b,dx,dy);
    Pad p=gamepads.Read(ms);f.pad=p.Type;
    driver.Step(f,ms,k,b,dx,dy,p);lastDeviceCheck=ms;
   }else{
    f.Neutral();
    if(!testing&&f.sheet<0&&bridge.Panels>0&&ms-lastDeviceCheck>=1000){f.pad=gamepads.Read(ms,true).Type;lastDeviceCheck=ms;}
   }
   if(f.d!=0||f.sheet>=0||f.m!=1||bridge.Panels==0)deskCheck.Reset();
   f.check=deskCheck.Phase;f.received=deskCheck.Signals;f.registered=testing?0:desk.Registered;
   string sig=f.Encode(0);
   if(prior!=sig||ms-lastEmit>=420){
    int pos=(int)((ms-started)%86400000);
    bridge.Publish(f.Encode(pos),f.Encode(pos,true));prior=sig;lastEmit=ms;
   }
  }
  protected override void ExitThreadCore(){
    if(stopped)return;stopped=true;pulse.Stop();pulse.Dispose();
    speech.Dispose();bridge.Dispose();if(desk!=null)desk.Dispose();if(gamepads!=null)gamepads.Dispose();
    if(tray!=null){tray.Visible=false;tray.Dispose();icon.Dispose();}post.Dispose();base.ExitThreadCore();
  }
 }
 static class MainApp {
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread] static int Main(string[] args){
  bool testing=args.Length==1&&args[0]=="--preview-test";
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  bool first;
  using(Mutex token=new Mutex(true,@"Local\GameDeskOverlay_"+Bridge.Port,out first)){
   if(!first){
    if(!testing){
      bool old=false;
      try{using(var w=new System.Net.WebClient{Proxy=null})old=w.DownloadString(Bridge.Home+"/health")!="GameDesk/1";}catch{}
      if(old)MessageBox.Show("其他版本还在运行。请在旧版控制台或托盘点「退出助手」，再打开游戏直播桌。OBS 地址保持不变。","游戏直播桌");
      else TrayHost.Open();
    }
    return 2;
   }
   try{using(var ctx=new TrayHost(testing))Application.Run(ctx);return 0;}
   catch(Exception e){
     if(testing){Console.Error.WriteLine(e.ToString());return 1;}
     string what=(e is SocketException)?"本机端口 17682 已被占用，请先关闭占用这个端口的程序。":"请把整个文件夹解压后再运行，并保留 Live2D 文件夹。\r\n"+e.Message;
     MessageBox.Show(what,"游戏直播桌");return 1;
   }
   finally{token.ReleaseMutex();}
  }
 }
 }
}
