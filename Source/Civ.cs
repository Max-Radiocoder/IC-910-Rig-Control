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
  // One shared physical-serial AND fixture gate, exact read payloads only.
  // 03 is a frequency READ; 05 and all status/control writes are excluded.
  public static void ValidateTelemetryRead(byte[] p){
    if(p==null||(!p.SequenceEqual(new byte[]{0x03})&&!p.SequenceEqual(new byte[]{0x15,0x02})&&!p.SequenceEqual(new byte[]{0x1C,0x00})))
      throw new ArgumentException("Not a permitted telemetry query.");
  }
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
  // IC-910 0C/0D: three little-endian BCD bytes in 100 Hz units.
  public static byte[] EncodeOffset(int hz){
    if(hz<0||hz%100!=0||hz/100>999999)throw new ArgumentException("Invalid duplex offset.");
    int n=hz/100;return new[]{ToBcd(n%100),ToBcd(n/100%100),ToBcd(n/10000)};
  }
  public static int DecodeOffset(byte[] f){
    if(f==null||f.Length!=9||f[4]!=0x0C)throw new BandUnavailable("Unexpected duplex offset readback.");
    return (Bcd(f[5])+Bcd(f[6])*100+Bcd(f[7])*10000)*100;
  }
  // Icom CI-V RF PWR level format: four BCD digits, MSB first, 0000-0255.
  public static byte[] EncodeLevel(int raw){
    if(raw<0||raw>255)throw new ArgumentException("Invalid RF power level.");
    return new[]{ToBcd(raw/100),ToBcd(raw%100)};
  }
  public static int DecodePower(byte[] f){
    if(f==null||f.Length!=9||f[4]!=0x14||f[5]!=0x0A)throw new BandUnavailable("Unexpected RF power level reply.");
    int raw=Bcd(f[6])*100+Bcd(f[7]);
    if(raw>255)throw new BandUnavailable("RF power level outside 0-255.");
    return raw;
  }
  public static int DecodeSignal(byte[] f){
    if(f==null||f.Length!=9||f[4]!=0x15||f[5]!=0x02)throw new BandUnavailable("Unexpected S-meter readback.");
    int raw=Bcd(f[6])*100+Bcd(f[7]);if(raw>255)throw new BandUnavailable("S-meter value outside 0-255.");
    return raw;
  }
  public static bool DecodeTxState(byte[] f){
    if(f==null||f.Length!=8||f[4]!=0x1C||f[5]!=0x00||f[6]>1)throw new BandUnavailable("RX/TX status not reported.");
    return f[6]==1;
  }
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
 public byte[] ExchangeTelemetry(byte[] payload){
   // Use the same exact read whitelist exercised by the offline fixtures.
   CivCodec.ValidateTelemetryRead(payload);
   return ExchangeCore(payload,false,port.BaudRate>=4800?450:1600);
 }
 public byte[] Exchange(byte[] payload,bool ack){return ExchangeCore(payload,ack,1600);}
 byte[] ExchangeCore(byte[] payload,bool ack,int limit) {
   byte[] tx=CivCodec.Frame(address,payload);
   var decoder=new CivDecoder();port.DiscardInBuffer();trace("TX "+CivCodec.Hex(tx));port.Write(tx,0,tx.Length);
   var timer=Stopwatch.StartNew();
   while(timer.ElapsedMilliseconds<limit){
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
         if(explicitRestore!=null&&pair!=null&&pair.Valid&&restored!=(restore=="Main"?pair.Main.Value:pair.Sub.Value))throw new BandUnavailable("Requested access band does not match exact readback.");
         ActiveBand=restore;
       }catch(Exception e){throw new IOException("Unable to confirm restoration of "+restore+". Check radio front panel and reconnect.",e);}
     }
   }
   if(pair.Valid)last=pair; return pair;
 }
}
sealed class TuneSafetyException:Exception { public readonly BandPair Before,After; public TuneSafetyException(string message,BandPair before=null,BandPair after=null,Exception inner=null):base(message,inner){Before=before;After=after;} }
sealed class DuplexReviewException:Exception { public readonly BandPair Pair; public DuplexReviewException(string message,BandPair pair):base(message){Pair=pair;} }
sealed class TuneResult { public BandPair Before,After; public long TargetHz; }
sealed class PassiveSample {
 public long? Hz;public bool? Tx;
 public bool MeterSampled;public int? RawSignal,Signal;
}
sealed class DirectRig:IRig {
 readonly ICivLink link;readonly CivBandAccess bands;readonly Action delay;readonly object frequencyGate=new object();DateTime nextMeterRetry=DateTime.MinValue,nextTxRetry=DateTime.MinValue,nextTxFrequencyRetry=DateTime.MinValue;bool txQueryRejected;string vfoRequest;
 public DirectRig(ICivLink l,Action wait=null){link=l;delay=wait??(()=>Thread.Sleep(250));bands=new CivBandAccess(l,wait);}
 public static DirectRig Open(string com,int baud,string addr,Action<string> log=null){return new DirectRig(new SerialCivLink(com,baud,addr,log));}
 // Passive polling never sends a selector, mode write or frequency write.
 public long ReadFrequencyPassive(){lock(frequencyGate){long hz=bands.Current();if(!Rules.InBand(hz))throw new BandUnavailable("Current frequency outside supported RF bands.");return hz;}}
 public long ReadFrequencyResilient(){
   lock(frequencyGate){
     long hz;
     try{hz=bands.Current();}
     catch(BandUnavailable){delay();hz=bands.Current();}
     catch(RigError){delay();hz=bands.Current();}
     if(!Rules.InBand(hz))throw new BandUnavailable("Current frequency outside supported RF bands.");
     return hz;
   }
 }
 // One serialized poll. The only permitted control payloads here are READS:
 // frequency 03, S-meter 15 02 and optional RX/TX condition 1C 00.
 // Some earlier IC-910 firmware rejects 1C 00. No 1C data byte is ever sent.
 byte[] Telemetry(byte[] payload){
   // Validate BEFORE choosing a real or recorded transport. The v1.12
   // tests previously bypassed the physical serial whitelist.
   CivCodec.ValidateTelemetryRead(payload);
   var serial=link as SerialCivLink;
   return serial!=null?serial.ExchangeTelemetry(payload):link.Exchange(payload,false);
 }
 int? ReadSignalOptional(){
   if(DateTime.UtcNow<nextMeterRetry)return null;
   try{return CivCodec.DecodeSignal(Telemetry(new byte[]{0x15,0x02}));}
   catch(RigError){nextMeterRetry=DateTime.UtcNow.AddSeconds(10);return null;}
   catch(BandUnavailable){nextMeterRetry=DateTime.UtcNow.AddSeconds(5);return null;}
 }
 bool? ReadTxOptional(){
   if(txQueryRejected||DateTime.UtcNow<nextTxRetry)return null;
   try{return CivCodec.DecodeTxState(Telemetry(new byte[]{0x1C,0x00}));}
   catch(RigError){txQueryRejected=true;return null;}
   catch(BandUnavailable){nextTxRetry=DateTime.UtcNow.AddSeconds(10);return null;}
 }
 public PassiveSample ReadPassiveSample(bool includeMeter,long? mainRx=null){
   lock(frequencyGate){
     var sample=new PassiveSample{Tx=ReadTxOptional()};
     // Confirmed TX: attempt only a read-only current-frequency query.
     // Older radios may hold RX or return the accessed SUB frequency.
     // No band selectors, meter requests or writes during confirmed TX.
     if(sample.Tx==true){
       if(DateTime.UtcNow>=nextTxFrequencyRetry){
         try{long hz=CivCodec.Frequency(Telemetry(new byte[]{0x03}));if(Rules.InBand(hz))sample.Hz=hz;else nextTxFrequencyRetry=DateTime.UtcNow.AddSeconds(1);}
         catch(RigError){nextTxFrequencyRetry=DateTime.UtcNow.AddSeconds(1);}
         catch(BandUnavailable){nextTxFrequencyRetry=DateTime.UtcNow.AddSeconds(1);}
       }
       return sample;
     }
     nextTxFrequencyRetry=DateTime.MinValue;
     sample.Hz=ReadFrequencyResilient();
     // PTT may begin between status and frequency reads. Recheck only
     // when an ostensibly RX sample changes the known MAIN frequency.
     if(sample.Tx==false&&mainRx.HasValue&&sample.Hz!=mainRx&&BandPair.BandOf(mainRx.Value)==BandPair.BandOf(sample.Hz.Value)){
       bool? again=ReadTxOptional();
       if(again==true){sample.Tx=true;return sample;}
       if(!again.HasValue)sample.Tx=null;
     }
     if(includeMeter){sample.MeterSampled=true;sample.RawSignal=ReadSignalOptional();}
     return sample;
   }
 }
 public State Read(){
   var s=new State{Hz=bands.Current(),Width=-1,Vfo="Current (not yet identified)"};
   s.Vfo=bands.Identify(s.Hz)??bands.ActiveBand??s.Vfo; byte[] m=null; try{m=ReadModeData();}catch(RigError){}catch(BandUnavailable){}
   s.Mode=m==null?"Unknown":CivCodec.ModeName(m[0]);s.FilterLabel=m==null?null:CivCodec.FilterName(m[1]);
   // Report filter selection but do not guess
   // a bandwidth in direct mode. Use normal front-panel filter selection.
   if(vfoRequest!=null)s.Vfo+=" / "+vfoRequest;
   s.RawSignal=ReadSignalOptional();
   return s;
 }
 public BandPair ActivateBand(string target){
   if(target!="Main"&&target!="Sub")throw new ArgumentException("Choose MAIN or SUB.");
   lock(frequencyGate){
     var result=bands.Read("direct CI-V access band",target);
     if(!result.Valid)throw new TuneSafetyException("Unable to verify the selected band. Read both before further control.",result);
     return result;
   }
 }
 public BandPair ReadBands(){return bands.Read("direct IC-910 CI-V");}
 public BandPair ProbeBands(string restore){return bands.Read("direct IC-910 CI-V snapshot",restore=="Sub"?"Sub":"Main");}
 public void Freq(long hz){
   long before=bands.Current(); SetVerified(before,hz);
 }
 // Normal IC-910 operation assigns different RF bands to MAIN and SUB.
 // Never address a 2 m frequency to a 70 cm slot (or vice versa).
 public TuneResult TuneBand(string target,long? hz,int delta=0){
   lock(frequencyGate){
     var cached=bands.LastPair;
     if(cached==null||!cached.Valid)throw new ArgumentException("Read both bands first; tuning is blocked until band assignment is known.");
     if(target!="Main"&&target!="Sub")throw new ArgumentException("Select MAIN or SUB as the tuning target.");
     long cachedTarget=target=="Main"?cached.Main.Value:cached.Sub.Value;
     if(hz.HasValue&&BandPair.BandOf(hz.Value)!=BandPair.BandOf(cachedTarget))throw new ArgumentException(target.ToUpperInvariant()+" is on "+Rules.Band(cachedTarget)+". Select the matching RF band or use Swap MAIN/SUB first.");
     BandPair before=null,after=null;
     try{
       // The user requested a write: obtain both actual frequencies before
       // writing, not a stale display value. Never guess assignment from a poll.
       before=bands.Read("direct CI-V pre-tune");
       if(!before.Valid)throw new TuneSafetyException("Unable to read both bands before tuning. No frequency write sent.",before);
       if(BandPair.BandOf(before.Main.Value)!=BandPair.BandOf(cached.Main.Value)||BandPair.BandOf(before.Sub.Value)!=BandPair.BandOf(cached.Sub.Value))
         throw new TuneSafetyException("MAIN/SUB RF assignment changed. No frequency write sent. Read both and review.",before,before);
       long start=target=="Main"?before.Main.Value:before.Sub.Value;
       long opposite=target=="Main"?before.Sub.Value:before.Main.Value;
       long desired=hz??(start+delta);
       Rules.Check(desired);
       if(BandPair.BandOf(desired)!=BandPair.BandOf(start))throw new ArgumentException("Tuning step would leave the selected RF band.");
       bands.SelectBand(target);long actual=bands.Current();
       if(actual!=start)throw new TuneSafetyException("Radio frequency changed during target verification. No frequency write sent.",before);
       if(actual!=desired)SetVerified(actual,desired);
       after=bands.Read("direct CI-V post-tune");
       if(!after.Valid)throw new TuneSafetyException("Unable to verify both bands after tuning. Check radio and Read both.",before,after);
       long changed=target=="Main"?after.Main.Value:after.Sub.Value;
       long other=target=="Main"?after.Sub.Value:after.Main.Value;
       if(changed!=desired||other!=opposite)throw new TuneSafetyException("Frequency verification failed: target expected "+Rules.MHz(desired)+", returned "+Rules.MHz(changed)+"; other band was "+Rules.MHz(opposite)+", now "+Rules.MHz(other)+" MHz. No corrective write attempted.",before,after);
       return new TuneResult{Before=before,After=after,TargetHz=desired};
     }catch(TuneSafetyException){throw;}
      catch(ArgumentException){throw;}
      catch(Exception e){throw new TuneSafetyException("Tune could not be verified: "+e.Message+" Check the radio and Read both. No automatic retry or corrective write.",before,after,e);}
   }
 }
 void SetVerified(long before,long hz){
   Rules.Check(hz);
   if(BandPair.BandOf(before)!=BandPair.BandOf(hz))throw new ArgumentException("Frequency is outside the accessed RF band. Select the correct MAIN or SUB target.");
   link.Exchange(new byte[]{0x05}.Concat(CivCodec.EncodeFrequency(hz)).ToArray(),true);
   delay();long actual=bands.Current();
   if(actual!=hz){delay();actual=bands.Current();}
   if(actual!=hz)throw new IOException("Frequency write was not verified: requested "+Rules.MHz(hz)+" MHz; radio returned "+Rules.MHz(actual)+" MHz. Reconnect after checking the front panel.");
 }
 // RF PWR is the control setting, not a measurement of transmitted watts.
 // In normal mode MAIN is transmit/receive. Intentionally access MAIN for
 // this action and restore the original access slot. No PTT is sent.
 public PowerResult Power(int raw,bool apply){
   if(raw<0||raw>255)throw new ArgumentException("Invalid RF power level.");
   lock(frequencyGate){
     var cached=bands.LastPair;
     if(cached==null||!cached.Valid)throw new ArgumentException("Read both bands before RF power control.");
     BandPair before=null,after=null;bool started=false;int? actual=null;string restore=null;
     try{
       before=bands.Read("direct CI-V pre-power");
       if(!before.Valid)throw new TuneSafetyException("Cannot read both bands before RF power control; no power write sent.",before);
       if(BandPair.BandOf(before.Main.Value)!=BandPair.BandOf(cached.Main.Value)||BandPair.BandOf(before.Sub.Value)!=BandPair.BandOf(cached.Sub.Value))
         throw new TuneSafetyException("MAIN/SUB assignment changed; no power write sent. Review and Read both.",before,before);
       restore=bands.ActiveBand;
       try{
         if(restore!="Main")bands.SelectBand("Main");
         if(bands.Current()!=before.Main.Value)throw new TuneSafetyException("MAIN frequency changed; no power write sent.",before);
         // Query is optional on this old model. If not reported, do not
         // assume the knob's prior value. Explicit Apply is still documented.
         actual=Optional(()=>CivCodec.DecodePower(link.Exchange(new byte[]{0x14,0x0A},false)));
         if(apply){
           if(!actual.HasValue||actual.Value!=raw){
             started=true;
             link.Exchange(new byte[]{0x14,0x0A}.Concat(CivCodec.EncodeLevel(raw)).ToArray(),true);
             delay();
             actual=Optional(()=>CivCodec.DecodePower(link.Exchange(new byte[]{0x14,0x0A},false)));
           }
         }
       }finally{
         if(restore=="Sub"&&bands.ActiveBand!="Sub")bands.SelectBand("Sub");
       }
       after=bands.Read("direct CI-V post-power",restore);
       if(!after.Valid||after.Main!=before.Main||after.Sub!=before.Sub)throw new TuneSafetyException("Radio frequencies changed or could not be verified after power operation; no corrective write.",before,after);
       if(apply&&actual.HasValue&&actual.Value!=raw)throw new TuneSafetyException("RF power readback differs from request; check radio. No retry.",before,after);
       return new PowerResult{Before=before,After=after,Applied=apply,Requested=raw,Level=actual};
     }catch(TuneSafetyException){throw;}
      catch(Exception e){throw new TuneSafetyException((started?"RF power not verified: ":"RF power read failed (no write sent): ")+e.Message+" No automatic retry.",before,after,e);}
   }
 }
 // Explicit only; pause passive polling in the UI throughout this transaction.
 // Never set frequency, PTT, tone or mode. Verify RF assignment and RX before
 // any duplex write; no automatic retry or correction after uncertain ACK.
 public RepeaterResult Repeater(string target,long expected,int choice,bool apply){
   lock(frequencyGate){
     var cached=bands.LastPair;
     if(target!="Main")throw new ArgumentException("Normal-mode repeater operation requires MAIN. Swap MAIN/SUB first.");if(cached==null||!cached.Valid)throw new ArgumentException("Read both first.");
     BandPair before=null,after=null;bool writeStarted=false;string restore=null;
     try{
       before=bands.Read("direct CI-V pre-duplex");
       if(!before.Valid)throw new TuneSafetyException("Cannot read both bands. No duplex write sent.",before);
       restore=bands.ActiveBand;
       if(BandPair.BandOf(before.Main.Value)!=BandPair.BandOf(cached.Main.Value)||BandPair.BandOf(before.Sub.Value)!=BandPair.BandOf(cached.Sub.Value))
         throw new DuplexReviewException("MAIN/SUB assignment changed. Review the refreshed bands and click Apply duplex again. No duplex write sent.",before);
       long hz=target=="Main"?before.Main.Value:before.Sub.Value;
       if(apply&&hz!=expected)throw new DuplexReviewException("RX changed since the preview. Review the refreshed RX/TX and click Apply duplex again. No duplex write sent.",before);
       var plan=RepeaterPlan.For(hz,apply?choice:1,!apply);
       if(restore!=target)bands.SelectBand(target);
       if(bands.Current()!=hz)throw new TuneSafetyException("Selected RX changed; no duplex write sent.",before);
       if(ReadModeData()[0]!=5)throw new ArgumentException("Repeater controls require FM on the selected band.");
       int offset=CivCodec.DecodeOffset(link.Exchange(new byte[]{0x0C},false));
       int? direction=null;
       if(apply){
         if(plan.Direction!=0&&offset!=plan.Offset){
           writeStarted=true;
           link.Exchange(new byte[]{0x0D}.Concat(CivCodec.EncodeOffset(plan.Offset)).ToArray(),true);
           delay();offset=CivCodec.DecodeOffset(link.Exchange(new byte[]{0x0C},false));
           if(offset!=plan.Offset)throw new TuneSafetyException("Duplex offset did not match readback; direction was not written. Check radio and Read both.",before);
         }
         // Explicit direction setting, including simplex. Offset is retained
         // in simplex; it is inactive. See radio front panel for confirmation.
         writeStarted=true;
         link.Exchange(new byte[]{0x0F,plan.Direction==0?(byte)0x10:plan.Direction<0?(byte)0x11:(byte)0x12},true);
         delay();
       }
       if(apply){offset=CivCodec.DecodeOffset(link.Exchange(new byte[]{0x0C},false));if(plan.Direction!=0&&offset!=plan.Offset)throw new TuneSafetyException("Duplex offset differs after direction setting; check radio. No retry.",before);}
       direction=Optional(()=>{
         var f=link.Exchange(new byte[]{0x0F},false);
         if(f.Length!=7||f[4]!=0x0F||f[5]<0x10||f[5]>0x12)throw new BandUnavailable("Duplex direction not reported.");
         return f[5]==0x10?0:f[5]==0x11?-1:1;
       });
       after=bands.Read("direct CI-V post-duplex",restore);
       if(!after.Valid||after.Main!=before.Main||after.Sub!=before.Sub)
         throw new TuneSafetyException("RX frequencies changed or could not be verified after duplex operation. No corrective write attempted.",before,after);
       if(apply&&direction.HasValue&&direction.Value!=plan.Direction)
         throw new TuneSafetyException("Duplex direction readback differs from request. Check radio; no retry.",before,after);
       return new RepeaterResult{After=after,Requested=plan,Applied=apply,Offset=offset,Direction=direction};
     }catch(TuneSafetyException){throw;}
      catch(DuplexReviewException){throw;}catch(ArgumentException){if(!writeStarted)throw;throw new TuneSafetyException("Duplex operation interrupted; check radio and Read both.",before,after);}
      catch(Exception e){throw new TuneSafetyException((writeStarted?"Duplex could not be verified: ":"Duplex read failed (no write sent): ")+e.Message+" No automatic retry.",before,after,e);}
   }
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









