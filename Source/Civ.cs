using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace IC910 {
// Raw CI-V framing is based on the actual diagnostic acknowledgments and
// frequency data returned by the user's IC-910 in normal mode.
static class CivCodec {
  public static byte[] Frame(byte address,params byte[] payload){return new byte[]{0xFE,0xFE,address,0xE0}.Concat(payload).Concat(new byte[]{0xFD}).ToArray();}
  public static string Hex(byte[] a){return BitConverter.ToString(a).Replace("-"," ");}
  public static bool FromRadio(byte[] f,byte addr){return f!=null&&f.Length>=6&&f[0]==0xFE&&f[1]==0xFE&&f[2]==0xE0&&f[3]==addr&&f[f.Length-1]==0xFD;}
  public static int Bcd(byte b){int high=b>>4,low=b&15;if(high>9||low>9)throw new BandUnavailable("Invalid BCD in IC-910 reply.");return high*10+low;}
  public static byte ToBcd(int n){return (byte)(((n/10)<<4)|(n%10));}
  public static long Frequency(byte[] f){if(f.Length!=11||f[4]!=3)throw new BandUnavailable("IC-910 response did not contain five frequency bytes.");long hz=0,mult=1;for(int i=5;i<10;i++){hz+=Bcd(f[i])*mult;mult*=100;}return hz;}
  public static byte[] EncodeFrequency(long hz){Rules.Check(hz);var bytes=new byte[5];for(int i=0;i<5;i++){bytes[i]=ToBcd((int)(hz%100));hz/=100;}return bytes;}
  // IC-910 owner recorded 04 05 01 for FM with the normal filter.
  // The generic Icom CI-V mode table assigns FM to 05, RTTY to 04.
  public static string ModeName(byte code){return code==0?"LSB":code==1?"USB":code==3?"CW":code==5?"FM":"Other (0x"+code.ToString("X2")+")";}
  public static byte ModeCode(string mode){
    switch(mode){case "LSB":return 0;case "USB":return 1;case "CW":return 3;case "FM":return 5;default:throw new ArgumentException("Unsupported mode.");}
  }
  public static byte[] ModeData(byte[] frame){
    if(frame==null||frame.Length!=8||frame[4]!=4||frame[7]!=0xFD)throw new BandUnavailable("IC-910 mode/filter reply unavailable.");
    return new[]{frame[5],frame[6]};
  }
  public static string FilterName(byte code){return code==1?"Normal":code==2?"Narrow":"Code "+code.ToString("X2");}
  public static byte[] EncodeTone(int tenths){if(!Rules.Tones.Contains(tenths))throw new ArgumentException("Unsupported PL tone.");return new[]{ToBcd(tenths/10000),ToBcd((tenths/100)%100),ToBcd(tenths%100)};}
  public static int DecodeTone(byte[] f){if(f.Length!=10||f[4]!=0x1B)throw new BandUnavailable("Unexpected CTCSS frequency reply.");return Bcd(f[6])*10000+Bcd(f[7])*100+Bcd(f[8]);}
}
sealed class CivDecoder {
 readonly List<byte> bytes=new List<byte>();
 public byte[] Feed(byte b){
   if(bytes.Count==0){if(b==0xFE)bytes.Add(b);return null;}
   if(bytes.Count==1){if(b==0xFE)bytes.Add(b);else bytes.Clear();return null;}
   if(bytes.Count==2&&b==0xFE)return null;
   bytes.Add(b);
   if(b==0xFD){byte[] result=bytes.ToArray();bytes.Clear();return result;}
   if(bytes.Count>100)bytes.Clear();return null;
 }
}
interface ICivLink:IDisposable {byte[] Exchange(byte[] payload,bool ack);}
sealed class SerialCivLink:ICivLink {
 readonly SerialPort port;readonly byte address;readonly Action<string> trace;
 public SerialCivLink(string com,int baud,string hex,Action<string> log=null) { trace=log??(_=>{});
   if(!Regex.IsMatch(com,@"^COM[1-9][0-9]{0,2}$",RegexOptions.IgnoreCase))throw new ArgumentException("Enter a valid COM port.");
   int n;if(!int.TryParse(hex,NumberStyles.HexNumber,Rules.C,out n)||n<1||n>127)throw new ArgumentException("Invalid CI-V address.");
   address=(byte)n;
   port=new SerialPort(com,baud,Parity.None,8,StopBits.One){Handshake=Handshake.None,DtrEnable=false,RtsEnable=false,ReadTimeout=150,WriteTimeout=1000};
   try{port.Open();trace("Opened "+com+" / "+baud+" / CI-V "+hex+"h, DTR/RTS off.");}catch{port.Dispose();throw;}
 }
 public byte[] Exchange(byte[] payload,bool ack) {
   byte[] tx=CivCodec.Frame(address,payload);
   var decoder=new CivDecoder();port.DiscardInBuffer();trace("TX "+CivCodec.Hex(tx));port.Write(tx,0,tx.Length);
   var timer=Stopwatch.StartNew();
   while(timer.ElapsedMilliseconds<1600){
     int b;try{b=port.ReadByte();}catch(TimeoutException){continue;}if(b<0)continue;
     var f=decoder.Feed((byte)b);if(f==null)continue;trace("RX "+CivCodec.Hex(f));if(!CivCodec.FromRadio(f,address))continue;
     if(f[4]==0xFA)throw new RigError("CI-V "+CivCodec.Hex(payload)+" (radio rejected)",-9);
     if(ack&&f[4]==0xFB)return f;
     if(!ack&&f[4]==payload[0]&&(payload.Length<2||f[5]==payload[1])){if(payload[0]==3){try{CivCodec.Frequency(f);}catch(BandUnavailable){continue;}}return f;}
   }
   trace("No matching reply to "+CivCodec.Hex(payload));throw new BandUnavailable("No CI-V reply to "+CivCodec.Hex(payload)+".");
 }
 public void Dispose(){port.Dispose();}
}
sealed class HamlibCivLink:ICivLink {
 readonly Func<string,Reply> command;readonly byte address;bool counted;
 public HamlibCivLink(Func<string,Reply> c,string hex){command=c;address=byte.Parse(hex,NumberStyles.HexNumber,Rules.C);}
 public static string RawCommand(byte address,byte[] payload,string terminator){
   // Only fixed, locally generated, radio-specific packets are used; no
   // arbitrary user-entered raw commands are exposed.
   string hex=string.Join(";",CivCodec.Frame(address,payload).Select(x=>"0x"+x.ToString("X2")));
   return @"\send_raw "+terminator+" "+hex;
 }
 public static List<byte[]> Frames(string text){
   var matches=Regex.Matches(text,@"(?i)0x([0-9a-f]{2})(?![0-9a-f])");
   if(matches.Count==0)matches=Regex.Matches(text,@"(?i)(?<![0-9a-z])([0-9a-f]{2})(?![0-9a-z])");
   var decoder=new CivDecoder();var frames=new List<byte[]>();
   foreach(Match m in matches){byte[] f=decoder.Feed(byte.Parse(m.Groups[1].Value,NumberStyles.HexNumber,Rules.C));if(f!=null)frames.Add(f);}
   return frames;
 }
 public byte[] Exchange(byte[] payload,bool ack){
   // Local rigctld only; use its documented ICOM reply terminator. The
   // older Windows builds emit textual 0xNN bytes; parse and validate
   // actual radio frame, never mistake CT-17 echo for acknowledgment.
   try{return Relay(payload,ack,counted);}
   catch(BandUnavailable){
     // Some versions stop at the echoed FD. A read-only frequency query
     // may be retried with the exact echo + response byte count from CT-17.
     // Do not retry a selector whose ACK may have been lost.
     if(!counted&&!ack&&payload.SequenceEqual(new byte[]{3})){
       var f=Relay(payload,ack,true);counted=true;return f;
     }
     throw;
   }
 }
 byte[] Relay(byte[] payload,bool ack,bool count){
   string terminator=count?(CivCodec.Frame(address,payload).Length+(ack?6:11)).ToString(Rules.C):"icom";
   var r=command(RawCommand(address,payload,terminator));
   var text=string.Join(" ",r.Lines);
   foreach(var f in Frames(text)){
     if(!CivCodec.FromRadio(f,address))continue;
     if(f[4]==0xFA)throw new RigError("CI-V "+CivCodec.Hex(payload)+" (radio rejected)",-9);
     if(ack&&f[4]==0xFB)return f;
     if(!ack&&f[4]==payload[0]&&(payload.Length<2||f[5]==payload[1])){if(payload[0]==3){try{CivCodec.Frequency(f);}catch(BandUnavailable){continue;}}return f;}
   }
   throw new BandUnavailable("Hamlib raw relay supplied no matching IC-910 reply to "+CivCodec.Hex(payload)+". Use Direct CI-V engine if this persists.");
 }
 public void Dispose(){}
}
// The exact sequence that succeeded on the physical radio. Read initially,
// select/read MAIN, select/read SUB, restore original access band, verify.
sealed class CivBandAccess {
 readonly ICivLink link;readonly Action delay;public string ActiveBand; BandPair last; public BandPair LastPair {get{return last;}} public string Identify(long hz){if(last==null||!last.Valid)return null;int x=BandPair.BandOf(hz);return x==BandPair.BandOf(last.Main.Value)?"Main":x==BandPair.BandOf(last.Sub.Value)?"Sub":null;}
 public CivBandAccess(ICivLink c,Action wait=null){link=c;delay=wait??(()=>Thread.Sleep(250));}
 public long Current(){return CivCodec.Frequency(link.Exchange(new byte[]{0x03},false));}
 public void SelectBand(string band){
   if(band!="Main"&&band!="Sub")throw new ArgumentException("Band must be MAIN or SUB.");
   ActiveBand=null; link.Exchange(new byte[]{0x07,band=="Main"?(byte)0xD0:(byte)0xD1},true);delay();ActiveBand=band;
 }
 public BandPair Read(string method,string explicitRestore=null){
   long before;
   try{before=Current();}
   catch(RigError e){return BandPair.Failed(e.Message);}
   catch(BandUnavailable e){return BandPair.Failed(e.Message);}
   if(BandPair.BandOf(before)==0)return BandPair.Failed("Initial frequency is outside the expected tuning bands; no band selection attempted."); long? main=null,sub=null;
   string restore=explicitRestore,previous=Identify(before);
   BandPair pair=null;bool attempted=false;
   try{
     attempted=true;SelectBand("Main");main=Current();
     SelectBand("Sub");sub=Current();
     pair=BandPair.Create(main.Value,sub.Value,method);
   }catch(RigError e){pair=BandPair.Failed(e.Message);}
    catch(BandUnavailable e){pair=BandPair.Failed(e.Message);}
   finally{
     if(attempted){
       // Match initial frequency's RF band, not Hamlib's potentially stale
       // VFO label. In normal mode MAIN and SUB must be distinct RF bands.
       int b=BandPair.BandOf(before);
       if(restore==null&&b>0&&main.HasValue&&BandPair.BandOf(main.Value)>0){
         restore=BandPair.BandOf(main.Value)==b?"Main":"Sub";
       }else if(restore==null&&b>0&&sub.HasValue&&BandPair.BandOf(sub.Value)>0){
         restore=BandPair.BandOf(sub.Value)==b?"Sub":"Main";
       }
       if(restore==null)restore=previous;
       if(restore!="Main"&&restore!="Sub")throw new IOException("Cannot determine which band was active before the CI-V probe. Check radio front panel and reconnect.");
       try{
         if(ActiveBand!=restore)SelectBand(restore);
         long restored=Current();
         if(explicitRestore==null&&b>0&&BandPair.BandOf(restored)!=b)throw new BandUnavailable("Restored readback does not match the original RF band.");
         ActiveBand=restore;
       }catch(Exception e){throw new IOException("Unable to confirm restoration of "+restore+". Check radio front panel and reconnect.",e);}
     }
   }
   if(pair.Valid)last=pair; return pair;
 }
}
sealed class DirectRig:IRig {
 readonly ICivLink link;readonly CivBandAccess bands;readonly Action delay;bool meterAvailable=true;string vfoRequest;
 public DirectRig(ICivLink l,Action wait=null){link=l;delay=wait??(()=>Thread.Sleep(250));bands=new CivBandAccess(l,wait);}
 public static DirectRig Open(string com,int baud,string addr,Action<string> log=null){return new DirectRig(new SerialCivLink(com,baud,addr,log));}
 public State Read(){
   var s=new State{Hz=bands.Current(),Width=-1,Vfo="Current (not yet identified)"};
   s.Vfo=bands.Identify(s.Hz)??bands.ActiveBand??s.Vfo; byte[] m=null; try{m=ReadModeData();}catch(RigError){}catch(BandUnavailable){}
   s.Mode=m==null?"Unknown":CivCodec.ModeName(m[0]);s.FilterLabel=m==null?null:CivCodec.FilterName(m[1]);
   // Report filter selection but do not guess
   // a bandwidth in direct mode. Use normal front-panel filter selection.
   if(vfoRequest!=null)s.Vfo+=" / "+vfoRequest;
   if(meterAvailable)try{var signal=link.Exchange(new byte[]{0x15,0x02},false);if(signal.Length>=9){int n=CivCodec.Bcd(signal[6])*100+CivCodec.Bcd(signal[7]);if(n<=255)s.RawSignal=n;}else meterAvailable=false;}catch(RigError){meterAvailable=false;}catch(BandUnavailable){meterAvailable=false;}
   return s;
 }
 public BandPair ReadBands(){return bands.Read("direct IC-910 CI-V");}
 public BandPair ProbeBands(string restore){return bands.Read("direct IC-910 CI-V snapshot",restore=="Sub"?"Sub":"Main");}
 public void Freq(long hz){
   long before=bands.Current(); SetVerified(before,hz);
 }
 // Normal IC-910 operation assigns different RF bands to MAIN and SUB.
 // Never address a 2 m frequency to a 70 cm slot (or vice versa).
 public void TuneBand(string target,long? hz,int delta=0){
   var pair=bands.LastPair;
   if(pair==null||!pair.Valid)throw new ArgumentException("Read both bands first; tuning is blocked until band assignment is known.");
   if(target!="Main"&&target!="Sub")throw new ArgumentException("Select MAIN or SUB as the tuning target.");
   long previous=target=="Main"?pair.Main.Value:pair.Sub.Value;
   if(hz.HasValue&&BandPair.BandOf(hz.Value)!=BandPair.BandOf(previous))throw new ArgumentException(target.ToUpperInvariant()+" is on "+Rules.Band(previous)+". Select the matching RF band or use Swap MAIN/SUB first.");
   bands.SelectBand(target); long current=bands.Current();
   if(BandPair.BandOf(current)!=BandPair.BandOf(previous))throw new ArgumentException("Band assignment changed on the radio. Click Read both and review the frequencies before tuning.");
   SetVerified(current,hz??(current+delta));
 }
 void SetVerified(long before,long hz){
   Rules.Check(hz);
   if(BandPair.BandOf(before)!=BandPair.BandOf(hz))throw new ArgumentException("Frequency is outside the accessed RF band. Select the correct MAIN or SUB target.");
   link.Exchange(new byte[]{0x05}.Concat(CivCodec.EncodeFrequency(hz)).ToArray(),true);
   delay();long actual=bands.Current();
   if(actual!=hz){delay();actual=bands.Current();}
   if(actual!=hz)throw new IOException("Frequency write was not verified: requested "+Rules.MHz(hz)+" MHz; radio returned "+Rules.MHz(actual)+" MHz. Reconnect after checking the front panel.");
 }
 byte[] ReadModeData(){return CivCodec.ModeData(link.Exchange(new byte[]{0x04},false));}
 public void Mode(string mode,int width){
   if(width!=0)throw new ArgumentException("Use Auto passband in direct mode; select optional filters on the radio.");
   byte m=CivCodec.ModeCode(mode);
   byte[] before=ReadModeData();
   // Already selected: preserve the exact existing filter and make no write.
   if(before[0]==m)return;
   // IC-910 uses filter byte 01 (normal), 02 (narrow). Select the
   // documented normal filter when switching operating mode; no arbitrary
   // filter width or unsupported optional CW filter is requested.
   link.Exchange(new[]{(byte)0x06,m,(byte)0x01},true);
   delay();byte[] actual=ReadModeData();
   if(actual[0]!=m||actual[1]!=1){delay();actual=ReadModeData();}
   if(actual[0]!=m||actual[1]!=1)throw new IOException("Mode write not verified: requested "+mode+" / Normal; returned "+CivCodec.ModeName(actual[0])+" / "+CivCodec.FilterName(actual[1])+". Check radio before reconnecting.");
 }
 public SwapResult SwapBands(){
   // Old IC-910-specific Hamlib backend uses its XCHG operation on
   // the accessed SUB band to exchange the actual RF bands. Since
   // the command table describes B0 differently, and the owner's v1.5 test succeeded, execute
   // ONLY on explicit user request and require exact swapped readback.
   var before=bands.Read("direct CI-V pre-exchange");
   if(!before.Valid)throw new ArgumentException("Read both bands before exchange; no swap command sent.");
   string restore=bands.ActiveBand;
   if(restore!="Main"&&restore!="Sub")throw new ArgumentException("Original access band not identified; no swap command sent.");
   bands.SelectBand("Sub");
   string error=null;
   try{link.Exchange(new byte[]{0x07,0xB0},true);delay();}
   catch(RigError e){error=e.Message;}
   catch(BandUnavailable e){error=e.Message;}
   // One exchange command only. Even when ACK is missing, read back
   // actual state; never send any extra exchange / frequency write.
   var after=bands.Read("direct CI-V post-exchange",restore);
   bool verified=error==null&&after.Valid&&after.Main==before.Sub&&after.Sub==before.Main;
   vfoRequest=null;
   return new SwapResult{Before=before,After=after,Verified=verified,
      Note=verified?"MAIN and SUB frequencies exchanged and verified.":(error??"The two RF frequencies did not exchange exactly.")+" No frequency write attempted."};
 }
 public void SwitchBandVfo(string target,string selected){
   if(target!="Main"&&target!="Sub")throw new ArgumentException("Select MAIN or SUB.");
   if(selected!="A"&&selected!="B")throw new ArgumentException("Select VFO A or B.");
   var pair=bands.LastPair;
   if(pair==null||!pair.Valid)throw new ArgumentException("Read both bands before selecting a VFO.");
   long expected=target=="Main"?pair.Main.Value:pair.Sub.Value;
   Vfo(target); // verified MAIN or SUB access first
   link.Exchange(new[]{(byte)0x07,selected=="A"?(byte)0x00:(byte)0x01},true);
   delay();long actual=bands.Current();
   if(BandPair.BandOf(actual)!=BandPair.BandOf(expected))throw new IOException("VFO selection returned an unexpected RF band. Check radio and reconnect.");
   // The IC-910 does not provide a confirmed current A/B query in this
   // implementation, so the indication is deliberately request-only.
   vfoRequest="VFO "+selected+" requested";
 }
 public void Vfo(string vfo){
   if(vfo=="Main"||vfo=="Sub"){bands.SelectBand(vfo);vfoRequest=null;var p=bands.LastPair;if(p!=null&&p.Valid&&bands.Identify(bands.Current())!=vfo)throw new ArgumentException("Band assignment changed; click Read both.");}
   else if(vfo=="VFOA"||vfo=="VFOB"){link.Exchange(new[]{(byte)0x07,vfo=="VFOA"?(byte)0:(byte)1},true);vfoRequest=vfo+" requested";}
   else throw new ArgumentException("Unsupported VFO.");
 }
 int? Optional(Func<int> read){try{return read();}catch(RigError){return null;}catch(BandUnavailable){return null;}}
 int Flag(byte code){var r=link.Exchange(new[]{(byte)0x16,code},false);if(r.Length!=8||r[6]>1)throw new BandUnavailable("Tone flag not reported.");return r[6];}
 void SetFlag(byte code,int flag){link.Exchange(new[]{(byte)0x16,code,(byte)flag},true);}
 void SetToneFrequency(byte code,int hz){link.Exchange(new[]{(byte)0x1B,code}.Concat(CivCodec.EncodeTone(hz)).ToArray(),true);}
 public ToneState ReadTone(){return new ToneState{Tx=Optional(()=>CivCodec.DecodeTone(link.Exchange(new byte[]{0x1B,0x00},false))),Rx=Optional(()=>CivCodec.DecodeTone(link.Exchange(new byte[]{0x1B,0x01},false))),Encode=Optional(()=>Flag(0x42)),Squelch=Optional(()=>Flag(0x43))};}
 public void SetTone(int type,int tx,int rx){
   if(type==0){SetFlag(0x43,0);SetFlag(0x42,0);}
   else if(type==1){SetToneFrequency(0x00,tx);SetFlag(0x43,0);SetFlag(0x42,1);}
   else if(type==2){SetToneFrequency(0x01,rx);SetFlag(0x42,0);SetFlag(0x43,1);}
   else throw new ArgumentException("Invalid tone mode.");
 }
 public void Dispose(){link.Dispose();}
}
}

