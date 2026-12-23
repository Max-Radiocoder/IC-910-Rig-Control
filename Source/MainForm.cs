using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text;
using System.Windows.Forms;

namespace IC910 {
static class PaintShape {
  public static GraphicsPath Rounded(Rectangle r,int radius){
    int d=radius*2;var path=new GraphicsPath();
    path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
    path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
  }
  public static void Surface(Graphics g,Rectangle r,int radius,Color fill,Color edge){
    if(r.Width<radius*2||r.Height<radius*2)return;
    var previous=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var shape=Rounded(r,radius))using(var b=new SolidBrush(fill))using(var p=new Pen(edge)){g.FillPath(b,shape);g.DrawPath(p,shape);}
    g.SmoothingMode=previous;
  }
}
class InstrumentCard:Panel {
  public Color Frame=Color.FromArgb(43,59,72),Outer=Color.FromArgb(13,19,27);
  public InstrumentCard(){DoubleBuffered=true;ResizeRedraw=true;}
  protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Outer);PaintShape.Surface(e.Graphics,new Rectangle(0,0,Width-1,Height-1),11,BackColor,Frame);}
}
class RigButton:Button {
  bool hover,pressed;
  public bool Primary;
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;pressed=false;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
  protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnPaint(PaintEventArgs pe){
    var bg=Parent==null?Color.FromArgb(22,31,42):Parent.BackColor;pe.Graphics.Clear(bg);
    Color fill=Enabled?(pressed?ControlPaint.Dark(BackColor,.12f):hover?ControlPaint.Light(BackColor,.12f):BackColor):Color.FromArgb(35,46,58);
    Color edge=Enabled?(Primary?fill:Color.FromArgb(65,82,96)):Color.FromArgb(45,55,66);
    PaintShape.Surface(pe.Graphics,new Rectangle(0,0,Width-1,Height-1),6,fill,edge);
    TextRenderer.DrawText(pe.Graphics,Text,Font,new Rectangle(3,0,Width-6,Height),Enabled?ForeColor:Color.FromArgb(129,148,163),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(pe.Graphics,new Rectangle(4,4,Width-8,Height-8),Enabled?ForeColor:Color.Gray,fill);
  }
}
class Meter:Control {
  public int? Signal,RawSignal; public Meter(){DoubleBuffered=true;BackColor=Color.FromArgb(12,21,28);}
  protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);int n=30,span=Math.Max(1,(Width-8)/n),count=RawSignal.HasValue?Math.Max(RawSignal.Value>0?1:0,Math.Min(n,(int)Math.Round(RawSignal.Value/255.0*n))):Signal.HasValue?Math.Max(0,Math.Min(n,(int)Math.Round((Signal.Value+54)/114.0*n))):0;
    for(int i=0;i<n;i++)using(var brush=new SolidBrush(i<count?(i<15?Color.FromArgb(78,221,187):i<23?Color.FromArgb(236,187,79):Color.FromArgb(240,112,101)):Color.FromArgb(42,56,67)))e.Graphics.FillRectangle(brush,4+i*span,2,Math.Max(1,span-3),Height-4);
  }
}
class BeveledTitle:Control {
  public BeveledTitle(){DoubleBuffered=true;AccessibleName="IC-910 Rig Control";Text="IC-910 Rig Control";Font=new Font("Segoe UI",23,FontStyle.Bold);ForeColor=Color.FromArgb(117,203,232);}
  protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var title=new GraphicsPath()){
      float em=Font.SizeInPoints*g.DpiY/72f;
      title.AddString(Text,Font.FontFamily,(int)FontStyle.Bold,em,new PointF(2,0),StringFormat.GenericTypographic);
      RectangleF bounds=title.GetBounds();
      if(bounds.Width<=0||bounds.Height<=0)return;
      float fit=Math.Min(1f,(Width-9)/bounds.Width);
      using(var matrix=new Matrix()){matrix.Scale(fit,fit);title.Transform(matrix);}
      bounds=title.GetBounds();
      using(var displaced=(GraphicsPath)title.Clone()){
        using(var m=new Matrix()){m.Translate(2,3);displaced.Transform(m);}
        using(var border=new Pen(Color.FromArgb(5,11,15),3))g.DrawPath(border,displaced);
        using(var deep=new SolidBrush(Color.FromArgb(17,59,76)))g.FillPath(deep,displaced);
      }
      using(var bevel=new LinearGradientBrush(bounds,Color.White,Color.Teal,LinearGradientMode.Vertical)){
        bevel.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(215,249,255),Color.FromArgb(144,229,240),Color.FromArgb(91,187,211),Color.FromArgb(56,135,168),Color.FromArgb(119,204,224)},Positions=new[]{0f,.24f,.46f,.78f,1f}};
        using(var outline=new Pen(Color.FromArgb(25,93,117),1.6f))g.DrawPath(outline,title);
        g.FillPath(bevel,title);
        using(var shine=new Pen(Color.FromArgb(165,234,248),.65f))g.DrawPath(shine,title);
      }
    }
  }
}
class MainForm:Form {
  static readonly Color Bg=Color.FromArgb(13,19,27),CardColor=Color.FromArgb(22,31,42),Ink=Color.FromArgb(235,242,250),Muted=Color.FromArgb(168,185,201),Accent=Color.FromArgb(78,221,187),SubAccent=Color.FromArgb(127,187,247),Error=Color.FromArgb(255,157,137),Edge=Color.FromArgb(43,57,71),DisplayBg=Color.FromArgb(10,20,28);
  TextBox com,addr,path,freq;
  readonly StringBuilder activityLog=new StringBuilder();
  ComboBox engine,rate,step,mode,width,vfo,toneMode,txTone,rxTone;
  CheckBox linesOff,auto;
  Button connect,disconnect,demo,browse,applyTone,readTone,probe,swap,mainA,mainB,subA,subB,meterMainButton,meterSubButton;
  Label status,mainDisplay,subDisplay,mainInfo,subInfo,modeRead,vfoRead,meterRead,subMeterRead,meterHeading,toneRead,detail,bandStatus,mainVfoReq,subVfoReq;
  TrackBar powerSlider;Label powerRequest,powerRead;Button powerApply,powerReadButton;
  ComboBox repMode,refreshRate;
  Button repApply,repReadButton;
  Label repTarget,repRx,repTx,repOffset,repRead;
  long? repPreviewHz,knownDuplexRx,knownDuplexTx,rxMainHz,rxSubHz;string repPreviewTarget;bool possibleTx,reportedTx;
  DateTime nextMeterSample=DateTime.MinValue;bool? lastReportedTx;string meterBand;


