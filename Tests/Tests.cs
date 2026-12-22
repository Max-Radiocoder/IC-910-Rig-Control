using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace IC910 {
sealed class DelayedRig:IRig {
 readonly Demo inner=new Demo();int active;public bool Overlap;public int ReadCount,BandCount;
 T Guard<T>(Func<T> f){if(Interlocked.Increment(ref active)!=1)Overlap=true;try{Thread.Sleep(220);return f();}finally{Interlocked.Decrement(ref active);}}
 public State Read(){ReadCount++;return Guard(()=>inner.Read());}
 public BandPair ReadBands(){BandCount++;return Guard(()=>inner.ReadBands());}
 public BandPair ProbeBands(string x){return Guard(()=>inner.ProbeBands(x));}
 public void Freq(long hz){Guard(()=>{inner.Freq(hz);return true;});}
 public void Mode(string m,int w){Guard(()=>{inner.Mode(m,w);return true;});}
 public void Vfo(string v){Guard(()=>{inner.Vfo(v);return true;});}
 public ToneState ReadTone(){return Guard(()=>inner.ReadTone());}
 public void SetTone(int type,int tx,int rx){Guard(()=>{inner.SetTone(type,tx,rx);return true;});}
 public void Dispose(){inner.Dispose();}
}
sealed class RecordedRadio:ICivLink {
 public string Active="Sub";public bool RejectSub,LostMainAck,IgnoreWrite,IgnoreMode,IgnoreSwap;public byte MainMode=5,SubMode=5,MainFilter=1,SubFilter=1;public List<string> Commands=new List<string>();
 public long Main=145875154,Sub=437341339,AlternateMain=145500000,AlternateSub=435500000;public byte MainVfo,SubVfo; public int Tx=885,Rx=885,Encode=0,Squelch=0;
 static byte[] Answer(params byte[] p){return new byte[]{0xFE,0xFE,0xE0,0x60}.Concat(p).Concat(new byte[]{0xFD}).ToArray();}
 public byte[] Exchange(byte[] p,bool ack){
   Commands.Add(CivCodec.Hex(p));
   if(p[0]==0x07){if(p[1]==0xB0){if(!IgnoreSwap){long old=Main;Main=Sub;Sub=old;old=AlternateMain;AlternateMain=AlternateSub;AlternateSub=old;var v=MainVfo;MainVfo=SubVfo;SubVfo=v;v=MainMode;MainMode=SubMode;SubMode=v;v=MainFilter;MainFilter=SubFilter;SubFilter=v;}return Answer(0xFB);}if(p[1]==0||p[1]==1){if(Active=="Main"&&MainVfo!=p[1]){long old=Main;Main=AlternateMain;AlternateMain=old;MainVfo=p[1];}else if(Active=="Sub"&&SubVfo!=p[1]){long old=Sub;Sub=AlternateSub;AlternateSub=old;SubVfo=p[1];}return Answer(0xFB);}if(p[1]==0xD0){Active="Main";if(LostMainAck){LostMainAck=false;throw new BandUnavailable("Lost ACK");}}if(p[1]==0xD1){if(RejectSub){RejectSub=false;throw new RigError("Sub",-9);}Active="Sub";}return Answer(0xFB);}
   if(p[0]==3)return Answer(new byte[]{3}.Concat(CivCodec.EncodeFrequency(Active=="Main"?Main:Sub)).ToArray());
   if(p[0]==4)return Answer(4,Active=="Main"?MainMode:SubMode,Active=="Main"?MainFilter:SubFilter);
   if(p[0]==0x15)return Answer(0x15,0x02,0x01,0x23);
   if(p[0]==5){long hz=CivCodec.Frequency(Answer(new byte[]{3}.Concat(p.Skip(1)).ToArray()));if(!IgnoreWrite){if(Active=="Main")Main=hz;else Sub=hz;}return Answer(0xFB);}
   if(p[0]==6){if(p.Length!=3||p[1]==4||p[2]!=1)throw new RigError("CI-V "+CivCodec.Hex(p)+" (radio rejected)",-9);if(!IgnoreMode){if(Active=="Main"){MainMode=p[1];MainFilter=p[2];}else{SubMode=p[1];SubFilter=p[2];}}return Answer(0xFB);}
   if(p[0]==0x1B){if(ack){int tone=CivCodec.DecodeTone(Answer(p));if(p[1]==0)Tx=tone;else Rx=tone;return Answer(0xFB);}return Answer(new byte[]{0x1B,p[1]}.Concat(CivCodec.EncodeTone(p[1]==0?Tx:Rx)).ToArray());}
   if(p[0]==0x16){if(ack){if(p[1]==0x42)Encode=p[2];else Squelch=p[2];return Answer(0xFB);}return Answer(0x16,p[1],(byte)(p[1]==0x42?Encode:Squelch));}
   throw new Exception("Unexpected command "+CivCodec.Hex(p));
 }
 public void Dispose(){}
}
static class Test {
 static int checks;
 static void Assert(bool c,string m){if(!c)throw new Exception("FAIL: "+m);checks++;Console.WriteLine("PASS: "+m);}
 static bool Fails(System.Action f){try{f();return false;}catch(Exception){return true;}}
 static Reply Data(string key,string value){var r=new Reply();r.Fields[key]=value;return r;}
 static BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static T Get<T>(MainForm f,string n){return (T)typeof(MainForm).GetField(n,Flags).GetValue(f);}
 static void Set(MainForm f,string n,object v){typeof(MainForm).GetField(n,Flags).SetValue(f,v);}
 static object Call(MainForm f,string n,params object[] a){return typeof(MainForm).GetMethod(n,Flags).Invoke(f,a);}
 static void Pump(Task t){DateTime deadline=DateTime.UtcNow.AddSeconds(15);while(!t.IsCompleted&&DateTime.UtcNow<deadline){Application.DoEvents();Thread.Sleep(10);}if(!t.IsCompleted)throw new Exception("UI operation timed out");t.GetAwaiter().GetResult();Application.DoEvents();}
 [STAThread]public static void Main(string[] args){
  Assert(Rules.ParseMHz("145.500000")==145500000,"MHz to integer Hz");
  Assert(Rules.ParseMHz("1296.100001")==1296100001,"23 cm / 1 Hz resolution");
  Assert(Fails(()=>Rules.ParseMHz("145.1234567")),"reject sub-Hz precision");
  Assert(Fails(()=>Rules.ParseMHz("155.0")),"reject unsupported band");
  Assert(Rules.Tones.Length==50&&Rules.Tones.Distinct().Count()==50,"50 standard PL tones");
  using(var r=new Demo()){
   var b=r.ReadBands();Assert(b.Valid&&b.Main==145500000&&b.Sub==435100000,"distinct MAIN and SUB in demo");
   r.Freq(145600000);Assert(r.ReadBands().Main==145600000&&r.ReadBands().Sub==435100000,"MAIN tuning does not alter SUB");
   r.Vfo("Sub");r.Freq(435200000);Assert(r.ReadBands().Main==145600000&&r.ReadBands().Sub==435200000,"SUB tuning does not alter MAIN");
   r.Mode("FM",0);r.SetTone(1,1000,885);Assert(r.ReadTone().Tx==1000&&r.ReadTone().Encode==1,"TX PL 100 Hz");
   r.SetTone(2,1000,1230);Assert(r.ReadTone().Rx==1230&&r.ReadTone().Squelch==1,"TSQL 123 Hz");
   r.SetTone(0,1000,1230);Assert(r.ReadTone().Encode==0&&r.ReadTone().Squelch==0,"PL off");
   r.ProbeBands("Main");Assert(r.Read().Vfo=="Main","manual probe restores selected VFO in simulation");
  }
  Assert(Reply.Parse(new StringReader("get_freq:\nFrequency: 145500000\nRPRT 0\n"),@"\get_freq").Get("Frequency")=="145500000","ERP get_freq parse");
  Assert(Reply.Parse(new StringReader("get_vfo_info: Main\nFreq: 145500000\nMode: FM\nWidth: 15000\nRPRT 0\n"),@"\get_vfo_info Main").Get("Freq")=="145500000","ERP get_vfo_info parse");
  Assert(Reply.Parse(new StringReader("get_ctcss_tone:\nCTCSS Tone: 1000\nRPRT 0\n"),@"\get_ctcss_tone").Get("CTCSS Tone")=="1000","ERP tone in tenths of Hz");
  Assert(Fails(()=>Reply.Parse(new StringReader("RPRT -11\n"),@"\get_vfo_info Main")),"handle standalone negative RPRT");
  Assert(Fails(()=>Reply.Parse(new StringReader("get_freq:\nFrequency: 145500000\n"),@"\get_freq")),"reject missing end marker");
  Assert(Hamlib.Args("COM3",9600,"60",49321,true).Contains("-m 3044 -r COM3 -s 9600 -c 0x60 -P NONE -T 127.0.0.1"),"known-working COM3 parameters retained / no PTT");
  List<string> cmds=new List<string>();
  var reader=new BandReader(c=>{cmds.Add(c);return Data("Freq",c.EndsWith("Main")?"145500000":"435100000");});
  var a=reader.Read();Assert(a.Valid&&a.Main==145500000&&a.Sub==435100000&&cmds.Count==2,"band reader explicit get_vfo_info MAIN and SUB");
  cmds.Clear();
  reader=new BandReader(c=>{cmds.Add(c);if(c.StartsWith(@"\get_vfo_info"))return Data("Freq","145500000");if(c.StartsWith(@"\set_vfo_opt"))return new Reply();return Data("Frequency",c.EndsWith("Main")?"145600000":"435200000");});
  a=reader.Read();Assert(a.Valid&&a.Main==145600000&&a.Sub==435200000,"duplicate-band response triggers targeted-frequency fallback");
  Assert(cmds.Last()==@"\set_vfo_opt 0","restore ordinary mode after explicit addressing");
  cmds.Clear();a=reader.Read();Assert(a.Valid&&cmds.First()==@"\set_vfo_opt 1"&&cmds.Count==4,"successful addressing method reused");
  reader=new BandReader(c=>{if(c.StartsWith(@"\set_vfo_opt"))return new Reply();return Data("Frequency","145500000");});
  Assert(!reader.Read().Valid,"never label a duplicate-band read as MAIN and SUB");
  cmds.Clear();reader=new BandReader(c=>{cmds.Add(c);if(c.StartsWith(@"\get_vfo_info")||c.EndsWith("Sub"))throw new RigError(c,-11);if(c.StartsWith(@"\set_vfo_opt"))return new Reply();return Data("Frequency","145500000");});
  Assert(!reader.Read().Valid&&cmds.Last()==@"\set_vfo_opt 0","unsupported secondary query fails without leaving VFO addressing enabled");
  reader=new BandReader(c=>{if(c.StartsWith(@"\get_vfo_info"))throw new RigError(c,-11);if(c==@"\set_vfo_opt 0")throw new RigError(c,-11);if(c==@"\set_vfo_opt 1")return new Reply();return Data("Frequency",c.EndsWith("Main")?"145500000":"435100000");});
  Assert(Fails(()=>reader.Read()),"failure restoring command mode is fatal before writes");
  byte[] mainFrame={0xFE,0xFE,0xE0,0x60,0x03,0x54,0x51,0x87,0x45,0x01,0xFD};
  byte[] subFrame={0xFE,0xFE,0xE0,0x60,0x03,0x39,0x13,0x34,0x37,0x04,0xFD};
  Assert(CivCodec.Frequency(mainFrame)==145875154&&CivCodec.Frequency(subFrame)==437341339,"decode actual radio diagnostic frames, exact 1 Hz precision");
  Assert(CivCodec.EncodeFrequency(437341339).SequenceEqual(subFrame.Skip(5).Take(5)),"frequency BCD encoding matches the report");
  Assert(CivCodec.Frame(0x60,0x07,0xD0).SequenceEqual(new byte[]{0xFE,0xFE,0x60,0xE0,0x07,0xD0,0xFD}),"MAIN select frame matches successful diagnostic");
  Assert(CivCodec.Frame(0x60,0x07,0xD1).SequenceEqual(new byte[]{0xFE,0xFE,0x60,0xE0,0x07,0xD1,0xFD}),"SUB select frame matches successful diagnostic");
  var fixture=new RecordedRadio();var access=new CivBandAccess(fixture,()=>{});
  var verified=access.Read("fixture");
  Assert(verified.Valid&&verified.Main==145875154&&verified.Sub==437341339&&fixture.Active=="Sub","read both exact logged frequencies and preserve original SUB selection");
  Assert(fixture.Commands.SequenceEqual(new[]{"03","07 D0","03","07 D1","03","03"}),"same diagnostic sequence including final verification");
  fixture.Active="Main";fixture.Commands.Clear();verified=access.Read("fixture");
  Assert(verified.Valid&&fixture.Active=="Main"&&fixture.Commands.Last()=="03","restores and verifies MAIN selection");
  fixture.Active="Sub";fixture.RejectSub=true;verified=access.Read("fixture");
  Assert(!verified.Valid&&fixture.Active=="Sub","rejected selection does not invent second-band data, restores SUB");
  fixture.Active="Sub";fixture.LostMainAck=true;verified=access.Read("fixture");
  Assert(!verified.Valid&&fixture.Active=="Sub","lost acknowledgment after possible band change still restores known original");
  var relay=new HamlibCivLink(cmd=>Reply.Parse(new StringReader("send_raw: icom\nReply: 0xFE 0xFE 0x60 0xE0 0x03 0xFD 0xFE 0xFE 0xE0 0x60 0x03 0x39 0x13 0x34 0x37 0x04 0xFD\nRPRT 0\n"),cmd),"60");
  Assert(CivCodec.Frequency(relay.Exchange(new byte[]{0x03},false))==437341339,"relay parser excludes CT-17 echo and accepts actual radio frame");
  var counted=new HamlibCivLink(cmd=>Reply.Parse(new StringReader("send_raw: reply\nReply: "+(cmd.Contains(" 17 ")?"FE FE 60 E0 03 FD FE FE E0 60 03 39 13 34 37 04 FD":"FE FE 60 E0 03 FD")+"\nRPRT 0\n"),cmd),"60");
  Assert(CivCodec.Frequency(counted.Exchange(new byte[]{3},false))==437341339,"frequency read retries echo-only raw reply using recorded byte count");
  Assert(HamlibCivLink.RawCommand(0x60,new byte[]{7,0xD1},"icom")==@"\send_raw icom 0xFE;0xFE;0x60;0xE0;0x07;0xD1;0xFD","Hamlib relay transmits fixed CI-V selector");
  var echoOnly=new HamlibCivLink(cmd=>Reply.Parse(new StringReader("send_raw: icom\nReply: FE FE 60 E0 07 D0 FD\nRPRT 0\n"),cmd),"60");
  Assert(Fails(()=>echoOnly.Exchange(new byte[]{7,0xD0},true)),"echo alone is not accepted as acknowledgment");
  using(var direct=new DirectRig(new RecordedRadio(),()=>{})){
   var pair=direct.ReadBands();Assert(pair.Valid&&direct.Read().Hz==437341339&&direct.Read().Vfo=="Sub","direct engine readback and active-band identification");
   direct.Vfo("Main");direct.Freq(145875155);Assert(direct.Read().Hz==145875155&&direct.ReadBands().Sub==437341339,"direct tuning preserves other band");
   direct.SetTone(1,744,885);var pl=direct.ReadTone();Assert(pl.Encode==1&&pl.Squelch==0&&pl.Tx==744,"direct PL encoding control (simulated)");
   direct.SetTone(2,744,1230);pl=direct.ReadTone();Assert(pl.Encode==0&&pl.Squelch==1&&pl.Rx==1230,"direct tone squelch control (simulated)");
   direct.SetTone(0,744,1230);pl=direct.ReadTone();Assert(pl.Encode==0&&pl.Squelch==0,"direct PL off (simulated)");
   Assert(direct.Read().RawSignal==123&&direct.Read().Mode=="FM","direct mode and raw signal readback (simulated)");
  }
  var writeFixture=new RecordedRadio();
  using(var d=new DirectRig(writeFixture,()=>{})){
   Assert(Fails(()=>d.TuneBand("Main",145880000))&&!writeFixture.Commands.Any(c=>c.StartsWith("05 ")),"block tuning until a successful pair read");
   d.ReadBands();writeFixture.Commands.Clear();d.TuneBand("Main",null,5000);
   Assert(writeFixture.Main==145880154&&writeFixture.Sub==437341339&&writeFixture.Active=="Main","target MAIN independently, +5 kHz from actual radio frequency");
   Assert(writeFixture.Commands.SequenceEqual(new[]{"07 D0","03","05 54 01 88 45 01","03"}),"MAIN selects, reads, sends exact five BCD bytes, verifies after write");
   d.ReadBands();writeFixture.Commands.Clear();d.TuneBand("Sub",null,-5000);
   Assert(writeFixture.Main==145880154&&writeFixture.Sub==437336339&&writeFixture.Active=="Sub","target SUB independently, -5 kHz from actual radio frequency");
   writeFixture.Commands.Clear();
   Assert(Fails(()=>d.TuneBand("Sub",145500000))&&writeFixture.Commands.Count==0,"block cross-band change before sending any selection or write");
   writeFixture.IgnoreWrite=true;writeFixture.Commands.Clear();
   Assert(Fails(()=>d.TuneBand("Sub",null,5000))&&writeFixture.Commands.Count(c=>c.StartsWith("05 "))==1,"acknowledged but unverified write fails and never retries frequency write");
   writeFixture.IgnoreWrite=false;long temp=writeFixture.Main;writeFixture.Main=writeFixture.Sub;writeFixture.Sub=temp;writeFixture.Commands.Clear();
   Assert(Fails(()=>d.TuneBand("Sub",null,5000))&&!writeFixture.Commands.Any(c=>c.StartsWith("05 ")),"detect swapped RF assignment before writing");
  }
  byte[] actualModeFrame={0xFE,0xFE,0xE0,0x60,0x04,0x05,0x01,0xFD};
  byte[] actualMode=CivCodec.ModeData(actualModeFrame);
  Assert(CivCodec.ModeName(actualMode[0])=="FM"&&CivCodec.FilterName(actualMode[1])=="Normal","exact captured physical IC-910 mode reply 04 05 01 decodes FM/Normal");
  Assert(CivCodec.ModeCode("FM")==5&&CivCodec.ModeName(4)!="FM","FM is 05; never transmit erroneous RTTY mode 04");
  Assert(CivCodec.Frame(0x60,6,CivCodec.ModeCode("FM"),1).SequenceEqual(new byte[]{0xFE,0xFE,0x60,0xE0,0x06,0x05,0x01,0xFD}),"FM command with normal filter is correctly framed");
  var modeRadio=new RecordedRadio();
  using(var d=new DirectRig(modeRadio,()=>{})){
   Assert(d.Read().Mode=="FM"&&d.Read().FilterLabel=="Normal","direct engine reports captured FM mode and filter");
   modeRadio.Commands.Clear();d.Mode("FM",0);Assert(modeRadio.Commands.SequenceEqual(new[]{"04"}),"already FM: query only; no redundant mode write");
   modeRadio.SubFilter=2;modeRadio.Commands.Clear();d.Mode("FM",0);Assert(modeRadio.SubFilter==2&&modeRadio.Commands.SequenceEqual(new[]{"04"}),"already-FM narrow filter preserved");
   modeRadio.Commands.Clear();d.Mode("USB",0);Assert(modeRadio.Commands.SequenceEqual(new[]{"04","06 01 01","04"})&&modeRadio.MainMode==5&&modeRadio.SubMode==1,"USB command includes filter and verification, preserves MAIN mode");
   modeRadio.Commands.Clear();d.Mode("FM",0);Assert(modeRadio.Commands.SequenceEqual(new[]{"04","06 05 01","04"})&&modeRadio.SubMode==5,"FM uses 05/01 and verifies returned mode");
   modeRadio.IgnoreMode=true;modeRadio.Commands.Clear();Assert(Fails(()=>d.Mode("USB",0))&&modeRadio.Commands.Count(c=>c.StartsWith("06 "))==1,"ignored mode write fails without retrying write");
   Assert(d.ReadTone().Tx==885,"PL controls remain readable using corrected FM decoding");
  }
  var vfRadio=new RecordedRadio();
  using(var d=new DirectRig(vfRadio,()=>{})){
   Assert(Fails(()=>d.SwitchBandVfo("Main","B"))&&!vfRadio.Commands.Any(c=>c=="07 01"),"block A/B request if band pair not known");
   d.ReadBands();vfRadio.Commands.Clear();d.SwitchBandVfo("Main","B");var p=d.ReadBands();
   Assert(vfRadio.MainVfo==1&&vfRadio.SubVfo==0&&p.Main==145500000&&p.Sub==437341339,"MAIN B selection preserves SUB A and reads independent frequencies");
   Assert(vfRadio.Commands.Take(4).SequenceEqual(new[]{"07 D0","03","07 01","03"}),"MAIN B sends MAIN select, verifies band, selects VFO B, verifies RF band");
   d.SwitchBandVfo("Sub","B");p=d.ReadBands();
   Assert(vfRadio.MainVfo==1&&vfRadio.SubVfo==1&&p.Main==145500000&&p.Sub==435500000,"SUB B selection preserves MAIN B");
   d.SwitchBandVfo("Main","A");p=d.ReadBands();Assert(p.Main==145875154&&p.Sub==435500000,"MAIN A restores previous fixture slot without affecting SUB");
   d.SwitchBandVfo("Sub","A");p=d.ReadBands();Assert(p.Main==145875154&&p.Sub==437341339,"SUB A restores previous fixture slot without affecting MAIN");
  }
  using(var d=new Demo()){d.SwitchBandVfo("Main","B");Assert(d.ReadBands().Main==145800000&&d.ReadBands().Sub==435100000,"demo independently switches MAIN VFO");d.SwitchBandVfo("Sub","B");Assert(d.ReadBands().Main==145800000&&d.ReadBands().Sub==437500000,"demo independently switches SUB VFO");}
  var pairTest=BandPair.Create(145500000,435000000,"test");
  Assert(pairTest.TargetOf(145500000)=="Main"&&pairTest.TargetOf(435000000)=="Sub"&&pairTest.TargetOf(1296100000)==null,"presets route by RF band, nonexistent 23 cm assignment returns no target");
  Assert(BandPair.Create(435000000,145500000,"test").TargetOf(145500000)=="Sub","preset target follows exchanged RF band");
  var exchange=new RecordedRadio();
  using(var d=new DirectRig(exchange,()=>{})){
   var r=d.SwapBands();
   Assert(r.Verified&&r.Before.Main==145875154&&r.Before.Sub==437341339&&r.After.Main==437341339&&r.After.Sub==145875154,"verify exact MAIN/SUB exchange");
   Assert(exchange.Commands.Count(c=>c=="07 B0")==1&&!exchange.Commands.Any(c=>c.StartsWith("05 ")),"exchange sends exactly one swap and zero frequency writes");
   Assert(exchange.Active=="Sub","exchange preserves original access slot");
   exchange.Commands.Clear();exchange.IgnoreSwap=true;r=d.SwapBands();
   Assert(!r.Verified&&r.After.Valid&&exchange.Commands.Count(c=>c=="07 B0")==1&&!exchange.Commands.Any(c=>c.StartsWith("05 ")),"acknowledged ineffective exchange is not reported as success and never writes frequency");
  }
  using(var d=new Demo()){d.SwitchBandVfo("Main","B");var s=d.SwapBands();Assert(s.Verified&&s.After.Main==435100000&&s.After.Sub==145800000,"demo swap exchanges RF assignments with selected VFO");d.SwitchBandVfo("Sub","A");Assert(d.ReadBands().Sub==145500000,"demo swaps full independent VFO pair");}
  Assert(new ToneState{Encode=1,Squelch=0,Tx=948,Rx=885}.Matches(1,948,885),"actual user PL readback verifies 94.8 Hz TX tone");
  Assert(!new ToneState{Encode=1,Squelch=0,Tx=885}.Matches(1,948,885)&&!new ToneState{Tx=948}.Matches(1,948,885),"PL mismatch or unknown flags not falsely verified");
  if(args.Contains("--backend-only")){Console.WriteLine("All "+checks+" backend checks passed. UI tests skipped; no physical radio contacted.");return;}
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var form=new MainForm()){
   form.Opacity=0;form.Show();Application.DoEvents();form.PerformLayout();
   Get<System.Windows.Forms.Timer>(form,"timer").Stop();
   var delayed=new DelayedRig();Set(form,"rig",delayed);Set(form,"simulated",true);
   Get<CheckBox>(form,"auto").Checked=true; Call(form,"Render",delayed.Read(),true);Call(form,"RenderBands",delayed.ReadBands());Call(form,"UpdateControls");
   Assert(form.Text=="IC-910 Rig Control v1.7"&&Get<Label>(form,"mainDisplay").Text=="145.500000"&&Get<Label>(form,"subDisplay").Text=="435.100000","two independent labels render");
   var combo=Get<ComboBox>(form,"toneMode");combo.SelectedIndex=1;
   var tx=Get<ComboBox>(form,"txTone");tx.SelectedIndex=Array.IndexOf(Rules.Tones,1000);
   // Force a read to be in flight, then open/select a dropdown while it completes.
   Task poll=(Task)Call(form,"Poll");Set(form,"runningPoll",poll);combo.Focus();combo.DroppedDown=true;Application.DoEvents();
   bool opened=combo.DroppedDown;Pump(poll);
   Assert(opened&&combo.DroppedDown,"PL dropdown stays open through completion of a background sample");
   Assert(combo.SelectedIndex==1&&tx.SelectedIndex==Array.IndexOf(Rules.Tones,1000)&&combo.Enabled,"poll retains requested tone selection and editor state");
   combo.DroppedDown=false;Application.DoEvents();
   poll=(Task)Call(form,"Poll");Set(form,"runningPoll",poll);Task apply=(Task)Call(form,"Tone",true);Pump(apply);
   Assert(!delayed.Overlap&&delayed.ReadTone().Tx==1000&&delayed.ReadTone().Encode==1,"PL button waits for in-flight polling and applies without overlapping Hamlib operations");
   Call(form,"RenderBands",BandPair.Failed("duplicate response"));
   Assert(Get<Label>(form,"mainDisplay").Text=="145.500000"&&Get<Label>(form,"mainInfo").Text.Contains("last read")&&Get<bool>(form,"bandAutoSuppressed"),"failed dual read preserves clearly marked last values and suspends repeated probing");
   Call(form,"RenderBands",delayed.ReadBands());Application.DoEvents();
   Get<CheckBox>(form,"auto").Checked=false;
   var tune=(Task)Call(form,"Action","Set frequency",new Action<IRig>(r=>r.Freq(145505000)),true,true);Pump(tune);
   Assert(Get<Label>(form,"mainDisplay").Text=="145.505000"&&Get<Label>(form,"subDisplay").Text=="435.100000","frequency write refreshes both labels even with automatic read OFF");
   Assert(Get<ComboBox>(form,"engine").SelectedIndex==1,"Direct CI-V is default engine");
   Call(form,"Disconnect","Test reconnection");Pump((Task)Call(form,"Connect",true));
   Assert(Get<Button>(form,"mainA").Enabled&&Get<Button>(form,"subB").Enabled,"independent A/B buttons enabled after demo band read");
   Pump((Task)Call(form,"SwitchBandVfo","Main","B"));
   Assert(Get<Label>(form,"mainDisplay").Text=="145.800000"&&Get<Label>(form,"subDisplay").Text=="435.100000"&&Get<Label>(form,"mainVfoReq").Text=="Last req: B","MAIN B UI refreshes both labels and shows requested A/B only");
   Pump((Task)Call(form,"SwitchBandVfo","Sub","B"));
   Assert(Get<Label>(form,"mainDisplay").Text=="145.800000"&&Get<Label>(form,"subDisplay").Text=="437.500000"&&Get<Label>(form,"subVfoReq").Text=="Last req: B","SUB B UI updates only SUB and preserves MAIN");
   Call(form,"FillPreset",145500000L);
   Assert((string)Get<ComboBox>(form,"vfo").SelectedItem=="Main"&&Get<TextBox>(form,"freq").Text=="145.500000","2 m fill chooses the existing MAIN RF band when SUB was targeted");
   Assert(Get<Label>(form,"mainDisplay").Text=="145.800000"&&Get<Label>(form,"subDisplay").Text=="437.500000","fill only changes input, not radio");
   Pump((Task)Call(form,"SetFrequency"));
   Assert(Get<Label>(form,"mainDisplay").Text=="145.500000"&&Get<Label>(form,"subDisplay").Text=="437.500000","Set frequency applies preset to correct band without changing other band");
   Pump((Task)Call(form,"SwapRequested"));
   Assert(Get<Label>(form,"mainDisplay").Text=="437.500000"&&Get<Label>(form,"subDisplay").Text=="145.500000","single-click swap refreshes exchanged frequency displays");
   Call(form,"FillPreset",145600000L); // RF routing tested via exact band assignment
   Assert((string)Get<ComboBox>(form,"vfo").SelectedItem=="Sub","2 m fill now routes to SUB after swap");
   Call(form,"FillPreset",1296100000L);Assert(Get<TextBox>(form,"freq").Text=="145.600000","unassigned 23 cm preset does not alter frequency input");
   Call(form,"FillPreset",145500000L);
   Pump((Task)Call(form,"SetFrequency"));
   Pump((Task)Call(form,"Action","Set mode FM",new Action<IRig>(r=>r.Mode("FM",0)),true,true));
   Get<ComboBox>(form,"toneMode").SelectedIndex=1;Get<ComboBox>(form,"txTone").SelectedIndex=Array.IndexOf(Rules.Tones,948);Pump((Task)Call(form,"Tone",true));
   Assert(Get<System.Text.StringBuilder>(form,"activityLog").ToString().Contains("Applied PL (verified)"),"activity history retained in memory without a bottom log pane");
   Assert(Get<Label>(form,"detail").Text.Contains("verified"),"compact status line still reports command results");
   bool openedLog=false,hasHistory=false;
   using(var closeLog=new System.Windows.Forms.Timer{Interval=80}){
    closeLog.Tick+=(sender,e)=>{
     foreach(Form dlg in Application.OpenForms.Cast<Form>().ToArray()){
      if(dlg.Text!="IC-910 Activity log")continue;
      openedLog=true;dlg.Opacity=0;
      hasHistory=dlg.Controls.OfType<TextBox>().Any(box=>box.Text.Contains("Applied PL (verified)"));
      closeLog.Stop();dlg.Close();break;
     }
    };
    closeLog.Start();Call(form,"ShowActivity");closeLog.Stop();
   }
   Assert(openedLog&&hasHistory,"top Activity log dialog opens and displays retained session history");
   if(args.Length>0){using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));bitmap.Save(args[0]);}Console.WriteLine("Render saved: "+args[0]);}
   Call(form,"Disconnect","Direct-fixture swap test");var physicalFixture=new RecordedRadio();var fixtureRig=new DirectRig(physicalFixture,()=>{});Set(form,"rig",fixtureRig);Set(form,"simulated",false);Set(form,"direct",true);Call(form,"Render",fixtureRig.Read(),true);Call(form,"RenderBands",fixtureRig.ReadBands());Call(form,"UpdateControls");physicalFixture.Commands.Clear();Pump((Task)Call(form,"SwapRequested"));Assert(physicalFixture.Commands.Count(c=>c=="07 B0")==1&&Get<Label>(form,"mainDisplay").Text=="437.341339"&&Get<Label>(form,"subDisplay").Text=="145.875154","single-click swap in Direct CI-V fixture needs no confirmation and verifies both readbacks");
   form.Close();
  }
  Console.WriteLine("All "+checks+" offline checks passed. No physical radio contacted.");
 }
}
}
