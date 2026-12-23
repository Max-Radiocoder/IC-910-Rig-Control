using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace IC910 {
class RigError:Exception { public RigError(string cmd,int n):base(cmd.StartsWith("CI-V ")?cmd:cmd+" returned Hamlib error "+n){} }
class Reply {
  public List<string> Lines=new List<string>(); public Dictionary<string,string> Fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  public string Get(string key){string s;if(!Fields.TryGetValue(key,out s))throw new IOException("Missing "+key+" in Hamlib response");return s;}
  public static Reply Parse(TextReader reader,string cmd){
    var r=new Reply();var expected=cmd.Substring(1).Split(' ')[0]+":";
    string h=reader.ReadLine();
    if(h!=null&&h.StartsWith("RPRT ")){int rc;if(!int.TryParse(h.Substring(5).Trim(),out rc))throw new IOException("Invalid Hamlib result: "+h);if(rc!=0)throw new RigError(cmd,rc);return r;}
    if(h==null||!h.StartsWith(expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Unexpected response: "+(h??"connection closed"));
    for(int i=0;i<100;i++){
      string line=reader.ReadLine();if(line==null)throw new IOException("Hamlib connection closed");
      if(line.StartsWith("RPRT ")){int n;if(!int.TryParse(line.Substring(5).Trim(),out n))throw new IOException("Invalid response: "+line);if(n!=0)throw new RigError(cmd,n);return r;}
      r.Lines.Add(line); int colon=line.IndexOf(':');if(colon>0)r.Fields[line.Substring(0,colon).Trim()]=line.Substring(colon+1).Trim();
    }
    throw new IOException("Unexpected response length");
  }
}
class ToneState {
 public int? Tx,Rx,Encode,Squelch;
 public bool Matches(int type,int tx,int rx){
   if(type==0)return Encode==0&&Squelch==0;
   if(type==1)return Encode==1&&Squelch==0&&Tx==tx;
   if(type==2)return Encode==0&&Squelch==1&&Rx==rx;
   return false;
 }
}
sealed class SwapResult {public BandPair Before,After;public bool Verified;public string Note; }
class State { public long Hz;public string Mode,Vfo,FilterLabel;public int Width;public int? Signal,RawSignal; }
sealed class BandPair {
  public long? Main,Sub;
  public string Method,Note;
  public DateTime ReadAt;
  public bool Valid { get { return Main.HasValue&&Sub.HasValue; } } public string TargetOf(long hz){if(!Valid)return null;int band=BandOf(hz);return band!=0&&band==BandOf(Main.Value)?"Main":band!=0&&band==BandOf(Sub.Value)?"Sub":null;}
  public static int BandOf(long hz){return hz>=144000000&&hz<=148000000?2:hz>=430000000&&hz<=450000000?70:hz>=1240000000&&hz<=1300000000?23:0;}
  public static BandPair Create(long main,long sub,string method){
    int a=BandOf(main),b=BandOf(sub);
    if(a==0||b==0)throw new BandUnavailable("A returned frequency is outside the IC-910 tuning bands.");
    if(a==b)throw new BandUnavailable("Both VFO requests returned the same RF band; MAIN/SUB cannot be identified reliably.");
    return new BandPair{Main=main,Sub=sub,Method=method,ReadAt=DateTime.Now};
  }
  public static BandPair Failed(string note){return new BandPair{Note=note};}
}
sealed class BandUnavailable:Exception { public BandUnavailable(string s):base(s){} }
// Keep the v1.0 command mode for ordinary controls. Only the band reader
// temporarily enables explicit VFO addressing when it needs that fallback.
sealed class BandReader {
  readonly Func<string,Reply> command;
  int preferred; // 0 unknown, 1 get_vfo_info, 2 targeted get_freq
  public BandReader(Func<string,Reply> c){command=c;}
  public static long Frequency(Reply r,params string[] keys){
    foreach(string key in keys){string v;decimal f;
      if(r.Fields.TryGetValue(key,out v)&&decimal.TryParse(v,NumberStyles.Float,Rules.C,out f)&&f>0&&f<10000000000m)return (long)Math.Round(f);
    }
    throw new BandUnavailable("Hamlib did not return a valid frequency field.");
  }
  BandPair ByInfo(){
    long a=Frequency(command(@"\get_vfo_info Main"),"Freq","Frequency");
    long b=Frequency(command(@"\get_vfo_info Sub"),"Freq","Frequency");
    return BandPair.Create(a,b,"get_vfo_info");
  }
  BandPair ByExplicitFreq(){
    command(@"\set_vfo_opt 1");
    try{
      long a=Frequency(command(@"\get_freq Main"),"Frequency","Freq");
      long b=Frequency(command(@"\get_freq Sub"),"Frequency","Freq");
      return BandPair.Create(a,b,"VFO-addressed get_freq");
    }finally{
      // If the server cannot restore the ordinary command syntax, no write
      // operation is safe until the client reconnects.
      try{command(@"\set_vfo_opt 0");}catch(Exception e){throw new IOException("Unable to restore ordinary Hamlib command mode. Reconnect before making changes.",e);}
    }
  }
  public BandPair Read(){
    var warnings=new List<string>();
    foreach(int method in preferred==2?new[]{2,1}:new[]{1,2}){
      try{BandPair p=method==1?ByInfo():ByExplicitFreq();preferred=method;return p;}
      catch(RigError e){warnings.Add(e.Message);}
      catch(BandUnavailable e){warnings.Add(e.Message);}
    }
    preferred=0;
    return BandPair.Failed(string.Join(" | ",warnings));
  }
}
static class Rules {
  public static readonly CultureInfo C=CultureInfo.InvariantCulture;
  public static readonly int[] Tones={670,693,719,744,770,797,825,854,885,915,948,974,1000,1035,1072,1109,1148,1188,1230,1273,1318,1365,1413,1462,1514,1567,1598,1622,1655,1679,1713,1738,1773,1799,1835,1862,1899,1928,1966,1995,2035,2065,2107,2181,2257,2291,2336,2418,2503,2541};
  public static readonly string[] Modes={"FM","USB","LSB","CW"}, Vfos={"Main","Sub","VFOA","VFOB"};
  public static bool InBand(long hz){return (hz>=144000000&&hz<=148000000)||(hz>=430000000&&hz<=450000000)||(hz>=1240000000&&hz<=1300000000);}
  public static long ParseMHz(string s){decimal v;if(!decimal.TryParse(s.Trim(),NumberStyles.AllowDecimalPoint,C,out v)||v<0||v>1300)throw new ArgumentException("Enter MHz using a decimal point, e.g. 145.500000.");
    v*=1000000;if(decimal.Truncate(v)!=v)throw new ArgumentException("Use up to six decimal places (1 Hz resolution).");long hz=(long)v;Check(hz);return hz;}
  public static void Check(long hz){if(!InBand(hz))throw new ArgumentException("Use 144–148, 430–450 or 1240–1300 MHz (23 cm option required). Regional radio limits may be narrower.");}
  public static string MHz(long hz){return (hz/1000000m).ToString("0.000000",C);}
  public static string Band(long hz){return hz>=1240000000?"23 cm":hz>=430000000?"70 cm":hz>=144000000?"2 m":"Other";}
}
sealed class RepeaterPlan {
 public long Rx,Tx;public int Offset,Direction;
 public static string Name(int direction){return direction==0?"Simplex":direction<0?"DUP-":"DUP+";}
 public static string Magnitude(int hz){return (hz/1000000m).ToString("0.000",Rules.C);}
 // Snapshot of unambiguous standard-shift pairs in the PARA public directory
 // (2026-12-23); these are reference pairs, NOT verified operational status.
 // Exclude blank/ambiguous offset entries, conflicting same-frequency shifts,
 // nonstandard shifts and entries explicitly digital-only.
 // https://www.para.org.ph/philippine-repeaters.html
 // 144.340 also confirmed by https://www.para.org.ph/nets.html
 static readonly Dictionary<long,int> PhilippinePairs=new Dictionary<long,int>{
   {144340000,600000},
   {144690000,-600000},{144720000,-600000},{144740000,-600000},
   {144760000,-600000},{144840000,-600000},{144880000,-600000},
   {144920000,-600000},{144940000,-600000},{144960000,-600000},
   {145000000,-600000},{145180000,-600000},
   {431100000,5000000},{431550000,5000000},{431850000,5000000},
   {431900000,5000000},{434025000,5000000},{434200000,5000000},
   {434350000,5000000},{434400000,5000000},{434450000,5000000},
   {434750000,5000000},{435500000,-5000000},{436800000,-5000000},
   {436850000,-5000000},{439000000,-5000000}
 };
 public static bool IsDirectoryPair(long rx){return PhilippinePairs.ContainsKey(rx);}
 // Frequency center check, not an authorization or occupied-bandwidth check.
 public static bool PhilippineCenter(long hz){return (hz>144000000&&hz<146000000)||(hz>430000000&&hz<440000000);}
 public static RepeaterPlan For(long rx,int choice,bool readOnly=false){
   int rf=BandPair.BandOf(rx);
   if(rf!=2&&rf!=70)throw new ArgumentException("Repeater offsets are available for 2 m and 70 cm only.");
   int magnitude=rf==2?600000:5000000;
   int direction=0;
   if(!readOnly&&!PhilippineCenter(rx))throw new ArgumentException("RX is outside the Philippine 2 m / 70 cm frequency-center range.");
   if(choice==0){
     int shift;
     if(!PhilippinePairs.TryGetValue(rx,out shift))throw new ArgumentException("No unambiguous PARA directory match. Confirm the local repeater and choose Simplex, DUP- or DUP+ manually.");
     magnitude=Math.Abs(shift);direction=Math.Sign(shift);
   }else if(choice==2)direction=-1;else if(choice==3)direction=1;else if(choice!=1)throw new ArgumentException("Choose a duplex mode.");
   long tx=rx+direction*(long)magnitude;
   if(BandPair.BandOf(tx)!=rf||(!readOnly&&!PhilippineCenter(tx)))throw new ArgumentException("Proposed TX is outside the Philippine 2 m / 70 cm frequency-center range.");
   return new RepeaterPlan{Rx=rx,Tx=tx,Offset=direction==0?0:magnitude,Direction=direction};
 }
}
sealed class RepeaterResult {
 public BandPair After;public RepeaterPlan Requested;public int Offset;public int? Direction;
 public bool Applied;
}
sealed class PowerResult {public BandPair Before,After;public int? Level;public int Requested;public bool Applied;}
static class PowerLevel {
 public static int Raw(int percent){if(percent<0||percent>100)throw new ArgumentException("Power control must be 0-100%.");return (int)Math.Round(percent*255.0/100,MidpointRounding.AwayFromZero);}
 public static int Percent(int raw){if(raw<0||raw>255)throw new ArgumentException("Invalid RF power level.");return (int)Math.Round(raw*100.0/255,MidpointRounding.AwayFromZero);}
}
interface IRig:IDisposable {State Read(); BandPair ReadBands(); BandPair ProbeBands(string restore);void Freq(long hz);void Mode(string mode,int width);void Vfo(string vfo); ToneState ReadTone(); void SetTone(int type,int tx,int rx);}
class Demo:IRig {
  readonly Dictionary<string,State> slots=new Dictionary<string,State>{
    {"Main",new State{Hz=145500000,Mode="FM",Width=15000}},{"Sub",new State{Hz=435100000,Mode="USB",Width=2300}},
    {"VFOA",new State{Hz=145500000,Mode="FM",Width=15000}},{"VFOB",new State{Hz=432100000,Mode="USB",Width=2300}}};
  readonly Dictionary<string,State> alternate=new Dictionary<string,State>{
    {"Main",new State{Hz=145800000,Mode="USB",Width=2300}},
    {"Sub",new State{Hz=437500000,Mode="FM",Width=15000}}};
  readonly Dictionary<string,string> selection=new Dictionary<string,string>{{"Main","A"},{"Sub","A"}};
  public SwapResult SwapBands(){
    var before=ReadBands();
    if(!before.Valid)throw new ArgumentException("Read both bands before exchange.");
    State saved=slots["Main"];slots["Main"]=slots["Sub"];slots["Sub"]=saved;
    saved=alternate["Main"];alternate["Main"]=alternate["Sub"];alternate["Sub"]=saved;
    string a=selection["Main"];selection["Main"]=selection["Sub"];selection["Sub"]=a;
    ToneState mt=null,st=null;tones.TryGetValue("Main",out mt);tones.TryGetValue("Sub",out st);
    if(st==null)tones.Remove("Main");else tones["Main"]=st;
    if(mt==null)tones.Remove("Sub");else tones["Sub"]=mt;
    var after=ReadBands();return new SwapResult{Before=before,After=after,Verified=after.Valid&&before.Main==after.Sub&&before.Sub==after.Main,Note="Simulated exchange"};
  }
  public void SwitchBandVfo(string target,string selected){
    if(!selection.ContainsKey(target)||(selected!="A"&&selected!="B"))throw new ArgumentException("Select a valid band and VFO.");
    if(selection[target]!=selected){State old=slots[target];slots[target]=alternate[target];alternate[target]=old;selection[target]=selected;}
    active=target;
  }
  string active="Main"; readonly Dictionary<string,ToneState> tones=new Dictionary<string,ToneState>();Random rand=new Random(910);
  public State Read(){var s=slots[active];return new State{Hz=s.Hz,Mode=s.Mode,Width=s.Width,Vfo=active,Signal=rand.Next(-35,-10)};}
  public BandPair ReadBands(){try{return BandPair.Create(slots["Main"].Hz,slots["Sub"].Hz,"Simulation");}catch(BandUnavailable e){return BandPair.Failed(e.Message);}}
  public BandPair ProbeBands(string restore){active=restore;return ReadBands();}
  public void Freq(long hz){Rules.Check(hz);slots[active].Hz=hz;}
  public void Mode(string m,int w){slots[active].Mode=m;slots[active].Width=w==0?(m=="FM"?15000:2300):w;}
  public void Vfo(string v){active=v;}
  public ToneState ReadTone(){ToneState t;if(!tones.TryGetValue(active,out t)){t=new ToneState{Tx=885,Rx=885,Encode=0,Squelch=0};tones[active]=t;}return t;}
  public void SetTone(int type,int tx,int rx){var t=ReadTone();if(type==1)t.Tx=tx;if(type==2)t.Rx=rx;t.Encode=type==1?1:0;t.Squelch=type==2?1:0;}
  int simulatedPower=64;
  public PowerResult Power(int raw,bool apply){
    if(raw<0||raw>255)throw new ArgumentException("Invalid RF power level.");
    var before=ReadBands();if(apply)simulatedPower=raw;
    return new PowerResult{Before=before,After=ReadBands(),Requested=raw,Level=simulatedPower,Applied=apply};
  }
  readonly Dictionary<int,int> duplexOffsets=new Dictionary<int,int>{{2,600000},{70,5000000}};
  readonly Dictionary<int,int> duplexDirections=new Dictionary<int,int>{{2,0},{70,0}};
  public RepeaterResult Repeater(string target,long expected,int choice,bool apply){
    if(target!="Main")throw new ArgumentException("Normal-mode repeater operation requires MAIN. Swap MAIN/SUB first.");
    long hz=slots[target].Hz;int rf=BandPair.BandOf(hz);
    if(slots[target].Mode!="FM")throw new ArgumentException("Repeater controls require FM on the selected band.");
    if(apply&&hz!=expected)throw new ArgumentException("Frequency changed. Read both and review.");
    var plan=RepeaterPlan.For(hz,apply?choice:1,!apply);
    active=target;
    if(apply){if(plan.Direction!=0)duplexOffsets[rf]=plan.Offset;duplexDirections[rf]=plan.Direction;}
    return new RepeaterResult{After=ReadBands(),Requested=plan,Applied=apply,Offset=duplexOffsets[rf],Direction=duplexDirections[rf]};
  }
  public void Dispose(){}
}
class Hamlib:IRig {
  Process daemon;TcpClient client;StreamReader reader;StreamWriter writer;
  readonly StringBuilder diagnostic=new StringBuilder();
  bool meter=true,vfoRead=true;string requested; CivBandAccess bands; bool civReady;
  public static string Locate(){
    foreach(string root in new[]{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hamlib","bin"),AppDomain.CurrentDomain.BaseDirectory}){
      string f=Path.Combine(root,"rigctld.exe");if(File.Exists(f))return f;}
    foreach(string dir in (Environment.GetEnvironmentVariable("Path")??"").Split(';'))try{string f=Path.Combine(dir.Trim().Trim('"'),"rigctld.exe");if(File.Exists(f))return Path.GetFullPath(f);}catch{}
    foreach(string dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)})try{
      foreach(string d in Directory.GetDirectories(dir,"hamlib*").OrderByDescending(x=>x)){string f=Path.Combine(d,"bin","rigctld.exe");if(File.Exists(f))return f;}
    }catch{}return "";
  }
  public static string Args(string com,int rate,string hex,int port,bool off){
    if(!Regex.IsMatch(com,@"^COM[1-9][0-9]{0,2}$",RegexOptions.IgnoreCase))throw new ArgumentException("Enter a valid COM port.");
    if(!new[]{300,1200,4800,9600,19200}.Contains(rate))throw new ArgumentException("Invalid baud rate.");
    int a;if(!int.TryParse(hex,NumberStyles.HexNumber,Rules.C,out a)||a<1||a>127)throw new ArgumentException("Enter a CI-V hexadecimal address between 01 and 7F.");
    return "-m 3044 -r "+com.ToUpperInvariant()+" -s "+rate+" -c 0x"+a.ToString("X2")+" -P NONE -T 127.0.0.1 -t "+port+(off?" -C dtr_state=OFF,rts_state=OFF":"");
  }
  void Log(string text){if(string.IsNullOrWhiteSpace(text))return;lock(diagnostic){diagnostic.AppendLine(text);if(diagnostic.Length>10000)diagnostic.Remove(0,diagnostic.Length-8000);}}
  public static Hamlib Open(string exe,string com,int rate,string hex,bool off){
    if(!File.Exists(exe)||!string.Equals(Path.GetFileName(exe),"rigctld.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Select Hamlib's rigctld.exe using Browse.");
    Hamlib r=new Hamlib();try{r.Start(Path.GetFullPath(exe),com,rate,hex,off);return r;}catch(Exception e){string d;lock(r.diagnostic)d=r.diagnostic.ToString();r.Dispose();throw new IOException(e.Message+(d.Length>0?" | "+d:""),e);}
  }
  void Start(string exe,string com,int rate,string hex,bool off){
    var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
    daemon=new Process{StartInfo=new ProcessStartInfo(exe,Args(com,rate,hex,port,off)){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true}};
    daemon.ErrorDataReceived+=(s,e)=>Log(e.Data);daemon.OutputDataReceived+=(s,e)=>Log(e.Data);
    if(!daemon.Start())throw new IOException("Could not start rigctld.");daemon.BeginErrorReadLine();daemon.BeginOutputReadLine();
    var clock=Stopwatch.StartNew();
    while(clock.ElapsedMilliseconds<18000){
      if(daemon.HasExited){daemon.WaitForExit();throw new IOException("rigctld exited ("+daemon.ExitCode+"). Check Hamlib, radio power and COM port.");}
      var c=new TcpClient(AddressFamily.InterNetwork);try{var ar=c.BeginConnect(IPAddress.Loopback,port,null,null);using(var signal=ar.AsyncWaitHandle){if(!signal.WaitOne(300)){c.Close();Thread.Sleep(100);continue;}c.EndConnect(ar);}client=c;break;}catch(SocketException){c.Close();Thread.Sleep(200);}
    }
    if(client==null)throw new IOException("Timed out opening rigctld.");
    client.ReceiveTimeout=12000;client.SendTimeout=3000;client.NoDelay=true;
    var stream=client.GetStream();reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);writer=new StreamWriter(stream,Encoding.ASCII,1024,true){NewLine="\n",AutoFlush=true}; bands=new CivBandAccess(new HamlibCivLink(Command,hex));
  }
  Reply Command(string cmd){if(client==null||daemon.HasExited)throw new IOException("Hamlib is not running.");writer.WriteLine("+"+cmd);return Reply.Parse(reader,cmd);}
  public State Read(){
    decimal f;if(!decimal.TryParse(Command(@"\get_freq").Get("Frequency"),NumberStyles.Float,Rules.C,out f)||f<=0||f>10000000000m)throw new IOException("Invalid frequency response.");
    var m=Command(@"\get_mode");int w;if(!int.TryParse(m.Get("Passband"),out w))throw new IOException("Invalid filter response.");
    var s=new State{Hz=civReady?bands.Current():(long)Math.Round(f),Mode=m.Get("Mode"),Width=w};
    if(vfoRead)try{s.Vfo=Command(@"\get_vfo").Get("VFO");}catch(RigError){vfoRead=false;}
    if(civReady&&bands.Identify(s.Hz)!=null)s.Vfo=bands.Identify(s.Hz)+" (CI-V)"; if(string.IsNullOrEmpty(s.Vfo))s.Vfo=requested==null?"Current (not reported)":requested+" (requested)";
    if(meter)try{var r=Command(@"\get_level STRENGTH");string v;int n;
      if((r.Fields.TryGetValue("Level Value",out v)||r.Fields.TryGetValue("STRENGTH",out v))&&int.TryParse(v,out n))s.Signal=n;else meter=false;
    }catch(RigError){meter=false;}
    return s;
  }
  public BandPair ReadBands(){var result=bands.Read("Hamlib CI-V relay");civReady=result.Valid;return result;}
  public BandPair ProbeBands(string restore){
    var result=bands.Read("Hamlib CI-V relay",restore=="Sub"?"Sub":"Main");civReady=result.Valid;return result;
  }
  public void Freq(long hz){Rules.Check(hz);long before=BandReader.Frequency(Command(@"\get_freq"),"Frequency");if(BandPair.BandOf(before)==0||BandPair.BandOf(before)!=BandPair.BandOf(hz))throw new ArgumentException("Select the appropriate RF band before tuning.");Command(@"\set_freq "+hz.ToString(Rules.C));}
  public void Mode(string m,int w){if(!Rules.Modes.Contains(m)||!new[]{0,600,2300,6000,15000}.Contains(w))throw new ArgumentException("Unsupported mode/filter.");Command(@"\set_mode "+m+" "+w);}
  public void Vfo(string v){if(!Rules.Vfos.Contains(v))throw new ArgumentException("Unsupported VFO.");if(v=="Main"||v=="Sub"){bands.SelectBand(v);}else Command(@"\set_vfo "+v);requested=v;}
  int? OptionalInt(string cmd,string key){try{int n;return int.TryParse(Command(cmd).Get(key),out n)?(int?)n:null;}catch(RigError){return null;}catch(IOException e){if(e.Message.StartsWith("Missing "))return null;throw;}}
  public ToneState ReadTone(){return new ToneState{Tx=OptionalInt(@"\get_ctcss_tone","CTCSS Tone"),Rx=OptionalInt(@"\get_ctcss_sql","CTCSS Sql"),Encode=OptionalInt(@"\get_func TONE","Func Status"),Squelch=OptionalInt(@"\get_func TSQL","Func Status")};}
  public void SetTone(int type,int tx,int rx){
    if(type<0||type>2||!Rules.Tones.Contains(tx)||!Rules.Tones.Contains(rx))throw new ArgumentException("Invalid CTCSS setting.");
    if(type==0){Command(@"\set_func TSQL 0");Command(@"\set_func TONE 0");}
    if(type==1){Command(@"\set_ctcss_tone "+tx);Command(@"\set_func TSQL 0");Command(@"\set_func TONE 1");}
    if(type==2){Command(@"\set_ctcss_sql "+rx);Command(@"\set_func TONE 0");Command(@"\set_func TSQL 1");}
  }
  public void Dispose(){try{if(client!=null)client.Close();}catch{}try{if(reader!=null)reader.Dispose();}catch{}try{if(writer!=null)writer.Dispose();}catch{}try{if(daemon!=null){if(!daemon.HasExited){daemon.Kill();daemon.WaitForExit(2000);}daemon.Dispose();}}catch{}client=null;daemon=null;}
}


}