  Meter meter,subMeter;
  IRig rig; State latest; BandPair lastBands; Task runningPoll=Task.FromResult(0);
  bool busy,simulated,direct,closing,pendingClose,edited,updating,needsReadBoth;
  readonly ToolTip tips=new ToolTip{AutoPopDelay=10000,InitialDelay=550,ReshowDelay=150,ShowAlways=true};
  readonly List<Control> radio=new List<Control>();
  readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
  public MainForm(){
    Text="IC-910 Rig Control v1.13 PH";Size=new Size(1020,948);MinimumSize=new Size(970,600);StartPosition=FormStartPosition.CenterScreen;
    BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
    var host=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Bg};Controls.Add(host); var root=new TableLayoutPanel{Dock=DockStyle.Top,Height=880,BackColor=Bg,ColumnCount=1,RowCount=7,Padding=new Padding(20,12,20,12)};
    foreach(int h in new[]{66,142,217,153,121,111})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));host.Controls.Add(root);
    var top=new Panel{Dock=DockStyle.Fill};root.Controls.Add(top,0,0);
    var title=new BeveledTitle{Location=new Point(0,0),Size=new Size(524,46),BackColor=Bg};top.Controls.Add(title);L(top,"CI-V / Hamlib  •  v1.13 PH",3,45,9,Muted,true);
    status=L(top,"●  Disconnected",0,0,12,Muted,true);status.AutoSize=false;status.Dock=DockStyle.Right;status.Width=240;status.TextAlign=ContentAlignment.MiddleRight; var activity=B(top,"Activity log",553,13,139,false);activity.Click+=(sender,e)=>ShowActivity();
    var c=Card(root,1);L(c,"Connection",15,8,13,Ink,true);
    com=TB("COM3",90);Field(c,"Serial port",com,15,36);
    rate=CB(new[]{"300","1200","4800","9600","19200"},3,95);Field(c,"Baud rate",rate,125,36);
    addr=TB("60",70);Field(c,"CI-V (hex)",addr,240,36);
    linesOff=new CheckBox{Text="",AccessibleName="DTR / RTS off",Checked=true,AutoSize=false,Size=new Size(18,21),ForeColor=Muted,Location=new Point(330,58)};c.Controls.Add(linesOff);var lineLabel=L(c,"DTR / RTS off",350,57,10,Muted,false);lineLabel.Click+=(sender,e)=>{if(linesOff.Enabled)linesOff.Checked=!linesOff.Checked;};
    connect=B(c,"Connect",495,53,102,true);disconnect=B(c,"Disconnect",607,53,110,false);demo=B(c,"Demo mode",727,53,119,false);
    L(c,"Engine",15,105,9,Muted,false); engine=CB(new[]{"Hamlib + CI-V","Direct CI-V"},1,166);engine.Location=new Point(73,98);c.Controls.Add(engine);L(c,"rigctld",252,105,9,Muted,false);
    path=TB(Hamlib.Locate(),420);path.Location=new Point(310,98);c.Controls.Add(path);
    browse=B(c,"Browse…",757,96,98,false);
    engine.SelectedIndexChanged+=(sender,e)=>UpdateControls(); c.Resize+=(s,e)=>{browse.Left=c.ClientSize.Width-112;path.Width=Math.Max(180,browse.Left-path.Left-10);};
    var d=Card(root,2);
    d.Paint+=(sender,e)=>{PaintShape.Surface(e.Graphics,new Rectangle(11,7,433,98),8,DisplayBg,Edge);PaintShape.Surface(e.Graphics,new Rectangle(467,7,433,98),8,DisplayBg,Edge);};
    L(d,"MAIN",23,12,12,Accent,true);L(d,"SUB",479,12,12,SubAccent,true); mainVfoReq=L(d,"No A/B request",93,15,9,Muted,false);subVfoReq=L(d,"No A/B request",549,15,9,Muted,false); mainA=B(d,"VFO A",217,12,88,false);mainB=B(d,"VFO B",311,12,88,false);subA=B(d,"VFO A",673,12,88,false);subB=B(d,"VFO B",767,12,88,false);foreach(var btn in new[]{mainA,mainB,subA,subB})btn.Height=26;radio.AddRange(new Control[]{mainA,mainB,subA,subB});
    mainDisplay=L(d,"---.------",21,38,34,Accent,true);mainDisplay.Font=new Font("Consolas",34,FontStyle.Bold);
    subDisplay=L(d,"---.------",477,38,34,SubAccent,true);subDisplay.Font=new Font("Consolas",34,FontStyle.Bold);
    L(d,"MHz",357,59,10,Muted,false);L(d,"MHz",813,59,10,Muted,false);
    mainInfo=L(d,"Not read",23,85,9,Muted,false);subInfo=L(d,"Not read",479,85,9,Muted,false);
    vfoRead=L(d,"Current radio frequency: —",20,116,10,Ink,false);
    modeRead=L(d,"Mode: — / Filter: —",20,138,10,Muted,false);
    meterHeading=L(d,"S-meter (one band at a time)",477,108,9,Muted,false);
    meterRead=L(d,"MAIN: select to sample",477,130,9,Muted,false);
    meter=new Meter{Location=new Point(669,130),Size=new Size(216,16),Anchor=AnchorStyles.Top|AnchorStyles.Left};d.Controls.Add(meter);
    subMeterRead=L(d,"SUB: select to sample",477,151,9,Muted,false);
    subMeter=new Meter{Location=new Point(669,151),Size=new Size(216,16),Anchor=AnchorStyles.Top|AnchorStyles.Left};d.Controls.Add(subMeter);
    foreach(var control in new Control[]{meterHeading,meterRead,meter,subMeterRead,subMeter})tips.SetToolTip(control,"The radio returns one raw S-meter reading. The row identifies the current CI-V accessed band from its frequency; the physical meter source must be verified against the radio. To read the other row choose the matching Target band and click Select band. No automatic band switching.");
    meterMainButton=B(d,"Monitor MAIN",20,154,123,false);
    meterSubButton=B(d,"Monitor SUB",151,154,123,false);
    meterMainButton.Height=meterSubButton.Height=30;
    meterMainButton.Click+=async(s,e)=>await MonitorBand("Main");
    meterSubButton.Click+=async(s,e)=>await MonitorBand("Sub");
    tips.SetToolTip(meterMainButton,"Explicitly select MAIN access and read both RF assignments, then monitor the MAIN access S-meter. Receive only.");
    tips.SetToolTip(meterSubButton,"Explicitly select SUB access and read both RF assignments, then monitor the SUB access S-meter. Receive only.");
    radio.AddRange(new Control[]{meterMainButton,meterSubButton});
    bandStatus=L(d,"MAIN/SUB readback pending. Connect to begin.",20,189,9,Muted,false);bandStatus.AutoSize=false;bandStatus.Width=535;bandStatus.Height=20;
    swap=B(d,"Swap MAIN/SUB",575,175,155,false);probe=B(d,"Probe bands…",740,175,145,false);

    var t=Card(root,3);L(t,"Tune and select",15,8,13,Ink,true);
    freq=TB("",180);freq.Font=new Font("Consolas",13);Field(t,"Frequency (MHz)",freq,15,35);
    var f=B(t,"Set frequency",205,53,120,true);
    step=CB(new[]{"1 Hz","10 Hz","50 Hz","100 Hz","500 Hz","1 kHz","2.5 kHz","5 kHz","6.25 kHz","10 kHz","12.5 kHz","25 kHz","100 kHz"},7,110);Field(t,"Tuning step",step,340,35);
    var minus=B(t,"−",460,53,44,false);var plus=B(t,"+",511,53,44,false);
    L(t,"Frequency Presets (then Set)",580,35,9,Muted,false);var p2=B(t,"2 m",580,53,75,false);var p70=B(t,"70 cm",662,53,75,false);var p23=B(t,"23 cm*",744,53,75,false);
    mode=CB(Rules.Modes,0,105);Field(t,"Mode",mode,15,94);width=CB(new[]{"Auto","600 Hz","2.3 kHz","6 kHz","15 kHz"},0,110);Field(t,"Passband",width,130,94);
    var m=B(t,"Set mode",251,112,100,true);mode.SelectedIndexChanged+=(s,e)=>UpdateWidths();UpdateWidths();
    vfo=CB(Rules.Vfos,0,110);Field(t,"Target band",vfo,367,94);var v=B(t,"Select band",487,112,130,false);
    auto=new CheckBox{Text="Auto Refresh",Checked=false,AutoSize=true,ForeColor=Muted,Location=new Point(622,119)};t.Controls.Add(auto);auto.CheckedChanged+=(s,e)=>{if(auto.Checked&&needsReadBoth){auto.Checked=false;Message("Read both successfully before re-enabling Auto Refresh.",true);return;}if(auto.Checked){bandStatus.Text="Auto: current RF only. Read both after front-panel M/S.";nextMeterSample=DateTime.MinValue;Log("Auto Refresh enabled: read-only frequency, S-meter and optional RX/TX status; no band selection.");}else if(lastBands!=null){ShowReceiveMain();MarkBandsStale("Auto Refresh off. RX snapshot held. Read both while receiving.");}};
    refreshRate=CB(new[]{"0.5 s","1 s","3 s"},0,73);refreshRate.Location=new Point(742,112);t.Controls.Add(refreshRate);
    refreshRate.AccessibleName="Auto Refresh interval";refreshRate.SelectedIndexChanged+=(s,e)=>{timer.Interval=new[]{500,1000,3000}[refreshRate.SelectedIndex];Log("Auto Refresh interval set to "+refreshRate.SelectedItem);};
    tips.SetToolTip(refreshRate,"Nominal frequency refresh interval. S-meter is sampled approximately once per second; no overlapping queries.");
    var read=B(t,"Read both",824,112,87,false);
    radio.AddRange(new Control[]{freq,f,step,minus,plus,p2,p70,p23,mode,width,m,vfo,v,auto,refreshRate,read,probe,swap});
    var p=Card(root,4);L(p,"PL tone / CTCSS (FM)",15,8,13,Ink,true);
    toneMode=CB(new[]{"Off / carrier squelch","TX encode (TONE)","Tone squelch (TSQL)"},0,178);Field(p,"Tone mode",toneMode,15,35);
    string[] tones=Rules.Tones.Select(x=>(x/10m).ToString("0.0",Rules.C)).ToArray();
    int def=Array.IndexOf(Rules.Tones,885);
    txTone=CB(tones,def,82);Field(p,"TX tone (Hz)",txTone,202,35);rxTone=CB(tones,def,82);Field(p,"TSQL tone (Hz)",rxTone,294,35);
    applyTone=B(p,"Apply PL",390,53,87,true);readTone=B(p,"Read PL",485,53,80,false);
    toneRead=L(p,"Readback: not read · Use Read PL to check the selected band.",15,91,10,Muted,false);
    radio.AddRange(new Control[]{toneMode,txTone,rxTone,applyTone,readTone});
    p.Paint+=(sender,e)=>{using(var pen=new Pen(Edge))e.Graphics.DrawLine(pen,585,10,585,101);};
    L(p,"TX power (MAIN)",603,8,13,Ink,true);
    powerSlider=new TrackBar{Minimum=0,Maximum=100,Value=10,TickStyle=TickStyle.None,SmallChange=1,LargeChange=10,AutoSize=false,Location=new Point(603,32),Size=new Size(177,30),BackColor=CardColor,AccessibleName="Requested radio power level"};
    p.Controls.Add(powerSlider);powerRequest=L(p,"10%",788,34,14,Accent,true);
    powerApply=B(p,"Apply power",603,59,115,true);powerReadButton=B(p,"Read power",727,59,111,false);
    powerRead=L(p,"Not read (setting, not watts)",603,93,9,Muted,false);
    powerRead.AutoSize=false;powerRead.Size=new Size(310,16);
    powerSlider.ValueChanged+=(sender,e)=>powerRequest.Text=powerSlider.Value+"%";
    powerApply.Click+=async(sender,e)=>await Power(true);powerReadButton.Click+=async(sender,e)=>await Power(false);
    tips.SetToolTip(powerSlider,"0% is minimum RF power, not zero watt output. The percent is the radio's control setting, not measured output.");
    tips.SetToolTip(powerApply,"Explicitly set MAIN TX power while receiving. No PTT or frequency write.");
    radio.AddRange(new Control[]{powerSlider,powerApply,powerReadButton});
    toneRead.AutoSize=false;toneRead.Size=new Size(565,19);
    var repCard=Card(root,5);
    L(repCard,"Repeater / Duplex (PH)",15,7,13,Ink,true);
    repTarget=L(repCard,"MAIN TX",275,11,10,Accent,true);
    L(repCard,"Shift selection",15,35,9,Muted,false);
    repMode=CB(new[]{"Auto (PARA)","Simplex","DUP-","DUP+"},0,142);
    repMode.Location=new Point(15,53);repCard.Controls.Add(repMode);
    L(repCard,"Offset preview (MHz)",174,35,9,Muted,false);repOffset=L(repCard,"-",176,54,11,Ink,true);
    L(repCard,"RX (MHz)",322,35,9,Muted,false);repRx=L(repCard,"-",322,54,11,Ink,true);
    L(repCard,"TX preview (MHz)",475,35,9,Muted,false);repTx=L(repCard,"-",475,54,11,Accent,true);
    repApply=B(repCard,"Apply duplex",655,48,114,true);
    repReadButton=B(repCard,"Read duplex",779,48,108,false);
    repRead=L(repCard,"Readback: not read. Auto (PARA) is a directory suggestion; verify locally.",15,83,9,Muted,false);
    repRead.AutoSize=false;repRead.Size=new Size(900,19);
    radio.AddRange(new Control[]{repMode,repApply,repReadButton});
    tips.SetToolTip(repMode,"Auto uses exact frequency matches from a dated PARA directory snapshot. Unlisted or ambiguous outputs require manual choice. Confirm actual local repeater shift.");
    repMode.SelectedIndexChanged+=(sender,e)=>RefreshRepeaterPreview();
    vfo.SelectedIndexChanged+=(sender,e)=>SyncRepeater();
    repApply.Click+=async(sender,e)=>await Repeater(true);repReadButton.Click+=async(sender,e)=>await Repeater(false);
    tips.SetToolTip(repApply,"Apply the shift to MAIN (TX band) while receiving only. Swap MAIN/SUB first to use the other RF band.");
    tips.SetToolTip(repReadButton,"Read actual stored offset and direction if reported by the radio.");
    var b=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Bg};root.Controls.Add(b,0,6);
    detail=L(b,"Connect while receiving only, or choose Demo mode without serial access.",0,0,10,Muted,false);
    detail.AutoSize=false;detail.Location=new Point(5,0);detail.Size=new Size(925,29);detail.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
    var foot=L(b,"*23 cm requires UX-910 option  •  Software PTT disabled",0,0,9,Muted,false);
    foot.AutoSize=false;foot.Location=new Point(5,30);foot.Size=new Size(925,18);foot.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
    b.Controls.Add(foot);foot.BringToFront();
    connect.Click+=async(s,e)=>await Connect(false);demo.Click+=async(s,e)=>await Connect(true);disconnect.Click+=async(s,e)=>await DisconnectRequested();
    browse.Click+=(s,e)=>{using(var dlg=new OpenFileDialog{Title="Locate Hamlib rigctld.exe",Filter="Hamlib daemon (rigctld.exe)|rigctld.exe",CheckFileExists=true}){if(File.Exists(path.Text))dlg.FileName=path.Text;if(dlg.ShowDialog(this)==DialogResult.OK)path.Text=dlg.FileName;}};
    freq.TextChanged+=(s,e)=>{if(!updating)edited=true;};freq.KeyDown+=async(s,e)=>{if(e.KeyCode==Keys.Enter&&rig!=null&&!busy){e.SuppressKeyPress=true;await SetFrequency();}};
    f.Click+=async(s,e)=>await SetFrequency();minus.Click+=async(s,e)=>await Nudge(-1);plus.Click+=async(s,e)=>await Nudge(1);
    p2.Click+=(s,e)=>FillPreset(145500000);p70.Click+=(s,e)=>FillPreset(435000000);p23.Click+=(s,e)=>FillPreset(1296100000);
    m.Click+=async(s,e)=>{string selected=(string)mode.SelectedItem;int w=(string)width.SelectedItem=="600 Hz"?600:(string)width.SelectedItem=="2.3 kHz"?2300:(string)width.SelectedItem=="6 kHz"?6000:(string)width.SelectedItem=="15 kHz"?15000:0;string target=(string)vfo.SelectedItem;await Action("Set mode "+selected,r=>{if(r is DirectRig)r.Vfo(target);r.Mode(selected,w);},true,true);};
    v.Click+=async(s,e)=>await SelectActiveBand();
    mainA.Click+=async(s,e)=>await SwitchBandVfo("Main","A");mainB.Click+=async(s,e)=>await SwitchBandVfo("Main","B");subA.Click+=async(s,e)=>await SwitchBandVfo("Sub","A");subB.Click+=async(s,e)=>await SwitchBandVfo("Sub","B");read.Click+=async(s,e)=>await ReadBoth(false);probe.Click+=async(s,e)=>await ProbeRequested();swap.Click+=async(s,e)=>await SwapRequested();
    toneMode.SelectedIndexChanged+=(s,e)=>UpdateControls();vfo.SelectedIndexChanged+=(s,e)=>{if(direct&&!busy&&rig!=null&&lastBands!=null&&lastBands.Valid){var target=(string)vfo.SelectedItem; if(target=="Main"||target=="Sub"){updating=true;freq.Text=Rules.MHz(target=="Main"?(rxMainHz??lastBands.Main.Value):(rxSubHz??lastBands.Sub.Value));updating=false;edited=true;Message("Target "+target.ToUpperInvariant()+" selected. Set frequency or +/- addresses this band.");}}};
    readTone.Click+=async(s,e)=>await Tone(false);applyTone.Click+=async(s,e)=>await Tone(true);
    tips.SetToolTip(p2,"Fill 145.500 MHz and target the slot already operating on 2 m. Click Set frequency to apply.");
    tips.SetToolTip(p70,"Fill 435.000 MHz and target the slot already operating on 70 cm.");
    tips.SetToolTip(p23,"Fill 1296.100 MHz when the 23 cm band is assigned (UX-910 required).");
    tips.SetToolTip(v,"Select the radio access band. Frequency, mode and PL actions automatically access their target.");
    tips.SetToolTip(auto,"Read current RF frequency, signal and optional TX status; never selects bands or keys the radio. Read both after physical M/S changes.");
    tips.SetToolTip(swap,"Exchange MAIN and SUB RF bands while receiving, then verify both frequencies.");
    // Polling never changes the enabled state or selected item of any editor.
    // Pause new polling while a dropdown is open; any manual action waits
    // asynchronously for the existing read to finish rather than losing a click.
    timer.Interval=500;timer.Tick+=(s,e)=>{if(rig!=null&&!busy&&auto.Checked&&!needsReadBoth&&!closing&&runningPoll.IsCompleted&&!MenuOpen())runningPoll=Poll();};timer.Start();
    FormClosing+=(s,e)=>{
      if(busy||!runningPoll.IsCompleted){e.Cancel=true;closing=true;pendingClose=true;Message("Waiting for the current radio operation to finish…");}
      else{closing=true;timer.Stop();if(rig!=null){rig.Dispose();rig=null;}}
    };
    RefreshRepeaterPreview();UpdateControls();Log("Ready. No command sent until Connect is selected.");
  }
  Panel Card(TableLayoutPanel root,int row){var p=new InstrumentCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,9),BackColor=CardColor,Outer=Bg,Frame=Edge};root.Controls.Add(p,0,row);return p;}
  Label L(Control p,string text,int x,int y,float size,Color color,bool bold){var l=new Label{Text=text,AutoSize=true,BackColor=Color.Transparent,UseMnemonic=false,Location=new Point(x,y),ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};p.Controls.Add(l);return l;}
  TextBox TB(string text,int w){return new TextBox{Text=text,Width=w,BackColor=Bg,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Font=Font};}
  ComboBox CB(string[] vals,int index,int w){var x=new ComboBox{Width=w,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Bg,ForeColor=Ink,FlatStyle=FlatStyle.Flat,Font=Font,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=24};x.Items.AddRange(vals);x.SelectedIndex=index;x.DrawItem+=(sender,e)=>{if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;using(var brush=new SolidBrush(!x.Enabled?Edge:selected?Color.FromArgb(45,76,86):Bg))e.Graphics.FillRectangle(brush,e.Bounds);TextRenderer.DrawText(e.Graphics,x.Items[e.Index].ToString(),x.Font,new Rectangle(e.Bounds.X+5,e.Bounds.Y,e.Bounds.Width-5,e.Bounds.Height),x.Enabled?Ink:Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);if(selected&&(e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();};return x;}
  Button B(Control p,string text,int x,int y,int w,bool primary){var b=new RigButton{Primary=primary,Text=text,Location=new Point(x,y),Size=new Size(w,32),FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Edge,ForeColor=primary?Bg:Ink,Font=new Font("Segoe UI Semibold",10),Cursor=Cursors.Hand,UseVisualStyleBackColor=false};b.FlatAppearance.BorderSize=0;p.Controls.Add(b);return b;}
  void Field(Control p,string label,Control x,int left,int top){L(p,label,left,top,9,Muted,false);x.Location=new Point(left,top+19);p.Controls.Add(x);}
  void Trace(string text){if(IsDisposed||!IsHandleCreated)return;try{BeginInvoke((System.Action)(()=>{if(!IsDisposed)Log(text);}));}catch(InvalidOperationException){}}
  void ShowActivity(){
    using(var dlg=new Form{Text="IC-910 Activity log",Size=new Size(820,540),MinimumSize=new Size(520,320),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink}){
      var body=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Text=activityLog.ToString(),BackColor=Bg,ForeColor=Ink,Font=new Font("Consolas",10)};
      var footer=new Panel{Dock=DockStyle.Bottom,Height=50};var copy=B(footer,"Copy log",12,8,115,true);var close=B(footer,"Close",137,8,100,false);
      copy.Click+=(s,e)=>{try{Clipboard.SetText(body.Text);copy.Text="Copied";}catch(Exception ex){MessageBox.Show(dlg,ex.Message,"Clipboard");}};
      close.Click+=(s,e)=>dlg.Close();dlg.Controls.Add(body);dlg.Controls.Add(footer);body.Select(body.TextLength,0);body.ScrollToCaret();dlg.ShowDialog(this);
    }
  }
  void Log(string text){if(activityLog.Length>80000)activityLog.Remove(0,activityLog.Length-60000);activityLog.AppendLine(DateTime.Now.ToString("HH:mm:ss")+"  "+text.Replace("\r\n"," | ").Replace("\n"," | "));}
  void UpdateWidths(){string current=(string)width.SelectedItem;string selected=(string)mode.SelectedItem;width.Items.Clear();width.Items.AddRange(selected=="FM"?new[]{"Auto","6 kHz","15 kHz"}:selected=="CW"?new[]{"Auto","600 Hz","2.3 kHz"}:new[]{"Auto","2.3 kHz"});width.SelectedIndex=width.Items.Contains(current)?width.Items.IndexOf(current):0;}
  bool MenuOpen(){return new[]{step,mode,width,vfo,toneMode,txTone,rxTone,repMode,refreshRate}.Any(x=>x.DroppedDown);}
  static void Enable(Control c,bool value){if(c.Enabled!=value)c.Enabled=value;}
  void UpdateToneButtons(){
    bool ready=rig!=null&&!busy&&!closing&&latest!=null&&(direct||latest.Mode=="FM");
    Enable(applyTone,ready);Enable(readTone,ready);
  }
  void UpdateControls(){
    bool on=rig!=null,ready=on&&!busy&&!closing;
    // Compute each control's final state once. Never toggle a combo off
    // and on in the same update; WinForms closes its dropdown when disabled.
    foreach(var x in radio){
      bool value=ready; if(x==auto&&needsReadBoth)value=false; if(x==refreshRate)value=ready; if(x==mainA||x==mainB||x==subA||x==subB||x==swap)value=ready&&(simulated||direct)&&lastBands!=null&&lastBands.Valid;
      if(x==meterMainButton||x==meterSubButton)value=ready&&(direct||simulated)&&!needsReadBoth&&lastBands!=null&&lastBands.Valid;
      if(x==repMode||x==repApply||x==repReadButton)value=ready&&(direct||simulated)&&!needsReadBoth&&repPreviewHz.HasValue;
      if(x==powerSlider||x==powerApply||x==powerReadButton)value=ready&&(direct||simulated)&&!needsReadBoth&&lastBands!=null&&lastBands.Valid;
      if(x==width&&direct)value=false; if(x==txTone)value=ready&&toneMode.SelectedIndex==1;
      if(x==rxTone)value=ready&&toneMode.SelectedIndex==2;
      if(x==applyTone||x==readTone)value=ready&&latest!=null&&(direct||latest.Mode=="FM");
      Enable(x,value);
    }
    foreach(var x in new Control[]{com,rate,addr,engine,connect,demo})Enable(x,!on&&!busy&&!closing); foreach(var x in new Control[]{path,browse,linesOff})Enable(x,!on&&!busy&&!closing&&engine.SelectedIndex==0);
    Enable(disconnect,on&&!busy&&!closing);
    status.Text=on?(simulated?"●  DEMO / simulated":"●  Connected"):busy?"●  Connecting…":"●  Disconnected";status.ForeColor=on?(needsReadBoth?Error:Accent):Muted;if(on&&needsReadBoth)status.Text="Check readback";
  }
  void Message(string text,bool error=false){detail.Text=text;detail.ForeColor=error?Error:Muted;}
  void FinishClose(){if(pendingClose&&!busy){pendingClose=false;BeginInvoke((System.Action)(()=>Close()));}}
  void EndOperation(){busy=false;UpdateControls();FinishClose();}
  async Task<bool> BeginManual(bool allowRecovery=false){
    if(busy||rig==null||closing)return false;
    if((possibleTx||reportedTx)&&!allowRecovery){Message("Possible TX offset sampled. Release PTT and wait for receive readback, or Read both while receiving.",true);return false;}
    busy=true;UpdateControls();
    try{await runningPoll;}catch(Exception e){PauseAutoRefresh("Pending read failed: "+e.Message);}
    if(rig==null||closing){EndOperation();return false;}
    if((possibleTx||reportedTx)&&!allowRecovery){Message("Possible TX offset sampled. Release PTT and wait for receive readback.",true);EndOperation();return false;}
    if(needsReadBoth&&!allowRecovery){Message("Read both successfully before changing radio settings.",true);EndOperation();return false;}
    return true;
  }
  async Task DisconnectRequested(){if(!await BeginManual(true))return;try{Disconnect("Disconnected.");}finally{EndOperation();}}
  async Task Connect(bool simulation){
    if(busy||rig!=null)return;busy=true;simulated=simulation;direct=!simulation&&engine.SelectedIndex==1; if(direct)width.SelectedIndex=0;vfo.Items.Clear();vfo.Items.AddRange(direct?new[]{"Main","Sub"}:Rules.Vfos);vfo.SelectedIndex=0;needsReadBoth=false;lastBands=null;mainVfoReq.Text="No A/B request";subVfoReq.Text="No A/B request";UpdateControls();IRig created=null;
    string exe=path.Text.Trim(),port=com.Text.Trim(),hex=addr.Text.Trim();int baud=int.Parse((string)rate.SelectedItem);bool off=linesOff.Checked;
    Message(simulation?"Starting simulation…":"Opening "+port+" at "+baud+" baud; waiting for frequency and mode readback.");
    try{
      created=await Task.Run<IRig>(()=>simulation?(IRig)new Demo():direct?(IRig)DirectRig.Open(port,baud,hex,Trace):Hamlib.Open(exe,port,baud,hex,off));
      State state=await Task.Run(()=>created.Read()); BandPair pair=await Task.Run(()=>created.ReadBands()); if(pair.Valid)state=await Task.Run(()=>created.Read()); rig=created;created=null;RenderBands(pair);Render(state,true);if(direct&&pair.Valid){int b=BandPair.BandOf(state.Hz);vfo.SelectedItem=b==BandPair.BandOf(pair.Main.Value)?"Main":"Sub";}
      Message(simulation?"DEMO MODE — simulated values only; no serial access.":"Connected: "+port+" / "+baud+" baud / CI-V "+hex.ToUpperInvariant()+"h. PTT disabled.");
      Log(simulation?"Demo session started.":"Connected via "+(direct?"Direct CI-V":"Hamlib + CI-V")+"."); if(!pair.Valid)Message("Connected, but dual-band read failed. See Activity log.",true);else if(!simulation)Message("Both bands read. Auto Refresh reads the current RF only; use Read both after front-panel M/S.");
    }catch(Exception ex){if(created!=null)created.Dispose();Message("Connection failed. See Activity for details; verify the connection engine and radio settings.",true);Log("Connection failed: "+ex.Message);}
    finally{EndOperation();}
  }
  void FillPreset(long hz){
    if(!direct&&!simulated){freq.Text=Rules.MHz(hz);return;}
    if(lastBands==null||!lastBands.Valid){Message("Read both bands before choosing an RF preset.",true);return;}
    string target=lastBands.TargetOf(hz);
    if(target==null){Message("The "+Rules.Band(hz)+" RF band is not assigned to MAIN or SUB. Assign it on the radio (23 cm requires UX-910), then click Read both.",true);Log("Preset blocked: "+Rules.Band(hz)+" not assigned.");return;}
    vfo.SelectedItem=target;freq.Text=Rules.MHz(hz);edited=true;
    string note=Rules.Band(hz)+" preset targets "+target.ToUpperInvariant()+". Click Set frequency to apply; Swap MAIN/SUB exchanges the assignments.";
    Message(note);bandStatus.Text=Rules.Band(hz)+" preset targets "+target.ToUpperInvariant()+"; click Set frequency.";Log(note);
  }
  async Task MonitorBand(string band){
    if(rig==null||busy||closing||needsReadBoth||reportedTx||possibleTx)return;
    if(!direct&&!simulated)return;
    vfo.SelectedItem=band;await SelectActiveBand();
  }
  async Task SelectActiveBand(){
    string target=(string)vfo.SelectedItem;
    if(!direct){await Action("Select "+target,r=>r.Vfo(target),true,simulated);return;}
    if(!await BeginManual())return;IRig current=rig;
    try{
      var pair=await Task.Run(()=>((DirectRig)current).ActivateBand(target));
      var state=await Task.Run(()=>current.Read());
      RenderBands(pair);Render(state,true);
      Message("Selected "+target.ToUpperInvariant()+"; both band assignments verified.");
      Log("Explicit access band "+target+" verified; both displays refreshed.");
    }catch(ArgumentException e){Message(e.Message,true);Log("Access blocked: "+e.Message);}
    catch(TuneSafetyException e){PauseAutoRefresh(e.Message);}
    catch(Exception e){PauseAutoRefresh("Access band readback failed: "+e.Message);}
    finally{EndOperation();}
  }
  async Task SwapRequested(){
    if(rig==null||busy)return;
    await SwapNow();
  }
  async Task SwapNow(){
    if(!await BeginManual())return;IRig current=rig;
    try{
      var result=await Task.Run(()=>{
        var d=current as DirectRig;var demoRig=current as Demo;
        if(d!=null)return d.SwapBands();
        if(demoRig!=null)return demoRig.SwapBands();
        throw new ArgumentException("Swap MAIN/SUB requires Direct CI-V (or Demo).");
      });
      ResetRepeaterRead();knownDuplexRx=null;knownDuplexTx=null;possibleTx=false;powerRead.Text="Not read (setting, not watts)";powerRead.ForeColor=Muted;mainVfoReq.Text="No A/B request";subVfoReq.Text="No A/B request";
      RenderBands(result.After);
      if(result.After.Valid){State actual=await Task.Run(()=>current.Read());Render(actual,true);string target=result.After.TargetOf(actual.Hz);if(target!=null)vfo.SelectedItem=target;}
      if(result.Verified){bandStatus.Text="MAIN/SUB exchange verified by exact frequency readback.";Message(result.Note);Log(result.Note);}
      else{bandStatus.Text="Exchange not verified. Check front panel; no frequency write sent.";bandStatus.ForeColor=Error;Message(result.Note,true);Log("Swap not verified: "+result.Note);}
    }catch(ArgumentException e){Message(e.Message,true);Log("Swap blocked: "+e.Message);}
    catch(Exception e){Log("Swap failed: "+e.Message);Disconnect("Exchange not verified. Check the radio before reconnecting.");Message(e.Message,true);}
    finally{EndOperation();}
  }
  async Task SetFrequency(){
    long hz;try{hz=Rules.ParseMHz(freq.Text);}catch(ArgumentException e){Message(e.Message,true);return;}
    string target=(string)vfo.SelectedItem;if(direct){await TuneDirect(target,hz,0);return;}await Action("Set "+Rules.MHz(hz)+" MHz",r=>{if(r is Demo)r.Vfo(target);r.Freq(hz);},true,true);
  }
  async Task Nudge(int direction){
    if(latest==null)return;int n=new[]{1,10,50,100,500,1000,2500,5000,6250,10000,12500,25000,100000}[step.SelectedIndex];
    string target=(string)vfo.SelectedItem;int delta=direction*n;
    if(direct){await TuneDirect(target,null,delta);return;}
    long hz=latest.Hz+delta;if(!Rules.InBand(hz)){Message("Tuning step would leave the supported frequency range.",true);return;}
    await Action("Tune "+(direction>0?"+":"-")+n+" Hz",r=>r.Freq(hz),true,true);
  }
  // Only explicit user actions may select an RF band. Background Auto Refresh
  // queries the currently accessed frequency and updates at most one RF-matched
  // display. It never changes the target dropdown or editable frequency.
  void ShowReceiveMain(){
    if(reportedTx||possibleTx){RenderMeter(null,null,"Signal: waiting");nextMeterSample=DateTime.MinValue;}
    if(rxMainHz.HasValue){mainDisplay.Text=Rules.MHz(rxMainHz.Value);mainDisplay.ForeColor=Accent;mainInfo.Text=Rules.Band(rxMainHz.Value)+" / RX held";}
  }
  void PassiveFrequency(long hz){PassiveRx(hz,null);}
  void PassiveRx(long hz,bool? txState){
    if(!Rules.InBand(hz))throw new BandUnavailable("Unexpected active frequency.");
    string target=lastBands!=null&&lastBands.Valid?lastBands.TargetOf(hz):null;
    string time=DateTime.Now.ToString("HH:mm:ss");
    // A sample equal to the known shifted frequency is ambiguous without
    // RX/TX condition readback. Show what the radio reports, but preserve RX.
    if(txState!=false&&target=="Main"&&knownDuplexRx.HasValue&&knownDuplexTx.HasValue&&knownDuplexRx!=knownDuplexTx&&hz==knownDuplexTx.Value){
      mainDisplay.Text=Rules.MHz(hz);mainDisplay.ForeColor=Error;
      mainInfo.Text="Possible TX offset / RX "+Rules.MHz(knownDuplexRx.Value);
      vfoRead.Text="Current: "+Rules.MHz(hz)+" MHz (TX unconfirmed)";
      bandStatus.Text="Offset frequency sampled; RX held internally.";
      if(!possibleTx)Log("Passive frequency matches known MAIN TX offset; actual PTT state not reported.");
      possibleTx=true;RenderMeter(null,null,"TX not confirmed");return;
    }
    if(txState==false||target=="Main"){if(possibleTx||reportedTx)ShowReceiveMain();possibleTx=false;reportedTx=false;}
    else if(reportedTx){reportedTx=false;possibleTx=true;mainInfo.Text="TX status unavailable / RX held";bandStatus.Text="TX state uncertain; release PTT.";RenderMeter(null,null,"TX not confirmed");return;}
    if(target=="Main"&&knownDuplexRx.HasValue&&knownDuplexRx.Value!=hz){knownDuplexRx=null;knownDuplexTx=null;}
    vfoRead.Text="Current: "+Rules.MHz(hz)+" MHz / "+Rules.Band(hz)+" (auto)";
    if(target=="Main"){rxMainHz=hz;mainDisplay.Text=Rules.MHz(hz);mainDisplay.ForeColor=Accent;mainInfo.Text=Rules.Band(hz)+" / RF match "+time;}
    else if(target=="Sub"){rxSubHz=hz;subDisplay.Text=Rules.MHz(hz);subDisplay.ForeColor=SubAccent;subInfo.Text=Rules.Band(hz)+" / RF match "+time;}
    bandStatus.Text=target==null?"RF assignment unknown. Click Read both.":txState.HasValue?"Auto: RF match / RX confirmed. Read both after M/S.":"Auto: RF match / TX status not reported. Read both after M/S.";
    bandStatus.ForeColor=target==null?Error:Muted;
    if(target==null)PauseAutoRefresh("Current RF band is outside the last verified MAIN/SUB assignment.");
    RefreshRepeaterPreview();
  }
  void ShowConfirmedTx(long? reportedHz){
    if(!reportedTx)Log("Radio reported TX status via CI-V 1C 00 (read only).");
    reportedTx=true;possibleTx=false;
    // The radio itself may report its shifted frequency via 03 on MAIN.
    // A SUB sample is never attributed to MAIN, nor is TX saved as RX.
    bool mainSample=reportedHz.HasValue&&lastBands!=null&&lastBands.Valid&&lastBands.TargetOf(reportedHz.Value)=="Main";
    if(mainSample&&rxMainHz.HasValue&&reportedHz.Value!=rxMainHz.Value){
      mainDisplay.Text=Rules.MHz(reportedHz.Value);mainDisplay.ForeColor=Error;
      mainInfo.Text="TX frequency read / RX "+Rules.MHz(rxMainHz.Value);
      vfoRead.Text="Radio reports TX / MAIN frequency read";
    }else if(knownDuplexRx.HasValue&&knownDuplexTx.HasValue&&knownDuplexRx==rxMainHz){
      mainDisplay.Text=Rules.MHz(knownDuplexTx.Value);mainDisplay.ForeColor=Error;
      mainInfo.Text="TX calculated / RX "+Rules.MHz(knownDuplexRx.Value);
      vfoRead.Text="Radio reports TX / frequency calculated";
    }else{
      ShowReceiveMain();mainDisplay.ForeColor=Error;
      mainInfo.Text="TX / RX held; offset not reported";
      vfoRead.Text=mainSample?"TX / CI-V still reports receive frequency":"TX / MAIN frequency not available";
    }
    bandStatus.Text="TX reported. Receive before making changes.";
    bandStatus.ForeColor=Error;RenderMeter(null,null,"TX / S-meter paused");
  }
  void RenderMeter(int? raw,int? db,string label){
    string band=label=="Main"?"Main":label=="Sub"?"Sub":null;
    meterBand=band;
    meterHeading.Text=band!=null?"S-meter (one band at a time)":label;
    string value=raw.HasValue?raw.Value+" / 255":db.HasValue?db.Value+" dB":"unavailable";
    meterRead.Text=band=="Main"?"MAIN access: "+value:band=="Sub"?"MAIN: select to sample":"MAIN: not sampled";
    subMeterRead.Text=band=="Sub"?"SUB access: "+value:band=="Main"?"SUB: select to sample":"SUB: not sampled";
    meterRead.ForeColor=band=="Main"?Accent:Muted;
    subMeterRead.ForeColor=band=="Sub"?SubAccent:Muted;
    meter.RawSignal=band=="Main"?raw:null;meter.Signal=band=="Main"?db:null;meter.Invalidate();
    subMeter.RawSignal=band=="Sub"?raw:null;subMeter.Signal=band=="Sub"?db:null;subMeter.Invalidate();
    if(band==null&&(raw.HasValue||db.HasValue))meterHeading.Text="S-meter: "+value+" (access unknown)";
  }
  void PauseAutoRefresh(string why){
    needsReadBoth=true;
    if(auto.Checked)auto.Checked=false;
    Enable(auto,false);
    MarkBandsStale("Refresh paused. Click Read both or Disconnect.");
    bandStatus.ForeColor=Error;
    status.Text="Check readback";status.ForeColor=Error;
    Message(why+" Read both before further control.",true);
    Log("Refresh/control paused: "+why);
  }
  async Task Poll(){
    IRig current=rig;
    if(current==null||needsReadBoth)return;
    long? mainRx=rxMainHz;
    bool sampleMeter=DateTime.UtcNow>=nextMeterSample;
    if(sampleMeter)nextMeterSample=DateTime.UtcNow.AddSeconds(1);
    try{
      PassiveSample sample=await Task.Run(()=>{
        var d=current as DirectRig;if(d!=null)return d.ReadPassiveSample(sampleMeter,mainRx);
        var state=current.Read();return new PassiveSample{Hz=state.Hz,MeterSampled=sampleMeter,RawSignal=state.RawSignal,Signal=state.Signal};
      });
      if(rig!=current||closing||!auto.Checked)return;
      // Even if a manual operation queued while this poll was running, hold
      // off writes on a positive status result. Don't update editable controls.
      if(busy){if(sample.Tx==true)reportedTx=true;return;}
      if(sample.Tx!=lastReportedTx){if(sample.Tx.HasValue)Log("CI-V TX status "+(sample.Tx.Value?"TX":"RX"));else Log("TX status not reported; using observed frequency only.");lastReportedTx=sample.Tx;}
      if(sample.Tx==true){ShowConfirmedTx(sample.Hz);return;}
      if(!sample.Hz.HasValue)return;
      PassiveRx(sample.Hz.Value,sample.Tx);
      string sampleBand=lastBands!=null&&lastBands.Valid?lastBands.TargetOf(sample.Hz.Value):null;if(!sample.MeterSampled&&!possibleTx&&!reportedTx&&sampleBand!=meterBand){RenderMeter(null,null,"Signal: waiting");nextMeterSample=DateTime.MinValue;}
      if(!reportedTx&&!possibleTx&&sample.MeterSampled){
        string band=lastBands!=null&&lastBands.Valid?lastBands.TargetOf(sample.Hz.Value):null;
        RenderMeter(sample.RawSignal,sample.Signal,band??"S-meter: access unknown");
      }
    }catch(Exception e){
      if(rig==current&&!closing)PauseAutoRefresh("Auto Refresh stopped: "+e.Message+". No frequency write sent.");
    }finally{FinishClose();}
  }
  async Task TuneDirect(string target,long? hz,int delta){
    if(!await BeginManual())return;
    IRig current=rig;
    try{
      TuneResult result=await Task.Run(()=>((DirectRig)current).TuneBand(target,hz,delta));
      RenderBands(result.After);
      var state=await Task.Run(()=>current.Read());Render(state,true);updating=true;freq.Text=Rules.MHz(result.TargetHz);updating=false;edited=false;
      string name=target.ToUpperInvariant()+" "+Rules.MHz(result.TargetHz)+" MHz";
      Message(name+" verified; other band unchanged.");
      Log("Tune verified: "+name+"; MAIN "+Rules.MHz(result.Before.Main.Value)+" -> "+Rules.MHz(result.After.Main.Value)+"; SUB "+Rules.MHz(result.Before.Sub.Value)+" -> "+Rules.MHz(result.After.Sub.Value));
    }catch(TuneSafetyException e){
      if(e.After!=null&&e.After.Valid)RenderBands(e.After);
      PauseAutoRefresh(e.Message);
    }catch(ArgumentException e){Message(e.Message,true);Log("Tune blocked: "+e.Message);}
     catch(Exception e){PauseAutoRefresh("Tune readback failed: "+e.Message);}
    finally{EndOperation();}
  }
  async Task Action(string name,System.Action<IRig> write,bool overwrite,bool refreshPair=false){
    if(!await BeginManual())return;
    IRig current=rig;
    try{
      State result=await Task.Run(()=>{if(write!=null)write(current);return current.Read();});
      if(!refreshPair)Render(result,overwrite);
      if(refreshPair){BandPair pair=await Task.Run(()=>current.ReadBands());RenderBands(pair);if(!pair.Valid){Message("Frequency command completed but dual readback failed. See Activity log.",true);return;}Render(result,overwrite);} else if(write!=null&&lastBands!=null)MarkBandsStale("Radio setting changed. Click Read both for a fresh snapshot.");
      if(name!=null&&(name.StartsWith("Select ")||name.StartsWith("Set mode ")))ResetRepeaterRead();
      if(name!=null&&name.StartsWith("Select ")){toneRead.Text="Readback: not read · Use Read PL to check the selected band.";toneRead.ForeColor=Muted;}
      if(name!=null){Message((simulated?"DEMO — ":"")+name+" • readback updated.");Log(name+" → "+Rules.MHz(result.Hz)+" MHz / "+result.Mode);}
    }catch(ArgumentException e){Message(e.Message,true);Log((name??"Read radio")+" blocked: "+e.Message);}
    catch(RigError e){Message(e.Message+". Check Activity and the radio front panel.",true);Log((name??"Read radio")+" failed: "+e.Message);}
    catch(Exception e){Log((name??"Read radio")+" failed: "+e.Message);Disconnect("Radio operation could not be verified. Check the radio before reconnecting.");Message(e.Message,true);}
    finally{EndOperation();}
  }
  async Task SwitchBandVfo(string target,string selected){
    if(!await BeginManual())return;IRig current=rig;
    try{
      State after=await Task.Run(()=>{
        var d=current as DirectRig;var demoRig=current as Demo;
        if(d!=null)d.SwitchBandVfo(target,selected);
        else if(demoRig!=null)demoRig.SwitchBandVfo(target,selected);
        else throw new ArgumentException("Independent A/B switching requires Direct CI-V.");
        return current.Read();
      });
      ResetRepeaterRead();if(target=="Main"){knownDuplexRx=null;knownDuplexTx=null;possibleTx=false;}vfo.SelectedItem=target;
      var p=await Task.Run(()=>current.ReadBands());RenderBands(p);if(p.Valid)Render(after,true);
      var label=target=="Main"?mainVfoReq:subVfoReq;
      label.Text="Last req: "+selected;
      string result=target.ToUpperInvariant()+" VFO "+selected+" requested; "+(p.Valid?"frequencies refreshed.":"dual read unavailable.");
      Message(result+" Confirm A/B on radio.",!p.Valid);Log(result);
    }catch(ArgumentException e){Message(e.Message,true);Log("VFO request blocked: "+e.Message);}
    catch(RigError e){Message(e.Message,true);Log("VFO request rejected: "+e.Message);}
    catch(Exception e){Log("VFO operation failed: "+e.Message);Disconnect("VFO selection could not be verified.");Message(e.Message,true);}
    finally{EndOperation();}
  }
  async Task ProbeRequested(){
    if(rig==null||busy)return;
    string restore=(string)vfo.SelectedItem; if(restore!="Main"&&restore!="Sub"){Message("Choose MAIN or SUB as the restore band.",true);return;}
    if(!simulated&&MessageBox.Show(this,"This optional diagnostic explicitly selects MAIN, then SUB, and requests a return to "+restore+". Watch the radio's front panel and do not transmit during the test. Continue?","Probe MAIN/SUB",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
    await ReadBoth(true,restore);
  }
  async Task ReadBoth(bool probeMode,string restore="Main"){
    if(reportedTx){Message("Release PTT before reading both bands.",true);return;}
    if(!await BeginManual(true))return;if(reportedTx){Message("Release PTT before reading both bands.",true);EndOperation();return;}IRig current=rig;
    ResetRepeaterRead();Message(probeMode?"Probing MAIN/SUB by explicit band selection…":"Reading MAIN and SUB via Hamlib…");
    try{
      State state=await Task.Run(()=>current.Read());Render(state,true);
      BandPair pair=await Task.Run(()=>probeMode?current.ProbeBands(restore):current.ReadBands());
      RenderBands(pair);
      // Re-read current state after a manual probe (which requested a VFO restore).
      if(pair.Valid){State after=await Task.Run(()=>current.Read());Render(after,true);if(direct){string target=(string)vfo.SelectedItem;if(target=="Main"||target=="Sub"){updating=true;freq.Text=Rules.MHz(target=="Main"?pair.Main.Value:pair.Sub.Value);updating=false;edited=false;}}}
      if(pair.Valid){if(probeMode){bandStatus.Text="Manual snapshot · Use Read both to refresh without changing the access band.";}Message((simulated?"DEMO — ":"")+"MAIN and SUB read successfully. Compare them with the radio front panel.");Log("MAIN "+Rules.MHz(pair.Main.Value)+" / SUB "+Rules.MHz(pair.Sub.Value)+" MHz via "+pair.Method);}
      else{Message("MAIN/SUB read unavailable. Current frequency remains available; see Activity. Try Direct CI-V if using Hamlib.",true);}
    }catch(Exception e){PauseAutoRefresh("Band read failed: "+e.Message);}
    finally{EndOperation();}
  }
  void MarkBandsStale(string note){
    if(lastBands!=null&&lastBands.Valid){
      mainDisplay.ForeColor=Muted;subDisplay.ForeColor=Muted;
      mainInfo.Text=mainInfo.Text.Contains("RF match")?mainInfo.Text.Replace("last RF match","RF match").Replace("RF match","last RF match"):Rules.Band(lastBands.Main.Value)+" • last read "+lastBands.ReadAt.ToString("HH:mm:ss");
      subInfo.Text=subInfo.Text.Contains("RF match")?subInfo.Text.Replace("last RF match","RF match").Replace("RF match","last RF match"):Rules.Band(lastBands.Sub.Value)+" • last read "+lastBands.ReadAt.ToString("HH:mm:ss");
    }
    bandStatus.Text=note;bandStatus.ForeColor=Muted;RenderMeter(null,null,"S-meter: refresh paused");
  }
  void RenderBands(BandPair pair){
    if(pair.Valid){
      if(lastBands==null||!lastBands.Valid||BandPair.BandOf(lastBands.Main.Value)!=BandPair.BandOf(pair.Main.Value)||BandPair.BandOf(lastBands.Sub.Value)!=BandPair.BandOf(pair.Sub.Value)){RenderMeter(null,null,"S-meter: waiting for read");nextMeterSample=DateTime.MinValue;}
      if(knownDuplexRx.HasValue&&pair.Main!=knownDuplexRx){knownDuplexRx=null;knownDuplexTx=null;}possibleTx=false;lastBands=pair;needsReadBoth=false;
      rxMainHz=pair.Main.Value;rxSubHz=pair.Sub.Value;reportedTx=false;mainDisplay.Text=Rules.MHz(pair.Main.Value);subDisplay.Text=Rules.MHz(pair.Sub.Value);
      mainDisplay.ForeColor=Accent;subDisplay.ForeColor=SubAccent;
      mainInfo.Text=Rules.Band(pair.Main.Value)+" · "+pair.ReadAt.ToString("HH:mm:ss");
      subInfo.Text=Rules.Band(pair.Sub.Value)+" · "+pair.ReadAt.ToString("HH:mm:ss");
      bandStatus.Text=(simulated?"DEMO: ":"")+"Read via "+pair.Method+" · "+(pair.Method=="Manual band selection"?"manual snapshot":"snapshot; original access band restored");bandStatus.ForeColor=Muted;
    }else{
      needsReadBoth=true;if(auto.Checked)auto.Checked=false;MarkBandsStale("MAIN/SUB unavailable — retry Read both or try Probe bands.");
      bandStatus.ForeColor=Error;Log("MAIN/SUB read unavailable: "+pair.Note);
      if(lastBands==null){mainInfo.Text="Not identified";subInfo.Text="Not identified";}
    }
    RefreshRepeaterPreview();
  }
  void ResetRepeaterRead(){repRead.Text="Readback: not read. Auto (PARA) is a directory suggestion; verify locally.";repRead.ForeColor=Muted;}
  void SyncRepeater(){
    RefreshRepeaterPreview();
    if(!busy)UpdateControls();
  }
  void RefreshRepeaterPreview(){
    string target="Main";long? hz=null;
    if((direct||simulated)&&lastBands!=null&&lastBands.Valid){
      long current=rxMainHz??lastBands.Main.Value;if(BandPair.BandOf(current)==2||BandPair.BandOf(current)==70)hz=current;
    }
    if(repPreviewHz!=hz||repPreviewTarget!=target)ResetRepeaterRead();
    repPreviewHz=hz;repPreviewTarget=target;
    repTarget.Text="MAIN TX"+(hz.HasValue?" / "+Rules.Band(hz.Value):"")+"  (swap bands to change)";
    repTarget.ForeColor=Accent;
    repRx.Text=hz.HasValue?Rules.MHz(hz.Value):"-";repTx.Text="-";repOffset.Text="-";
    if(hz.HasValue){
      try{var plan=RepeaterPlan.For(hz.Value,repMode.SelectedIndex);repOffset.Text=(plan.Direction==0?"0.000":(plan.Direction<0?"-":"+")+RepeaterPlan.Magnitude(plan.Offset));repTx.Text=Rules.MHz(plan.Tx);}
      catch(ArgumentException){
        bool missing=repMode.SelectedIndex==0&&RepeaterPlan.PhilippineCenter(hz.Value)&&!RepeaterPlan.IsDirectoryPair(hz.Value);
        repOffset.Text=missing?"Manual":"Invalid";repTx.Text=missing?"Select shift":"Out of band";
        if(missing){repTarget.Text="MAIN TX / "+Rules.Band(hz.Value)+"  (no clear PARA match)";repTarget.ForeColor=Muted;}
      }
    }else if(rig!=null)repRead.Text=(direct||simulated)?"Repeater needs 2 m or 70 cm on MAIN. Swap MAIN/SUB if needed.":"Repeater control requires Direct CI-V.";
  }
  async Task Power(bool apply){
    if(rig==null||busy||closing||needsReadBoth||(!direct&&!simulated))return;
    int raw=PowerLevel.Raw(powerSlider.Value);
    if(!await BeginManual())return;IRig current=rig;
    try{
      var result=await Task.Run(()=>{
        var d=current as DirectRig;var sim=current as Demo;
        if(d!=null)return d.Power(raw,apply);
        if(sim!=null)return sim.Power(raw,apply);
        throw new ArgumentException("Power control requires Direct CI-V.");
      });
      RenderBands(result.After);
      if(result.Level.HasValue){
        powerSlider.Value=PowerLevel.Percent(result.Level.Value);
        powerRead.Text="Readback: "+powerSlider.Value+"%  ("+result.Level.Value+"/255)";
        powerRead.ForeColor=Accent;
        Message(apply?"RF power setting verified. Both frequencies unchanged.":"RF power setting read. Not measured output watts.");
      }else{
        powerRead.Text=apply?"ACK; verify actual RF power":"Power readback unavailable";
        powerRead.ForeColor=Muted;
        Message(apply?"RF power command acknowledged; verify power setting on the radio.":"Radio did not report RF power level.");
      }
      Log((apply?"Apply power: ":"Read power: ")+powerRead.Text);
    }catch(TuneSafetyException e){if(e.After!=null&&e.After.Valid)RenderBands(e.After);powerRead.Text="Power readback unverified";powerRead.ForeColor=Error;PauseAutoRefresh(e.Message);}
    catch(ArgumentException e){Message(e.Message,true);Log("Power blocked: "+e.Message);}
    catch(Exception e){powerRead.Text="Power readback unverified";powerRead.ForeColor=Error;PauseAutoRefresh("Power operation failed: "+e.Message);}
    finally{EndOperation();}
  }
  async Task Repeater(bool apply){
    if(!repPreviewHz.HasValue||busy||needsReadBoth)return;
    string target=repPreviewTarget;long expected=repPreviewHz.Value;int choice=repMode.SelectedIndex;
    if(apply){try{RepeaterPlan.For(expected,choice);}catch(ArgumentException e){Message(e.Message,true);return;}}
    if(!await BeginManual())return;IRig current=rig;
    try{
      var result=await Task.Run(()=>{
        var d=current as DirectRig;var demoRig=current as Demo;
        if(d!=null)return d.Repeater(target,expected,choice,apply);
        if(demoRig!=null)return demoRig.Repeater(target,expected,choice,apply);
        throw new ArgumentException("Repeater control requires Direct CI-V.");
      });
      RenderBands(result.After);
      var state=await Task.Run(()=>current.Read());Render(state,false);
      int? knownDirection=result.Direction??(result.Applied?(int?)result.Requested.Direction:null);
      if(knownDirection.HasValue&&result.After.Main.HasValue){
        knownDuplexRx=result.After.Main.Value;knownDuplexTx=knownDuplexRx.Value+knownDirection.Value*(long)result.Offset;
      }else if(knownDuplexRx!=result.After.Main||!knownDuplexTx.HasValue||(knownDuplexTx.Value!=knownDuplexRx&&Math.Abs(knownDuplexTx.Value-knownDuplexRx.Value)!=result.Offset)){knownDuplexRx=null;knownDuplexTx=null;}possibleTx=false;
      string stored=RepeaterPlan.Magnitude(result.Offset)+" MHz stored";
      string actual=result.Direction.HasValue?RepeaterPlan.Name(result.Direction.Value):apply?RepeaterPlan.Name(result.Requested.Direction)+" ACK; verify front panel":"direction not reported; verify front panel";
      if(result.Direction.HasValue){long actualTx=result.Requested.Rx+result.Direction.Value*(long)result.Offset;actual+=" / TX "+Rules.MHz(actualTx)+" MHz";}
      repRead.Text="Readback ("+target.ToUpperInvariant()+"): "+stored+" / "+actual;
      repRead.ForeColor=result.Direction.HasValue?Accent:Muted;
      Message(apply?(result.Direction.HasValue?"Duplex verified; both RX frequencies unchanged.":"Duplex command acknowledged; confirm direction on the radio."):"Duplex readback updated; check front panel if direction not reported.");
      Log((apply?"Applied duplex ":"Read duplex ")+repRead.Text+"; both RX frequencies unchanged.");
    }catch(DuplexReviewException e){RenderBands(e.Pair);ResetRepeaterRead();Message(e.Message,true);Log("Duplex review: "+e.Message);}
    catch(TuneSafetyException e){if(e.After!=null&&e.After.Valid)RenderBands(e.After);ResetRepeaterRead();PauseAutoRefresh(e.Message);}
    catch(ArgumentException e){Message(e.Message,true);Log("Duplex blocked: "+e.Message);}
    catch(Exception e){ResetRepeaterRead();PauseAutoRefresh("Duplex readback failed: "+e.Message);}
    finally{EndOperation();}
  }
  string ToneHz(int? hz){return hz.HasValue?(hz.Value/10m).ToString("0.0",Rules.C)+" Hz":"not reported";}
  string Flag(int? flag){return !flag.HasValue?"?":flag.Value!=0?"on":"off";}
  async Task Tone(bool write){
    if(busy||rig==null||closing||latest==null||(!direct&&latest.Mode!="FM"))return;
    int type=toneMode.SelectedIndex,tx=Rules.Tones[txTone.SelectedIndex],rx=Rules.Tones[rxTone.SelectedIndex];string target=(string)vfo.SelectedItem;
    if(!await BeginManual())return;IRig current=rig;
    try{
      if(direct){State state=await Task.Run(()=>{current.Vfo(target);return current.Read();});Render(state,true);} if(latest==null||latest.Mode!="FM"){Message("PL tone controls require FM mode.",true);return;}
      ToneState t=await Task.Run(()=>{if(write)current.SetTone(type,tx,rx);return current.ReadTone();});
      toneRead.Text="Readback: TONE "+Flag(t.Encode)+" ("+ToneHz(t.Tx)+")  /  TSQL "+Flag(t.Squelch)+" ("+ToneHz(t.Rx)+")";
      toneRead.ForeColor=Ink;
      if(t.Tx.HasValue&&Rules.Tones.Contains(t.Tx.Value))txTone.SelectedIndex=Array.IndexOf(Rules.Tones,t.Tx.Value);
      if(t.Rx.HasValue&&Rules.Tones.Contains(t.Rx.Value))rxTone.SelectedIndex=Array.IndexOf(Rules.Tones,t.Rx.Value);
      if(t.Encode.HasValue&&t.Squelch.HasValue)toneMode.SelectedIndex=t.Squelch.Value!=0?2:t.Encode.Value!=0?1:0;
      bool verified=write&&t.Matches(type,tx,rx); if(write){toneRead.ForeColor=verified?Accent:Error;Message(verified?"PL settings verified by radio readback.":"PL command sent but requested settings are not fully verified; see readback.",!verified);}else Message("PL actual radio readback updated. Unknown values are marked ?.");
      Log((write?(verified?"Applied PL (verified): ":"Applied PL (not verified): "):"Read PL: ")+toneRead.Text);
    }catch(ArgumentException e){Message(e.Message,true);Log("PL blocked: "+e.Message);}
    catch(RigError e){toneRead.Text="PL readback stale. A prior command may have succeeded; use Read PL.";toneRead.ForeColor=Error;Message(e.Message+". Check the front panel and read PL before retrying.",true);Log("PL command: "+e.Message);}
    catch(Exception e){Log("PL command failed: "+e.Message);Disconnect("Connection lost during PL operation; check radio settings.");Message("Connection lost. Check tone state on radio before retrying.",true);}
    finally{EndOperation();}
  }
  void Render(State s,bool overwrite){
    bool changed=latest==null||Rules.Band(latest.Hz)!=Rules.Band(s.Hz)||latest.Vfo!=s.Vfo||latest.Mode!=s.Mode;
    latest=s;
    vfoRead.Text="Current: "+Rules.MHz(s.Hz)+" MHz  ·  "+s.Vfo;
    modeRead.Text="Mode: "+s.Mode+"  /  Filter: "+(s.FilterLabel??(s.Width<0?"not reported":s.Width+" Hz"));
    string signalBand=!needsReadBoth&&lastBands!=null&&lastBands.Valid?lastBands.TargetOf(s.Hz):null;RenderMeter(s.RawSignal,s.Signal,signalBand??"S-meter: access unknown");
    if(changed){toneRead.Text=s.Mode=="FM"?"Readback: not read · Use Read PL to check the selected band.":"PL tone controls are available in FM mode.";toneRead.ForeColor=Muted;}
    if(overwrite||(!edited&&!freq.Focused&&!MenuOpen())){updating=true;freq.Text=Rules.MHz(s.Hz);updating=false;edited=false;}
    if(overwrite&&mode.Items.Contains(s.Mode))mode.SelectedItem=s.Mode;
  }
  void Disconnect(string message){
    IRig old=rig;rig=null;if(old!=null)try{old.Dispose();}catch(Exception e){Log("Serial close: "+e.Message);}if(auto.Checked)auto.Checked=false;needsReadBoth=false;latest=null;simulated=false;direct=false;lastBands=null;mainVfoReq.Text="No A/B request";subVfoReq.Text="No A/B request";
    knownDuplexRx=null;knownDuplexTx=null;rxMainHz=null;rxSubHz=null;possibleTx=false;reportedTx=false;lastReportedTx=null;meterBand=null;nextMeterSample=DateTime.MinValue;mainDisplay.Text="---.------";subDisplay.Text="---.------";
    mainDisplay.ForeColor=Accent;subDisplay.ForeColor=SubAccent;mainInfo.Text="Not read";subInfo.Text="Not read";
    vfoRead.Text="Current radio frequency: —";modeRead.Text="Mode: — / Filter: —";RenderMeter(null,null,"S-meter: unavailable");
    bandStatus.Text="MAIN/SUB readback pending. Connect to begin.";bandStatus.ForeColor=Muted;
    toneRead.Text="Readback: not read";toneRead.ForeColor=Muted;powerRead.Text="Not read (setting, not watts)";powerRead.ForeColor=Muted;ResetRepeaterRead();RefreshRepeaterPreview();Message(message);Log(message);UpdateControls();
  }
}
static class Program {
  [STAThread]public static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());}
}
}















